using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{

    public partial class BikeController : Entity
    {
        /// <summary> 强起跳蓄力阈值（0~1），来自 <see cref="BikeControllerPrefabData"/>。 </summary>
        public float StrongBunnyHopChargeThreshold =>
            bikePreCon != null ? bikePreCon.strongBunnyHopChargeThreshold : 0.6f;

        private BikeControllerPrefabData bikePreCon;
        [SerializeField]
        private BikeControllerData BikeControllerData;

        // 骑行状态
        private bool m_IsRiding = false;
        private CyclistEntity m_CurrentRider = null;

        #region 车辆参数
        private float m_forwardValue = 0f;   // 前进驱动输入 [0,1]
        private float m_backValue = 0f;      // 后退驱动输入 [0,1]
        private float m_brakeValue = 0f;     // 刹车输入 [0,1]
        private float m_inputHorizontal = 0f;
        private float m_inputVertical = 0f;
        private float m_steerInputFiltered = 0f;

        // 跳跃相关参数
        private bool m_isChargingJump = false;
        private bool m_shouldJump = false;
        private float m_bunnyHopCharge = 0f;
        /// <summary> 跳跃动画触发用，不受 FixedUpdate 清空 shouldJump 影响，由 <see cref="TryConsumeBunnyHopAnimatorJump"/> 消费。 </summary>
        private bool m_bunnyHopAnimatorJumpPending = false;
        /// <summary> 与 <see cref="m_bunnyHopAnimatorJumpPending"/> 同步快照的蓄力进度，供动画层区分强/弱跳跃。 </summary>
        private float m_bunnyHopAnimatorJumpChargeNormalized = 0f;

        // 视觉模拟相关参数
        private Transform m_bikeLeanRoot;
        private Quaternion m_bikeLeanBaseLocalRotation = Quaternion.identity;
        private float m_bikeLeanCurrentAngle = 0f;
        /// <summary> 平滑后的坡面侧倾有符号角（度），用于抑制法线噪声导致的倾角跳变。 </summary>
        private float m_smoothedSurfaceBankSignedRoll = 0f;
        /// <summary> 连续离地累计时间；超过阈值后才停止驱动 bikeRoot，避免崎岖路面接地抖动把倾斜烘焙进基准旋转。 </summary>
        private float m_bikeLeanAirborneTime = 0f;
        private const float BikeLeanAirborneHoldSeconds = 0.12f;
        private Transform m_visualSwayRoot;
        private Quaternion m_visualSwayBaseLocalRotation = Quaternion.identity;
        private float m_visualSwayPhase = 0f;
        private float m_visualSwaySmoothedAngle = 0f;
        private readonly List<float> m_frontWheelSpinAngles = new List<float>();
        private readonly List<float> m_rearWheelSpinAngles = new List<float>();
        private bool m_crankVisualCacheReady = false;
        private float m_crankAngle = 0f;
        private Quaternion m_powerGearBaseLocalRotation = Quaternion.identity;
        private Quaternion m_leftPedalBaseLocalRotation = Quaternion.identity;
        private Quaternion m_rightPedalBaseLocalRotation = Quaternion.identity;
        private bool m_cachedBaseConstraints = false;
        private RigidbodyConstraints m_baseConstraints = RigidbodyConstraints.None;
        #endregion

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            bikePreCon = GetComponent<BikeControllerPrefabData>();
            if (bikePreCon == null)
            {
                Log.Error("BikeControllerPrefabData is invalid");
                return;
            }

            bikePreCon.InitBikeData();
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            BikeControllerData = userData as BikeControllerData;
            if (BikeControllerData == null)
            {
                Log.Error("BikeControllerData is invalid");
                return;
            }

            if (bikePreCon == null)
            {
                bikePreCon = GetComponent<BikeControllerPrefabData>();
                if (bikePreCon == null)
                {
                    Log.Error("BikeControllerPrefabData is invalid");
                    return;
                }

                bikePreCon.InitBikeData();
            }

            m_bikeLeanRoot = null;
            m_visualSwayRoot = null;
            m_bikeLeanCurrentAngle = 0f;
            m_smoothedSurfaceBankSignedRoll = 0f;
            m_bikeLeanBaseLocalRotation = Quaternion.identity;
            m_bikeLeanAirborneTime = 0f;
            m_visualSwayPhase = 0f;
            m_visualSwaySmoothedAngle = 0f;
            m_visualSwayBaseLocalRotation = Quaternion.identity;

            m_steerInputFiltered = 0f;
            m_cachedBaseConstraints = false;
            ResetWheelSpinAngles();
            m_crankVisualCacheReady = false;
            m_crankAngle = 0f;
            m_powerGearBaseLocalRotation = Quaternion.identity;
            m_leftPedalBaseLocalRotation = Quaternion.identity;
            m_rightPedalBaseLocalRotation = Quaternion.identity;

            ApplyWheelVisualBaselinePose();

            // 车身 Legacy Animation 常开；出场时播一次「特技还原默认轨」与预制姿态对齐（名称见 BikeControllerPrefabData）。
            SetBikeStuntResourcesIdle();

            // 注册空中状态提供者与主控实体，供特技/基础动作检测使用。特技配置由角色决定，在角色上车时同步，此处不设置。
            if (GameEntry.Control != null)
            {
                GameEntry.Control.SetIsAirborneProvider(() => !QueryGrounded());
                GameEntry.Control.SetMainBikeEntity(this);
            }

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Fire(this, BicycleEntityCreatedEvent.Create(this));
            }

            ResetBikeImpactAudioState();
            InitControlMode();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            TryHideJumpChargeBar();
            StopBikeGameplaySounds();
            CleanupBikeStuntOnEntityHide(isShutdown);
            if (GameEntry.Control != null)
            {
                GameEntry.Control.SetIsAirborneProvider(null);
                if (GameEntry.Control.MainBikeEntity == this)
                    GameEntry.Control.SetMainBikeEntity(null);
            }
            base.OnHide(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            m_CurrentControlMode?.OnUpdate(elapseSeconds);
        }

        void FixedUpdate()
        {
            m_CurrentControlMode?.OnFixedUpdate(Time.fixedDeltaTime);
        }

        void LateUpdate()
        {
            m_CurrentControlMode?.OnLateUpdate(Time.deltaTime);
        }

        private void EnforceRootRollZero()
        {
            if (bikePreCon == null)
                return;

            Rigidbody rb = bikePreCon.bikeRigigbody;
            if (rb == null)
                return;

            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(euler.z, 0f)) > 0.001f)
                transform.rotation = Quaternion.Euler(euler.x, euler.y, 0f);

            Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);
            if (Mathf.Abs(localAngularVelocity.z) > 0.0001f)
            {
                localAngularVelocity.z = 0f;
                rb.angularVelocity = transform.TransformDirection(localAngularVelocity);
            }
        }


        #region 公共访问器

        /// <summary>
        /// 是否正在骑行
        /// </summary>
        public bool IsRiding => m_IsRiding;

        /// <summary>
        /// 当前骑行者
        /// </summary>
        public CyclistEntity CurrentRider => m_CurrentRider;

        public BikeControllerPrefabData _BikeControllerPrefabData => bikePreCon;

        /// <summary> 特技逻辑执行中（由配置的 stuntDuration 计时，与动画播放状态无关）。 </summary>
        public bool IsStuntAnimationExecuting => m_IsBikeStuntExecuting;

        /// <summary> 是否按住跳跃键正在蓄力兔跳。 </summary>
        public bool IsBunnyHopCharging => m_isChargingJump;

        /// <summary> 本帧是否将在物理更新中执行兔跳（松开蓄力键且蓄力大于 0）。 </summary>
        public bool HasPendingBunnyHop => m_shouldJump;

        /// <summary> 当前兔跳蓄力量（与 maxBunnyHopStrength 同单位：沿世界竖直叠加的速度，m/s）。 </summary>
        public float BunnyHopCharge => m_bunnyHopCharge;

        /// <summary> 蓄力进度 0~1（供 Animator / IK 蓄力行为等读取）。 </summary>
        public float BunnyHopChargeNormalized
        {
            get
            {
                if (bikePreCon == null)
                {
                    return 0f;
                }

                float max = bikePreCon.maxBunnyHopStrength;
                return max > 1e-5f ? Mathf.Clamp01(m_bunnyHopCharge / max) : 0f;
            }
        }

        /// <summary> 骑行动画层跳跃触发：返回 true 一次后清除，避免与物理帧时序竞争导致丢触发。 </summary>
        public bool TryConsumeBunnyHopAnimatorJump(out float chargeNormalized)
        {
            chargeNormalized = 0f;
            if (!m_bunnyHopAnimatorJumpPending)
            {
                return false;
            }

            m_bunnyHopAnimatorJumpPending = false;
            chargeNormalized = m_bunnyHopAnimatorJumpChargeNormalized;
            m_bunnyHopAnimatorJumpChargeNormalized = 0f;
            return true;
        }

        #endregion


    }
    [Serializable]
    public class BikeControllerData : EntityData
    {
        public BikeControllerData(int entityId, int typeId) : base(entityId, typeId) { }

    }

}
