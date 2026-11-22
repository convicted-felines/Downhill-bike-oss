using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityGameFramework.Runtime;

namespace MainGame
{


    public class BikeControllerPrefabData : MonoBehaviour
    {

        #region 驱动参数
        [Header("驱动参数")]
        [SerializeField]
        [Tooltip("骑行时到达最高速度就不会在施加力")]
        private float m_maxSpeed = 20f;

        [Header("动力（速度-加速度曲线-驱动力）")]
        [SerializeField]
        [Tooltip("速度-加速度曲线")]
        private AnimationCurve m_speedAccelerationCurve;
        [SerializeField]
        [Tooltip("前进驱动力")]
        private float m_motorTorque = 10f;
        [SerializeField]
        [Tooltip("仰角-驱动力倍率曲线。横轴：车身仰角（度），相对水平面抬头为正、低头为负；纵轴：前进驱动力倍率。平路/下坡建议为 1，上坡随仰角增大而降低；未配置时视为 1。")]
        private AnimationCurve m_pitchDriveMultiplierCurve;

        [Header("刹车与倒车")]
        [SerializeField]
        [Tooltip("刹车力度")]
        private float m_brakeForce = 10f;
        [SerializeField]
        [Tooltip("倒车速度")]
        private float m_reversingSpeed = 2f;
        [SerializeField]
        [Tooltip("倒车驱动力（与前进分开配置，避免仅靠较低倒车速度在陡坡上倒骑攀爬）")]
        private float m_reverseMotorTorque = 300f;

        [Header("前进/后退（输入蓄力与切换阈值）")]
        [SerializeField]
        [Tooltip("前进值从0蓄到1的速度（每秒），按住A时前进输入逐渐增大")]
        private float m_forwardChargeUpSpeed = 3f;
        [SerializeField]
        [Tooltip("前进速度高于此值时按B为刹车，否则为后退；单位与速度一致")]
        private float m_forwardSpeedBrakeThreshold = 0.5f;

        [Header("转向（角度/曲线/输入/限制）")]
        [SerializeField]
        [Tooltip("最大转向角度")]
        private float m_maxSteerAngle = 0.3f;
        [SerializeField]
        [Tooltip("速度-转向角曲线")]
        private AnimationCurve m_speedSteerAngleCurve;
        [SerializeField]
        [Tooltip("转向输入死区，小于该值视为0")]
        [Range(0f, 0.4f)]
        private float m_steerInputDeadzone = 0.08f;
        [SerializeField]
        [Tooltip("转向输入指数曲线，>1 让小输入更细腻")]
        [Range(1f, 3f)]
        private float m_steerInputExponent = 1.6f;
        [SerializeField]
        [Tooltip("转向输入上升速度（每秒）")]
        private float m_steerInputRiseRate = 8f;
        [SerializeField]
        [Tooltip("转向输入回中速度（每秒）")]
        private float m_steerInputFallRate = 12f;
        [SerializeField]
        [Tooltip("低速转向衰减生效速度（m/s），低于此值按 lowSpeedSteerMultiplier 衰减最大转角")]
        private float m_lowSpeedSteerAssistSpeed = 3f;
        [SerializeField]
        [Tooltip("低速时最大转向角倍率，越小越不容易原地打转")]
        [Range(0.1f, 1f)]
        private float m_lowSpeedSteerMultiplier = 0.45f;
        [SerializeField]
        [Tooltip("横摆角速度开始限舵阈值（度/秒）")]
        private float m_yawRateSteerLimitStart = 90f;
        [SerializeField]
        [Tooltip("横摆角速度达到该值时使用最小限舵倍率（度/秒）")]
        private float m_yawRateSteerLimitEnd = 220f;
        [SerializeField]
        [Tooltip("高横摆角速度时最大转向角最小倍率")]
        [Range(0.1f, 1f)]
        private float m_yawRateSteerMinMultiplier = 0.35f;

        [Header("倾斜（最大倾斜角-速度曲线）")]
        [SerializeField]
        [Tooltip("最大倾斜角度")]
        private float m_maxLeanAngle = 15f;
        [SerializeField]
        [Tooltip("速度-倾斜角曲线")]
        private AnimationCurve m_speedLeanCurve;

