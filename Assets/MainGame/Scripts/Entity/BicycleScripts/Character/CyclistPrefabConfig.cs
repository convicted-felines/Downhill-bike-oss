using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Serialization;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 骑行者预制体配置：IK、生命、布偶与步行刚体参数（由 <see cref="CyclistAction_walk"/> 读取）。
    /// </summary>
    public class CyclistPrefabConfig : MonoBehaviour
    {

        #region 步行刚体（CyclistAction_walk）
        [Header("步行 — 刚体运动")]
        public CyclistMovementSpeed freeSpeed = new CyclistMovementSpeed
        {
            accelBlendTime = 0.12f,
            decelBlendTime = 0.1f,
            animBlendTime = 0.05f,
            rotationSpeed = 16f,
            walkByDefault = false,
            rotateWithCamera = false,
            walkSpeed = 2f,
            runningSpeed = 4f,
            sprintSpeed = 6f,
        };

        [Tooltip("跳跃期间竖直速度（Invector jumpHeight）。")]
        public float jumpHeight = 4f;

        [Tooltip("空中水平移动速度。")]
        public float airSpeed = 5f;

        [Tooltip("空中方向与速度平滑。")]
        public float airSmooth = 6f;

        [Tooltip("非着地时附加重力（Invector extraGravity，通常为负）。")]
        public float extraGravity = -10f;

        [Tooltip("跳跃维持时间。")]
        public float jumpTimer = 0.3f;

        [Tooltip("可行走的最大地面坡度角。")]
        [Range(30f, 80f)]
        public float slopeLimit = 75f;

        [Tooltip("地面检测层；为 Nothing 时使用 DefaultRaycastLayers。")]
        public LayerMask groundLayerMask;

        [Tooltip("判定为着地的最大离地距离。")]
        public float groundMinDistance = 0.25f;

        [Tooltip("SphereCast 向下探测的最大附加距离。")]
        public float groundMaxDistance = 0.5f;

        #endregion
        #region IK参数

        [Header("IK引用")]
        [SerializeField]
        public GameObject globalRigRoot;
        public GameObject hipIK, chestIK, FootIK_Left, FootIK_Right, headIK, HandIK_Left, HandIK_Right;

        public const float HandIkLocalPositionOffsetScale = 0.01f;
        [Header("骑行—手部 IK")]
        [SerializeField]
        [Tooltip("骑行时左手 IK 目标相对左把手局部坐标系的偏移；配置单位为厘米（运行时 ×0.01 转为米），X/Y/Z 沿把手局部右/上/前")]
        private Vector3 m_leftHandIkLocalOffsetFromHandle = Vector3.zero;
        [SerializeField]
        [Tooltip("骑行时右手 IK 目标相对右把手局部坐标系的偏移；配置单位为厘米（运行时 ×0.01 转为米），X/Y/Z 沿把手局部右/上/前")]
        private Vector3 m_rightHandIkLocalOffsetFromHandle = Vector3.zero;
        [SerializeField]
        [Tooltip("骑行时左手 IK 目标相对左把手的额外局部欧拉角偏移（度）；最终旋转 = 把手旋转 × 本偏移")]
        private Vector3 m_leftHandIkLocalRotationOffsetFromHandle = Vector3.zero;
        [SerializeField]
        [Tooltip("骑行时右手 IK 目标相对右把手的额外局部欧拉角偏移（度）；最终旋转 = 把手旋转 × 本偏移")]
        private Vector3 m_rightHandIkLocalRotationOffsetFromHandle = Vector3.zero;

        [Header("骑行 — 脚踏 IK")]
        [SerializeField]
        [Tooltip("骑行时左脚 IK 目标相对左脚踏板局部坐标系的偏移（米）；X/Y/Z 沿踏板局部右/上/前，仅受踏板旋转影响，不受踏板缩放影响")]
        private Vector3 m_leftFootIkLocalOffsetFromPedal = new Vector3(0f, 0.08f, 0f);
        [SerializeField]
        [Tooltip("骑行时右脚 IK 目标相对右脚踏板局部坐标系的偏移（米）；X/Y/Z 沿踏板局部右/上/前，仅受踏板旋转影响，不受踏板缩放影响")]
        private Vector3 m_rightFootIkLocalOffsetFromPedal = new Vector3(0f, 0.08f, 0f);
        #endregion

        #region 生命值

        [Header("生命值")]
        [SerializeField]
        public int MaxHealth = 3;
        [SerializeField]
        public int CurrentHealth = 3;


        #endregion

        [Header("角色布偶参数")]
        [SerializeField]
        private bool m_ragDoolDetachLimbs = false;
        [SerializeField]
        private GameObject m_ragBoneRoot;
        [SerializeField]
        private GameObject m_ragDollCameraFollowTarget;
        [Tooltip("摔落状态倒计时（秒），结束后触发起身并切回行走。")]
        [SerializeField]
        private float m_fallRecoverDelay = 3f;
        [Tooltip("骑行时车速超过该值（m/s），骨骼 Trigger 碰到实体障碍会布偶摔落。")]
        [SerializeField]
        private float m_highSpeedBodyFallSpeedThreshold = 20f;

        [Header("饰品挂接点")]
        [Tooltip("帽子饰品父节点；留空则挂到角色根节点。")]
        [SerializeField]
        private GameObject m_hatAttachPoint;
        [Tooltip("上衣/衣服饰品父节点；留空则挂到角色根节点。")]
        [SerializeField]
        private GameObject m_clothesAttachPoint;
        [Tooltip("裤子饰品父节点；留空则挂到角色根节点。")]
        [SerializeField]
        private GameObject m_pantsAttachPoint;
        [Tooltip("鞋子饰品父节点；留空则挂到角色根节点。")]
        [SerializeField]
        private GameObject m_shoesAttachPoint;

        [Header("掉落物挂接")]
        [Tooltip("步行拾取掉落物后的父节点（如手部挂点）。")]
        [SerializeField]
        private GameObject m_dropItemAttachPoint;

        #region 公共访问器

        [HideInInspector]
        public Rig globalRig;
        [HideInInspector]
        public TwoBoneIKConstraint footIK_LeftConstraint, footIK_RightConstraint, footIK_Idle_LeftConstraint, chestIKConstraint, handIK_LeftConstraint, handIK_RightConstraint;
        [HideInInspector]
        public MultiParentConstraint hipIKConstraint;
        [HideInInspector]
        public ChainIKConstraint chestIKChainIKConstraint;
        [HideInInspector]
        public MultiAimConstraint headIKConstraint;
        [HideInInspector]
        public bool ragDoolDetachLimbs => m_ragDoolDetachLimbs;
        [HideInInspector]
        public GameObject ragBoneRoot => m_ragBoneRoot;
        [HideInInspector]
        public GameObject ragDollCameraFollowTarget=> m_ragDollCameraFollowTarget;
        public float FallRecoverDelay => m_fallRecoverDelay;
        public float HighSpeedBodyFallSpeedThreshold => m_highSpeedBodyFallSpeedThreshold;

        /// <summary>
        /// 按饰品类型返回挂接点 Transform；未配置时返回 null，表示挂到 owner 根节点。
        /// </summary>
        public Transform GetAccessoryAttachTransform(AccessoryType accessoryType)
        {
            GameObject attachPoint = GetAccessoryAttachPoint(accessoryType);
            return attachPoint != null ? attachPoint.transform : null;
        }

        private GameObject GetAccessoryAttachPoint(AccessoryType accessoryType)
        {
            switch (accessoryType)
            {
                case AccessoryType.Hat:
                    return m_hatAttachPoint;
                case AccessoryType.Clothes:
                    return m_clothesAttachPoint;
                case AccessoryType.Pants:
                    return m_pantsAttachPoint;
                case AccessoryType.Shoes:
                    return m_shoesAttachPoint;
                default:
                    return null;
            }
        }

        [HideInInspector]
        public Vector3 leftHandIkLocalOffsetFromHandle => m_leftHandIkLocalOffsetFromHandle * HandIkLocalPositionOffsetScale;
        [HideInInspector]
        public Vector3 rightHandIkLocalOffsetFromHandle => m_rightHandIkLocalOffsetFromHandle * HandIkLocalPositionOffsetScale;
        [HideInInspector]
        public Vector3 leftHandIkLocalRotationOffsetFromHandle => m_leftHandIkLocalRotationOffsetFromHandle;
        [HideInInspector]
        public Vector3 rightHandIkLocalRotationOffsetFromHandle => m_rightHandIkLocalRotationOffsetFromHandle;
        [HideInInspector]
        public Vector3 leftFootIkLocalOffsetFromPedal => m_leftFootIkLocalOffsetFromPedal;
        [HideInInspector]
        public Vector3 rightFootIkLocalOffsetFromPedal => m_rightFootIkLocalOffsetFromPedal;

        public Transform DropItemAttachTransform => m_dropItemAttachPoint != null ? m_dropItemAttachPoint.transform : null;

        #endregion

        public void Initialize()
        {
            if (globalRigRoot != null)
                globalRig = globalRigRoot.GetComponent<Rig>();
            if (FootIK_Left != null)
                footIK_LeftConstraint = FootIK_Left.GetComponent<TwoBoneIKConstraint>();

            if (FootIK_Right != null)
                footIK_RightConstraint = FootIK_Right.GetComponent<TwoBoneIKConstraint>();

            if (chestIK != null)
                chestIKConstraint = chestIK.GetComponent<TwoBoneIKConstraint>();

            if (HandIK_Left != null)
                handIK_LeftConstraint = HandIK_Left.GetComponent<TwoBoneIKConstraint>();

            if (HandIK_Right != null)
                handIK_RightConstraint = HandIK_Right.GetComponent<TwoBoneIKConstraint>();

            if (hipIK != null)
                hipIKConstraint = hipIK.GetComponent<MultiParentConstraint>();

            if (chestIK != null)
                chestIKChainIKConstraint = chestIK.GetComponent<ChainIKConstraint>();

            if (headIK != null)
                headIKConstraint = headIK.GetComponent<MultiAimConstraint>();

            ValidateRidingIkReferences();

            freeSpeed.MigrateLegacySmoothing();
        }

        private void ValidateRidingIkReferences()
        {
            ValidateHandIkReference("Left", HandIK_Left, handIK_LeftConstraint);
            ValidateHandIkReference("Right", HandIK_Right, handIK_RightConstraint);
        }

        private void ValidateHandIkReference(string side, GameObject handIkObject, TwoBoneIKConstraint constraint)
        {
            if (handIkObject == null)
            {
                Log.Warning($"[RidingIK] {name}: 未绑定 HandIK_{side}，骑手上车后 {side} 手无法 IK 到车把。");
                return;
            }

            if (constraint == null)
            {
                Log.Warning($"[RidingIK] {name}: HandIK_{side} 缺少 TwoBoneIKConstraint 组件。");
                return;
            }

            var data = constraint.data;
            if (data.root == null || data.mid == null || data.tip == null)
            {
                Log.Warning($"[RidingIK] {name}: HandIK_{side} 的 Root/Mid/Tip 骨骼未配置。");
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            freeSpeed.MigrateLegacySmoothing();
        }
#endif

    }

    [System.Serializable]
    public class CyclistMovementSpeed
    {
        [Tooltip("开始推动摇杆/按键后，约多少秒加速到全速。")]
        [Range(0f, 1f)]
        public float accelBlendTime = 0.12f;

        [Tooltip("松开移动输入后，约多少秒完全静止（位移与速度）。")]
        [Range(0f, 1f)]
        public float decelBlendTime = 0.1f;

        [Tooltip("脚步动画 ManSpeed 混合时间（秒）；0 表示立即切换。")]
        [Range(0f, 0.5f)]
        public float animBlendTime = 0.05f;

        public float rotationSpeed = 16f;
        public bool walkByDefault;
        public bool rotateWithCamera;
        public float walkSpeed = 2f;
        public float runningSpeed = 4f;
        public float sprintSpeed = 6f;

        /// <summary>
        /// 将约 <paramref name="blendTimeSeconds"/> 秒内的平滑进度换算为 Lerp 系数。
        /// </summary>
        public static float BlendTimeToLerpFactor(float blendTimeSeconds, float deltaTime)
        {
            if (blendTimeSeconds <= 0.001f)
            {
                return 1f;
            }

            return Mathf.Clamp(2f * deltaTime / blendTimeSeconds, 0f, 1f);
        }

        public float GetMoveBlendFactor(bool hasMoveInput, float deltaTime)
        {
            float blendTime = hasMoveInput ? accelBlendTime : decelBlendTime;
            return BlendTimeToLerpFactor(blendTime, deltaTime);
        }

        /// <summary>
        /// 将旧预制体里 1–20 的 movementSmooth 自动换算为秒级减速时间。
        /// </summary>
        public void MigrateLegacySmoothing()
        {
            if (decelBlendTime > 1f)
            {
                decelBlendTime = Mathf.Clamp(2f / decelBlendTime, 0.02f, 1f);
            }
        }
    }
}