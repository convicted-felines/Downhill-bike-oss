using System.Collections;
using System.Collections.Generic;
using UnityGameFramework.Runtime;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 摔落人偶实体数据。用于在角色身体碰撞后生成人偶并拟合角色当前姿态。
    /// </summary>
    public class RagdollEntityData : EntityData
    {
        public Vector3 Velocity;
        public Animator SourceAnimator;
        public CyclistEntity CyclistToRestore;
        public Entity BikeEntity;
        /// <summary>
        /// 为 true 时降低 Joint 的 breakForce，各段刚体可在受力后断开散架。
        /// 关节断裂后 Unity 会销毁 Joint 组件；散架模式不复原关节，仅在下一次 Show 时重设骨骼/刚体位姿。
        /// </summary>
        public bool DetachLimbs;

        public string boneRootName;

        /// <summary>摔落触发瞬间采集的角色骨骼世界空间姿态；布偶创建后优先用此数据对齐。</summary>
        public RagdollBonePoseSnapshot BonePoseSnapshot;

        public RagdollEntityData(int entityId, int typeId) : base(entityId, typeId) { }

        public static RagdollEntityData Create(int entityId, int typeId, Vector3 position, Quaternion rotation, Vector3 velocity,
            Animator sourceAnimator, CyclistEntity cyclistToRestore, Entity bikeEntity, string assetName, string boneRootName,
            RagdollBonePoseSnapshot bonePoseSnapshot, bool detachLimbs = false)
        {
            var data = new RagdollEntityData(entityId, typeId)
            {
                Position = position,
                Rotation = rotation,
                Velocity = velocity,
                SourceAnimator = sourceAnimator,
                CyclistToRestore = cyclistToRestore,
                BikeEntity = bikeEntity,
                AssetName = assetName,
                boneRootName = boneRootName,
                BonePoseSnapshot = bonePoseSnapshot?.Clone(),
                DetachLimbs = detachLimbs
            };
            return data;
        }

        public override void Clear()
        {
            base.Clear();
            Velocity = Vector3.zero;
            SourceAnimator = null;
            CyclistToRestore = null;
            BikeEntity = null;
            DetachLimbs = false;
            boneRootName = null;
            BonePoseSnapshot?.Clear();
            BonePoseSnapshot = null;
        }
    }

    /// <summary>
    /// 摔落人偶实体：仅身体部位物理模拟；摄像机跟随配置的刚体骨骼。起身由 <see cref="CyclistAction_fall"/> 采样跟随点平移车手根节点，不同步旋转与关节姿态。
    /// </summary>
    public class RagdollEntity : Entity
    {
        private const float CharacterJointProjectionDistance = 0.1f;
        private const float CharacterJointProjectionAngle = 180f;
        private const float DetachBreakForce = 0.1f;

        private RagdollEntityData m_Data;
        private Rigidbody m_HipsRigidbody;
        private Transform m_HipsTransform;
        private List<Rigidbody> m_CachedRigidbodies;
        private Dictionary<Joint, (Rigidbody connectedBody, float breakForce, float breakTorque)> m_DefaultJointState;
        /// <summary>散架模式：Init 时缓存各骨骼默认 local 位姿，复用前还原以清除上次模拟对 localPosition 的改写。</summary>
        private List<DefaultLocalPose> m_DefaultLocalPoses;
        private Coroutine m_ReleasePhysicsCoroutine;

        private struct DefaultLocalPose
        {
            public Transform Transform;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
        }

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            CacheDefaultJointState();
            CacheDefaultLocalPoses();
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_Data = userData as RagdollEntityData;
            if (m_Data == null)
            {
                Log.Error("RagdollEntityData is invalid");
                return;
            }

            StopReleasePhysicsCoroutine();

            if (!m_Data.DetachLimbs)
            {
                RestoreDefaultJointConnections();
            }

            m_HipsTransform = FindChildRecursive(CachedTransform, m_Data.CyclistToRestore.CyclistPrefabConfig.ragBoneRoot.name);
            if (m_HipsTransform == null)
            {
                Log.Warning("RagdollEntity: rigidbody hip not found on ragdoll, fallback to root transform.");
                m_HipsTransform = CachedTransform;
            }

            m_HipsRigidbody = m_HipsTransform.GetComponent<Rigidbody>();
            if (m_HipsRigidbody == null && m_HipsTransform != CachedTransform)
            {
                m_HipsRigidbody = CachedTransform.GetComponent<Rigidbody>();
            }

            ApplyCapturedPoseAndSchedulePhysicsRelease();

            Transform cameraFollow = GetCameraFollowTransform();
            if (GameEntry.Control.bicycleCamera != null
                && GameEntry.Control.bicycleCamera.followTarget == m_Data.CyclistToRestore.CachedTransform
                && cameraFollow != null)
            {
                GameEntry.Control.bicycleCamera.SetFollowCyclist(cameraFollow, snapCameraState: false);
            }

            CyclistEntity sourceCyclist = m_Data.CyclistToRestore;
            if (sourceCyclist != null)
            {
                GameEntry.Entity.ShowEquippedAccessoriesForRagdoll(this, sourceCyclist);
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            GameEntry.Entity.HideAttachedAccessoryEntitiesForOwner(this);

            StopReleasePhysicsCoroutine();
            ResetRagdollPhysicsForPool();
            if (m_Data == null || !m_Data.DetachLimbs)
            {
                RestoreDefaultJointConnections();
            }

            m_Data = null;
            m_HipsRigidbody = null;
            m_HipsTransform = null;
            base.OnHide(isShutdown, userData);
        }

        private void CacheDefaultJointState()
        {
            if (m_DefaultJointState != null)
            {
                return;
            }

            m_DefaultJointState = new Dictionary<Joint, (Rigidbody connectedBody, float breakForce, float breakTorque)>();
            Joint[] joints = CachedTransform.GetComponentsInChildren<Joint>(true);
            for (int i = 0; i < joints.Length; i++)
            {
                Joint joint = joints[i];
                m_DefaultJointState[joint] = (joint.connectedBody, joint.breakForce, joint.breakTorque);
            }
        }

        private void CacheDefaultLocalPoses()
        {
            if (m_DefaultLocalPoses != null)
            {
                return;
            }

            Transform[] transforms = CachedTransform.GetComponentsInChildren<Transform>(true);
            m_DefaultLocalPoses = new List<DefaultLocalPose>(transforms.Length);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform transform = transforms[i];
                if (transform == CachedTransform)
                {
                    continue;
                }

                m_DefaultLocalPoses.Add(new DefaultLocalPose
                {
                    Transform = transform,
                    LocalPosition = transform.localPosition,
                    LocalRotation = transform.localRotation,
                    LocalScale = transform.localScale
                });
            }
        }

        /// <summary>
        /// 散架后各刚体独立运动，Unity 会把 Transform.localPosition 改成与父节点脱节的值；
        /// 复用前还原预制体默认 local 位姿，再叠加姿态快照的旋转，避免部位逐次越来越远。
        /// </summary>
        private void ResetHierarchyToDefaultLocalPoses()
        {
            if (m_DefaultLocalPoses == null)
            {
                return;
            }

            for (int i = 0; i < m_DefaultLocalPoses.Count; i++)
            {
                DefaultLocalPose pose = m_DefaultLocalPoses[i];
                if (pose.Transform == null)
                {
                    continue;
                }

                pose.Transform.localPosition = pose.LocalPosition;
                pose.Transform.localRotation = pose.LocalRotation;
                pose.Transform.localScale = pose.LocalScale;
            }
        }

        private void RestoreDefaultJointConnections()
        {
            if (m_DefaultJointState == null)
            {
                return;
            }

            foreach (KeyValuePair<Joint, (Rigidbody connectedBody, float breakForce, float breakTorque)> entry in m_DefaultJointState)
            {
                Joint joint = entry.Key;
                if (joint == null)
                {
                    continue;
                }

                joint.connectedBody = entry.Value.connectedBody;
                joint.breakForce = entry.Value.breakForce;
                joint.breakTorque = entry.Value.breakTorque;
            }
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

        private void ApplyCapturedPoseAndSchedulePhysicsRelease()
        {
            EnsureRigidbodyCache();
            PrepareRigidbodiesForPoseEdit(m_CachedRigidbodies);

            if (m_Data.DetachLimbs)
            {
                ResetHierarchyToDefaultLocalPoses();
            }

            bool poseApplied = m_Data.BonePoseSnapshot != null
                && m_Data.BonePoseSnapshot.TryApplyToRagdoll(CachedTransform, m_Data.boneRootName);

            if (!poseApplied)
            {
                Transform source = m_Data.CyclistToRestore != null ? m_Data.CyclistToRestore.CachedTransform : null;
                Transform sourceHips = source != null ? FindChildRecursive(source, m_Data.boneRootName) : null;
                if (sourceHips == null)
                {
                    Log.Warning("RagdollEntity: no pose snapshot and source bone root not found.");
                }
                else
                {
                    CopyHierarchyPose(sourceHips, m_HipsTransform);
                }
            }

            Physics.SyncTransforms();
            SyncRigidbodiesFromTransforms(m_CachedRigidbodies);

            if (m_Data.DetachLimbs)
            {
                ApplyDetachBreakForce();
                RealignJointAnchorsToCurrentPose();
            }
            else
            {
                RealignJointAnchorsToCurrentPose();
                ConfigureCharacterJointProjection();
            }

            m_ReleasePhysicsCoroutine = StartCoroutine(ReleasePhysicsAfterPoseSettled());
        }

        private IEnumerator ReleasePhysicsAfterPoseSettled()
        {
            // 姿态在 Update 中写入，延迟到下一 FixedUpdate 再开启动力学，避免首帧关节与 Transform 不同步。
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();

            if (m_Data != null && m_Data.DetachLimbs)
            {
                SyncRigidbodiesFromTransforms(m_CachedRigidbodies);
                RealignJointAnchorsToCurrentPose();
            }
            else
            {
                RealignJointAnchorsToCurrentPose();
            }

            ReleaseRigidbodiesToSimulation(m_CachedRigidbodies);
            if (m_Data != null)
            {
                ApplyVelocity(m_Data.Velocity);
            }

            m_ReleasePhysicsCoroutine = null;
        }

        private void StopReleasePhysicsCoroutine()
        {
            if (m_ReleasePhysicsCoroutine == null)
            {
                return;
            }

            StopCoroutine(m_ReleasePhysicsCoroutine);
            m_ReleasePhysicsCoroutine = null;
        }

        private void EnsureRigidbodyCache()
        {
            if (m_CachedRigidbodies == null)
            {
                m_CachedRigidbodies = new List<Rigidbody>(32);
            }
            else
            {
                m_CachedRigidbodies.Clear();
            }

            CachedTransform.GetComponentsInChildren(true, m_CachedRigidbodies);
        }

        private static void PrepareRigidbodiesForPoseEdit(List<Rigidbody> rigidbodies)
        {
            for (int i = 0; i < rigidbodies.Count; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (rb == null)
                {
                    continue;
                }

                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
        }

        private static void SyncRigidbodiesFromTransforms(List<Rigidbody> rigidbodies)
        {
            for (int i = 0; i < rigidbodies.Count; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (rb == null)
                {
                    continue;
                }

                rb.position = rb.transform.position;
                rb.rotation = rb.transform.rotation;
            }
        }

        private static void ReleaseRigidbodiesToSimulation(List<Rigidbody> rigidbodies)
        {
            for (int i = 0; i < rigidbodies.Count; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (rb == null)
                {
                    continue;
                }

                rb.position = rb.transform.position;
                rb.rotation = rb.transform.rotation;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = false;
            }

            Physics.SyncTransforms();
        }

        /// <summary>
        /// 按当前 Transform 相对位置重算 Joint.connectedAnchor，避免池化复用后仍使用旧锚点导致第二帧关节暴力拉扯。
        /// </summary>
        private void RealignJointAnchorsToCurrentPose()
        {
            Joint[] joints = CachedTransform.GetComponentsInChildren<Joint>(true);
            for (int i = 0; i < joints.Length; i++)
            {
                Joint joint = joints[i];
                Rigidbody connectedBody = joint.connectedBody;
                if (connectedBody == null)
                {
                    continue;
                }

                joint.autoConfigureConnectedAnchor = false;
                Vector3 anchorWorld = joint.transform.TransformPoint(joint.anchor);
                joint.connectedAnchor = connectedBody.transform.InverseTransformPoint(anchorWorld);
            }
        }

        private void ConfigureCharacterJointProjection()
        {
            CharacterJoint[] joints = CachedTransform.GetComponentsInChildren<CharacterJoint>(true);
            for (int i = 0; i < joints.Length; i++)
            {
                CharacterJoint joint = joints[i];
                joint.enableProjection = true;
                joint.projectionDistance = CharacterJointProjectionDistance;
                joint.projectionAngle = CharacterJointProjectionAngle;
            }
        }

        /// <summary>回池前重置刚体，避免下次 Show 继承上次模拟的速度。</summary>
        private void ResetRagdollPhysicsForPool()
        {
            EnsureRigidbodyCache();
            PrepareRigidbodiesForPoseEdit(m_CachedRigidbodies);

            if (m_Data != null && m_Data.DetachLimbs)
            {
                ResetHierarchyToDefaultLocalPoses();
                SyncRigidbodiesFromTransforms(m_CachedRigidbodies);
            }

            Physics.SyncTransforms();
        }

        /// <summary>散架模式：仅降低仍存在的 Joint 断开阈值，不备份/恢复连接。</summary>
        private void ApplyDetachBreakForce()
        {
            CharacterJoint[] joints = CachedTransform.GetComponentsInChildren<CharacterJoint>(true);
            for (int i = 0; i < joints.Length; i++)
            {
                CharacterJoint joint = joints[i];
                joint.breakForce = DetachBreakForce;
                joint.breakTorque = DetachBreakForce;
            }
        }

        private static void CopyHierarchyPose(Transform source, Transform target)
        {
            if (source == null || target == null)
            {
                return;
            }

            target.SetPositionAndRotation(source.position, source.rotation);

            int childCount = Mathf.Min(source.childCount, target.childCount);
            for (int i = 0; i < childCount; i++)
            {
                CopyHierarchyPose(source.GetChild(i), target.GetChild(i));
            }
        }

        private void ApplyVelocity(Vector3 velocity)
        {
            if (m_Data != null && m_Data.DetachLimbs)
            {
                EnsureRigidbodyCache();
                for (int i = 0; i < m_CachedRigidbodies.Count; i++)
                {
                    m_CachedRigidbodies[i].velocity = velocity;
                }

                return;
            }

            if (m_HipsRigidbody != null)
            {
                m_HipsRigidbody.velocity = velocity;
            }
        }

        public Transform HipsTransform => m_HipsTransform != null ? m_HipsTransform : CachedTransform;

        /// <summary>摄像机跟随用骨骼（<see cref="CyclistPrefabConfig.ragDollCameraFollowTarget"/>，否则髋部）。</summary>
        public Transform CameraFollowTransform => GetCameraFollowTransform();

        /// <summary>采样摄像机所跟随的布偶刚体世界坐标，供起身时平移车手根节点。</summary>
        public bool TryGetCameraFollowWorldPosition(out Vector3 worldPosition)
        {
            Transform follow = GetCameraFollowTransform();
            if (follow == null)
            {
                worldPosition = default;
                return false;
            }

            worldPosition = follow.position;
            return true;
        }

        private Transform GetCameraFollowTransform()
        {
            CyclistPrefabConfig config = m_Data?.CyclistToRestore?.CyclistPrefabConfig;
            if (config?.ragDollCameraFollowTarget != null)
            {
                Transform configured = FindChildRecursive(CachedTransform, config.ragDollCameraFollowTarget.name);
                if (configured != null)
                {
                    return configured;
                }
            }

            return HipsTransform;
        }

        /// <summary>当前人偶是否由指定车手摔落流程生成（用于脱卡时查找并回收）。</summary>
        public bool IsBoundToCyclist(CyclistEntity cyclist)
        {
            return cyclist != null && m_Data != null && ReferenceEquals(m_Data.CyclistToRestore, cyclist);
        }

        /// <summary>散架模式：关节断裂后各刚体已分离，起身缓动需逐骨世界位姿插值。</summary>
        public bool DetachLimbs => m_Data != null && m_Data.DetachLimbs;

        /// <summary>起身缓动前冻结布偶刚体，便于逐帧写入关节姿态。</summary>
        public void FreezeForStandUpBlend()
        {
            StopReleasePhysicsCoroutine();
            EnsureRigidbodyCache();
            PrepareRigidbodiesForPoseEdit(m_CachedRigidbodies);
        }

        /// <summary>手动改写布偶骨骼后同步刚体与关节锚点。</summary>
        public void SyncPoseAfterManualEdit()
        {
            EnsureRigidbodyCache();
            SyncRigidbodiesFromTransforms(m_CachedRigidbodies);
            Physics.SyncTransforms();

            if (m_Data == null || !m_Data.DetachLimbs)
            {
                RealignJointAnchorsToCurrentPose();
            }
        }

        /// <summary>采样髋部世界坐标，供起身时将角色根节点对齐到布偶臀部。</summary>
        public bool TryGetHipsWorldPosition(out Vector3 worldPosition)
        {
            if (m_HipsTransform == null)
            {
                worldPosition = default;
                return false;
            }

            worldPosition = m_HipsTransform.position;
            return true;
        }
    }
}