        [Header("坡面横向倾斜（环道/倾斜路，仅驱动车身倾斜根节点）")]
        [SerializeField]
        [Tooltip("是否启用随速度与行驶方向变化的坡面横向倾斜")]
        private bool m_enableSurfaceBankLean = true;
        [SerializeField]
        [Tooltip("坡面侧倾角低于该值（度）时不施加横向倾斜；超过后在此后的 fade 范围内平滑增强，避免硬阈值跳变")]
        private float m_minSurfaceBankSlopeAngle = 1.5f;
        [SerializeField]
        [Tooltip("超过 min 侧倾角后，在此角度范围内从 0 线性过渡到满强度")]
        private float m_surfaceBankSlopeFadeAngle = 4f;
        [SerializeField]
        [Tooltip("坡面侧倾角读数平滑速度（越大跟随越快）")]
        private float m_surfaceBankSlopeSmoothSpeed = 12f;
        [SerializeField]
        [Tooltip("坡面横向倾斜的最大角度（度）；满速且沿等高线行驶时达到此值，与当前速度线性对应")]
        private float m_maxSurfaceBankLeanAngle = 15f;

        [Header("视觉摇摆（前进时左右摇摆角度/周期曲线）")]
        [SerializeField]
        [Tooltip("前进驱动时视觉左右摇摆的最大角度（度）；实际 × 速度-角度曲线 × 前进输入")]
        private float m_visualSwayMaxAngle = 4f;
        [SerializeField]
        [Tooltip("摇摆一整周的最大周期（秒）；实际周期 × 速度-周期曲线；越小摆得越快")]
        private float m_visualSwayMaxPeriod = 1.2f;
        [SerializeField]
        [Tooltip("摇摆角度相对速度的曲线：横轴为当前速度与 maxSpeed 的比值（0~1），纵轴 0~1 乘在最大摇摆角上")]
        private AnimationCurve m_visualSwayAngleSpeedCurve;
        [SerializeField]
        [Tooltip("摇摆周期相对速度的曲线：横轴为速度与 maxSpeed 的比值（0~1），纵轴乘在最大周期上（建议低速偏高周、高速偏低周）")]
        private AnimationCurve m_visualSwayPeriodSpeedCurve;


        #endregion


        #region 跳跃参数

        [Header("跳跃参数")]
        [SerializeField]
        [Tooltip("蓄满时沿世界竖直叠加的速度（m/s），非冲量")]
        private float m_maxBunnyHopStrength = 5f;
        [SerializeField]
        [Tooltip("蓄力速度（m/s 每秒）")]
        private float m_bunnyHopChargeUpStrength = 5f;
        [SerializeField]
        [Tooltip("兔跳竖直速度倍数曲线。横轴：沿车身前进方向速率与 maxSpeed 的比值（0~1）；纵轴：乘在蓄力速度上的倍率。空或未设关键帧时视为 1。")]
        private AnimationCurve m_bunnyHopSpeedMultiplierCurve;
        [SerializeField]
        [Tooltip("兔跳松开瞬间，沿摇杆在水平面上的方向额外叠加的速度：竖直 deltaV × 本系数 × 摇杆拨幅(0~1)。与 Vertical/Horizontal 轴一致（如前推 Vertical 即车身水平朝前）。为 0 时不叠加。")]
        private float m_bunnyHopStickBoostMultiplier = 0.35f;
        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("蓄力进度超过该比例时使用强起跳动画（角色 Bike_Jump / 车身「起跳」），否则使用弱起跳。")]
        private float m_strongBunnyHopChargeThreshold = 0.6f;

