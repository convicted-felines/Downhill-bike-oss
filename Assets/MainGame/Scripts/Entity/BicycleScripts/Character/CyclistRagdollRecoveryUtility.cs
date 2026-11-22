using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 摔落布偶起身上下文，供自定义恢复策略读取摔落锚点与布偶状态。
    /// </summary>
    public sealed class CyclistFallRecoveryContext
    {
        public Vector3 FallAnchorWorld { get; }
        public Quaternion FallAnchorRotation { get; }
        public Vector3 FollowBoneLocalOffsetFromRoot { get; }
        public RagdollEntity Ragdoll { get; }

        private CyclistFallRecoveryContext(
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            Vector3 followBoneLocalOffsetFromRoot,
            RagdollEntity ragdoll)
        {
            FallAnchorWorld = fallAnchorWorld;
            FallAnchorRotation = fallAnchorRotation;
            FollowBoneLocalOffsetFromRoot = followBoneLocalOffsetFromRoot;
            Ragdoll = ragdoll;
        }

        public static CyclistFallRecoveryContext Create(
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            Vector3 followBoneLocalOffsetFromRoot,
            RagdollEntity ragdoll)
        {
            return new CyclistFallRecoveryContext(
                fallAnchorWorld,
                fallAnchorRotation,
                followBoneLocalOffsetFromRoot,
                ragdoll);
        }
    }

    /// <summary>
    /// 摔落倒计时结束后的自定义恢复策略（如跑酷关卡传送至存档点）。
    /// </summary>
    public interface ICyclistFallRecoveryHandler
    {
        void RecoverFromFall(CyclistEntity cyclist, CyclistFallRecoveryContext context);
    }

    /// <summary>
    /// 车手摔落布偶起身位姿计算与恢复应用，供 <see cref="CyclistAction_fall"/> 与关卡逻辑复用。
    /// </summary>
    public static class CyclistRagdollRecoveryUtility
    {
        private const float RecoverBelowGroundProbeSky = 40f;
        private const float RecoverBelowGroundProbeDown = 250f;
        private const float RecoverBelowGroundEpsilon = 0.12f;
        private const float RecoverGroundMinNormalY = 0.35f;

        public static void ApplyDefaultStandUpRecovery(
            CyclistEntity cyclist,
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            Vector3 followBoneLocalOffsetFromRoot)
        {
            if (cyclist == null)
            {
                return;
            }

            RagdollEntity ragdoll = CyclistEntity.FindActiveRagdollEntityFor(cyclist);
            BeginDefaultStandUpRecovery(cyclist, fallAnchorWorld, fallAnchorRotation, ragdoll);
        }

        /// <summary>
        /// 根据布偶臀部关节 Z 轴朝向选择起身动画：朝向上用坐起身，朝向地面用趴起身。
        /// </summary>
        public static string ResolveGetUpAnimatorStateName(RagdollEntity ragdoll)
        {
            Transform hips = ragdoll?.HipsTransform;
            if (hips == null)
            {
                return CyclistEntity.SitGetUpAnimatorStateName;
            }

            float upComponent = Vector3.Dot(hips.forward, Vector3.up);
            return upComponent >= 0f
                ? CyclistEntity.SitGetUpAnimatorStateName
                : CyclistEntity.ProneGetUpAnimatorStateName;
        }

        /// <summary>
        /// 摔落倒计时结束后进入起身状态：布偶缓动到起身动画起始姿势，再播放起身动画。
        /// </summary>
        public static void BeginDefaultStandUpRecovery(
            CyclistEntity cyclist,
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            RagdollEntity ragdoll)
        {
            if (cyclist == null)
            {
                return;
            }

            if (ragdoll == null)
            {
                Quaternion recoveryRotation = ResolveRecoveryWorldRotation(fallAnchorRotation, null);
                ApplyRecoverToExplicitPose(cyclist, fallAnchorWorld, recoveryRotation);
                return;
            }

            cyclist.ChangeState(
                CyclistState.起身,
                CyclistGetUpEnterData.Create(fallAnchorWorld, fallAnchorRotation, ragdoll));
        }

        public static Vector3 ResolveRecoveryWorldPositionFromHips(
            Transform cyclistRoot,
            CyclistPrefabConfig config,
            Vector3 ragdollHipsWorld,
            Quaternion recoveryRotation)
        {
            Vector3 hipLocalOffset = ResolveHipLocalOffsetFromRoot(cyclistRoot, config);
            Vector3 rootWorld = ragdollHipsWorld - recoveryRotation * hipLocalOffset;
            return SnapRecoveryRootToGround(rootWorld);
        }

        public static Vector3 ResolveHipLocalOffsetFromRoot(Transform cyclistRoot, CyclistPrefabConfig config)
        {
            Transform hipBone = FindHipBoneTransform(cyclistRoot, config);
            return hipBone != null
                ? cyclistRoot.InverseTransformPoint(hipBone.position)
                : Vector3.zero;
        }

        /// <summary>与布偶镜头跟随点一致的骨骼（优先 <see cref="CyclistPrefabConfig.ragDollCameraFollowTarget"/>）。</summary>
        public static Transform ResolveCameraFollowTransform(Transform cyclistRoot, CyclistPrefabConfig config)
        {
            return FindFollowBoneTransform(cyclistRoot, config);
        }

        /// <summary>
        /// 隐藏布偶、恢复车手实体显示并置于指定位姿，切回行走状态。
        /// </summary>
        public static void ApplyRecoverToExplicitPose(CyclistEntity cyclist, Vector3 worldPosition, Quaternion worldRotation)
        {
            if (cyclist == null)
            {
                return;
            }

            HideBoundRagdollIfAny(cyclist);
            cyclist.ClearBikeControllerReference();
            cyclist.SetCyclistWorldPose(worldPosition, worldRotation);
            cyclist.ResetAnimatorToWalkIdle();
            cyclist.ForceApplyIkWeightsImmediate("步行");
            SetCyclistPresentationActive(cyclist, true);

            if (GameEntry.Control.bicycleCamera != null)
            {
                GameEntry.Control.bicycleCamera.SetFollowCyclist(cyclist.CachedTransform, snapCameraState: false);
            }

            cyclist.ChangeState(CyclistState.行走);
        }

        public static void HideBoundRagdollIfAny(CyclistEntity cyclist)
        {
            RagdollEntity ragdoll = CyclistEntity.FindActiveRagdollEntityFor(cyclist);
            if (ragdoll != null)
            {
                GameEntry.Entity.HideEntity(ragdoll);
            }
        }

        public static Vector3 ResolveFollowBoneLocalOffsetFromRoot(Transform cyclistRoot, CyclistPrefabConfig config)
        {
            Transform followBone = FindFollowBoneTransform(cyclistRoot, config);
            return followBone != null
                ? cyclistRoot.InverseTransformPoint(followBone.position)
                : Vector3.zero;
        }

        public static Quaternion ResolveRecoveryWorldRotation(Quaternion fallAnchorRotation, RagdollEntity ragdoll)
        {
            if (ragdoll != null)
            {
                Transform follow = ragdoll.CameraFollowTransform;
                if (follow != null)
                {
                    if (TryGetHorizontalLookRotation(follow.forward, out Quaternion fromRagdoll))
                    {
                        return fromRagdoll;
                    }

                    if (TryGetHorizontalLookRotation(follow.right, out fromRagdoll))
                    {
                        return fromRagdoll;
                    }
                }
            }

            return ResolveUprightYawFromRotation(fallAnchorRotation);
        }

        /// <summary>
        /// 角色已采样起身动画第 0 帧后，绕世界 Y 轴搜索根节点 Yaw，使角色臀部世界旋转与布偶最接近。
        /// 趴/坐起身时髋部常大角度侧倾，直接读 eulerAngles.y 会触发万向节锁并出现约 90° 偏差。
        /// </summary>
        public static Quaternion ResolveRecoveryWorldRotationAlignedToRagdollHipYaw(
            Transform cyclistRoot,
            CyclistPrefabConfig config,
            RagdollEntity ragdoll,
            Quaternion initialRecoveryRotation)
        {
            Transform cyclistHip = FindHipBoneTransform(cyclistRoot, config);
            Transform ragdollHip = ragdoll?.HipsTransform;
            if (cyclistHip == null || ragdollHip == null)
            {
                return ExtractUprightYawRotation(initialRecoveryRotation);
            }

            float currentRootYaw = ExtractUprightYawRotation(initialRecoveryRotation).eulerAngles.y;
            float rootYawDelta = FindBestRootYawDeltaForHipAlignment(
                cyclistHip.rotation,
                ragdollHip.rotation);
            float alignedRootYaw = currentRootYaw + rootYawDelta;
            return Quaternion.Euler(0f, alignedRootYaw, 0f);
        }

        /// <summary>
        /// 求绕世界 Y 轴旋转角色后，角色臀部与布偶臀部四元数角距离最小的增量（度）。
        /// </summary>
        private static float FindBestRootYawDeltaForHipAlignment(
            Quaternion characterHipWorldRot,
            Quaternion ragdollHipWorldRot)
        {
            float bestDelta = 0f;
            float bestAngle = float.MaxValue;

            for (int i = 0; i < 720; i++)
            {
                float delta = i * 0.5f;
                Quaternion adjustedHip = Quaternion.Euler(0f, delta, 0f) * characterHipWorldRot;
                float angle = Quaternion.Angle(adjustedHip, ragdollHipWorldRot);
                if (IsBetterHipYawDeltaCandidate(angle, delta, bestAngle, bestDelta))
                {
                    bestAngle = angle;
                    bestDelta = delta;
                }
            }

            return Mathf.DeltaAngle(0f, bestDelta);
        }

        private static bool IsBetterHipYawDeltaCandidate(
            float angle,
            float delta,
            float bestAngle,
            float bestDelta)
        {
            if (angle < bestAngle - 1e-4f)
            {
                return true;
            }

            if (Mathf.Abs(angle - bestAngle) > 1e-4f)
            {
                return false;
            }

            return Mathf.Abs(Mathf.DeltaAngle(0f, delta)) < Mathf.Abs(Mathf.DeltaAngle(0f, bestDelta));
        }

        private static Quaternion ExtractUprightYawRotation(Quaternion source)
        {
            Vector3 euler = source.eulerAngles;
            return Quaternion.Euler(0f, euler.y, 0f);
        }

        public static Vector3 ResolveRecoveryWorldPosition(
            Vector3 fallAnchorWorld,
            Vector3 followBoneLocalOffsetFromRoot,
            Quaternion recoveryRotation,
            Vector3? ragdollFollowWorld)
        {
            if (!ragdollFollowWorld.HasValue || IsFollowPointBelowGround(ragdollFollowWorld.Value))
            {
                return fallAnchorWorld;
            }

            Vector3 rootWorld = ragdollFollowWorld.Value - recoveryRotation * followBoneLocalOffsetFromRoot;
            return SnapRecoveryRootToGround(rootWorld);
        }

        private static void SetCyclistPresentationActive(CyclistEntity cyclist, bool active)
        {
            if (active)
            {
                cyclist.RestoreCyclistLogicRenderersIfSuppressed();
            }

            cyclist.Visible = active;

            if (cyclist.CyclistAnimator != null)
            {
                cyclist.CyclistAnimator.enabled = active;
            }

            if (active)
            {
                cyclist.EnableWalkPhysics();
            }
            else
            {
                cyclist.DisableWalkPhysics();
            }
        }

        private static Transform FindHipBoneTransform(Transform root, CyclistPrefabConfig config)
        {
            if (root == null)
            {
                return null;
            }

            if (config?.ragBoneRoot != null)
            {
                Transform hips = FindChildRecursive(root, config.ragBoneRoot.name);
                if (hips != null)
                {
                    return hips;
                }
            }

            return root;
        }

        private static Transform FindFollowBoneTransform(Transform root, CyclistPrefabConfig config)
        {
            if (root == null)
            {
                return null;
            }

            if (config?.ragDollCameraFollowTarget != null)
            {
                Transform configured = FindChildRecursive(root, config.ragDollCameraFollowTarget.name);
                if (configured != null)
                {
                    return configured;
                }
            }

            if (config?.ragBoneRoot != null)
            {
                Transform hips = FindChildRecursive(root, config.ragBoneRoot.name);
                if (hips != null)
                {
                    return hips;
                }
            }

            return root;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Quaternion ResolveUprightYawFromRotation(Quaternion source)
        {
            if (TryGetHorizontalLookRotation(source * Vector3.forward, out Quaternion look))
            {
                return look;
            }

            if (TryGetHorizontalLookRotation(source * Vector3.right, out look))
            {
                return look;
            }

            return Quaternion.identity;
        }

        private static bool TryGetHorizontalLookRotation(Vector3 worldDirection, out Quaternion lookRotation)
        {
            Vector3 flat = worldDirection;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-4f)
            {
                lookRotation = Quaternion.identity;
                return false;
            }

            lookRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            return true;
        }

        private static Vector3 SnapRecoveryRootToGround(Vector3 rootWorld)
        {
            int mask = Physics.DefaultRaycastLayers;
            Vector3 rayOrigin = rootWorld + Vector3.up * RecoverBelowGroundProbeSky;
            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit,
                    RecoverBelowGroundProbeSky + RecoverBelowGroundProbeDown, mask, QueryTriggerInteraction.Ignore))
            {
                return rootWorld;
            }

            if (hit.normal.y < RecoverGroundMinNormalY)
            {
                return rootWorld;
            }

            if (rootWorld.y < hit.point.y - RecoverBelowGroundEpsilon)
            {
                return new Vector3(rootWorld.x, hit.point.y + RecoverBelowGroundEpsilon, rootWorld.z);
            }

            return rootWorld;
        }

        private static bool IsFollowPointBelowGround(Vector3 followWorld)
        {
            int mask = Physics.DefaultRaycastLayers;
            Vector3 rayOrigin = followWorld + Vector3.up * RecoverBelowGroundProbeSky;
            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit,
                    RecoverBelowGroundProbeSky + RecoverBelowGroundProbeDown, mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            if (hit.normal.y < RecoverGroundMinNormalY)
            {
                return false;
            }

            return followWorld.y < hit.point.y - RecoverBelowGroundEpsilon;
        }
    }
}
