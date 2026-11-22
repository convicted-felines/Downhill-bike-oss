using System;
using System.Collections.Generic;
using DG.Tweening;
using GameFramework;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class CyclistEntity : Entity
    {
        /// <summary>传入动作 <see cref="CyclistActionMode.OnExit"/>，表示实体回池回收，跳过下车补间等 Hide 后不应延续的表现。</summary>
        internal static readonly object EntityRecycleExitReason = new object();

        /// <summary>传送塔线缆滑行：立即下车，跳过下车动画与位移补间。</summary>
        internal static readonly object CableTransferTeleportExitReason = new object();

        [SerializeField]
        private CyclistEntityData m_CyclistEntityData;

        public CyclistState cyclistState = CyclistState.行走;
        private CyclistPrefabConfig m_CyclistPrefbConfig;

        /// <summary>玩法会话等外部约束：为 true 时禁止主动按键下车（摔落强制脱钩不受影响）。</summary>
        private bool m_ManualDismountBlocked;

        /// <summary>上车/下车共用 L 键：消费一次按下后，必须松开才能再次切换，避免同一 Down 下车后又立即上车。</summary>
        private bool m_MountToggleReady = true;

        // 存储所有状态对应的行为模式实例
        private Dictionary<CyclistState, CyclistActionMode> m_ActionModeCache = new Dictionary<CyclistState, CyclistActionMode>();


        #region 生命周期


        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_CyclistEntityData = userData as CyclistEntityData;
            if (m_CyclistEntityData == null)
            {
                Log.Error("CyclistEntityData is invalid");
                return;
            }

            //初始化各类组件（需先于生命值，从 CyclistPrefabConfig 读取）
            InitComponerts();
            m_ManualDismountBlocked = false;
            m_MountToggleReady = true;

            // 对象池复用时 base.OnShow 只更新了 Transform；同步步行刚体位姿，避免启用物理后回到 Hide 前坐标。
            SetCyclistWorldPose(m_CyclistEntityData.Position, m_CyclistEntityData.Rotation);

            //初始化预制体配置
            m_CyclistPrefbConfig.Initialize();
            InitHealth();
            ResetPresentationForShow();
            // 初始化动作模式
            InitActionMode();
            // 特技：全局目录 + 存档解锁 + 可选运行时判定过滤（BuiltinData）
            if (GameEntry.BuiltinData != null)
            {
                GameEntry.BuiltinData.ApplyEffectiveStuntConfigToControl();
            }
            GameEntry.Entity.RefreshEquippedAccessoriesForCyclist(this);

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Fire(this, CyclistEntityCreatedEvent.Create(this));
            }
        }

        private void FixedUpdate()
        {
            if (!Available)
            {
                return;
            }

            cyclistAction?.OnFixedUpdate(Time.fixedDeltaTime);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            cyclistAction?.OnUpdate(elapseSeconds);
            cyclistAction?.OnLateUpdate(elapseSeconds);
            GameplayWindSoundLogic.Tick(this);

            if (!IsDriving
                && GameEntry.Control != null
                && GameEntry.Control.GameplayInput != null
                && GameEntry.Control.GameplayInput.DebugFall.WasPressedThisFrame())
            {
                ChangeState(CyclistState.摔落, CyclistFallEnterData.ForDebug(bonePoseSnapshot: CaptureRagdollBonePoseSnapshot()));
            }
        }

        protected override void OnAttachTo(EntityLogic parentEntity, Transform parentTransform, object userData)
        {
            base.OnAttachTo(parentEntity, parentTransform, userData);
            Log.Info("CyclistEntity OnAttachTo" + parentEntity.Name);

            m_IsDriving = true;

            // CachedTransform.DOLocalMove(new Vector3(0, 1.2f, 0), 0.5f);

        }

        protected override void OnDetached(EntityLogic childEntity, object userData)
        {
            base.OnDetached(childEntity, userData);

            m_IsDriving = false;

            Log.Info("CyclistEntity OnDetached");
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            ForceDropCarriedItemIfAny();
            ClearDropItemNearbyState();
            InvalidateCyclistRendererCache();
            GameplayWindSoundLogic.Stop(Id);
            base.OnHide(isShutdown, userData);
            DisableWalkPhysics();
        }


        #endregion

        #region 动作模式

        private void InitActionMode()
        {
            // 根据当前状态初始化对应的动作模式
            ChangeState(cyclistState);
        }

        /// <summary>
        /// 切换到指定的状态
        /// </summary>
        /// <param name="newState">目标状态</param>
        /// <param name="userData">传递给OnEnter和OnExit的用户数据</param>
        /// <returns>是否成功切换状态</returns>
        public bool ChangeState(CyclistState newState, object userData = null)
        {
            // 如果目标状态与当前状态相同，不进行切换
            if (cyclistState == newState && cyclistAction != null)
            {
                return false;
            }

            // 退出当前行为
            if (cyclistAction != null)
            {
                cyclistAction.OnExit(userData);
            }

            // 更新状态
            cyclistState = newState;

            // 获取或创建行为实例（使用缓存）
            cyclistAction = GetOrCreateActionMode(newState);
            if (cyclistAction == null)
            {
                Log.Error($"无法创建状态 {newState} 对应的行为模式");
                return false;
            }

            // 进入新行为
            cyclistAction.OnEnter(userData);
            return true;
        }

        /// <summary>
        /// 获取或创建指定状态对应的行为模式实例（使用缓存）
        /// </summary>
        /// <param name="state">状态</param>
        /// <returns>行为模式实例，如果状态无效则返回null</returns>
        private CyclistActionMode GetOrCreateActionMode(CyclistState state)
        {
            // 如果缓存中已存在，直接返回
            if (m_ActionModeCache.TryGetValue(state, out CyclistActionMode cachedAction))
            {
                return cachedAction;
            }

            // 缓存中不存在，创建新实例并缓存
            CyclistActionMode newAction = CreateActionModeInstance(state);
            if (newAction != null)
            {
                m_ActionModeCache[state] = newAction;
            }
            return newAction;
        }

        /// <summary>
        /// 创建新的行为模式实例
        /// </summary>
        /// <param name="state">状态</param>
        /// <returns>行为模式实例，如果状态无效则返回null</returns>
        private CyclistActionMode CreateActionModeInstance(CyclistState state)
        {

            switch (state)
            {
                case CyclistState.行走:
                    return new CyclistAction_walk(this);
                case CyclistState.骑行:
                    return new CyclistAction_cycling(this);
                case CyclistState.摔落:
                    return new CyclistAction_fall(this);
                case CyclistState.起身:
                    return new CyclistAction_getUp(this);
                default:
                    Log.Error($"未知的状态: {state}");
                    return null;
            }
        }
        #endregion

        private void InitComponerts()
        {
            m_CyclistAnimator = gameObject.GetComponent<Animator>();
            if (m_CyclistAnimator == null)
            {
                Log.Error("Animator is null");
            }

            m_CyclistPrefbConfig = gameObject.GetComponent<CyclistPrefabConfig>();
            if (m_CyclistPrefbConfig == null)
            {
                Log.Error("CyclistPrefabConfig is null");
            }

            m_CyclistRigBuilder = gameObject.GetComponent<RigBuilder>();
            if (m_CyclistRigBuilder == null)
            {
                Log.Error("Rig is null");
            }

            EnsureWalkPhysicsSetup();
            EnsureRiderBodyCollisionRelays();
        }





        #region 生命值

        private int m_CurrentHealth;

        /// <summary> 当前生命值（运行时）。上限与初始值见 <see cref="CyclistPrefabConfig"/>。 </summary>
        public int Health => m_CurrentHealth;

        /// <summary> 生命上限，来自预制体配置。 </summary>
        public int HealthMax => m_CyclistPrefbConfig != null ? m_CyclistPrefbConfig.MaxHealth : 0;

        private void InitHealth()
        {
            if (m_CyclistPrefbConfig == null)
            {
                m_CurrentHealth = 0;
                return;
            }

            int max = Mathf.Max(0, m_CyclistPrefbConfig.MaxHealth);
            m_CurrentHealth = Mathf.Clamp(m_CyclistPrefbConfig.CurrentHealth, 0, max);
        }

        /// <summary>
        /// 修改生命值（可正可负），结果限制在 [0, HealthMax]。
        /// 派发 <see cref="CyclistHealthChangedEvent"/>：只要 <paramref name="delta"/> 非零即派发（含锁血/已满血时数值被截断、实际变化为 0 的情况），便于 UI 与关卡逻辑仍能做受击反馈。
        /// </summary>
        /// <param name="delta">变更量，负数为伤害。</param>
        /// <returns><paramref name="delta"/> 非零时为 true；delta 为 0 或配置缺失时为 false。</returns>
        public bool ModifyHealth(int delta)
        {
            if (m_CyclistPrefbConfig == null || delta == 0)
            {
                return false;
            }

            int maxHealth = Mathf.Max(0, m_CyclistPrefbConfig.MaxHealth);
            int previous = m_CurrentHealth;
            int next = Mathf.Clamp(previous + delta, 0, maxHealth);
            int actualDelta = next - previous;
            if (next != previous)
            {
                m_CurrentHealth = next;
            }

            GameEntry.Event.Fire(this, CyclistHealthChangedEvent.Create(this, previous, next, maxHealth, actualDelta, delta));
            return true;
        }

        #endregion



        #region 状态切换

        /// <summary>
        /// 尝试让角色上车并切换到骑行状态。
        /// </summary>
        /// <param name="bike">目标自行车。</param>
        /// <param name="ignoreWalkMountGroundCheck">为 true 时跳过步行态接地校验（如打断自行车传送后立即上车）。</param>
        public bool TryEnterCycling(BikeController bike, bool ignoreWalkMountGroundCheck = false)
        {
            if (bike == null)
            {
                return false;
            }

            if (IsDismountPositionShifting)
            {
                return false;
            }

            if (!ignoreWalkMountGroundCheck
                && cyclistAction is CyclistAction_walk walkAction
                && !walkAction.CanMountBike)
            {
                return false;
            }

            Log.Info("切换到骑行状态" + bike.Name);
            m_BikeController = bike;
            return ChangeState(CyclistState.骑行);
        }

        /// <summary>
        /// 是否禁止主动按键下车（不影响摔落等强制切状态）。
        /// </summary>
        public bool ManualDismountBlocked
        {
            get => m_ManualDismountBlocked;
            set => m_ManualDismountBlocked = value;
        }

        /// <summary>
        /// 消费一次上车/下车按键。同一 Down 只切换一次，松开后才允许再次切换。
        /// </summary>
        internal bool TryConsumeMountTogglePress()
        {
            if (GameEntry.Control == null)
            {
                return false;
            }

            bool keyHeld = GameEntry.Control.GetKey(KeyCode.L)
                || GameEntry.Control.GetKeyDown(KeyCode.L)
                || GameEntry.Control.GetKeyUp(KeyCode.L);
            if (!keyHeld)
            {
                m_MountToggleReady = true;
            }

            if (!m_MountToggleReady || !GameEntry.Control.GetKeyDown(KeyCode.L))
            {
                return false;
            }

            m_MountToggleReady = false;
            GameEntry.Control.ConsumeKey(KeyCode.L);
            return true;
        }

        /// <summary>
        /// 尝试结束骑行并切换到步行状态。
        /// </summary>
        public bool TryExitCyclingToWalk()
        {
            if (cyclistState != CyclistState.骑行)
            {
                return false;
            }

            if (m_ManualDismountBlocked)
            {
                return false;
            }

            // 上车动作（移车 + 挂接 + 上车 IK）未完成前不允许手动下车；摔车等强制切状态不受此限制。
            if (cyclistAction is CyclistAction_cycling cyclingAction && !cyclingAction.IsManualDismountAllowed)
            {
                return false;
            }

            if (m_BikeController != null && !m_BikeController.IsBikeGrounded)
            {
                return false;
            }

            m_BikeController = null;
            return ChangeState(CyclistState.行走);
        }

        /// <summary>
        /// 强制结束骑行并切换到行走，不校验上车动画/挂接流程是否完成；用于脱卡传送等。
        /// </summary>
        public bool ForceExitCyclingToWalk()
        {
            if (cyclistState != CyclistState.骑行)
            {
                return false;
            }

            m_BikeController = null;
            return ChangeState(CyclistState.行走);
        }

        /// <summary>
        /// 传送塔线缆滑行前强制下车：脱钩并切步行，但不播下车动画与侧移补间。
        /// </summary>
        public bool ForceExitCyclingForCableTransfer()
        {
            if (cyclistState != CyclistState.骑行)
            {
                return false;
            }

            m_BikeController = null;
            return ChangeState(CyclistState.行走, CableTransferTeleportExitReason);
        }

        /// <summary>
        /// 线缆滑行结束或中断后：启用步行物理并以空中下落方式交给玩家控制。
        /// </summary>
        public void BeginCableTransferAirborneFall()
        {
            EndCableTransferTeleportMotion();

            if (cyclistAction is CyclistAction_walk walkAction)
            {
                walkAction.BeginAirborneFall();
            }

            EnableWalkPhysics();
        }

        /// <summary>
        /// 线缆滑行期间：冻结步行逻辑，并将 Animator 切到 Normal 更新，避免与 DOTween 位姿冲突抖动。
        /// </summary>
        public void BeginCableTransferTeleportMotion()
        {
            m_IsCableTransferTeleportInProgress = true;
            DisableWalkPhysics();

            if (m_CyclistAnimator == null)
            {
                return;
            }

            if (!m_HasCachedCableTransferAnimatorUpdateMode)
            {
                m_CachedCableTransferAnimatorUpdateMode = m_CyclistAnimator.updateMode;
                m_HasCachedCableTransferAnimatorUpdateMode = true;
            }

            m_CyclistAnimator.updateMode = AnimatorUpdateMode.Normal;
            m_CyclistAnimator.SetFloat("ManSpeed", 0f);
            m_CyclistAnimator.SetBool("传送", true);
        }

        /// <summary>
        /// 线缆滑行结束：恢复 Animator 更新模式。
        /// </summary>
        public void EndCableTransferTeleportMotion()
        {
            m_IsCableTransferTeleportInProgress = false;
            EndCableTransferHandIk();

            if (m_CyclistAnimator != null)
            {
                m_CyclistAnimator.SetBool("传送", false);
            }

            if (m_CyclistAnimator == null || !m_HasCachedCableTransferAnimatorUpdateMode)
            {
                return;
            }

            m_CyclistAnimator.updateMode = m_CachedCableTransferAnimatorUpdateMode;
            m_HasCachedCableTransferAnimatorUpdateMode = false;
        }

        /// <summary>
        /// 线缆滑行阶段：将右手 IK 绑定到沿缆移动的传送点。
        /// </summary>
        public void BeginCableTransferHandIk(Transform gripTarget)
        {
            if (gripTarget == null)
            {
                return;
            }

            ForceApplyIkWeightsImmediate("传送");
            SetHandIkTarget(m_CyclistPrefbConfig?.handIK_RightConstraint, gripTarget);
            RebuildCableTransferRig();
        }

        /// <summary>
        /// 线缆滑行结束：解除右手 IK 目标并恢复步行 IK 权重。
        /// </summary>
        public void EndCableTransferHandIk()
        {
            ClearHandIkTarget(m_CyclistPrefbConfig?.handIK_RightConstraint);
            ForceApplyIkWeightsImmediate("步行");
            RebuildCableTransferRig();
        }

        internal void RebuildCableTransferRig()
        {
            if (m_CyclistRigBuilder != null)
            {
                m_CyclistRigBuilder.Build();
            }
        }

        private static void SetHandIkTarget(TwoBoneIKConstraint constraint, Transform target)
        {
            if (constraint == null || target == null)
            {
                return;
            }

            TwoBoneIKConstraintData data = constraint.data;
            data.target = target;
            constraint.data = data;
        }

        private static void ClearHandIkTarget(TwoBoneIKConstraint constraint)
        {
            if (constraint == null)
            {
                return;
            }

            TwoBoneIKConstraintData data = constraint.data;
            data.target = null;
            constraint.data = data;
        }

        internal bool IsCableTransferTeleportInProgress => m_IsCableTransferTeleportInProgress;

        /// <summary>
        /// 在已加载实体中查找与指定车手绑定的摔落布偶（若存在）。
        /// </summary>
        public static RagdollEntity FindActiveRagdollEntityFor(CyclistEntity cyclist)
        {
            if (cyclist == null)
            {
                return null;
            }

            UnityGameFramework.Runtime.Entity[] loaded = GameEntry.Entity.GetAllLoadedEntities();
            if (loaded == null)
            {
                return null;
            }

            for (int i = 0; i < loaded.Length; i++)
            {
                UnityGameFramework.Runtime.Entity wrapped = loaded[i];
                if (wrapped != null && wrapped.Logic is RagdollEntity ragdoll && ragdoll.IsBoundToCyclist(cyclist))
                {
                    return ragdoll;
                }
            }

            return null;
        }

        /// <summary>
        /// 打断摔落布偶流程：隐藏关联人偶，将车手切回行走并置于指定世界位姿（不参与站起动画延迟）。
        /// </summary>
        public bool TryAbortRagdollFallToWalkAt(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (cyclistState != CyclistState.摔落 && cyclistState != CyclistState.起身)
            {
                return false;
            }

            if (cyclistAction is CyclistAction_fall fallAction)
            {
                fallAction.CancelPendingRecovery();
            }

            if (cyclistAction is CyclistAction_getUp getUpAction)
            {
                getUpAction.CancelGetUp();
            }

            RagdollEntity ragdoll = FindActiveRagdollEntityFor(this);
            if (ragdoll != null)
            {
                GameEntry.Entity.HideEntity(ragdoll);
            }

            m_BikeController = null;

            RestoreCyclistLogicRenderersIfSuppressed();

            if (m_CyclistAnimator != null)
            {
                m_CyclistAnimator.enabled = true;
                ResetAnimatorToWalkIdle();
            }

            DisableWalkPhysics();
            SetCyclistWorldPose(worldPosition, worldRotation);
            EnableWalkPhysics();
            Visible = true;

            return ChangeState(CyclistState.行走);
        }

        private void EnsureWalkPhysicsSetup()
        {
            CharacterController legacyController = GetComponent<CharacterController>();
            if (legacyController != null)
            {
                legacyController.enabled = false;
            }

            m_WalkCapsuleCollider = GetComponent<CapsuleCollider>();
            if (m_WalkCapsuleCollider == null)
            {
                m_WalkCapsuleCollider = gameObject.AddComponent<CapsuleCollider>();
                if (legacyController != null)
                {
                    m_WalkCapsuleCollider.height = legacyController.height;
                    m_WalkCapsuleCollider.radius = legacyController.radius;
                    m_WalkCapsuleCollider.center = legacyController.center;
                }
                else
                {
                    m_WalkCapsuleCollider.height = 1.8f;
                    m_WalkCapsuleCollider.radius = 0.3f;
                    m_WalkCapsuleCollider.center = new Vector3(0f, 0.9f, 0f);
                }
            }

            m_WalkRigidbody = GetComponent<Rigidbody>();
            if (m_WalkRigidbody == null)
            {
                m_WalkRigidbody = gameObject.AddComponent<Rigidbody>();
            }

            m_WalkRigidbody.useGravity = false;
            m_WalkRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            m_WalkRigidbody.constraints = RigidbodyConstraints.FreezeRotation;

            DisableWalkPhysics();
        }

        public void EnableWalkPhysics()
        {
            if (cyclistState == CyclistState.骑行)
            {
                return;
            }

            if (m_WalkRigidbody != null)
            {
                m_WalkRigidbody.isKinematic = false;
            }

            if (m_WalkCapsuleCollider != null)
            {
                m_WalkCapsuleCollider.enabled = true;
            }
        }

        public void DisableWalkPhysics()
        {
            if (m_WalkRigidbody != null)
            {
                if (!m_WalkRigidbody.isKinematic)
                {
                    m_WalkRigidbody.velocity = Vector3.zero;
                    m_WalkRigidbody.angularVelocity = Vector3.zero;
                }

                m_WalkRigidbody.isKinematic = true;
            }

            if (m_WalkCapsuleCollider != null)
            {
                m_WalkCapsuleCollider.enabled = false;
            }
        }

        public void SetCyclistWorldPose(Vector3 worldPosition, Quaternion worldRotation)
        {
            bool wasKinematic = m_WalkRigidbody != null && m_WalkRigidbody.isKinematic;
            if (m_WalkRigidbody != null)
            {
                m_WalkRigidbody.isKinematic = true;
            }

            CachedTransform.SetPositionAndRotation(worldPosition, worldRotation);
            if (m_WalkRigidbody != null)
            {
                m_WalkRigidbody.position = worldPosition;
                m_WalkRigidbody.rotation = worldRotation;
                // 骑行中必须保持 kinematic，不能还原为步行时的 wasKinematic=false，否则挂接后物理会把根节点拉回旧坐标。
                bool keepKinematic = wasKinematic || cyclistState == CyclistState.骑行;
                m_WalkRigidbody.isKinematic = keepKinematic;
                if (!keepKinematic)
                {
                    m_WalkRigidbody.velocity = Vector3.zero;
                    m_WalkRigidbody.angularVelocity = Vector3.zero;
                }
            }
        }

        private void EnsureRiderBodyCollisionRelays()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null)
                {
                    continue;
                }
                if (collider is CharacterController)
                {
                    continue;
                }

                if (m_WalkCapsuleCollider != null && collider == m_WalkCapsuleCollider)
                {
                    continue;
                }

                var relay = collider.gameObject.GetOrAddComponent<CyclistBodyCollisionRelay>();
                relay.Initialize(this);
            }
        }

        /// <summary>
        /// 处理骑手身体碰撞。特技执行中，或骑行车速超过阈值碰到实体障碍时，终止特技并布偶摔落。
        /// 自行车负责清理自身特技状态，骑手负责自己的摔落布偶逻辑。
        /// </summary>
        public void HandleRiderBodyCollision(Collision collision, Transform collisionSource)
        {
            if (collision == null || collisionSource == null)
            {
                return;
            }

            if (!IsDriving)
            {
                return;
            }

            // 与同属于一辆车（自行车+骑手）的 Collider 碰撞不触发（不能用 transform.root：GF 实体均在 Game Framework 根下）。
            if (IsPartOfCurrentBikeAssembly(collision.transform))
            {
                return;
            }

            if (!ShouldFallFromRiderBodyImpact(ignoreTriggerObstacle: false))
            {
                return;
            }

            if (collision.contactCount <= 0)
            {
                return;
            }

            ContactPoint contact = collision.GetContact(0);

            if (GameEntry.Event != null)
                GameEntry.Event.Fire(this, StuntAbortedByBodyCollisionEvent.Create(this, contact.point, contact.normal));

            OnCyclistCollisionFall();
        }

        public void HandleRiderBodyCollider(Collider collider, Transform collisionSource)
        {
            if (!m_IsDriving || collider == null || collisionSource == null)
            {
                return;
            }

            // 与同属于一辆车（自行车+骑手）的 Collider 碰撞不触发（不能用 transform.root：GF 实体均在 Game Framework 根下）。
            if (IsPartOfCurrentBikeAssembly(collider.transform))
            {
                return;
            }

            // 骨骼 Trigger 与玩法 Trigger 重叠时不摔落（特技与高速路径一致，仅实心障碍可摔）。
            if (!ShouldFallFromRiderBodyImpact(ignoreTriggerObstacle: collider.isTrigger))
            {
                return;
            }

            if (GameEntry.Event != null)
                GameEntry.Event.Fire(this, StuntAbortedByBodyCollisionEvent.Create(this, collider.transform.position, collider.transform.forward));

            OnCyclistCollisionFall();
        }

        /// <summary>
        /// 特技中身体碰撞，或骑行车速超过阈值且碰到实体障碍时，应进入布偶摔落。
        /// </summary>
        /// <param name="ignoreTriggerObstacle">
        /// 为 true 时表示对方是 Trigger：特技与高速路径均忽略（避免穿过拾取/出生点等玩法区误摔）；仅实心障碍可触发摔落。
        /// </param>
        private bool ShouldFallFromRiderBodyImpact(bool ignoreTriggerObstacle)
        {
            if (cyclistState == CyclistState.摔落 || cyclistState == CyclistState.起身)
            {
                return false;
            }

            if (ignoreTriggerObstacle)
            {
                return false;
            }

            if (IsRiderStuntLogicActive())
            {
                return true;
            }

            return GetCurrentBikeSpeed() > ResolveHighSpeedBodyFallSpeedThreshold();
        }

        private float GetCurrentBikeSpeed()
        {
            if (m_BikeController == null || m_BikeController._BikeControllerPrefabData == null)
            {
                return 0f;
            }

            return m_BikeController._BikeControllerPrefabData.speed;
        }

        private float ResolveHighSpeedBodyFallSpeedThreshold()
        {
            return m_CyclistPrefbConfig != null
                ? m_CyclistPrefbConfig.HighSpeedBodyFallSpeedThreshold
                : 20f;
        }

        private void OnCyclistCollisionFall()
        {
            Vector3 bikeVelocity = Vector3.zero;
            if (m_BikeController != null && m_BikeController._BikeControllerPrefabData != null)
            {
                bikeVelocity = m_BikeController._BikeControllerPrefabData.velocity;
            }

            // 必须在 HandleRiderStuntBodyCollision 之前采集：该方法会 UnavailableBike 并解除滚转约束，车身会立刻回正。
            RagdollBonePoseSnapshot bonePoseSnapshot = CaptureRagdollBonePoseSnapshot();
            // 先终止特技并停止车身动画，idle 还原推迟至下次上车。
            m_BikeController?.HandleRiderStuntBodyCollision();
            ChangeState(CyclistState.摔落, CyclistFallEnterData.ForStuntCollision(bikeVelocity, bonePoseSnapshot));
        }

        /// <summary> 特技逻辑是否仍在配置时长窗口内（自行车/角色任一侧为 true 即可）。 </summary>
        internal bool IsRiderStuntLogicActive()
        {
            if (m_BikeController != null && m_BikeController.IsStuntAnimationExecuting)
            {
                return true;
            }

            if (cyclistAction is CyclistAction_cycling cyclingAction && cyclingAction.IsStuntExecuting)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 判定 Transform 是否属于当前骑行的自行车实体树（含挂接的骑手与饰品），用于过滤本车内部碰撞。
        /// </summary>
        private bool IsPartOfCurrentBikeAssembly(Transform target)
        {
            if (target == null)
            {
                return false;
            }

            Transform bikeRoot = m_BikeController != null ? m_BikeController.CachedTransform : null;
            if (bikeRoot != null && (target == bikeRoot || target.IsChildOf(bikeRoot)))
            {
                return true;
            }

            if (CachedTransform != null && (target == CachedTransform || target.IsChildOf(CachedTransform)))
            {
                return true;
            }

            return false;
        }

        #endregion

        #region 布偶功能

        /// <summary>从当前角色骨骼层级采集布偶对齐用世界空间姿态快照。</summary>
        internal RagdollBonePoseSnapshot CaptureRagdollBonePoseSnapshot()
        {
            string boneRootName = m_CyclistPrefbConfig?.ragBoneRoot != null
                ? m_CyclistPrefbConfig.ragBoneRoot.name
                : null;
            return RagdollBonePoseSnapshot.CaptureFromHierarchy(CachedTransform, boneRootName);
        }

        /// <summary>由 <see cref="CyclistAction_fall"/> 在进入摔落时调用，生成布偶实体。</summary>
        internal void SpawnFallRagdoll(Vector3 initialVelocity, RagdollBonePoseSnapshot bonePoseSnapshot)
        {
            var ragdollData = RagdollEntityData.Create(
                CommonUtility.PermanentId,
                1001,
                CachedTransform.position,
                CachedTransform.rotation,
                initialVelocity,
                m_CyclistAnimator,
                this,
                m_BikeController,
                string.Concat(m_CyclistEntityData.AssetName, "_RagDoll"),
                m_CyclistPrefbConfig.ragBoneRoot.name,
                bonePoseSnapshot,
                m_CyclistPrefbConfig.ragDoolDetachLimbs
            );

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Fire(this, CyclistRagdollFallEvent.Create(this));
            }

            GameEntry.Entity.ShowRagdoll(ragdollData);
        }

        internal void ClearBikeControllerReference()
        {
            m_BikeController = null;
        }

        private const string WalkIdleAnimatorStateName = "HumanM@Idle01";
        internal const string ProneGetUpAnimatorStateName = "趴起身";
        internal const string SitGetUpAnimatorStateName = "坐起身";

        /// <summary>
        /// 摔落/起身前清空 Animator（含骑行子状态机），并落到 Base Layer 步行 idle。
        /// </summary>
        internal void ResetAnimatorToWalkIdle()
        {
            if (m_CyclistAnimator == null)
            {
                return;
            }

            m_CyclistAnimator.Rebind();
            m_CyclistAnimator.Update(0f);
            m_CyclistAnimator.SetFloat("ManSpeed", 0f);
            m_CyclistAnimator.SetFloat("BikeSpeed", 0f);
            m_CyclistAnimator.SetBool("IsGrounded", true);
            m_CyclistAnimator.SetBool("Bike_IsGrounded", false);
            m_CyclistAnimator.SetBool("Bike_Sprint", false);
            m_CyclistAnimator.SetBool("Bike_Charge", false);
            m_CyclistAnimator.Play(WalkIdleAnimatorStateName, 0, 0f);
            m_CyclistAnimator.Update(0f);
        }

        /// <summary>
        /// 隐藏角色时采样起身动画第 0 帧，作为布偶缓动的目标姿势（不 Rebind，避免骨骼跳变）。
        /// </summary>
        internal void PrepareAnimatorForGetUpPoseSampling(string getUpAnimatorStateName)
        {
            if (m_CyclistAnimator == null || string.IsNullOrEmpty(getUpAnimatorStateName))
            {
                return;
            }

            if (m_CyclistPrefbConfig?.globalRig != null)
            {
                m_CyclistPrefbConfig.globalRig.weight = 0f;
            }

            if (m_CyclistRigBuilder != null)
            {
                m_CyclistRigBuilder.enabled = false;
            }

            m_CyclistAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            m_CyclistAnimator.enabled = true;
            m_CyclistAnimator.speed = 0f;
            m_CyclistAnimator.SetFloat("ManSpeed", 0f);
            m_CyclistAnimator.SetFloat("BikeSpeed", 0f);
            m_CyclistAnimator.SetBool("IsGrounded", true);
            m_CyclistAnimator.SetBool("Bike_IsGrounded", false);
            m_CyclistAnimator.SetBool("Bike_Sprint", false);
            m_CyclistAnimator.SetBool("Bike_Charge", false);
            m_CyclistAnimator.Play(getUpAnimatorStateName, 0, 0f);
            m_CyclistAnimator.Update(0f);
            m_CyclistAnimator.Update(0f);
        }

        /// <summary>在 Animator 已处于起身动画第 0 帧后采集骨骼，供布偶缓动目标使用。</summary>
        internal RagdollBonePoseSnapshot CaptureGetUpTargetPoseSnapshot(string boneRootName, string getUpAnimatorStateName)
        {
            PrepareAnimatorForGetUpPoseSampling(getUpAnimatorStateName);
            return RagdollBonePoseSnapshot.CaptureFromHierarchy(CachedTransform, boneRootName);
        }

        /// <summary>起身动画播放前恢复 IK Rig。</summary>
        internal void RestoreStandUpRigIfDisabled()
        {
            if (m_CyclistRigBuilder == null || m_CyclistRigBuilder.enabled)
            {
                return;
            }

            RestoreRigBuilderAfterStandUpSampling();
        }

        private void RestoreRigBuilderAfterStandUpSampling()
        {
            if (m_CyclistRigBuilder == null)
            {
                return;
            }

            m_CyclistRigBuilder.enabled = true;
            m_CyclistRigBuilder.Build();
        }

        /// <summary>布偶缓动完成后开始播放起身动画。</summary>
        internal void BeginGetUpAnimationPlayback(string getUpAnimatorStateName)
        {
            if (m_CyclistAnimator == null || string.IsNullOrEmpty(getUpAnimatorStateName))
            {
                return;
            }

            RestoreRigBuilderAfterStandUpSampling();
            m_CyclistAnimator.speed = 1f;
            m_CyclistAnimator.Play(getUpAnimatorStateName, 0, 0f);
        }

        /// <summary>起身动画是否已结束（离开当前起身状态或播放完毕）。</summary>
        internal bool IsGetUpAnimationComplete(bool playbackStarted, string getUpAnimatorStateName)
        {
            if (!playbackStarted || m_CyclistAnimator == null || string.IsNullOrEmpty(getUpAnimatorStateName))
            {
                return false;
            }

            int getUpStateHash = Animator.StringToHash(getUpAnimatorStateName);
            AnimatorStateInfo state = m_CyclistAnimator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == getUpStateHash)
            {
                return state.normalizedTime >= 1f;
            }

            return true;
        }

        #endregion

        #region 起身呈现（激活实体，仅从游戏相机隐藏，Scene 视图仍可见）

        private int m_StandUpBlendOriginalLayer = -1;
        private int m_StandUpHiddenLayerMaskBit;
        private bool m_StandUpHiddenFromGameCamera;

        /// <summary>
        /// 起身姿势缓动：激活 GameObject、启用 Animator，挂到 StandUpHidden 层并从游戏相机剔除。
        /// </summary>
        internal void EnterStandUpPoseBlendPresentation()
        {
            gameObject.SetActive(true);
            m_StandUpBlendOriginalLayer = gameObject.layer;
            if (Constant.Layer.StandUpHiddenLayerId >= 0)
            {
                gameObject.SetLayerRecursively(Constant.Layer.StandUpHiddenLayerId);
            }

            BeginHideFromGameCameraOnly();
            DisableWalkPhysics();

            if (m_CyclistAnimator != null)
            {
                m_CyclistAnimator.enabled = true;
            }
        }

        /// <summary>布偶缓动结束，恢复 Layer / 相机剔除并同步框架 Visible 状态。</summary>
        internal void EnterStandUpPlaybackPresentation()
        {
            RestoreStandUpBlendPresentationIfNeeded();
            Visible = true;
        }

        internal void RestoreCyclistLogicRenderersIfSuppressed()
        {
            RestoreStandUpBlendPresentationIfNeeded();
        }

        private void RestoreStandUpBlendPresentationIfNeeded()
        {
            EndHideFromGameCameraOnly();

            if (m_StandUpBlendOriginalLayer >= 0)
            {
                gameObject.SetLayerRecursively(m_StandUpBlendOriginalLayer);
                m_StandUpBlendOriginalLayer = -1;
            }
        }

        private void BeginHideFromGameCameraOnly()
        {
            if (Constant.Layer.StandUpHiddenLayerId < 0)
            {
                return;
            }

            Camera gameCamera = GameEntry.Control?.bicycleCamera?.bicCamera;
            if (gameCamera == null)
            {
                return;
            }

            m_StandUpHiddenLayerMaskBit = 1 << Constant.Layer.StandUpHiddenLayerId;
            gameCamera.cullingMask &= ~m_StandUpHiddenLayerMaskBit;
            m_StandUpHiddenFromGameCamera = true;
        }

        private void EndHideFromGameCameraOnly()
        {
            if (!m_StandUpHiddenFromGameCamera)
            {
                return;
            }

            Camera gameCamera = GameEntry.Control?.bicycleCamera?.bicCamera;
            if (gameCamera != null)
            {
                gameCamera.cullingMask |= m_StandUpHiddenLayerMaskBit;
            }

            m_StandUpHiddenFromGameCamera = false;
            m_StandUpHiddenLayerMaskBit = 0;
        }

        private void InvalidateCyclistRendererCache()
        {
            RestoreStandUpBlendPresentationIfNeeded();
        }

        #endregion


        #region 公共访问器

        private CyclistActionMode cyclistAction;
        /// <summary>
        /// 车手预制体配置信息
        /// </summary>

        private Animator m_CyclistAnimator;
        private Rigidbody m_WalkRigidbody;
        private CapsuleCollider m_WalkCapsuleCollider;
        private RigBuilder m_CyclistRigBuilder;

        private BikeController m_BikeController;

        public BikeController _BikeController => m_BikeController;

        private bool m_IsDriving = false;

        public bool IsDriving
        {
            get => m_IsDriving;
        }

        /// <summary>下车解挂后的世界坐标补间进行中；补间结束前不启用步行物理。</summary>
        internal bool IsDismountPositionShifting { get; set; }

        private bool m_IsCableTransferTeleportInProgress;
        private bool m_HasCachedCableTransferAnimatorUpdateMode;
        private AnimatorUpdateMode m_CachedCableTransferAnimatorUpdateMode;

        public CyclistEntityData Data
        {
            get { return m_CyclistEntityData; }
        }

        // 公共访问器，供 CyclistActionMode 使用
        public CyclistPrefabConfig CyclistPrefabConfig => m_CyclistPrefbConfig;

        /// <summary>起身/布偶阶段与镜头跟随布偶时相同的骨骼挂点。</summary>
        public Transform ResolveCameraFollowTransform()
        {
            return CyclistRagdollRecoveryUtility.ResolveCameraFollowTransform(CachedTransform, m_CyclistPrefbConfig)
                ?? CachedTransform;
        }

        // 公共访问器，供 CyclistActionMode 使用
        public Animator CyclistAnimator => m_CyclistAnimator;
        public Rigidbody WalkRigidbody => m_WalkRigidbody;
        public CapsuleCollider WalkCapsuleCollider => m_WalkCapsuleCollider;
        public RigBuilder CyclistRigBuilder => m_CyclistRigBuilder;

        /// <summary>
        /// 从任意车手状态立即应用命名 IK 配置（摔落/步行时 Animator 行为无法走骑行 Action 时使用）。
        /// </summary>
        internal void ForceApplyIkWeightsImmediate(string stateName)
        {
            if (m_ActionModeCache.TryGetValue(CyclistState.骑行, out CyclistActionMode cyclingMode)
                && cyclingMode is CyclistAction_cycling cyclingAction)
            {
                cyclingAction.ForceApplyIkWeightsImmediate(stateName);
                return;
            }

            ApplyIkWeightsImmediateFallback(stateName);
        }

        private void ApplyIkWeightsImmediateFallback(string stateName)
        {
            var ikConfig = GameEntry.BuiltinData?.CyclingIKConfig?.GetIKWeights(stateName);
            CyclistPrefabConfig config = m_CyclistPrefbConfig;
            if (ikConfig == null || config == null)
            {
                return;
            }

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

            if (config.hipIKConstraint != null)
            {
                config.hipIKConstraint.weight = ikConfig.hipsWeight;
            }

            if (config.chestIKChainIKConstraint != null)
            {
                config.chestIKChainIKConstraint.weight = ikConfig.chestWeight;
            }

            if (config.headIKConstraint != null)
            {
                config.headIKConstraint.weight = ikConfig.headWeight;
            }

            if (m_CyclistRigBuilder != null)
            {
                m_CyclistRigBuilder.Build();
            }
        }

        /// <summary>
        /// 供 Animator StateMachineBehaviour 调用：按配置名切换骑行 IK。
        /// </summary>
        public bool TryBlendCyclingIKByConfigName(string ikConfigName, float enterBlendDuration = -1f)
        {
            if (TryGetCachedCyclingAction(out CyclistAction_cycling cyclingAction))
            {
                return cyclingAction.TryBlendToNamedIKConfig(ikConfigName, enterBlendDuration);
            }

            ForceApplyIkWeightsImmediate(ikConfigName);
            return true;
        }

        private bool TryGetCachedCyclingAction(out CyclistAction_cycling cyclingAction)
        {
            if (cyclistAction is CyclistAction_cycling activeCycling)
            {
                cyclingAction = activeCycling;
                return true;
            }

            if (m_ActionModeCache.TryGetValue(CyclistState.骑行, out CyclistActionMode cyclingMode)
                && cyclingMode is CyclistAction_cycling cachedCycling)
            {
                cyclingAction = cachedCycling;
                return true;
            }

            cyclingAction = null;
            return false;
        }

        internal bool TryGetCachedWalkAction(out CyclistAction_walk walkAction)
        {
            if (cyclistAction is CyclistAction_walk activeWalk)
            {
                walkAction = activeWalk;
                return true;
            }

            if (m_ActionModeCache.TryGetValue(CyclistState.行走, out CyclistActionMode walkMode)
                && walkMode is CyclistAction_walk cachedWalk)
            {
                walkAction = cachedWalk;
                return true;
            }

            walkAction = null;
            return false;
        }

        /// <summary>
        /// 停止骑行 IK 权重补间，不写入目标数值（由下一状态或新补间决定）。
        /// </summary>
        public void KillCyclingIkWeightBlendTweens()
        {
            if (TryGetCachedCyclingAction(out CyclistAction_cycling cyclingAction))
            {
                cyclingAction.KillCyclingIkWeightBlendTweens();
            }
        }

        /// <summary> 将 IK 补间纳入骑行统一定时器（如蓄力进度 Tween）。 </summary>
        public void TagCyclingIkTween(Tween tween)
        {
            if (cyclistAction is CyclistAction_cycling cyclingAction)
            {
                cyclingAction.TagCyclingIkTween(tween);
            }
        }

        /// <summary>
        /// 供 Animator 蓄力状态行为调用：按蓄力进度在两个 IK 配置之间混合。
        /// </summary>
        public bool TryApplyCyclingIKByProgress(string fromIkConfigName, string toIkConfigName, float progress01)
        {
            if (cyclistAction is CyclistAction_cycling cyclingAction)
            {
                return cyclingAction.TryApplyLerpedIKConfigsByProgress(fromIkConfigName, toIkConfigName, progress01);
            }

            return false;
        }

        /// <summary>
        /// 读取当前骑行 IK 各约束权重快照（进入蓄力前调用一次）。
        /// </summary>
        public bool TryBuildCurrentCyclingIkWeightSnapshot(out IKWeightConfig snapshot)
        {
            snapshot = null;
            if (cyclistAction is CyclistAction_cycling cyclingAction)
            {
                return cyclingAction.TryBuildCurrentIkWeightSnapshot(out snapshot);
            }

            return false;
        }

        /// <summary>
        /// 从快照插值到命名满蓄力 IK 配置（蓄力进度 0~1）。
        /// </summary>
        public bool TryApplyCyclingIKByProgress(IKWeightConfig fromSnapshot, string toIkConfigName, float progress01)
        {
            if (cyclistAction is CyclistAction_cycling cyclingAction)
            {
                return cyclingAction.TryApplyLerpedIKConfigsByProgress(fromSnapshot, toIkConfigName, progress01);
            }

            return false;
        }

        protected internal override void ReleaseData()
        {
            CyclistAction_cycling.DestroyRidingIkRuntimeTargetsOnEntityRecycle(this);
            ResetRuntimeStateForPoolRecycle();

            // 清理所有缓存的行为模式
            foreach (var actionMode in m_ActionModeCache.Values)
            {
                if (actionMode != null)
                {
                    actionMode.OnExit(EntityRecycleExitReason);
                }
            }

            CleanupTweenAndMotionStateOnRecycle();

            m_IsDriving = false;
            m_ManualDismountBlocked = false;
            m_MountToggleReady = true;
            m_BikeController = null;
            m_ActionModeCache.Clear();
            cyclistAction = null;

            // 重置状态与运动字段，确保实体被对象池复用再次 OnShow 时能以正确的起始状态初始化
            cyclistState = CyclistState.行走;

            ReferencePool.Release(m_CyclistEntityData);
            m_CyclistEntityData = null;
        }

        private void CleanupTweenAndMotionStateOnRecycle()
        {
            if (CachedTransform != null)
            {
                DOTween.Kill(CachedTransform, complete: false);
            }

            IsDismountPositionShifting = false;
        }

        /// <summary>对象池回收前清理运行时表现，避免摔落等状态残留到下次 Show。</summary>
        private void ResetRuntimeStateForPoolRecycle()
        {
            if (cyclistAction is CyclistAction_fall fallAction)
            {
                fallAction.CancelPendingRecovery();
            }

            if (cyclistAction is CyclistAction_getUp getUpAction)
            {
                getUpAction.CancelGetUp();
            }

            RagdollEntity ragdoll = FindActiveRagdollEntityFor(this);
            if (ragdoll != null)
            {
                GameEntry.Entity.HideEntity(ragdoll);
            }

            RestoreCyclistLogicRenderersIfSuppressed();
            RestoreStandUpRigIfDisabled();
            Visible = true;

            if (m_CyclistAnimator == null)
            {
                m_CyclistAnimator = gameObject.GetComponent<Animator>();
            }

            if (m_CyclistAnimator != null)
            {
                m_CyclistAnimator.enabled = true;
                m_CyclistAnimator.speed = 1f;
            }
        }

        /// <summary>对象池复用 Show 时恢复 Animator、物理与可见性。</summary>
        private void ResetPresentationForShow()
        {
            RestoreCyclistLogicRenderersIfSuppressed();
            RestoreStandUpRigIfDisabled();
            Visible = true;

            if (m_CyclistAnimator != null)
            {
                m_CyclistAnimator.enabled = true;
                m_CyclistAnimator.speed = 1f;
                ResetAnimatorToWalkIdle();
            }

            ForceApplyIkWeightsImmediate("步行");
            EnableWalkPhysics();
        }

        #endregion
    }


    [Serializable]
    public class CyclistEntityData : EntityData
    {
        //这里是需要在创建前传入的信息
        public CyclistEntityData(int entityId, int typeId) : base(entityId, typeId) { }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class CyclistBodyCollisionRelay : MonoBehaviour
    {
        private CyclistEntity m_Owner;

        public void Initialize(CyclistEntity owner)
        {
            m_Owner = owner;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (m_Owner == null)
            {
                return;
            }

            m_Owner.HandleRiderBodyCollision(collision, transform);
        }

        private void OnTriggerEnter(Collider collider)
        {
            if (m_Owner == null)
            {
                return;
            }

            m_Owner.HandleRiderBodyCollider(collider, transform);
        }
    }
}