        [Header("俯仰扭矩（空中）")]
        [SerializeField]
        [Tooltip("双轮均离地时，摇杆竖直轴可驱动的最大俯仰角（度）。")]
        private float m_maxAirPitchAngle = 35f;
        [SerializeField]
        [Tooltip("俯仰 PD 控制的比例增益：角误差（度）× 本值 → 沿车身右轴的角加速度（ForceMode.Acceleration）。")]
        private float m_airPitchTorque = 22f;
        [SerializeField]
        [Tooltip("俯仰角速度阻尼，抑制空中俯仰振荡。")]
        private float m_airPitchAngularDamping = 6f;
        [SerializeField]
        [Tooltip("单帧施加的最大俯仰角加速度上限（ForceMode.Acceleration）。")]
        private float m_airPitchMaxTorque = 40f;

        [Header("冲刺")]
        [SerializeField]
        [Tooltip("冲刺蓄力上限；满蓄力时可按 R 进入冲刺")]
        private float m_maxSprintCharge = 100f;
        [SerializeField]
        [Tooltip("非冲刺状态下，骑行时每秒自动恢复的蓄力值")]
        private float m_sprintChargeRecoverPerSecond = 15f;
        [SerializeField]
        [Tooltip("冲刺状态下每秒基础消耗的蓄力值")]
        private float m_sprintChargeDrainPerSecond = 20f;
        [SerializeField]
        [Tooltip("冲刺状态下按住前进键时，额外每秒消耗的蓄力值")]
        private float m_sprintChargeForwardExtraDrainPerSecond = 30f;
        [SerializeField]
        [Tooltip("冲刺状态下允许的最高速度倍率（相对 maxSpeed）")]
        private float m_sprintMaxSpeedMultiplier = 1.25f;
        [SerializeField]
        [Tooltip("冲刺状态下前进驱动的扭矩倍率")]
        private float m_sprintMotorTorqueMultiplier = 1.4f;
        [SerializeField]
        [Tooltip("冲刺状态下视觉摇摆角度倍率（相对默认计算角度）")]
        private float m_sprintVisualSwayAngleMultiplier = 1.8f;

        #endregion

        #region 视觉旋转（曲柄）

        [Header("视觉旋转")]
        [SerializeField]
        [Tooltip("曲柄旋转角速度(度/秒)与自行车前进速度的比值，调大则脚蹬转得更快")]
        private float m_crankRotationSpeedRatio = 90f;
        [SerializeField]
        [Tooltip("曲柄旋转角速度上限(度/秒)，防止高速下山按加速时脚蹬转得过快；约等于 RPM×6，默认 720≈120RPM")]
        private float m_maxCrankRotationSpeedDegPerSec = 720f;

        #endregion

        #region 车身物体

        private Rigidbody m_rb;
        private Collider m_bikeCollider;
        [Header("车身物体")]
        [SerializeField]
        [FormerlySerializedAs("bikeObjects")]
        private BikeObjects m_bikeObjects;


        /// <summary>
        /// 自行车特技动画，暂时尝试使用旧版动画
        /// </summary>
        private Animation m_bikeStuntAnimation;

        [SerializeField]
        [Tooltip("特技结束或中断时播放的 Legacy 片段名（须与 Animation 组件列表一致），用于拉回骑行默认姿态；可按车型填写不同名称。留空时脚本按 idle 处理。")]
        private string m_bikeStuntIdleClipName = "idle";

        [SerializeField]
        [Tooltip("兔跳起跳瞬间播放的 Legacy 片段名（须与 Animation 组件列表一致）。留空时不播放车身起跳动画。")]
        private string m_bikeBunnyHopClipName = "起跳";

        [SerializeField]
        [Tooltip("兔跳蓄力未达强起跳阈值时播放的 Legacy 片段名。留空时回退为强起跳片段名。")]
        private string m_bikeBunnyHopWeakClipName = "起跳弱";

        #endregion




        #region 公共访问器

        [HideInInspector]
        public float speed => m_rb.velocity.magnitude;
        [HideInInspector]
        public Vector3 velocity => m_rb.velocity;

        [HideInInspector]
        public float speedRatio => m_maxSpeed > 0f ? Mathf.Clamp01(speed / m_maxSpeed) : 0f;

