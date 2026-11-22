using UnityGameFramework.Runtime;
using DG.Tweening;
using GameFramework.Event;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using System.Collections;

namespace MainGame
{
    public class CyclistAction_cycling : CyclistActionMode
    {
        private const float MountBikeMoveDuration = 0.5f;
        private const float MountHorizontalOffset = 0.3f;
        /// <summary>与 OnBike 动画时长对齐（64 帧 @ 30fps，Animator Speed = 2）。</summary>
        private const float MountCharacterShiftDuration = 1f;
        private const string RidingIkRuntimeRootName = "RidingIkRuntimeTargets";
        private const string LeftHandRidingIkTargetName = "LeftHandRidingIkTarget";
        private const string RightHandRidingIkTargetName = "RightHandRidingIkTarget";
        private const string LeftFootRidingIkTargetName = "LeftFootRidingIkTarget";
        private const string RightFootRidingIkTargetName = "RightFootRidingIkTarget";

        public CyclistAction_cycling(CyclistEntity cyclist) : base(cyclist) { }

        #region 字段与属性

        private BikeController bikeController;
        private CyclingIKConfig ikConfig;
        private IKWeightConfig currentIKWeights;
        private float lastSpeed = 0f;
        private bool m_HasSubscribedEvents = false;
        private Tween m_RestoreRideIdleIkTween;
        private Sequence m_MountBikeSequence;
        private Tween m_MountBikeRecoveryDelayTween;
        private Tween m_MountUnlockTween;
        private Tween m_MountCharacterShiftTween;
        private Vector3 m_MountOffsetDirectionWorld;
        private Vector3 m_PreMountWorldPosition;
        private readonly object m_IkWeightTweenId = new object();

        /// <summary> 上车流程（移车、挂接、上车 IK 混合）是否已全部结束，允许按输入手动下车。 </summary>
        private bool m_CanManualDismount = false;

        /// <summary> 当前是否有特技逻辑执行中（由 stuntDuration 计时，与 Animator 播放状态无关）。 </summary>
        private bool m_IsStuntExecuting = false;

        private int m_ActiveStuntId = -1;
        private string m_ActiveStuntName;

        /// <summary> 供碰撞等逻辑判断：特技是否仍在配置时长窗口内。 </summary>
        public bool IsStuntExecuting => m_IsStuntExecuting;

        private Transform m_LeftHandIkRuntimeTarget;
        private Transform m_RightHandIkRuntimeTarget;
        private Transform m_LeftFootIkRuntimeTarget;
        private Transform m_RightFootIkRuntimeTarget;
        private Transform m_HipIkSaddleSrc;
        private Transform m_HipIkChargeSrc;
        private Transform m_HipIkJumpSrc;

        private float m_LastHipSaddle = 1f;
        private float m_LastHipCharge;
        private float m_LastHipJump;
        private bool m_WasBunnyHopCharging;

        public override CyclistState State => CyclistState.骑行;

        /// <summary> 供实体判断：仅在为 true 时响应手动下车（摔落等强制切状态不经过此判断）。 </summary>
        public bool IsManualDismountAllowed => m_CanManualDismount;

        #endregion

        #region 生命周期方法

        public override void OnEnter(object userData = null)
        {
            _BikeController = _CyclistEntity._BikeController;
            if (_BikeController == null)
            {
                Log.Warning("Bike entity is null.");
                return;
            }

            m_CanManualDismount = false;
            KillMountBikeSequence();
            KillMountUnlockTween();
            KillIkWeightTweens();

            SubscribeEvents();

            _CyclistEntity.DisableWalkPhysics();
            _BikeController.BeginMountSequencePhysicsLock();

            m_MountOffsetDirectionWorld = GetMountOffsetDirectionWorld();
            m_PreMountWorldPosition = _CyclistEntity.CachedTransform.position;
            Vector3 bikeTargetPosition = m_PreMountWorldPosition + m_MountOffsetDirectionWorld * MountHorizontalOffset;

            Tween bikeMovement = _BikeController.CachedTransform.DOMove(bikeTargetPosition, MountBikeMoveDuration);
            Tween bikeRotation = _BikeController.CachedTransform.DORotate(_CyclistEntity.CachedTransform.rotation.eulerAngles, MountBikeMoveDuration);

            m_MountBikeSequence = DOTween.Sequence();
            m_MountBikeSequence.Join(bikeMovement);
            m_MountBikeSequence.Join(bikeRotation);
            m_MountBikeSequence.OnComplete(() =>
            {
                m_MountBikeSequence = null;
                BeginFinalizeMountAfterBikeApproach();
            });
        }

        public override void OnExit(object userData = null)
        {
            KillMountBikeSequence();
            KillMountUnlockTween();
            KillMountCharacterShiftTween();
            _BikeController?.EndMountSequencePhysicsLock();

            UnsubscribeEvents();
            m_CanManualDismount = false;

            if (_CyclistEntity.CyclistAnimator != null)
            {
                _CyclistEntity.CyclistAnimator.SetBool("Bike_IsGrounded", false);
            }

            bool isFall = userData is CyclistFallEnterData;
            bool isRecycle = userData == CyclistEntity.EntityRecycleExitReason;
            bool isCableTransfer = userData == CyclistEntity.CableTransferTeleportExitReason;
            bool isManualDismount = !isFall && !isRecycle && !isCableTransfer;

            // 手动下车：保留 IK 目标与当前权重，由 OffBike / idle 状态的 CyclistIKStateBehaviour 缓动至步行。
            if (!isManualDismount)
            {
                KillIkWeightTweens();
                ClearIKTargets();
            }

            // 因身体碰撞切到摔落时，由 CyclistAction_fall 统一脱钩/隐藏/布偶；此处关闭骑行 IK，不触发 OffBike 与 Detach
            if (isFall)
            {
                AbortStuntRecoveryForFall();
                ApplyIKWeightsImmediate("步行");
                return;
            }

            // 实体回池回收 / 传送塔线缆滑行：只做脱钩与 IK 复位，不播下车动画、不启动 DOMove 补间。
            if (isRecycle || isCableTransfer)
            {
                KillRestoreRideIdleIkTween();
                m_IsStuntExecuting = false;
                m_ActiveStuntId = -1;
                m_ActiveStuntName = null;
                ApplyIKWeightsImmediate("步行");
                GameEntry.Entity.DetachEntity(_CyclistEntity);
                return;
            }

            KillRestoreRideIdleIkTween();
            m_IsStuntExecuting = false;
            m_ActiveStuntId = -1;
            m_ActiveStuntName = null;

            // 必须先清 Bike_Charge，否则 Base Layer AnyState 会拉回 onbike_charge，与 OffBike 冲突导致卡在蓄力态。
            ResetCyclingChargeAnimatorState(_CyclistEntity.CyclistAnimator);
            _CyclistEntity.CyclistAnimator.SetTrigger("OffBike");
            _CyclistEntity.CyclistAnimator.SetFloat("BikeSpeed", 0f);
            _CyclistEntity.CyclistAnimator.SetBool("Bike_Sprint", false);
            _CyclistEntity.IsDismountPositionShifting = true;
            _CyclistEntity.DisableWalkPhysics();
            GameEntry.Entity.DetachEntity(_CyclistEntity);
            BeginDismountWorldShift();
        }

        public override void OnUpdate(float deltaTime)
        {
            UpdateCyclingAnimatorParameters();
            TryExitCyclingFromInput();
            _CyclistEntity.PollDropItemPickupInput();
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
        }

        public override void OnLateUpdate(float deltaTime)
        {
            UpdateRidingHandIkTargets();
            UpdateRidingFootIkTargets();
        }