        [HideInInspector]
        public float maxSpeed => m_maxSpeed;
        [HideInInspector]
        public float motorTorque => m_motorTorque;
        [HideInInspector]
        public float reverseMotorTorque => m_reverseMotorTorque;
        [HideInInspector]
        public float brakeForce => m_brakeForce;
        [HideInInspector]
        public float reversingSpeed => m_reversingSpeed;
        [HideInInspector]
        public float forwardChargeUpSpeed => m_forwardChargeUpSpeed;
        [HideInInspector]
        public float forwardSpeedBrakeThreshold => m_forwardSpeedBrakeThreshold;
        [HideInInspector]
        public AnimationCurve speedAccelerationCurve => m_speedAccelerationCurve;
        [HideInInspector]
        public AnimationCurve pitchDriveMultiplierCurve => m_pitchDriveMultiplierCurve;
        [HideInInspector]
        public float maxSteerAngle => m_maxSteerAngle;
        [HideInInspector]
        public AnimationCurve speedSteerAngleCurve => m_speedSteerAngleCurve;
        [HideInInspector]
        public float steerInputDeadzone => m_steerInputDeadzone;
        [HideInInspector]
        public float steerInputExponent => m_steerInputExponent;
        [HideInInspector]
        public float steerInputRiseRate => m_steerInputRiseRate;
        [HideInInspector]
        public float steerInputFallRate => m_steerInputFallRate;
        [HideInInspector]
        public float lowSpeedSteerAssistSpeed => m_lowSpeedSteerAssistSpeed;
        [HideInInspector]
        public float lowSpeedSteerMultiplier => m_lowSpeedSteerMultiplier;
        [HideInInspector]
        public float yawRateSteerLimitStart => m_yawRateSteerLimitStart;
        [HideInInspector]
        public float yawRateSteerLimitEnd => m_yawRateSteerLimitEnd;
        [HideInInspector]
        public float yawRateSteerMinMultiplier => m_yawRateSteerMinMultiplier;
        [HideInInspector]
        public float maxLeanAngle => m_maxLeanAngle;
        [HideInInspector]
        public AnimationCurve speedLeanCurve => m_speedLeanCurve;
        [HideInInspector]
        public bool enableSurfaceBankLean => m_enableSurfaceBankLean;
        [HideInInspector]
        public float minSurfaceBankSlopeAngle => m_minSurfaceBankSlopeAngle;
        [HideInInspector]
        public float surfaceBankSlopeFadeAngle => m_surfaceBankSlopeFadeAngle;
        [HideInInspector]
        public float surfaceBankSlopeSmoothSpeed => m_surfaceBankSlopeSmoothSpeed;
        [HideInInspector]
        public float maxSurfaceBankLeanAngle => m_maxSurfaceBankLeanAngle;
        [HideInInspector]
        public float visualSwayMaxAngle => m_visualSwayMaxAngle;
        [HideInInspector]
        public float visualSwayMaxPeriod => m_visualSwayMaxPeriod;
        [HideInInspector]
        public AnimationCurve visualSwayAngleSpeedCurve => m_visualSwayAngleSpeedCurve;
        [HideInInspector]
        public AnimationCurve visualSwayPeriodSpeedCurve => m_visualSwayPeriodSpeedCurve;
        [HideInInspector]
        public float maxBunnyHopStrength => m_maxBunnyHopStrength;
        [HideInInspector]
        public float bunnyHopChargeUpStrength => m_bunnyHopChargeUpStrength;
        [HideInInspector]
        public float bunnyHopStickBoostMultiplier => m_bunnyHopStickBoostMultiplier;
        /// <summary> 强起跳蓄力阈值（0~1）；超过则播放强起跳动画。 </summary>
        [HideInInspector]
        public float strongBunnyHopChargeThreshold => m_strongBunnyHopChargeThreshold;
        [HideInInspector]
        public float maxSprintCharge => m_maxSprintCharge;
        [HideInInspector]
        public float sprintChargeRecoverPerSecond => m_sprintChargeRecoverPerSecond;
        [HideInInspector]
        public float sprintChargeDrainPerSecond => m_sprintChargeDrainPerSecond;
        [HideInInspector]
        public float sprintChargeForwardExtraDrainPerSecond => m_sprintChargeForwardExtraDrainPerSecond;
        [HideInInspector]
        public float sprintMaxSpeedMultiplier => m_sprintMaxSpeedMultiplier;
        [HideInInspector]
        public float sprintMotorTorqueMultiplier => m_sprintMotorTorqueMultiplier;
        [HideInInspector]
        public float sprintVisualSwayAngleMultiplier => m_sprintVisualSwayAngleMultiplier;
        [HideInInspector]
        public float maxAirPitchAngle => m_maxAirPitchAngle;
        [HideInInspector]
        public float airPitchTorque => m_airPitchTorque;
        [HideInInspector]
        public float airPitchAngularDamping => m_airPitchAngularDamping;
        [HideInInspector]
        public float airPitchMaxTorque => m_airPitchMaxTorque;

        /// <summary>
        /// 按前进速率占比（0~1）采样兔跳力度倍数；用于抵消或强化高速时轮子带来的额外起跳量。
        /// </summary>
        public float EvaluateBunnyHopSpeedMultiplier(float forwardSpeedRatio01)
        {
            if (m_bunnyHopSpeedMultiplierCurve == null || m_bunnyHopSpeedMultiplierCurve.length == 0)
                return 1f;
            return Mathf.Max(0f, m_bunnyHopSpeedMultiplierCurve.Evaluate(Mathf.Clamp01(forwardSpeedRatio01)));
        }

        /// <summary>
        /// 按车身仰角（度，抬头为正）采样前进驱动力倍率；曲线未配置时返回 1。
        /// </summary>
        public float EvaluatePitchDriveMultiplier(float pitchElevationDegrees)
        {
            if (m_pitchDriveMultiplierCurve == null || m_pitchDriveMultiplierCurve.length == 0)
                return 1f;
            return Mathf.Max(0f, m_pitchDriveMultiplierCurve.Evaluate(pitchElevationDegrees));
        }

        [HideInInspector]
        public float crankRotationSpeedRatio => m_crankRotationSpeedRatio;

        [HideInInspector]
        public float maxCrankRotationSpeedDegPerSec => m_maxCrankRotationSpeedDegPerSec;

        [HideInInspector] public bool hasBikeObjects => m_bikeObjects != null;
        [HideInInspector] public List<WheelCollider> frontWheelColliders => m_bikeObjects != null ? m_bikeObjects.前轮碰撞体 : null;
        [HideInInspector] public List<WheelCollider> rearWheelColliders => m_bikeObjects != null ? m_bikeObjects.后轮碰撞体 : null;
        [HideInInspector] public List<GameObject> frontWheelVisual => m_bikeObjects != null ? m_bikeObjects.前轮视觉对象 : null;
        [HideInInspector] public List<GameObject> rearWheelVisual => m_bikeObjects != null ? m_bikeObjects.后轮视觉对象 : null;
        /// <summary> 后车轴枢轴（可选）；存在时由其 -Z 指向后轮碰撞体中心，后轮视觉仅模拟滚动。 </summary>
        [HideInInspector] public Transform rearWheelAxleTransform => m_bikeObjects != null && m_bikeObjects.后车轴 != null ? m_bikeObjects.后车轴.transform : null;
        [HideInInspector] public GameObject powerGear => m_bikeObjects != null ? m_bikeObjects.动力齿轮 : null;
        [HideInInspector] public GameObject leftPedal => m_bikeObjects != null ? m_bikeObjects.左脚踏板 : null;
        [HideInInspector] public GameObject rightPedal => m_bikeObjects != null ? m_bikeObjects.右脚踏板 : null;

        [HideInInspector]
        public Rigidbody bikeRigigbody => m_rb;

        [HideInInspector] public Transform FrameFork => m_bikeObjects.前叉.transform;
        [HideInInspector] public Transform FrameForkSuspension => m_bikeObjects != null && m_bikeObjects.前叉悬挂 != null ? m_bikeObjects.前叉悬挂.transform : null;
        [HideInInspector] public Transform bikeRoot => m_bikeObjects != null && m_bikeObjects.车身倾斜根节点 != null ? m_bikeObjects.车身倾斜根节点.transform : null;
        [HideInInspector] public Transform visualLeanRoot => m_bikeObjects != null && m_bikeObjects.视觉摇摆根节点 != null ? m_bikeObjects.视觉摇摆根节点.transform : null;