        /// <summary>移车对齐结束后挂接骑手并进入骑行。</summary>
        private void BeginFinalizeMountAfterBikeApproach()
        {
            if (!CanContinueMountSequence())
            {
                return;
            }

            KillMountBikeRecoveryDelayTween();
            CompleteMountAndEnterRiding();
        }

        private void CompleteMountAndEnterRiding()
        {
            m_MountBikeRecoveryDelayTween = null;
            if (!CanContinueMountSequence())
            {
                return;
            }

            GameEntry.Entity.AttachEntity(_CyclistEntity, _BikeController, "BikeRoot/CyclistRoot");
            Transform cyclistTransform = _CyclistEntity.CachedTransform;
            _CyclistEntity.SetCyclistWorldPose(m_PreMountWorldPosition, _BikeController.CachedTransform.rotation);
            _CyclistEntity.CyclistAnimator.SetFloat("ManSpeed", 0);
            _CyclistEntity.CyclistAnimator.SetFloat("BikeSpeed", 0f);
            _CyclistEntity.CyclistAnimator.SetBool("Bike_Sprint", false);
            _CyclistEntity.CyclistAnimator.SetTrigger("OnBike");
            SetIKTarget();
            // IK 由 OnBike / onbike_idle 等状态的 CyclistIKStateBehaviour 驱动，避免与 ridebike 补间抢占。
            BeginMountCharacterShift();
            ScheduleMountUnlockAfterIkBlend(MountCharacterShiftDuration);
        }

        private bool CanContinueMountSequence()
        {
            if (_CyclistEntity == null || _CyclistEntity.cyclistState != CyclistState.骑行)
            {
                return false;
            }

            if (_CyclistEntity._BikeController == null || _CyclistEntity._BikeController != _BikeController)
            {
                return false;
            }

            return true;
        }

        #endregion

        #region IK 管理

        private void SetIKTarget()
        {
            // 检查是否已经获取到 BikeEntity 和相关配置
            if (_CyclistEntity._BikeController == null || _CyclistEntity._BikeController._BikeControllerPrefabData == null)
            {
                Log.Warning("BikeEntity or BikePrefabConfig is null.");
                return;
            }

            var bikeConfig = _CyclistEntity._BikeController._BikeControllerPrefabData;
            var cyclistConfig = _CyclistEntity.CyclistPrefabConfig;
            if (cyclistConfig == null)
            {
                Log.Warning("[RidingIK] CyclistPrefabConfig is null.");
                return;
            }

            LogRidingIkSetupIssues(cyclistConfig, bikeConfig);

            // 髋部 MultiParent：默认车座；若自行车配置了蓄力点+起跳点则启用三源（权重由 CyclingIKConfig + Animator 蓄力等行为脚本驱动）
            m_HipIkSaddleSrc = null;
            m_HipIkChargeSrc = null;
            m_HipIkJumpSrc = null;
            m_LastHipSaddle = 1f;
            m_LastHipCharge = 0f;
            m_LastHipJump = 0f;

            if (cyclistConfig.hipIKConstraint != null && bikeConfig.saddleTargetTransform != null)
            {
                var hipData = cyclistConfig.hipIKConstraint.data;
                Transform chargeTf = bikeConfig.hipChargePointTransform;
                Transform jumpTf = bikeConfig.hipJumpPointTransform;
                if (chargeTf != null && jumpTf != null)
                {
                    m_HipIkSaddleSrc = bikeConfig.saddleTargetTransform;
                    m_HipIkChargeSrc = chargeTf;
                    m_HipIkJumpSrc = jumpTf;
                    var hipSources = new WeightedTransformArray(3);
                    hipSources.SetTransform(0, m_HipIkSaddleSrc);
                    hipSources.SetWeight(0, 1f);
                    hipSources.SetTransform(1, m_HipIkChargeSrc);
                    hipSources.SetWeight(1, 0f);
                    hipSources.SetTransform(2, m_HipIkJumpSrc);
                    hipSources.SetWeight(2, 0f);
                    hipData.sourceObjects = hipSources;
                    cyclistConfig.hipIKConstraint.data = hipData;
                }
                else
                {
                    var hipSources = new WeightedTransformArray(1);
                    hipSources.SetTransform(0, bikeConfig.saddleTargetTransform);
                    hipSources.SetWeight(0, 1f);
                    hipData.sourceObjects = hipSources;
                    cyclistConfig.hipIKConstraint.data = hipData;
                }
            }

            // 设置胸部 IK 目标 - TwistChain 使用胸部目标作为 root/tip 目标来驱动胸椎扭转
            if (cyclistConfig.chestIKChainIKConstraint != null && bikeConfig.chestIkTargetTransform != null)
            {
                var chestData = cyclistConfig.chestIKChainIKConstraint.data;
                chestData.target = bikeConfig.chestIkTargetTransform;
                cyclistConfig.chestIKChainIKConstraint.data = chestData;
            }

            SetupRidingHandIkTargets();
            UpdateRidingHandIkTargets();
            SetTwoBoneIkTarget(cyclistConfig.handIK_LeftConstraint, m_LeftHandIkRuntimeTarget);
            SetTwoBoneIkTarget(cyclistConfig.handIK_RightConstraint, m_RightHandIkRuntimeTarget);

            SetupRidingFootIkTargets();
            UpdateRidingFootIkTargets();

            SetTwoBoneIkTarget(
                cyclistConfig.footIK_LeftConstraint,
                m_LeftFootIkRuntimeTarget,
                bikeConfig.leftkneeDirectionHintTransform);

            SetTwoBoneIkTarget(
                cyclistConfig.footIK_RightConstraint,
                m_RightFootIkRuntimeTarget,
                bikeConfig.rightkneeDirectionHintTransform);

            // 设置后要构建一次才能有效
            if (_CyclistEntity.CyclistRigBuilder != null)
            {
                _CyclistEntity.CyclistRigBuilder.Build();
            }
            else
            {
                Log.Warning($"[RidingIK] {_CyclistEntity.name}: RigBuilder 缺失，骑行 IK 无法生效。");
            }
        }

        /// <summary>
        /// TwoBoneIKConstraint.data 为结构体，必须读-改-写回，否则 target/hint 不会生效。
        /// </summary>
        private static void SetTwoBoneIkTarget(TwoBoneIKConstraint constraint, Transform target, Transform hint = null)
        {
            if (constraint == null || target == null)
            {
                return;
            }

            var data = constraint.data;
            data.target = target;
            if (hint != null)
            {
                data.hint = hint;
            }

            constraint.data = data;
        }

        private static void ClearTwoBoneIkTarget(TwoBoneIKConstraint constraint)
        {
            if (constraint == null)
            {
                return;
            }

            var data = constraint.data;
            data.target = null;
            constraint.data = data;
        }

        private static bool IsTwoBoneIkChainConfigured(TwoBoneIKConstraint constraint)
        {
            if (constraint == null)
            {
                return false;
            }

            var data = constraint.data;
            return data.root != null && data.mid != null && data.tip != null;
        }

        private void LogRidingIkSetupIssues(CyclistPrefabConfig cyclistConfig, BikeControllerPrefabData bikeConfig)
        {
            string cyclistName = _CyclistEntity != null ? _CyclistEntity.name : "Cyclist";
            string bikeName = _CyclistEntity._BikeController != null ? _CyclistEntity._BikeController.name : "Bike";

            LogHandIkSetupIssue(cyclistName, bikeName, "左", cyclistConfig.HandIK_Left, cyclistConfig.handIK_LeftConstraint, bikeConfig.leftHandleGrip);
            LogHandIkSetupIssue(cyclistName, bikeName, "右", cyclistConfig.HandIK_Right, cyclistConfig.handIK_RightConstraint, bikeConfig.rightHandleGrip);
            LogFootIkSetupIssue(cyclistName, bikeName, "左", cyclistConfig.FootIK_Left, cyclistConfig.footIK_LeftConstraint, bikeConfig.leftPedal);
            LogFootIkSetupIssue(cyclistName, bikeName, "右", cyclistConfig.FootIK_Right, cyclistConfig.footIK_RightConstraint, bikeConfig.rightPedal);
        }