        [HideInInspector] public GameObject leftHandleGrip => m_bikeObjects != null ? m_bikeObjects.左把手 : null;
        [HideInInspector] public GameObject rightHandleGrip => m_bikeObjects != null ? m_bikeObjects.右把手 : null;

        [HideInInspector] public Transform leftkneeDirectionHintTransform => m_bikeObjects != null && m_bikeObjects.左膝盖方向提示 != null ? m_bikeObjects.左膝盖方向提示.transform : null;
        [HideInInspector] public Transform rightkneeDirectionHintTransform => m_bikeObjects != null && m_bikeObjects.右膝盖方向提示 != null ? m_bikeObjects.右膝盖方向提示.transform : null;

        [HideInInspector] public Transform saddleTargetTransform => m_bikeObjects != null && m_bikeObjects.车座目标点 != null ? m_bikeObjects.车座目标点.transform : null;
        [HideInInspector] public Transform chestIkTargetTransform => m_bikeObjects != null && m_bikeObjects.胸部IK目标 != null ? m_bikeObjects.胸部IK目标.transform : null;

        /// <summary> 兔跳蓄力时臀部 IK 朝向的参考点（与车座、起跳点一起参与 MultiParent 混合）。 </summary>
        [HideInInspector] public Transform hipChargePointTransform => m_bikeObjects != null && m_bikeObjects.兔跳蓄力点 != null ? m_bikeObjects.兔跳蓄力点.transform : null;

        /// <summary> 释放起跳瞬间臀部 IK 快速对齐的参考点，随后回到车座。 </summary>
        [HideInInspector] public Transform hipJumpPointTransform => m_bikeObjects != null && m_bikeObjects.兔跳起跳点 != null ? m_bikeObjects.兔跳起跳点.transform : null;
        [HideInInspector] public Animation bikeStuntAnimation => m_bikeStuntAnimation;

        /// <summary> 特技结束后用于还原的 Legacy 片段名；空字符串时逻辑上等价于 "idle"。 </summary>
        [HideInInspector] public string bikeStuntIdleClipName => m_bikeStuntIdleClipName;

        /// <summary> 兔跳起跳时播放的 Legacy 片段名；空字符串时不播放。 </summary>
        [HideInInspector] public string bikeBunnyHopClipName => m_bikeBunnyHopClipName;

        /// <summary> 兔跳弱起跳时播放的 Legacy 片段名；空字符串时回退为 <see cref="bikeBunnyHopClipName"/>。 </summary>
        [HideInInspector] public string bikeBunnyHopWeakClipName => m_bikeBunnyHopWeakClipName;
        #endregion

        #region 车轮视觉基准（预制体默认姿态，首次创建时缓存）

        private bool m_wheelVisualBaselinesCached;
        private Quaternion m_frameForkBaseLocalRotation = Quaternion.identity;
        private Vector3 m_frontForkSuspensionBaseLocalPos = Vector3.zero;
        private readonly List<float> m_frontWheelColliderBaseLocalY = new List<float>();
        private readonly List<Quaternion> m_frontWheelVisualBaseLocalRotation = new List<Quaternion>();
        private readonly List<float> m_rearWheelColliderBaseLocalY = new List<float>();
        private readonly List<Vector3> m_rearWheelVisualBaseLocalPosition = new List<Vector3>();
        private readonly List<Quaternion> m_rearWheelVisualBaseLocalRotation = new List<Quaternion>();

        public bool WheelVisualBaselinesCached => m_wheelVisualBaselinesCached;
        public Quaternion FrameForkBaseLocalRotation => m_frameForkBaseLocalRotation;
        public Vector3 FrontForkSuspensionBaseLocalPos => m_frontForkSuspensionBaseLocalPos;
        public IReadOnlyList<float> FrontWheelColliderBaseLocalY => m_frontWheelColliderBaseLocalY;
        public IReadOnlyList<Quaternion> FrontWheelVisualBaseLocalRotation => m_frontWheelVisualBaseLocalRotation;
        public IReadOnlyList<float> RearWheelColliderBaseLocalY => m_rearWheelColliderBaseLocalY;
        public IReadOnlyList<Vector3> RearWheelVisualBaseLocalPosition => m_rearWheelVisualBaseLocalPosition;
        public IReadOnlyList<Quaternion> RearWheelVisualBaseLocalRotation => m_rearWheelVisualBaseLocalRotation;

        private void Reset()
        {
            m_pitchDriveMultiplierCurve = new AnimationCurve(
                new Keyframe(-45f, 1f),
                new Keyframe(0f, 1f),
                new Keyframe(30f, 0.65f),
                new Keyframe(50f, 0.25f),
                new Keyframe(75f, 0f));
        }

        private void Awake()
        {
            CacheWheelVisualBaselines();
        }

        /// <summary>
        /// 在车辆 GameObject 首次创建时记录预制体对齐好的车轮视觉基准，后续仅按基准 + 碰撞体偏移计算。
        /// </summary>
        private void CacheWheelVisualBaselines()
        {
            if (m_wheelVisualBaselinesCached || !hasBikeObjects)
                return;

            if (FrameFork != null)
                m_frameForkBaseLocalRotation = FrameFork.localRotation;
            if (FrameForkSuspension != null)
                m_frontForkSuspensionBaseLocalPos = FrameForkSuspension.localPosition;

            m_frontWheelColliderBaseLocalY.Clear();
            m_frontWheelVisualBaseLocalRotation.Clear();
            m_rearWheelColliderBaseLocalY.Clear();
            m_rearWheelVisualBaseLocalPosition.Clear();
            m_rearWheelVisualBaseLocalRotation.Clear();

            CacheFrontWheelVisualBaselines();
            CacheRearWheelVisualBaselines();
            m_wheelVisualBaselinesCached = true;
        }

        private void CacheFrontWheelVisualBaselines()
        {
            Transform fork = FrameFork;
            if (fork == null)
                return;

            List<WheelCollider> colliders = frontWheelColliders;
            List<GameObject> visuals = frontWheelVisual;
            if (colliders == null || visuals == null)
                return;

            int count = Mathf.Min(colliders.Count, visuals.Count);
            if (count <= 0)
                return;

            Quaternion savedForkRotation = fork.localRotation;
            fork.localRotation = m_frameForkBaseLocalRotation;

            for (int i = 0; i < count; i++)
            {
                WheelCollider col = colliders[i];
                GameObject visual = visuals[i];

                if (visual != null)
                    m_frontWheelVisualBaseLocalRotation.Add(visual.transform.localRotation);
                else
                    m_frontWheelVisualBaseLocalRotation.Add(Quaternion.identity);

                if (col != null)
                {
                    col.GetWorldPose(out Vector3 colliderWorldPos, out _);
                    m_frontWheelColliderBaseLocalY.Add(fork.InverseTransformPoint(colliderWorldPos).y);
                }
                else
                {
                    m_frontWheelColliderBaseLocalY.Add(0f);
                }
            }

            fork.localRotation = savedForkRotation;
        }

        private void CacheRearWheelVisualBaselines()
        {
            List<WheelCollider> colliders = rearWheelColliders;
            List<GameObject> visuals = rearWheelVisual;
            if (colliders == null || visuals == null)
                return;

            int count = Mathf.Min(colliders.Count, visuals.Count);
            if (count <= 0)
                return;

            for (int i = 0; i < count; i++)
            {
                WheelCollider col = colliders[i];
                GameObject visual = visuals[i];
                Transform visualTransform = visual != null ? visual.transform : null;
                Transform visualParent = visualTransform != null ? visualTransform.parent : null;

                if (visualTransform != null)
                {
                    m_rearWheelVisualBaseLocalPosition.Add(visualTransform.localPosition);
                    m_rearWheelVisualBaseLocalRotation.Add(visualTransform.localRotation);
                }
                else
                {
                    m_rearWheelVisualBaseLocalPosition.Add(Vector3.zero);
                    m_rearWheelVisualBaseLocalRotation.Add(Quaternion.identity);
                }

                if (col != null && visualParent != null)
                {
                    col.GetWorldPose(out Vector3 colliderWorldPos, out _);
                    m_rearWheelColliderBaseLocalY.Add(visualParent.InverseTransformPoint(colliderWorldPos).y);
                }
                else
                {
                    m_rearWheelColliderBaseLocalY.Add(0f);
                }
            }
        }