        private static void LogFootIkSetupIssue(
            string cyclistName,
            string bikeName,
            string sideLabel,
            GameObject footIkObject,
            TwoBoneIKConstraint constraint,
            GameObject pedal)
        {
            if (footIkObject == null)
            {
                Log.Warning($"[RidingIK] {cyclistName}: 未绑定 {sideLabel}脚 FootIK 对象（CyclistPrefabConfig.FootIK_{(sideLabel == "左" ? "Left" : "Right")}）。");
                return;
            }

            if (constraint == null)
            {
                Log.Warning($"[RidingIK] {cyclistName}: {sideLabel}脚 IK 节点缺少 TwoBoneIKConstraint 组件。");
                return;
            }

            if (!IsTwoBoneIkChainConfigured(constraint))
            {
                Log.Warning($"[RidingIK] {cyclistName}: {sideLabel}脚 IK 骨骼链（Root/Mid/Tip）未配置。");
            }

            if (pedal == null)
            {
                Log.Warning($"[RidingIK] {bikeName}: 未配置 {sideLabel}脚踏板（BikeObjects.{(sideLabel == "左" ? "左脚踏板" : "右脚踏板")}）。");
            }
        }

        private static void LogHandIkSetupIssue(
            string cyclistName,
            string bikeName,
            string sideLabel,
            GameObject handIkObject,
            TwoBoneIKConstraint constraint,
            GameObject handleGrip)
        {
            if (handIkObject == null)
            {
                Log.Warning($"[RidingIK] {cyclistName}: 未绑定 {sideLabel}手 HandIK 对象（CyclistPrefabConfig.HandIK_{(sideLabel == "左" ? "Left" : "Right")}）。");
                return;
            }

            if (constraint == null)
            {
                Log.Warning($"[RidingIK] {cyclistName}: {sideLabel}手 IK 节点缺少 TwoBoneIKConstraint 组件。");
                return;
            }

            if (!IsTwoBoneIkChainConfigured(constraint))
            {
                Log.Warning($"[RidingIK] {cyclistName}: {sideLabel}手 IK 骨骼链（Root/Mid/Tip）未配置。");
            }

            if (handleGrip == null)
            {
                Log.Warning($"[RidingIK] {bikeName}: 未配置 {sideLabel}把手（BikeObjects.{(sideLabel == "左" ? "左把手" : "右把手")}）。");
            }
        }

        private void ClearIKTargets()
        {
            var cyclistConfig = _CyclistEntity.CyclistPrefabConfig;
            if (cyclistConfig == null) return;

            // 清除所有 IK 目标
            ClearTwoBoneIkTarget(cyclistConfig.handIK_LeftConstraint);
            ClearTwoBoneIkTarget(cyclistConfig.handIK_RightConstraint);
            ClearTwoBoneIkTarget(cyclistConfig.footIK_LeftConstraint);
            ClearTwoBoneIkTarget(cyclistConfig.footIK_RightConstraint);

            if (cyclistConfig.hipIKConstraint != null)
            {
                var hipData = cyclistConfig.hipIKConstraint.data;
                hipData.sourceObjects = new WeightedTransformArray(0);
                cyclistConfig.hipIKConstraint.data = hipData;
            }

            if (cyclistConfig.chestIKChainIKConstraint != null)
            {
                var chestData = cyclistConfig.chestIKChainIKConstraint.data;
                chestData.target = null;
                cyclistConfig.chestIKChainIKConstraint.data = chestData;
            }

            if (cyclistConfig.headIKConstraint != null)
            {
                var headData = cyclistConfig.headIKConstraint.data;
                headData.sourceObjects = new WeightedTransformArray(0);
                cyclistConfig.headIKConstraint.data = headData;
            }

            ReleaseRidingIkRuntimeTargets();

            if (_CyclistEntity.CyclistRigBuilder != null)
            {
                _CyclistEntity.CyclistRigBuilder.Build();
            }
        }

        private void SetupRidingHandIkTargets()
        {
            if (_CyclistEntity == null)
            {
                return;
            }

            m_LeftHandIkRuntimeTarget = EnsureRidingIkRuntimeTarget(ref m_LeftHandIkRuntimeTarget, LeftHandRidingIkTargetName);
            m_RightHandIkRuntimeTarget = EnsureRidingIkRuntimeTarget(ref m_RightHandIkRuntimeTarget, RightHandRidingIkTargetName);
        }

        private void UpdateRidingHandIkTargets()
        {
            if (_BikeController == null || _CyclistEntity == null)
            {
                return;
            }

            var bikeConfig = _BikeController._BikeControllerPrefabData;
            var cyclistConfig = _CyclistEntity.CyclistPrefabConfig;
            if (bikeConfig == null || cyclistConfig == null)
            {
                return;
            }

            SyncHandIkTargetFromHandle(
                bikeConfig.leftHandleGrip,
                m_LeftHandIkRuntimeTarget,
                cyclistConfig.leftHandIkLocalOffsetFromHandle,
                cyclistConfig.leftHandIkLocalRotationOffsetFromHandle);
            SyncHandIkTargetFromHandle(
                bikeConfig.rightHandleGrip,
                m_RightHandIkRuntimeTarget,
                cyclistConfig.rightHandIkLocalOffsetFromHandle,
                cyclistConfig.rightHandIkLocalRotationOffsetFromHandle);
        }

        private void SetupRidingFootIkTargets()
        {
            if (_CyclistEntity == null)
            {
                return;
            }

            m_LeftFootIkRuntimeTarget = EnsureRidingIkRuntimeTarget(ref m_LeftFootIkRuntimeTarget, LeftFootRidingIkTargetName);
            m_RightFootIkRuntimeTarget = EnsureRidingIkRuntimeTarget(ref m_RightFootIkRuntimeTarget, RightFootRidingIkTargetName);
        }

        private Transform GetOrCreateRidingIkRuntimeRoot()
        {
            Transform cyclistRoot = _CyclistEntity.CachedTransform;
            Transform root = cyclistRoot.Find(RidingIkRuntimeRootName);
            if (root == null)
            {
                var rootGo = new GameObject(RidingIkRuntimeRootName);
                rootGo.transform.SetParent(cyclistRoot, false);
                root = rootGo.transform;
            }

            root.gameObject.SetActive(true);
            return root;
        }

        private Transform EnsureRidingIkRuntimeTarget(ref Transform cachedTarget, string objectName)
        {
            Transform root = GetOrCreateRidingIkRuntimeRoot();
            if (cachedTarget != null)
            {
                cachedTarget.gameObject.SetActive(true);
                return cachedTarget;
            }

            Transform existing = root.Find(objectName);
            if (existing == null)
            {
                Transform legacy = _CyclistEntity.CachedTransform.Find(objectName);
                if (legacy != null && legacy.parent == _CyclistEntity.CachedTransform)
                {
                    legacy.SetParent(root, false);
                    existing = legacy;
                }
            }

            if (existing != null)
            {
                cachedTarget = existing;
                cachedTarget.gameObject.SetActive(true);
                return cachedTarget;
            }

            var go = new GameObject(objectName);
            go.transform.SetParent(root, false);
            cachedTarget = go.transform;
            return cachedTarget;
        }

        /// <summary>
        /// 下车时仅隐藏骑行 IK 运行时节点，保留对象供下次上车复用。
        /// </summary>
        private void ReleaseRidingIkRuntimeTargets()
        {
            if (_CyclistEntity == null)
            {
                return;
            }

            Transform root = _CyclistEntity.CachedTransform.Find(RidingIkRuntimeRootName);
            if (root != null)
            {
                root.gameObject.SetActive(false);
            }
        }

        internal static void DestroyRidingIkRuntimeTargetsOnEntityRecycle(CyclistEntity cyclistEntity)
        {
            if (cyclistEntity == null)
            {
                return;
            }

            Transform root = cyclistEntity.CachedTransform.Find(RidingIkRuntimeRootName);
            if (root != null)
            {
                Object.Destroy(root.gameObject);
            }
        }

        private void UpdateRidingFootIkTargets()
        {
            if (_BikeController == null || _CyclistEntity == null)
            {
                return;
            }

            var bikeConfig = _BikeController._BikeControllerPrefabData;
            var cyclistConfig = _CyclistEntity.CyclistPrefabConfig;
            if (bikeConfig == null || cyclistConfig == null)
            {
                return;
            }

            SyncRidingIkTargetFromAnchor(
                bikeConfig.leftPedal,
                m_LeftFootIkRuntimeTarget,
                cyclistConfig.leftFootIkLocalOffsetFromPedal);
            SyncRidingIkTargetFromAnchor(
                bikeConfig.rightPedal,
                m_RightFootIkRuntimeTarget,
                cyclistConfig.rightFootIkLocalOffsetFromPedal);
        }

        /// <summary>
        /// 每帧将手部 IK 目标的世界位置/旋转对齐到把手（含角色位置偏移与局部旋转偏移）。
        /// </summary>
        private static void SyncHandIkTargetFromHandle(
            GameObject handleGrip,
            Transform handIkTarget,
            Vector3 localPositionOffset,
            Vector3 localRotationOffsetEuler)
        {
            if (handleGrip == null || handIkTarget == null)
            {
                return;
            }

            Transform handleTransform = handleGrip.transform;
            handIkTarget.rotation = handleTransform.rotation * Quaternion.Euler(localRotationOffsetEuler);
            handIkTarget.position = handleTransform.position + handleTransform.TransformDirection(localPositionOffset);
        }

        /// <summary>
        /// 将骑行 IK 目标对齐到锚点局部偏移；仅用锚点旋转映射偏移，忽略缩放。
        /// </summary>
        private static void SyncRidingIkTargetFromAnchor(GameObject anchor, Transform ikTarget, Vector3 localOffset)
        {
            if (anchor == null || ikTarget == null)
            {
                return;
            }

            Transform anchorTransform = anchor.transform;
            ikTarget.position = anchorTransform.position + anchorTransform.TransformDirection(localOffset);
        }

        /// <summary>
        /// 应用 IK 权重配置（使用 DOTween 缓动到目标值）
        /// </summary>
        private void ApplyIKWeights(float duration, string state)
        {
            var ikConfig = GameEntry.BuiltinData.CyclingIKConfig.GetIKWeights(state);
            if (ikConfig == null || _CyclistEntity.CyclistPrefabConfig == null) return;

            var config = _CyclistEntity.CyclistPrefabConfig;

            // 使用 DOTween 缓动到目标权重
            if (config.globalRig != null)
            {
                TagIkTween(DOTween.To(() => config.globalRig.weight, x => config.globalRig.weight = x, ikConfig.globalIkWeight, duration));
            }

            if (config.footIK_LeftConstraint != null)
            {
                Log.Info("Left foot ik weight: " + ikConfig.leftFootWeight);
                TagIkTween(DOTween.To(() => config.footIK_LeftConstraint.weight,
                    x => config.footIK_LeftConstraint.weight = x,
                    ikConfig.leftFootWeight, duration));
            }


            if (config.footIK_RightConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.footIK_RightConstraint.weight,
                    x => config.footIK_RightConstraint.weight = x,
                    ikConfig.rightFootWeight, duration));
            }