        #endregion

        #region 初始化

        public void InitBikeData()
        {
            Log.Info("InitBikeData");
            m_rb = GetComponent<Rigidbody>();
            m_bikeCollider = GetComponent<Collider>();
            m_bikeStuntAnimation = GetComponentInChildren<Animation>();

            if (!m_wheelVisualBaselinesCached)
                CacheWheelVisualBaselines();

            ValidateConfig();
        }


        public bool ValidateConfig()
        {
            if (m_rb == null)
            {
                Debug.LogError("请为车辆添加Rigidbody");
                return false;
            }
            if (m_bikeCollider == null)
            {
                Debug.LogError("请为车辆添加碰撞体");
                return false;
            }

            if (m_bikeObjects == null)
            {
                Debug.LogError("请为车辆添加BikeObjects");
                return false;
            }
            if (m_bikeObjects.前轮碰撞体 == null || m_bikeObjects.前轮碰撞体.Count == 0)
            {
                Debug.LogError("请为车辆添加前轮碰撞体");
                return false;
            }
            if (m_bikeObjects.后轮碰撞体 == null || m_bikeObjects.后轮碰撞体.Count == 0)
            {
                Debug.LogError("请为车辆添加后轮碰撞体");
                return false;
            }
            if (m_bikeObjects.前轮视觉对象 == null || m_bikeObjects.前轮视觉对象.Count == 0)
            {
                Debug.LogError("请为车辆添加前轮视觉对象");
                return false;
            }
            if (m_bikeObjects.前叉悬挂 == null)
            {
                Debug.LogError("请为车辆添加前叉悬挂对象");
                return false;
            }
            if (m_bikeObjects.后轮视觉对象 == null || m_bikeObjects.后轮视觉对象.Count == 0)
            {
                Debug.LogError("请为车辆添加后轮视觉对象");
            }

            WarnIfMissingRidingIkTarget("左把手", m_bikeObjects.左把手);
            WarnIfMissingRidingIkTarget("右把手", m_bikeObjects.右把手);
            WarnIfMissingRidingIkTarget("左脚踏板", m_bikeObjects.左脚踏板);
            WarnIfMissingRidingIkTarget("右脚踏板", m_bikeObjects.右脚踏板);
            WarnIfMissingRidingIkTarget("车座 IK 目标", m_bikeObjects.车座目标点);
            WarnIfMissingRidingIkTarget("胸部 IK 目标", m_bikeObjects.胸部IK目标);

            return true;
        }

        private void WarnIfMissingRidingIkTarget(string label, GameObject target)
        {
            if (target == null)
            {
                Debug.LogWarning($"[{name}] 未配置 {label}，骑手上车后对应 IK 无法对齐。", this);
            }
        }

        #endregion

    }

}

/// <summary>
/// 自行车对象
/// </summary>
[Serializable]
public class BikeObjects
{

    public List<WheelCollider> 前轮碰撞体;

    public List<WheelCollider> 后轮碰撞体;


    public List<GameObject> 前轮视觉对象;

    public List<GameObject> 后轮视觉对象;

    public GameObject 后车轴;

    public GameObject 前叉;

    public GameObject 前叉悬挂;

    public GameObject 车身倾斜根节点;

    public GameObject 视觉摇摆根节点;
    
    public GameObject 左把手;

    public GameObject 右把手;

    public GameObject 动力齿轮;

    public GameObject 左脚踏板;

    public GameObject 右脚踏板;

    public GameObject 车座目标点;

    public GameObject 胸部IK目标;

    public GameObject 兔跳蓄力点;

    public GameObject 兔跳起跳点;

    public GameObject 左膝盖方向提示;

    public GameObject 右膝盖方向提示;

}