            if (config.handIK_LeftConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.handIK_LeftConstraint.weight,
                    x => config.handIK_LeftConstraint.weight = x,
                    ikConfig.leftHandWeight, duration));
            }

            if (config.handIK_RightConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.handIK_RightConstraint.weight,
                    x => config.handIK_RightConstraint.weight = x,
                    ikConfig.rightHandWeight, duration));
            }

            if (config.footIK_Idle_LeftConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.footIK_Idle_LeftConstraint.weight,
                    x => config.footIK_Idle_LeftConstraint.weight = x,
                    ikConfig.leftFootIdleWeight, duration));
            }

            TweenHipIkWeights(duration, ikConfig);

            if (config.chestIKChainIKConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.chestIKChainIKConstraint.weight,
                    x => config.chestIKChainIKConstraint.weight = x,
                    ikConfig.chestWeight, duration));
            }

            if (config.headIKConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.headIKConstraint.weight,
                    x => config.headIKConstraint.weight = x,
                    ikConfig.headWeight, duration));
            }
        }

        private void ApplyIKWeightsFromConfig(float duration, IKWeightConfig targetIkConfig)
        {
            if (targetIkConfig == null || _CyclistEntity == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return;
            }

            var config = _CyclistEntity.CyclistPrefabConfig;
            Log.Info($"Apply IK Weights From Config, duration: {duration}");

            if (config.globalRig != null)
            {
                TagIkTween(DOTween.To(() => config.globalRig.weight, x => config.globalRig.weight = x, targetIkConfig.globalIkWeight, duration));
            }

            if (config.footIK_LeftConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.footIK_LeftConstraint.weight,
                    x => config.footIK_LeftConstraint.weight = x,
                    targetIkConfig.leftFootWeight, duration));
            }

            if (config.footIK_RightConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.footIK_RightConstraint.weight,
                    x => config.footIK_RightConstraint.weight = x,
                    targetIkConfig.rightFootWeight, duration));
            }

            if (config.handIK_LeftConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.handIK_LeftConstraint.weight,
                    x => config.handIK_LeftConstraint.weight = x,
                    targetIkConfig.leftHandWeight, duration));
            }

            if (config.handIK_RightConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.handIK_RightConstraint.weight,
                    x => config.handIK_RightConstraint.weight = x,
                    targetIkConfig.rightHandWeight, duration));
            }

            if (config.footIK_Idle_LeftConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.footIK_Idle_LeftConstraint.weight,
                    x => config.footIK_Idle_LeftConstraint.weight = x,
                    targetIkConfig.leftFootIdleWeight, duration));
            }

            TweenHipIkWeights(duration, targetIkConfig);

            if (config.chestIKChainIKConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.chestIKChainIKConstraint.weight,
                    x => config.chestIKChainIKConstraint.weight = x,
                    targetIkConfig.chestWeight, duration));
            }

            if (config.headIKConstraint != null)
            {
                TagIkTween(DOTween.To(() => config.headIKConstraint.weight,
                    x => config.headIKConstraint.weight = x,
                    targetIkConfig.headWeight, duration));
            }
        }

        /// <summary> 立即将 IK 权重设为配置值（下车/摔车等与缓动无关的路径使用）。 </summary>
        internal void ForceApplyIkWeightsImmediate(string state)
        {
            KillIkWeightTweens();
            ApplyIKWeightsImmediate(state);
            if (_CyclistEntity.CyclistRigBuilder != null)
            {
                _CyclistEntity.CyclistRigBuilder.Build();
            }
        }

        /// <summary> 立即将 IK 权重设为配置值（下车/摔车等与缓动无关的路径使用）。 </summary>
        private void ApplyIKWeightsImmediate(string state)
        {
            var ikConfig = GameEntry.BuiltinData.CyclingIKConfig.GetIKWeights(state);
            if (ikConfig == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return;
            }

            var config = _CyclistEntity.CyclistPrefabConfig;

            if (config.globalRig != null)
            {
                config.globalRig.weight = ikConfig.globalIkWeight;
            }

            if (config.footIK_LeftConstraint != null)
            {
                config.footIK_LeftConstraint.weight = ikConfig.leftFootWeight;
            }

            if (config.footIK_RightConstraint != null)
            {
                config.footIK_RightConstraint.weight = ikConfig.rightFootWeight;
            }

            if (config.handIK_LeftConstraint != null)
            {
                config.handIK_LeftConstraint.weight = ikConfig.leftHandWeight;
            }

            if (config.handIK_RightConstraint != null)
            {
                config.handIK_RightConstraint.weight = ikConfig.rightHandWeight;
            }

            if (config.footIK_Idle_LeftConstraint != null)
            {
                config.footIK_Idle_LeftConstraint.weight = ikConfig.leftFootIdleWeight;
            }

            ApplyHipIkImmediate(ikConfig);

            if (config.chestIKChainIKConstraint != null)
            {
                config.chestIKChainIKConstraint.weight = ikConfig.chestWeight;
            }

            if (config.headIKConstraint != null)
            {
                config.headIKConstraint.weight = ikConfig.headWeight;
            }

        }

        /// <summary> 臀部 MultiParent 整体权重 + 车座/跳跃点/起跳点三源混合。 </summary>
        private void ApplyHipIkImmediate(IKWeightConfig ikConfig)
        {
            if (ikConfig == null || _CyclistEntity?.CyclistPrefabConfig?.hipIKConstraint == null)
            {
                return;
            }

            var hip = _CyclistEntity.CyclistPrefabConfig.hipIKConstraint;
            hip.weight = ikConfig.hipsWeight;

            ApplyHipMultiParentWeights(ikConfig.hipsSeatWeight, ikConfig.hipsLeapPointWeight, ikConfig.hipsTakeoffPointWeight);

        }

        /// <summary> 缓动臀部整体权重与三源目标权重（与 <see cref="ApplyIKWeights"/> / FromConfig 共用）。 </summary>
        private void TweenHipIkWeights(float duration, IKWeightConfig targetIkConfig)
        {
            if (targetIkConfig == null || _CyclistEntity?.CyclistPrefabConfig?.hipIKConstraint == null)
            {
                return;
            }

            SyncHipIkCacheFromConstraints();

            var config = _CyclistEntity.CyclistPrefabConfig;
            float wStart = config.hipIKConstraint.weight;
            float wEnd = targetIkConfig.hipsWeight;
            Vector3 vStart = new Vector3(m_LastHipSaddle, m_LastHipCharge, m_LastHipJump);
            Vector3 vEnd = new Vector3(targetIkConfig.hipsSeatWeight, targetIkConfig.hipsLeapPointWeight, targetIkConfig.hipsTakeoffPointWeight);
            float hipTweenParam = 0f;
            TagIkTween(DOTween.To(() => hipTweenParam, x =>
            {
                hipTweenParam = x;
                config.hipIKConstraint.weight = Mathf.Lerp(wStart, wEnd, x);

                Vector3 v = Vector3.Lerp(vStart, vEnd, x);
                ApplyHipMultiParentWeights(v.x, v.y, v.z);

            }, 1f, duration));
        }

        /// <summary> 从 Rig 约束读取臀部三源权重，避免缓动起点与缓存不一致。 </summary>
        private void SyncHipIkCacheFromConstraints()
        {
            var hip = _CyclistEntity?.CyclistPrefabConfig?.hipIKConstraint;
            if (hip == null)
            {
                return;
            }

            var sources = hip.data.sourceObjects;
            if (sources.Count >= 3)
            {
                m_LastHipSaddle = sources[0].weight;
                m_LastHipCharge = sources[1].weight;
                m_LastHipJump = sources[2].weight;
            }
        }

        private void ApplyHipMultiParentWeights(float saddle, float charge, float jump)
        {
            if (_CyclistEntity == null)
            {
                return;
            }

            var cyclistConfig = _CyclistEntity.CyclistPrefabConfig;
            if (cyclistConfig?.hipIKConstraint == null || m_HipIkSaddleSrc == null || m_HipIkChargeSrc == null || m_HipIkJumpSrc == null)
            {
                return;
            }


            //如果全部近似相等以后就不在设置
            if (Mathf.Approximately(saddle, m_LastHipSaddle) && Mathf.Approximately(charge, m_LastHipCharge) && Mathf.Approximately(jump, m_LastHipJump))
            {
                return;
            }

            m_LastHipSaddle = saddle;
            m_LastHipCharge = charge;
            m_LastHipJump = jump;

            var hipData = cyclistConfig.hipIKConstraint.data;
            var hipSources = new WeightedTransformArray(3);
            hipSources.SetTransform(0, m_HipIkSaddleSrc);
            hipSources.SetWeight(0, saddle);
            hipSources.SetTransform(1, m_HipIkChargeSrc);
            hipSources.SetWeight(1, charge);
            hipSources.SetTransform(2, m_HipIkJumpSrc);
            hipSources.SetWeight(2, jump);
            hipData.sourceObjects = hipSources;
            cyclistConfig.hipIKConstraint.data = hipData;

            // Log.Info($"Apply Hip MultiParent Weights - Saddle: {saddle:F2}, Charge: {charge:F2}, Jump: {jump:F2}");
        }

        #endregion

        #region 事件订阅与处理

        /// <summary>
        /// 订阅所有需要的事件
        /// </summary>
        private void SubscribeEvents()
        {
            if (m_HasSubscribedEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(StuntExecutedEvent.EventId, OnBikeStuntExecuted);
            GameEntry.Event.Subscribe(StuntAbortedByGroundContactEvent.EventId, OnStuntAbortedByGroundContact);
            m_HasSubscribedEvents = true;
        }

        /// <summary>
        /// 取消订阅所有事件
        /// </summary>
        private void UnsubscribeEvents()
        {
            if (!m_HasSubscribedEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(StuntExecutedEvent.EventId, OnBikeStuntExecuted);
            GameEntry.Event.Unsubscribe(StuntAbortedByGroundContactEvent.EventId, OnStuntAbortedByGroundContact);
            m_HasSubscribedEvents = false;
        }

        private void OnBikeStuntExecuted(object sender, GameEventArgs e)
        {
            var evt = e as StuntExecutedEvent;
            if (evt == null || _CyclistEntity == null || _CyclistEntity._BikeController == null)
            {
                return;
            }

            // 仅跟随当前骑行中的自行车执行动作，忽略角色自身再次发出的执行事件。
            if (evt.SourceType != "Bike" || evt.Source != _CyclistEntity._BikeController)
            {
                return;
            }

            if (!m_CanManualDismount)
            {
                return;
            }

            if (m_IsStuntExecuting)
            {
                return;
            }

            var stuntData = GetStuntActionData(evt.StuntName);
            if (stuntData == null)
            {
                Log.Warning($"特技 [{evt.StuntName}] 未在角色特技配置中找到。");
                return;
            }

            PlayStuntAnimation(stuntData, evt.StuntName, evt.StuntId);
        }

        private void OnStuntAbortedByGroundContact(object sender, GameEventArgs e)
        {
            var evt = e as StuntAbortedByGroundContactEvent;
            if (evt == null || evt.Source != _CyclistEntity?._BikeController || !m_IsStuntExecuting)
                return;

            CompleteCyclistStuntImmediately(fireCompletedEvent: true, triggerStuntEndVisual: true);
        }

        #endregion

        #region 特技动画播放

        private void PlayStuntAnimation(StuntActionData stuntData, string actionName, int stuntId)
        {
            if (stuntData == null || _CyclistEntity == null || _CyclistEntity.CyclistAnimator == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(stuntData.animationName))
            {
                Log.Warning($"特技 [{actionName}] 未配置动画触发器 (animationName)。");
                return;
            }

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Fire(this, StuntExecutedEvent.Create(_CyclistEntity, stuntId, actionName, "Cyclist"));
            }

            m_IsStuntExecuting = true;
            m_ActiveStuntId = stuntId;
            m_ActiveStuntName = actionName;
            _CyclistEntity.CyclistAnimator.SetTrigger(stuntData.animationName);
            ScheduleStuntCompletionByDuration(stuntData.stuntDuration);
        }

        /// <summary> 按配置的 stuntDuration 结束特技逻辑；Animator 自然归位，不参与判定。 </summary>
        private void ScheduleStuntCompletionByDuration(float stuntDuration)
        {
            KillRestoreRideIdleIkTween();

            float duration = stuntDuration > 0f ? stuntDuration : 0.1f;
            m_RestoreRideIdleIkTween = DOVirtual.DelayedCall(duration, () =>
            {
                m_RestoreRideIdleIkTween = null;
                if (!m_IsStuntExecuting)
                {
                    return;
                }

                CompleteCyclistStuntImmediately(fireCompletedEvent: true, triggerStuntEndVisual: false);
            });
        }

        /// <summary> 结束特技逻辑（可选触发 StuntEnd 收势动画，但不等待其播完）。 </summary>
        private void CompleteCyclistStuntImmediately(bool fireCompletedEvent, bool triggerStuntEndVisual)
        {
            KillRestoreRideIdleIkTween();

            if (!m_IsStuntExecuting)
                return;

            if (triggerStuntEndVisual && _CyclistEntity?.CyclistAnimator != null)
            {
                _CyclistEntity.CyclistAnimator.SetTrigger("StuntEnd");
            }

            if (fireCompletedEvent && GameEntry.Event != null && !string.IsNullOrEmpty(m_ActiveStuntName))
            {
                StuntActionData stuntData = GetStuntActionData(m_ActiveStuntName);
                int stuntScore = stuntData != null ? stuntData.stuntScore : 0;
                // 角色侧完毕事件：自然计时结束为完整完成；触地中断路径也会走 fireCompletedEvent=true
                bool isFullCompletion = !triggerStuntEndVisual;
                GameEntry.Event.Fire(this, StuntExecutedCompletedEvent.Create(_CyclistEntity, m_ActiveStuntId, m_ActiveStuntName, "Cyclist", stuntScore, isFullCompletion));
            }

            m_IsStuntExecuting = false;
            m_ActiveStuntId = -1;
            m_ActiveStuntName = null;
            ApplyIKWeights(0.2f, "onbike_idle");
        }

        /// <summary>
        /// 摔落：清除特技计时；角色 Animator 由 <see cref="CyclistAction_fall"/> 重置，车身由自行车侧立即播 idle 还原。
        /// </summary>
        private void AbortStuntRecoveryForFall()
        {
            bool wasStuntActive = m_IsStuntExecuting
                || (m_RestoreRideIdleIkTween != null && m_RestoreRideIdleIkTween.IsActive());

            KillRestoreRideIdleIkTween();

            if (wasStuntActive)
            {
                _BikeController?.AbortBikeStuntOnRiderFall();
            }

            m_IsStuntExecuting = false;
            m_ActiveStuntId = -1;
            m_ActiveStuntName = null;
        }

        #endregion

        #region 辅助方法

        private void KillRestoreRideIdleIkTween()
        {
            if (m_RestoreRideIdleIkTween == null)
            {
                return;
            }

            if (m_RestoreRideIdleIkTween.IsActive())
            {
                m_RestoreRideIdleIkTween.Kill();
            }
            m_RestoreRideIdleIkTween = null;
        }

        private static Vector3 GetMountOffsetDirectionWorld(Transform cyclistTransform)
        {
            Vector3 direction = cyclistTransform.right;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.right;
        }

        private Vector3 GetMountOffsetDirectionWorld()
        {
            return GetMountOffsetDirectionWorld(_CyclistEntity.CachedTransform);
        }

        private void BeginMountCharacterShift()
        {
            KillMountCharacterShiftTween();
            Transform cyclistTransform = _CyclistEntity.CachedTransform;
            _CyclistEntity.SetCyclistWorldPose(m_PreMountWorldPosition, _BikeController.CachedTransform.rotation);

            m_MountCharacterShiftTween = cyclistTransform
                .DOLocalMove(Vector3.zero, MountCharacterShiftDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(CompleteMountCharacterShift);
        }

        private void CompleteMountCharacterShift()
        {
            m_MountCharacterShiftTween = null;
            if (!CanContinueMountSequence())
            {
                return;
            }

            Transform cyclistTransform = _CyclistEntity.CachedTransform;
            cyclistTransform.localPosition = Vector3.zero;
            cyclistTransform.localRotation = Quaternion.identity;
        }

        private void BeginDismountWorldShift()
        {
            KillMountCharacterShiftTween();
            _CyclistEntity.IsDismountPositionShifting = true;
            _CyclistEntity.DisableWalkPhysics();

            Transform cyclistTransform = _CyclistEntity.CachedTransform;
            Vector3 currentWorldPosition = cyclistTransform.position;
            Vector3 leftDirection = -GetMountOffsetDirectionWorld(cyclistTransform);
            Vector3 targetWorldPosition = currentWorldPosition + leftDirection * MountHorizontalOffset;

            m_MountCharacterShiftTween = cyclistTransform
                .DOMove(targetWorldPosition, MountCharacterShiftDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(CompleteDismountWorldShift);
        }

        private void CompleteDismountWorldShift()
        {
            m_MountCharacterShiftTween = null;
            _CyclistEntity.IsDismountPositionShifting = false;
            _CyclistEntity.EnableWalkPhysics();
        }

        private void KillMountCharacterShiftTween()
        {
            if (m_MountCharacterShiftTween == null)
            {
                return;
            }

            if (m_MountCharacterShiftTween.IsActive())
            {
                m_MountCharacterShiftTween.Kill();
            }

            m_MountCharacterShiftTween = null;

            if (_CyclistEntity != null && _CyclistEntity.IsDismountPositionShifting)
            {
                _CyclistEntity.IsDismountPositionShifting = false;
                _CyclistEntity.EnableWalkPhysics();
            }
        }

        private void KillMountBikeSequence()
        {
            if (m_MountBikeSequence != null && m_MountBikeSequence.IsActive())
            {
                m_MountBikeSequence.Kill();
            }

            m_MountBikeSequence = null;
            KillMountBikeRecoveryDelayTween();
        }

        private void KillMountBikeRecoveryDelayTween()
        {
            if (m_MountBikeRecoveryDelayTween == null)
            {
                return;
            }

            if (m_MountBikeRecoveryDelayTween.IsActive())
            {
                m_MountBikeRecoveryDelayTween.Kill();
            }

            m_MountBikeRecoveryDelayTween = null;
        }

        private void KillMountUnlockTween()
        {
            if (m_MountUnlockTween != null && m_MountUnlockTween.IsActive())
            {
                m_MountUnlockTween.Kill();
            }

            m_MountUnlockTween = null;
        }

        private void KillIkWeightTweens()
        {
            DOTween.Kill(m_IkWeightTweenId);
        }

        private void TagIkTween(Tween tween)
        {
            if (tween != null)
            {
                tween.SetId(m_IkWeightTweenId);
            }
        }

        private void ScheduleMountUnlockAfterIkBlend(float ikBlendDuration)
        {
            KillMountUnlockTween();
            float delay = ikBlendDuration > 0f ? ikBlendDuration : 0f;
            if (delay <= 0f)
            {
                m_CanManualDismount = true;
                return;
            }

            m_MountUnlockTween = DOVirtual.DelayedCall(delay, () =>
            {
                if (_CyclistEntity != null && _CyclistEntity.cyclistState == CyclistState.骑行)
                {
                    m_CanManualDismount = true;
                }

                m_MountUnlockTween = null;
            });
        }

        private void TryExitCyclingFromInput()
        {
            if (!_CyclistEntity.TryConsumeMountTogglePress())
            {
                return;
            }

            _CyclistEntity.TryExitCyclingToWalk();
        }

        /// <summary>
        /// 驱动骑行子状态机参数：待机/移动/蓄力/跳跃。
        /// </summary>
        private void UpdateCyclingAnimatorParameters()
        {
            if (_CyclistEntity == null || _BikeController == null || _CyclistEntity.CyclistAnimator == null)
            {
                return;
            }

            Animator animator = _CyclistEntity.CyclistAnimator;
            var bikePrefabData = _BikeController._BikeControllerPrefabData;
            float bikeSpeed = 0f;
            if (bikePrefabData != null && bikePrefabData.bikeRigigbody != null)
            {
                // 使用自行车前向速度绝对值驱动 onbike_idle/onbike_move 切换。
                bikeSpeed = Mathf.Abs(Vector3.Dot(bikePrefabData.bikeRigigbody.velocity, _BikeController.CachedTransform.forward));
            }
            animator.SetFloat("BikeSpeed", bikeSpeed);

            animator.SetBool("Bike_IsGrounded", _BikeController.IsBikeGrounded);

            bool isBunnyHopCharging = _BikeController.IsBunnyHopCharging;
            bool jumpAnimatorConsumed = _BikeController.TryConsumeBunnyHopAnimatorJump(out float jumpChargeNormalized);
            if (jumpAnimatorConsumed)
            {
                // 起跳前先清蓄力 bool，避免 AnyState(Bike_Charge) 与 onbike_charge 本地过渡抢状态。
                ResetCyclingChargeAnimatorState(animator);
                if (jumpChargeNormalized > _BikeController.StrongBunnyHopChargeThreshold)
                {
                    animator.SetTrigger("Bike_Jump");
                    Log.Info("Pending bunny hop detected, trigger strong jump animation.");
                }
                else
                {
                    animator.SetTrigger("Bike_JumpWeak");
                    // 弱跳跳过 onbike_jump 的 IK 行为，且快速连点会打断待机补间；此处强制拉回待机 IK。
                    TryBlendToNamedIKConfig("onbike_idle");
                    Log.Info("Pending bunny hop detected, trigger weak jump animation.");
                }
            }
            else if (m_WasBunnyHopCharging && !isBunnyHopCharging)
            {
                // 零蓄力松键等未触发跳跃时，Animator 可能仍停在 onbike_charge，需主动恢复待机 IK。
                TryBlendToNamedIKConfig("onbike_idle");
            }

            if (!jumpAnimatorConsumed)
            {
                animator.SetBool("Bike_Charge", isBunnyHopCharging);
                m_WasBunnyHopCharging = isBunnyHopCharging;
            }

            animator.SetBool("Bike_Sprint", _BikeController.IsSprinting);
        }

        /// <summary>
        /// 清除骑行蓄力 Animator 参数，避免 Base Layer AnyState(Bike_Charge) 与 OffBike / 起跳过渡冲突。
        /// </summary>
        private void ResetCyclingChargeAnimatorState(Animator animator)
        {
            if (animator == null)
            {
                return;
            }

            animator.SetBool("Bike_Charge", false);
            m_WasBunnyHopCharging = false;
        }

        private StuntActionData GetStuntActionData(string stuntName)
        {
            if (string.IsNullOrEmpty(stuntName))
            {
                return null;
            }

            return GameEntry.BuiltinData != null ? GameEntry.BuiltinData.ResolveStuntActionData(stuntName) : null;
        }

        /// <summary>
        /// 停止所有骑行 IK 权重补间（不修改当前权重，由后续逻辑或新补间接管）。
        /// 供 Animator StateMachineBehaviour 在状态离开时调用，避免快速切状态时残留 tween 抢写。
        /// </summary>
        public void KillCyclingIkWeightBlendTweens()
        {
            KillIkWeightTweens();
        }

        /// <summary> 将外部 IK 驱动补间纳入统一定时器，便于 KillCyclingIkWeightBlendTweens 一并终止。 </summary>
        public void TagCyclingIkTween(Tween tween)
        {
            TagIkTween(tween);
        }

        /// <summary>
        /// 供 Animator StateMachineBehaviour 调用：按配置名应用 IK，并支持覆盖进入补间时间。
        /// </summary>
        public bool TryBlendToNamedIKConfig(string ikConfigName, float enterBlendDuration = -1f)
        {
            if (string.IsNullOrEmpty(ikConfigName))
            {
                return false;
            }

            if (string.Equals(ikConfigName, "步行", System.StringComparison.Ordinal))
            {
                ClearIKTargets();
            }

            var cyclingIkConfig = GameEntry.BuiltinData != null ? GameEntry.BuiltinData.CyclingIKConfig : null;
            if (cyclingIkConfig == null)
            {
                return false;
            }

            if (!cyclingIkConfig.TryGetIKConfig(ikConfigName, out var targetIkConfig, out var defaultBlendDuration))
            {
                Log.Warning($"[CyclingIK] 未找到 IK 配置: {ikConfigName}");
                return false;
            }

            SyncHipIkCacheFromConstraints();
            KillIkWeightTweens();
            float duration = enterBlendDuration >= 0f ? enterBlendDuration : defaultBlendDuration;
            if (duration <= 0f || IsNearlyAtIkTarget(targetIkConfig))
            {
                ApplyIKWeightsImmediateFromConfig(targetIkConfig);
            }
            else
            {
                ApplyIKWeightsFromConfig(duration, targetIkConfig);
            }

            return true;
        }

        private bool IsNearlyAtIkTarget(IKWeightConfig targetIkConfig, float epsilon = 0.02f)
        {
            if (targetIkConfig == null || _CyclistEntity?.CyclistPrefabConfig == null)
            {
                return false;
            }

            if (!TryBuildCurrentIkWeightSnapshot(out var current) || current == null)
            {
                return false;
            }

            return Mathf.Abs(current.globalIkWeight - targetIkConfig.globalIkWeight) <= epsilon
                && Mathf.Abs(current.hipsWeight - targetIkConfig.hipsWeight) <= epsilon
                && Mathf.Abs(current.hipsSeatWeight - targetIkConfig.hipsSeatWeight) <= epsilon
                && Mathf.Abs(current.hipsLeapPointWeight - targetIkConfig.hipsLeapPointWeight) <= epsilon
                && Mathf.Abs(current.hipsTakeoffPointWeight - targetIkConfig.hipsTakeoffPointWeight) <= epsilon
                && Mathf.Abs(current.chestWeight - targetIkConfig.chestWeight) <= epsilon
                && Mathf.Abs(current.leftFootWeight - targetIkConfig.leftFootWeight) <= epsilon
                && Mathf.Abs(current.rightFootWeight - targetIkConfig.rightFootWeight) <= epsilon
                && Mathf.Abs(current.leftFootIdleWeight - targetIkConfig.leftFootIdleWeight) <= epsilon
                && Mathf.Abs(current.leftHandWeight - targetIkConfig.leftHandWeight) <= epsilon
                && Mathf.Abs(current.rightHandWeight - targetIkConfig.rightHandWeight) <= epsilon
                && Mathf.Abs(current.headWeight - targetIkConfig.headWeight) <= epsilon;
        }

        /// <summary>
        /// 从当前 Rig 约束读取一份 IK 权重快照（进入蓄力等状态时用，不依赖命名起始配置）。
        /// </summary>
        public bool TryBuildCurrentIkWeightSnapshot(out IKWeightConfig snapshot)
        {
            snapshot = new IKWeightConfig();
            if (_CyclistEntity == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return false;
            }

            var c = _CyclistEntity.CyclistPrefabConfig;
            if (c.globalRig != null)
            {
                snapshot.globalIkWeight = c.globalRig.weight;
            }

            if (c.footIK_LeftConstraint != null)
            {
                snapshot.leftFootWeight = c.footIK_LeftConstraint.weight;
            }

            if (c.footIK_RightConstraint != null)
            {
                snapshot.rightFootWeight = c.footIK_RightConstraint.weight;
            }

            if (c.handIK_LeftConstraint != null)
            {
                snapshot.leftHandWeight = c.handIK_LeftConstraint.weight;
            }

            if (c.handIK_RightConstraint != null)
            {
                snapshot.rightHandWeight = c.handIK_RightConstraint.weight;
            }

            if (c.footIK_Idle_LeftConstraint != null)
            {
                snapshot.leftFootIdleWeight = c.footIK_Idle_LeftConstraint.weight;
            }

            if (c.chestIKChainIKConstraint != null)
            {
                snapshot.chestWeight = c.chestIKChainIKConstraint.weight;
            }

            if (c.headIKConstraint != null)
            {
                snapshot.headWeight = c.headIKConstraint.weight;
            }

            if (c.hipIKConstraint != null)
            {
                snapshot.hipsWeight = c.hipIKConstraint.weight;
                var sources = c.hipIKConstraint.data.sourceObjects;
                if (sources.Count >= 3)
                {
                    snapshot.hipsSeatWeight = sources[0].weight;
                    snapshot.hipsLeapPointWeight = sources[1].weight;
                    snapshot.hipsTakeoffPointWeight = sources[2].weight;
                }
                else
                {
                    snapshot.hipsSeatWeight = m_LastHipSaddle;
                    snapshot.hipsLeapPointWeight = m_LastHipCharge;
                    snapshot.hipsTakeoffPointWeight = m_LastHipJump;
                }
            }

            m_LastHipSaddle = snapshot.hipsSeatWeight;
            m_LastHipCharge = snapshot.hipsLeapPointWeight;
            m_LastHipJump = snapshot.hipsTakeoffPointWeight;
            return true;
        }

        /// <summary>
        /// 供蓄力状态机行为调用：从「进入蓄力瞬间」的快照插值到命名满蓄力配置。
        /// </summary>
        public bool TryApplyLerpedIKConfigsByProgress(IKWeightConfig fromSnapshot, string toIkConfigName, float progress01)
        {
            if (fromSnapshot == null || string.IsNullOrEmpty(toIkConfigName))
            {
                return false;
            }

            var cyclingIkConfig = GameEntry.BuiltinData != null ? GameEntry.BuiltinData.CyclingIKConfig : null;
            if (cyclingIkConfig == null || _CyclistEntity == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return false;
            }

            if (!cyclingIkConfig.TryGetIKConfig(toIkConfigName, out var toConfig, out _))
            {
                Log.Warning($"[CyclingIK] 未找到目标 IK 配置: {toIkConfigName}");
                return false;
            }

            IKWeightConfig blended = LerpIKWeightConfig(fromSnapshot, toConfig, Mathf.Clamp01(progress01));
            ApplyIKWeightsImmediateFromConfig(blended);
            return true;
        }

        /// <summary>
        /// 按进度在两个命名 IK 配置之间线性混合并即时应用（仍供其它调用方使用）。
        /// </summary>
        public bool TryApplyLerpedIKConfigsByProgress(string fromIkConfigName, string toIkConfigName, float progress01)
        {
            if (string.IsNullOrEmpty(fromIkConfigName) || string.IsNullOrEmpty(toIkConfigName))
            {
                return false;
            }

            var cyclingIkConfig = GameEntry.BuiltinData != null ? GameEntry.BuiltinData.CyclingIKConfig : null;
            if (cyclingIkConfig == null || _CyclistEntity == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return false;
            }

            if (!cyclingIkConfig.TryGetIKConfig(fromIkConfigName, out var fromConfig, out _))
            {
                Log.Warning($"[CyclingIK] 未找到起始 IK 配置: {fromIkConfigName}");
                return false;
            }

            if (!cyclingIkConfig.TryGetIKConfig(toIkConfigName, out var toConfig, out _))
            {
                Log.Warning($"[CyclingIK] 未找到目标 IK 配置: {toIkConfigName}");
                return false;
            }

            IKWeightConfig blended = LerpIKWeightConfig(fromConfig, toConfig, Mathf.Clamp01(progress01));
            ApplyIKWeightsImmediateFromConfig(blended);
            return true;
        }

        private static IKWeightConfig LerpIKWeightConfig(IKWeightConfig fromConfig, IKWeightConfig toConfig, float t)
        {
            return new IKWeightConfig
            {
                globalIkWeight = Mathf.Lerp(fromConfig.globalIkWeight, toConfig.globalIkWeight, t),
                hipsWeight = Mathf.Lerp(fromConfig.hipsWeight, toConfig.hipsWeight, t),
                hipsSeatWeight = Mathf.Lerp(fromConfig.hipsSeatWeight, toConfig.hipsSeatWeight, t),
                hipsLeapPointWeight = Mathf.Lerp(fromConfig.hipsLeapPointWeight, toConfig.hipsLeapPointWeight, t),
                hipsTakeoffPointWeight = Mathf.Lerp(fromConfig.hipsTakeoffPointWeight, toConfig.hipsTakeoffPointWeight, t),
                chestWeight = Mathf.Lerp(fromConfig.chestWeight, toConfig.chestWeight, t),
                leftFootWeight = Mathf.Lerp(fromConfig.leftFootWeight, toConfig.leftFootWeight, t),
                rightFootWeight = Mathf.Lerp(fromConfig.rightFootWeight, toConfig.rightFootWeight, t),
                leftFootIdleWeight = Mathf.Lerp(fromConfig.leftFootIdleWeight, toConfig.leftFootIdleWeight, t),
                leftHandWeight = Mathf.Lerp(fromConfig.leftHandWeight, toConfig.leftHandWeight, t),
                rightHandWeight = Mathf.Lerp(fromConfig.rightHandWeight, toConfig.rightHandWeight, t),
                headWeight = Mathf.Lerp(fromConfig.headWeight, toConfig.headWeight, t),
            };
        }

        private void ApplyIKWeightsImmediateFromConfig(IKWeightConfig ikConfig)
        {
            if (ikConfig == null || _CyclistEntity == null || _CyclistEntity.CyclistPrefabConfig == null)
            {
                return;
            }

            var config = _CyclistEntity.CyclistPrefabConfig;
            if (config.globalRig != null) config.globalRig.weight = ikConfig.globalIkWeight;
            if (config.footIK_LeftConstraint != null) config.footIK_LeftConstraint.weight = ikConfig.leftFootWeight;
            if (config.footIK_RightConstraint != null) config.footIK_RightConstraint.weight = ikConfig.rightFootWeight;
            if (config.handIK_LeftConstraint != null) config.handIK_LeftConstraint.weight = ikConfig.leftHandWeight;
            if (config.handIK_RightConstraint != null) config.handIK_RightConstraint.weight = ikConfig.rightHandWeight;
            if (config.footIK_Idle_LeftConstraint != null) config.footIK_Idle_LeftConstraint.weight = ikConfig.leftFootIdleWeight;
            ApplyHipIkImmediate(ikConfig);
            if (config.chestIKChainIKConstraint != null) config.chestIKChainIKConstraint.weight = ikConfig.chestWeight;
            if (config.headIKConstraint != null) config.headIKConstraint.weight = ikConfig.headWeight;
        }

        #endregion
    }
}