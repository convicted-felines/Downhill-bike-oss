using System;
using DG.Tweening;
using Invector;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 第三人称镜头，逻辑与 Invector <see cref="vThirdPersonCamera"/> 一致；
    /// 骑行时轨道水平角随车体 yaw 转动，仰角随车体俯仰变化（带阻尼，减轻颠簸抖动）。
    /// </summary>
    public class BicycleCamera : Entity
    {
        [SerializeField]
        private BicycleCameraData m_CameraData;

        public Camera bicCamera = null;
        private AudioListener m_AudioListener;
        [SerializeField]
        private Transform m_FollowTarget;

        [Header("Invector 镜头（与 LITE 模板默认值一致）")]
        [SerializeField]
        private float m_WalkDefaultDistance = 4f;
        [SerializeField]
        private float m_WalkTargetPivotOffset = 0f;
        [SerializeField]
        private float m_WalkHeight = 1f;
        [SerializeField]
        private float m_SmoothFollow = 10f;
        [SerializeField]
        private float m_SmoothCameraRotation = 12f;

        [Header("布偶恢复")]
        [Tooltip("摔落起身或脱离布偶跟随后，位置/旋转缓动的持续时间（秒）；0 表示仅保留切换时不重置镜头。")]
        [SerializeField]
        private float m_RagdollRecoveryBlendDuration = 1.5f;
        [Tooltip("恢复缓动开始时相对正常 smooth 的倍率（越小越柔和）。")]
        [Range(0.05f, 1f)]
        [SerializeField]
        private float m_RagdollRecoverySmoothFactor = 0.35f;
        [Tooltip("摔落进入布偶后，遮挡检测允许靠近的最小距离 = 布偶目标距离 × 该系数。")]
        [Range(0.5f, 1f)]
        [SerializeField]
        private float m_RagdollOcclusionMinDistanceFactor = 0.75f;

        [SerializeField]
        private float m_RightOffset = 0f;
        [SerializeField]
        private float m_XMouseSensitivity = 3f;
        [SerializeField]
        private float m_YMouseSensitivity = 3f;
        [SerializeField]
        private float m_YMinLimit = -40f;
        [SerializeField]
        private float m_YMaxLimit = 80f;

        [Header("骑行")]
        [SerializeField]
        private float m_RideTargetPivotOffset = 0f;
        [SerializeField]
        private float m_RideHeight = 0.8f;
        [SerializeField]
        private float m_DefaultDistance = 5.8f;
        [Tooltip("骑行时镜头随车体俯仰的平滑时间（秒）；越大阻尼越强，可减轻崎岖路面抖动。")]
        [SerializeField]
        private float m_RidePitchFollowSmoothTime = 0.85f;

        [Header("速度感（骑行）")]
        [SerializeField]
        [Tooltip("按车速调整 FOV / 距离 / 高度 / 前视；关闭则保持原固定机位。")]
        private bool m_EnableSpeedFeel = true;
        [SerializeField]
        [Tooltip("速度感曲线横轴=1 时对应的车速（米/秒）。约 35≈126km/h，便于下坡超 maxSpeed 时仍有余量。")]
        private float m_SpeedFeelReferenceSpeed = 35f;
        [SerializeField]
        [Tooltip("横轴：速度/参考速度（0~1）；纵轴：FOV 额外增量（度）。")]
        private AnimationCurve m_SpeedFovBoostCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.35f, 1.5f),
            new Keyframe(0.7f, 7f),
            new Keyframe(1f, 12f));
        [SerializeField]
        [Tooltip("横轴：速度归一；纵轴：相对默认距离的额外拉远（米）。")]
        private AnimationCurve m_SpeedDistanceBoostCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.5f, 0.4f),
            new Keyframe(1f, 1.2f));
        [SerializeField]
        [Tooltip("横轴：速度归一；纵轴：枢轴高度偏移（米），负值更贴地。")]
        private AnimationCurve m_SpeedHeightOffsetCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.6f, -0.08f),
            new Keyframe(1f, -0.25f));
        [SerializeField]
        [Tooltip("横轴：速度归一；纵轴：沿车头方向的前视偏移（米）。")]
        private AnimationCurve m_SpeedLookAheadCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.4f, 0.3f),
            new Keyframe(1f, 1.8f));
        [SerializeField]
        [Tooltip("速度感各参数平滑时间（秒）。")]
        private float m_SpeedFeelSmoothTime = 0.22f;
        [SerializeField]
        [Tooltip("非骑行时 FOV 回到基准的平滑时间（秒）。")]
        private float m_FovRestoreSmoothTime = 0.35f;
        [SerializeField]
        [Tooltip("加速时额外 FOV 冲击（短促变宽，强化加速感）。")]
        private bool m_EnableAccelFovKick = true;
        [SerializeField]
        [Tooltip("每 (m/s²) 正向加速度贡献的 FOV 增量（度）。")]
        private float m_AccelFovKickPerMs2 = 0.35f;
        [SerializeField]
        [Tooltip("加速 FOV 冲击上限（度）。")]
        private float m_AccelFovKickMax = 5f;
        [SerializeField]
        [Tooltip("加速 FOV 冲击每秒衰减量（度/秒）。")]
        private float m_AccelFovKickDecay = 10f;

        [Tooltip("遮挡射线检测的层；Character / NoCollideCharacter / Bike 层始终会被排除。")]
        [SerializeField]
        private LayerMask m_CullingLayerMask;

        [Header("角色近距隐藏")]
        [Tooltip("摄像机与角色距离小于该值时在视野中隐藏角色；设为 0 则关闭。")]
        [SerializeField]
        private float m_CharacterHideDistance = 2f;
        [Tooltip("已隐藏后，距离大于该值才重新显示（应不小于 characterHideDistance）。")]
        [SerializeField]
        private float m_CharacterShowDistance = 2.3f;

        [Header("遮挡")]
        [Tooltip("从枢轴沿镜头臂方向 SphereCast 的半径。")]
        [SerializeField]
        private float m_OcclusionSphereRadius = 0.3f;
        [Tooltip("仰角越大附加的 SphereCast 半径，减轻仰视时近裁剪面擦地。")]
        [SerializeField]
        private float m_OcclusionUpLookRadiusBonus = 0.35f;
        [Tooltip("被遮挡时拉近镜头的平滑时间（秒）。")]
        [SerializeField]
        private float m_OcclusionPullInSmoothTime = 0.06f;
        [Tooltip("遮挡消失后恢复距离的平滑时间（秒）。")]
        [SerializeField]
        private float m_OcclusionReleaseSmoothTime = 0.35f;

        private Transform m_TargetLookAt;

        private float m_MouseX;
        private float m_MouseY;
        private float m_Distance;
        private float m_DistanceVelocity;
        private float m_BlendedPivotOffset;
        private float m_BlendedHeight;

        private bool m_HasLastSubjectYaw;
        private float m_LastSubjectYaw;
        private bool m_HasLastSubjectPitch;
        private float m_LastSubjectPitch;
        private float m_SmoothedSubjectPitch;
        private float m_SmoothedSubjectPitchVelocity;
        private FollowMode m_LastFollowMode;
        private float m_RagdollRecoveryBlendRemaining;
        private float m_RagdollModeDistanceTarget;
        private float m_RagdollRecoveryStartDistance;
        private float m_FollowPivotTransitionDuration;
        private float m_FollowPivotTransitionRemaining;
        private Vector3 m_FollowPivotTransitionStartWorld;
        /// <summary>切换跟随 Transform 时抵消枢轴世界坐标突变，再逐帧衰减回 0。</summary>
        private Vector3 m_FollowPivotCompensation;

        private Transform m_CharacterHideRoot;
        private RendererState[] m_CharacterRendererStates;
        private bool m_CharacterRenderersHiddenByCamera;
        private Canvas m_BoundWorldUiCanvas;

        private float m_BaseFov = 60f;
        private bool m_HasBaseFov;
        private float m_SmoothedLookAhead;
        private float m_LookAheadVelocity;
        private float m_SmoothedHeightOffset;
        private float m_HeightOffsetVelocity;
        private float m_SmoothedDistanceBoost;
        private float m_DistanceBoostVelocity;
        private float m_SmoothedFovBoost;
        private float m_FovBoostVelocity;
        private float m_AccelFovKick;
        private float m_LastBikeSpeed = -1f;

        private bool m_CinematicActive;
        private Vector3 m_CinematicReturnPosition;
        private Quaternion m_CinematicReturnRotation;
        private Sequence m_CinematicSequence;

        private struct RendererState
        {
            public Renderer Renderer;
            public bool OriginalEnabled;
        }

        private const float CamDirForward = -1f;
        private const float ClipPlaneMargin = 0f;
        private const float OcclusionRayPadding = 0.2f;
        private const float CullingMinDist = 0.1f;
        private const float UpLookPitchThreshold = 15f;
        private const float XMinLimit = -360f;
        private const float XMaxLimit = 360f;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_CameraData = userData as BicycleCameraData;
            if (m_CameraData == null)
            {
                Log.Error("BicycleCameraData is invalid");
                return;
            }

            bicCamera = GetComponent<Camera>();
            GameEntry.Control.bicycleCamera = this;
            CaptureBaseFov();
            ResetSpeedFeelState();
            BindWorldUiEventCamera();
            EnsureGameplayAudioListener();

            if (m_CameraData.target != null)
            {
                SetFollowCyclist(m_CameraData.target);
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            StopCinematicImmediate(restoreFollow: false);
            ReleaseGameplayAudioListener();
            RestoreBaseFovImmediate();
            ResetSpeedFeelState();
            m_CameraData = null;
            m_DistanceVelocity = 0f;
            ClearWorldUiEventCamera();
            RestoreCharacterRenderersIfHidden();
            DestroyTargetLookAt();
            if (GameEntry.Control != null && GameEntry.Control.bicycleCamera == this)
            {
                GameEntry.Control.bicycleCamera = null;
            }

            base.OnHide(isShutdown, userData);
        }

        /// <summary>
        /// 3D 玩法音效依赖跟随镜头的 AudioListener；UGF 默认 Listener 在 GameFramework 原点，角色远离后会听不到。
        /// </summary>
        private void EnsureGameplayAudioListener()
        {
            m_AudioListener = gameObject.GetOrAddComponent<AudioListener>();
            m_AudioListener.enabled = true;

            // 只关闭框架 Listener，避免误关其它相机；并保证始终至少有一个启用的 Listener。
            if (GameEntry.Sound != null)
            {
                AudioListener frameworkListener = GameEntry.Sound.GetComponent<AudioListener>();
                if (frameworkListener != null && frameworkListener != m_AudioListener)
                {
                    frameworkListener.enabled = false;
                }
            }
        }

        private void ReleaseGameplayAudioListener()
        {
            if (m_AudioListener != null)
            {
                m_AudioListener.enabled = false;
            }

            // 镜头回收后恢复框架 Listener，避免场景无 Listener（无 Listener 时 Play 后 isPlaying 可能立刻为 false）。
            if (GameEntry.Sound != null)
            {
                AudioListener frameworkListener = GameEntry.Sound.GetComponent<AudioListener>();
                if (frameworkListener != null)
                {
                    frameworkListener.enabled = true;
                }
            }
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            if (m_CinematicActive)
            {
                return;
            }

            RotateCamera();
        }

        private void FixedUpdate()
        {
            if (m_CinematicActive || m_FollowTarget == null || m_TargetLookAt == null || bicCamera == null)
            {
                return;
            }

            FollowMode mode = ResolveFollowMode();
            UpdateFollowModeTransition(mode);
            UpdateRagdollRecoveryBlend(mode);
            ApplySubjectYawSync(mode);
            ApplySubjectPitchSync(mode);
            CameraMovement(mode);
            m_LastFollowMode = mode;
        }

        /// <summary>是否处于展示/过场机位（此时不跟随角色、不接受视角输入）。</summary>
        public bool IsCinematicActive => m_CinematicActive;

        /// <summary>
        /// 记录当前机位，并将摄像机缓动到指定世界位姿；期间暂停跟随逻辑。
        /// </summary>
        public void BeginCinematicMoveTo(Vector3 worldPosition, Quaternion worldRotation, float duration, Action onComplete)
        {
            KillCinematicSequence();
            m_CinematicReturnPosition = CachedTransform.position;
            m_CinematicReturnRotation = CachedTransform.rotation;
            m_CinematicActive = true;

            float moveDuration = Mathf.Max(0f, duration);
            if (moveDuration <= 0f)
            {
                CachedTransform.SetPositionAndRotation(worldPosition, worldRotation);
                onComplete?.Invoke();
                return;
            }

            // WebGL：用独立时间轴，避免 timescale/暂停导致 OnComplete 不触发。
            m_CinematicSequence = DOTween.Sequence();
            m_CinematicSequence.SetUpdate(UpdateType.Normal, true);
            m_CinematicSequence.SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            m_CinematicSequence.Append(CachedTransform.DOMove(worldPosition, moveDuration).SetEase(Ease.InOutQuad).SetUpdate(UpdateType.Normal, true));
            m_CinematicSequence.Join(CachedTransform.DORotateQuaternion(worldRotation, moveDuration).SetEase(Ease.InOutQuad).SetUpdate(UpdateType.Normal, true));
            m_CinematicSequence.OnComplete(() =>
            {
                m_CinematicSequence = null;
                onComplete?.Invoke();
            });
        }

        /// <summary>
        /// 将摄像机缓动回 <see cref="BeginCinematicMoveTo"/> 记录的原机位，结束后恢复跟随。
        /// </summary>
        public void BeginCinematicReturn(float duration, Action onComplete)
        {
            if (!m_CinematicActive)
            {
                onComplete?.Invoke();
                return;
            }

            KillCinematicSequence();
            float moveDuration = Mathf.Max(0f, duration);
            if (moveDuration <= 0f)
            {
                CachedTransform.SetPositionAndRotation(m_CinematicReturnPosition, m_CinematicReturnRotation);
                EndCinematicAndResumeFollow();
                onComplete?.Invoke();
                return;
            }

            m_CinematicSequence = DOTween.Sequence();
            m_CinematicSequence.SetUpdate(UpdateType.Normal, true);
            m_CinematicSequence.SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            m_CinematicSequence.Append(
                CachedTransform.DOMove(m_CinematicReturnPosition, moveDuration).SetEase(Ease.InOutQuad).SetUpdate(UpdateType.Normal, true));
            m_CinematicSequence.Join(
                CachedTransform.DORotateQuaternion(m_CinematicReturnRotation, moveDuration).SetEase(Ease.InOutQuad).SetUpdate(UpdateType.Normal, true));
            m_CinematicSequence.OnComplete(() =>
            {
                m_CinematicSequence = null;
                EndCinematicAndResumeFollow();
                onComplete?.Invoke();
            });
        }

        /// <summary>立即结束展示机位；可选是否恢复跟随。</summary>
        public void StopCinematicImmediate(bool restoreFollow = true)
        {
            KillCinematicSequence();
            if (!m_CinematicActive)
            {
                return;
            }

            if (restoreFollow)
            {
                CachedTransform.SetPositionAndRotation(m_CinematicReturnPosition, m_CinematicReturnRotation);
                EndCinematicAndResumeFollow();
            }
            else
            {
                m_CinematicActive = false;
            }
        }

        private void EndCinematicAndResumeFollow()
        {
            m_CinematicActive = false;
            if (m_FollowTarget != null)
            {
                // 不重置轨道角，从当前世界位姿平滑接回跟随。
                SetFollowCyclist(m_FollowTarget, snapCameraState: false);
            }
        }

        private void KillCinematicSequence()
        {
            if (m_CinematicSequence == null)
            {
                return;
            }

            // complete:false — 避免 Kill 时误触发 OnComplete 造成展示状态机重入。
            m_CinematicSequence.Kill(complete: false);
            m_CinematicSequence = null;
        }

        /// <param name="snapCameraState">
        /// 为 false 时保留当前轨道角、距离与高度（布偶与角色间切换、摔落起身时使用，避免镜头突变）。
        /// </param>
        public void SetFollowCyclist(Transform followTarget, bool snapCameraState = true)
        {
            if (followTarget == null)
            {
                Log.Error("Follow target is invalid");
                return;
            }

            if (m_CinematicActive)
            {
                // 展示过场进行中禁止 Kill tween，否则 OnComplete 丢失 → 线缆/回位永不执行。
                if (!CableTransferTowerShowcaseUtility.IsPlaying)
                {
                    // 重绑跟随时若过场标志残留，先清掉，否则 FixedUpdate 仍会跳过跟随。
                    KillCinematicSequence();
                    m_CinematicActive = false;
                }
            }

            RestoreCharacterRenderersIfHidden();
            InvalidateCharacterHideCache();

            Transform previousTarget = m_FollowTarget;
            if (!snapCameraState && previousTarget != null && previousTarget != followTarget)
            {
                Vector3 oldPivot = GetFollowPivotWorld(previousTarget);
                m_FollowTarget = followTarget;
                m_FollowPivotCompensation += oldPivot - GetFollowPivotWorld(followTarget);

                bool wasFollowingRagdoll = previousTarget.GetComponentInParent<RagdollEntity>() != null;
                bool willFollowRagdoll = followTarget.GetComponentInParent<RagdollEntity>() != null;
                if (wasFollowingRagdoll && !willFollowRagdoll && m_FollowPivotTransitionRemaining <= 0f)
                {
                    BeginRagdollRecoveryBlend();
                }
            }
            else
            {
                m_FollowTarget = followTarget;
                if (snapCameraState)
                {
                    m_FollowPivotCompensation = Vector3.zero;
                }
            }

            EnsureTargetLookAt();
            if (snapCameraState)
            {
                InitInvectorStateFromTarget(followTarget);
            }
        }

        /// <summary>
        /// 将跟随目标切到 <paramref name="followTarget"/>，并在指定时长内把观察枢轴从当前位置缓动到新目标。
        /// 用于摔落起身姿势混合阶段（跟随角色根节点，时长与布偶姿势缓动一致）。
        /// </summary>
        public void BeginFollowPivotTransition(Transform followTarget, float duration)
        {
            if (followTarget == null)
            {
                Log.Error("Follow target is invalid");
                return;
            }

            if (m_FollowTarget == null)
            {
                SetFollowCyclist(followTarget, snapCameraState: true);
                return;
            }

            RestoreCharacterRenderersIfHidden();
            InvalidateCharacterHideCache();

            m_FollowPivotTransitionStartWorld = GetFollowPivotWorld(m_FollowTarget) + m_FollowPivotCompensation;
            m_FollowTarget = followTarget;
            m_FollowPivotCompensation = Vector3.zero;
            m_FollowPivotTransitionDuration = Mathf.Max(duration, 0f);
            m_FollowPivotTransitionRemaining = m_FollowPivotTransitionDuration;
            m_RagdollRecoveryBlendRemaining = 0f;

            EnsureTargetLookAt();
        }

        private void ClearFollowPivotTransition()
        {
            m_FollowPivotTransitionDuration = 0f;
            m_FollowPivotTransitionRemaining = 0f;
            m_FollowPivotTransitionStartWorld = Vector3.zero;
        }

        /// <summary>移除跟随目标（如关内打开商店预览时），避免对象池复用后镜头仍跟随展示模型。</summary>
        public void ClearFollowCyclist()
        {
            // 商店回收角色前必须先结束过场，否则 m_CinematicActive 卡住会导致重绑后仍不跟随。
            if (m_CinematicActive)
            {
                StopCinematicImmediate(restoreFollow: false);
            }

            RestoreCharacterRenderersIfHidden();
            InvalidateCharacterHideCache();
            m_FollowTarget = null;
            m_FollowPivotCompensation = Vector3.zero;
            ClearFollowPivotTransition();
            m_HasLastSubjectYaw = false;
            ResetSubjectPitchSyncState();
            m_RagdollRecoveryBlendRemaining = 0f;
            DestroyTargetLookAt();
        }

        public Transform followTarget => m_FollowTarget;

        /// <summary> 步行移动方向参考（与 Invector 使用 cameraMain.transform 一致）。 </summary>
        public bool TryGetMoveReferenceTransform(out Transform reference)
        {
            if (bicCamera != null)
            {
                reference = bicCamera.transform;
                return true;
            }

            reference = null;
            return false;
        }

        private enum FollowMode
        {
            Walk,
            Riding,
            Ragdoll,
        }

        private FollowMode ResolveFollowMode()
        {
            if (m_FollowTarget.GetComponentInParent<RagdollEntity>() != null)
            {
                return FollowMode.Ragdoll;
            }

            CyclistEntity cyclist = m_FollowTarget.GetComponent<CyclistEntity>();
            if (cyclist != null && cyclist.cyclistState == CyclistState.骑行)
            {
                BikeController bike = GetBikeFromFollowTarget(m_FollowTarget);
                if (bike != null && bike.IsRiding)
                {
                    return FollowMode.Riding;
                }
            }

            return FollowMode.Walk;
        }

        /// <summary> 骑行时车体 yaw 变化同步到轨道水平角（镜头随角色/车转向）。 </summary>
        private void ApplySubjectYawSync(FollowMode mode)
        {
            if (mode != FollowMode.Riding)
            {
                m_HasLastSubjectYaw = false;
                return;
            }

            Transform yawSource = GetRidingOrientationSource();
            if (yawSource == null)
            {
                m_HasLastSubjectYaw = false;
                return;
            }

            float yaw = yawSource.eulerAngles.y;
            if (m_HasLastSubjectYaw)
            {
                m_MouseX += Mathf.DeltaAngle(m_LastSubjectYaw, yaw);
            }

            m_LastSubjectYaw = yaw;
            m_HasLastSubjectYaw = true;
        }

        /// <summary>
        /// 骑行时车体俯仰变化同步到轨道仰角；经 SmoothDampAngle 滤波后再增量写入，减轻颠簸抖动。
        /// </summary>
        private void ApplySubjectPitchSync(FollowMode mode)
        {
            if (mode != FollowMode.Riding)
            {
                ResetSubjectPitchSyncState();
                return;
            }

            Transform pitchSource = GetRidingOrientationSource();
            if (pitchSource == null)
            {
                ResetSubjectPitchSyncState();
                return;
            }

            float pitch = GetBikePitchElevationDegrees(pitchSource);
            if (!m_HasLastSubjectPitch)
            {
                m_SmoothedSubjectPitch = pitch;
                m_LastSubjectPitch = pitch;
                m_SmoothedSubjectPitchVelocity = 0f;
                m_HasLastSubjectPitch = true;
                return;
            }

            float smoothTime = Mathf.Max(m_RidePitchFollowSmoothTime, 0.01f);
            m_SmoothedSubjectPitch = Mathf.SmoothDampAngle(
                m_SmoothedSubjectPitch,
                pitch,
                ref m_SmoothedSubjectPitchVelocity,
                smoothTime);
            // 轨道 m_MouseY 减小为仰视；与车体仰角反向写入，使镜头随车身同向俯仰。
            m_MouseY -= Mathf.DeltaAngle(m_LastSubjectPitch, m_SmoothedSubjectPitch);
            m_LastSubjectPitch = m_SmoothedSubjectPitch;
            m_MouseY = vExtensions.ClampAngle(m_MouseY, m_YMinLimit, m_YMaxLimit);
        }

        private void ResetSubjectPitchSyncState()
        {
            m_HasLastSubjectPitch = false;
            m_SmoothedSubjectPitchVelocity = 0f;
        }

        private Transform GetRidingOrientationSource()
        {
            BikeController bike = GetBikeFromFollowTarget(m_FollowTarget);
            return bike != null ? bike.CachedTransform : m_FollowTarget;
        }

        /// <summary> 车身仰角（度）：相对水平面，车头抬高为正。 </summary>
        private static float GetBikePitchElevationDegrees(Transform bikeTransform)
        {
            return -Mathf.DeltaAngle(0f, bikeTransform.eulerAngles.x);
        }

        /// <summary> 对应 Invector <c>vThirdPersonCamera.RotateCamera</c>。 </summary>
        private void RotateCamera()
        {
            if (m_FollowTarget == null)
            {
                return;
            }

            float x = GameEntry.Control.GetInputAxis("Horizontal_Right");
            float y = GameEntry.Control.GetInputAxis("Vertical_Right");

            m_MouseX += x * m_XMouseSensitivity;
            m_MouseY -= y * m_YMouseSensitivity;

            m_MouseY = vExtensions.ClampAngle(m_MouseY, m_YMinLimit, m_YMaxLimit);
            m_MouseX = vExtensions.ClampAngle(m_MouseX, XMinLimit, XMaxLimit);
        }

        /// <summary> 更新枢轴、轨道角与遮挡约束下的镜头距离，最终写入 Transform。 </summary>
        private void CameraMovement(FollowMode mode)
        {
            SpeedFeelSample speedFeel = UpdateSpeedFeel(mode);

            float defaultDistance = GetDefaultDistanceForMode(mode) + speedFeel.DistanceBoost;
            float recoveryBlendFactor = GetRagdollRecoveryBlendFactor();
            if (m_RagdollRecoveryBlendRemaining > 0f)
            {
                float duration = m_RagdollRecoveryBlendDuration;
                if (duration > 0f)
                {
                    float t = 1f - m_RagdollRecoveryBlendRemaining / duration;
                    float targetDistance = GetDefaultDistanceForMode(mode) + speedFeel.DistanceBoost;
                    defaultDistance = Mathf.Lerp(m_RagdollRecoveryStartDistance, targetDistance, t);
                }
            }

            float blendT = m_SmoothFollow * recoveryBlendFactor * Time.deltaTime;
            float rotationBlendFactor = m_SmoothCameraRotation * recoveryBlendFactor * Time.deltaTime;

            m_BlendedPivotOffset = Mathf.Lerp(m_BlendedPivotOffset, GetTargetPivotOffsetForMode(mode), blendT);
            m_BlendedHeight = Mathf.Lerp(m_BlendedHeight, GetHeightForMode(mode) + speedFeel.HeightOffset, blendT);

            Vector3 targetPos = ResolveFollowPivotWorld();
            Vector3 lookAheadOffset = GetRidingLookAheadOffset(mode, speedFeel.LookAhead);
            Vector3 pivotPos = targetPos + lookAheadOffset + Vector3.up * m_BlendedHeight;
            m_TargetLookAt.position = pivotPos;
            m_TargetLookAt.rotation = Quaternion.Slerp(
                m_TargetLookAt.rotation,
                Quaternion.Euler(m_MouseY, m_MouseX, 0f),
                rotationBlendFactor);

            Vector3 camDir = GetCameraArmDirection(m_RightOffset);
            float minDistance = GetOcclusionMinDistance(mode, defaultDistance);
            float desiredDistance = ResolveOcclusionDistance(
                pivotPos, camDir, defaultDistance, minDistance, GetCullingLayerMask(), mode);

            float smoothTime = desiredDistance < m_Distance - 0.001f
                ? m_OcclusionPullInSmoothTime
                : m_OcclusionReleaseSmoothTime;
            smoothTime = Mathf.Max(smoothTime / Mathf.Max(recoveryBlendFactor, 0.01f), 0.01f);
            m_Distance = Mathf.SmoothDamp(m_Distance, desiredDistance, ref m_DistanceVelocity, smoothTime);

            Vector3 cameraPos = pivotPos + camDir * m_Distance;
            CachedTransform.position = cameraPos;
            CachedTransform.rotation = Quaternion.LookRotation(
                BuildLookPoint(pivotPos, camDir, m_Distance) - cameraPos);
            ApplySpeedFeelFov(speedFeel.FovBoost);
            UpdateCharacterVisibility(mode, targetPos);
        }

        private struct SpeedFeelSample
        {
            public float DistanceBoost;
            public float HeightOffset;
            public float LookAhead;
            public float FovBoost;
        }

        private void CaptureBaseFov()
        {
            if (bicCamera == null)
            {
                return;
            }

            m_BaseFov = bicCamera.fieldOfView;
            m_HasBaseFov = true;
        }

        private void RestoreBaseFovImmediate()
        {
            if (bicCamera != null && m_HasBaseFov)
            {
                bicCamera.fieldOfView = m_BaseFov;
            }
        }

        private void ResetSpeedFeelState()
        {
            m_SmoothedLookAhead = 0f;
            m_LookAheadVelocity = 0f;
            m_SmoothedHeightOffset = 0f;
            m_HeightOffsetVelocity = 0f;
            m_SmoothedDistanceBoost = 0f;
            m_DistanceBoostVelocity = 0f;
            m_SmoothedFovBoost = 0f;
            m_FovBoostVelocity = 0f;
            m_AccelFovKick = 0f;
            m_LastBikeSpeed = -1f;
        }

        /// <summary>
        /// 骑行时按车速平滑采样速度感参数；非骑行时衰减归零。
        /// 参考速度用绝对 m/s，避免下坡超过 maxSpeed 后 speedRatio 顶死在 1。
        /// </summary>
        private SpeedFeelSample UpdateSpeedFeel(FollowMode mode)
        {
            float targetNorm = 0f;
            float rawDistanceBoost = 0f;
            float rawHeightOffset = 0f;
            float rawLookAhead = 0f;
            float rawFovBoost = 0f;
            float currentSpeed = 0f;
            bool riding = mode == FollowMode.Riding && m_EnableSpeedFeel;

            if (riding)
            {
                BikeController bike = GetBikeFromFollowTarget(m_FollowTarget);
                BikeControllerPrefabData prefab = bike != null ? bike._BikeControllerPrefabData : null;
                if (prefab != null)
                {
                    currentSpeed = Mathf.Max(0f, prefab.speed);
                    float reference = Mathf.Max(m_SpeedFeelReferenceSpeed, 0.01f);
                    targetNorm = Mathf.Clamp01(currentSpeed / reference);
                    rawDistanceBoost = EvaluateSpeedCurve(m_SpeedDistanceBoostCurve, targetNorm);
                    rawHeightOffset = EvaluateSpeedCurve(m_SpeedHeightOffsetCurve, targetNorm);
                    rawLookAhead = EvaluateSpeedCurve(m_SpeedLookAheadCurve, targetNorm);
                    rawFovBoost = EvaluateSpeedCurve(m_SpeedFovBoostCurve, targetNorm);
                }
            }

            float smoothTime = Mathf.Max(m_SpeedFeelSmoothTime, 0.01f);
            m_SmoothedDistanceBoost = Mathf.SmoothDamp(
                m_SmoothedDistanceBoost, rawDistanceBoost, ref m_DistanceBoostVelocity, smoothTime);
            m_SmoothedHeightOffset = Mathf.SmoothDamp(
                m_SmoothedHeightOffset, rawHeightOffset, ref m_HeightOffsetVelocity, smoothTime);
            m_SmoothedLookAhead = Mathf.SmoothDamp(
                m_SmoothedLookAhead, rawLookAhead, ref m_LookAheadVelocity, smoothTime);
            m_SmoothedFovBoost = Mathf.SmoothDamp(
                m_SmoothedFovBoost, rawFovBoost, ref m_FovBoostVelocity, smoothTime);

            UpdateAccelFovKick(riding, currentSpeed);

            return new SpeedFeelSample
            {
                DistanceBoost = m_SmoothedDistanceBoost,
                HeightOffset = m_SmoothedHeightOffset,
                LookAhead = m_SmoothedLookAhead,
                FovBoost = m_SmoothedFovBoost + m_AccelFovKick,
            };
        }

        private void UpdateAccelFovKick(bool riding, float currentSpeed)
        {
            if (!m_EnableAccelFovKick || !riding)
            {
                m_AccelFovKick = Mathf.MoveTowards(m_AccelFovKick, 0f, m_AccelFovKickDecay * Time.deltaTime);
                m_LastBikeSpeed = -1f;
                return;
            }

            if (m_LastBikeSpeed >= 0f)
            {
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                float accel = (currentSpeed - m_LastBikeSpeed) / dt;
                if (accel > 0f)
                {
                    m_AccelFovKick = Mathf.Min(
                        m_AccelFovKickMax,
                        m_AccelFovKick + accel * m_AccelFovKickPerMs2 * dt);
                }
            }

            m_LastBikeSpeed = currentSpeed;
            m_AccelFovKick = Mathf.MoveTowards(m_AccelFovKick, 0f, m_AccelFovKickDecay * Time.deltaTime);
        }

        private void ApplySpeedFeelFov(float fovBoost)
        {
            if (bicCamera == null)
            {
                return;
            }

            if (!m_HasBaseFov)
            {
                CaptureBaseFov();
            }

            float targetFov = m_BaseFov + Mathf.Max(0f, fovBoost);
            float restoreSmooth = Mathf.Max(m_FovRestoreSmoothTime, 0.01f);
            // FOV 与速度感共用平滑，非骑行时用稍慢的恢复时间避免突变。
            float t = fovBoost > 0.01f
                ? 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(m_SpeedFeelSmoothTime, 0.01f))
                : 1f - Mathf.Exp(-Time.deltaTime / restoreSmooth);
            bicCamera.fieldOfView = Mathf.Lerp(bicCamera.fieldOfView, targetFov, t);
        }

        private Vector3 GetRidingLookAheadOffset(FollowMode mode, float lookAhead)
        {
            if (mode != FollowMode.Riding || lookAhead <= 0.001f)
            {
                return Vector3.zero;
            }

            Transform source = GetRidingOrientationSource();
            if (source == null)
            {
                return Vector3.zero;
            }

            Vector3 forward = Vector3.ProjectOnPlane(source.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            return forward.normalized * lookAhead;
        }

        private static float EvaluateSpeedCurve(AnimationCurve curve, float speedNorm)
        {
            if (curve == null || curve.length == 0)
            {
                return 0f;
            }

            return curve.Evaluate(Mathf.Clamp01(speedNorm));
        }

        private Vector3 GetCameraArmDirection(float rightOffset)
        {
            Vector3 camDir = (CamDirForward * m_TargetLookAt.forward) + (rightOffset * m_TargetLookAt.right);
            camDir.Normalize();
            return camDir;
        }

        private Vector3 BuildLookPoint(Vector3 pivotPos, Vector3 camDir, float armLength)
        {
            Vector3 lookPoint = pivotPos + m_TargetLookAt.forward * 2f;
            lookPoint += m_TargetLookAt.right * Vector3.Dot(camDir * armLength, m_TargetLookAt.right);
            return lookPoint;
        }

        private float GetUpLookFactor()
        {
            return Mathf.Clamp01((m_MouseY - UpLookPitchThreshold) / Mathf.Max(m_YMaxLimit - UpLookPitchThreshold, 1f));
        }

        /// <summary>
        /// 枢轴→理想机位方向的允许臂长：臂心射线 / 球体扫掠（地面）+ 近裁角点射线（墙体）。
        /// 各探针只收紧距离，最终经 SmoothDamp 一次，避免多层 Lerp 振荡。
        /// </summary>
        private float ResolveOcclusionDistance(
            Vector3 pivotPos,
            Vector3 camDir,
            float defaultDistance,
            float minDistance,
            LayerMask cullingLayer,
            FollowMode mode)
        {
            float allowed = defaultDistance;
            float castDistance = defaultDistance + OcclusionRayPadding;
            float upLookFactor = GetUpLookFactor();
            float sphereRadius = m_OcclusionSphereRadius + upLookFactor * m_OcclusionUpLookRadiusBonus;

            allowed = ReduceAllowedDistance(allowed, pivotPos, camDir, castDistance, 0f, cullingLayer, mode);
            allowed = ReduceAllowedDistance(allowed, pivotPos, camDir, castDistance, sphereRadius, cullingLayer, mode);

            if (upLookFactor > 0f)
            {
                Vector3 loweredPivot = pivotPos - Vector3.up * (upLookFactor * m_OcclusionSphereRadius);
                float loweredRadius = sphereRadius + m_OcclusionSphereRadius * 0.5f;
                allowed = ReduceAllowedDistance(
                    allowed, loweredPivot, camDir, castDistance, loweredRadius, cullingLayer, mode);
            }

            allowed = ReduceAllowedDistanceByNearClipCorners(
                allowed, pivotPos, camDir, defaultDistance, upLookFactor, cullingLayer, mode);

            return Mathf.Clamp(allowed, minDistance, defaultDistance);
        }

        /// <summary> 近裁剪面角点射线防穿墙；仰视时跳过下沿角点，地面由 SphereCast 负责。 </summary>
        private float ReduceAllowedDistanceByNearClipCorners(
            float allowed,
            Vector3 pivotPos,
            Vector3 camDir,
            float defaultDistance,
            float upLookFactor,
            LayerMask cullingLayer,
            FollowMode mode)
        {
            Vector3 probeCamPos = pivotPos + camDir * defaultDistance;
            Quaternion probeRotation = Quaternion.LookRotation(
                BuildLookPoint(pivotPos, camDir, defaultDistance) - probeCamPos);
            ClipPlanePoints corners = bicCamera.NearClipPlanePoints(probeCamPos, probeRotation, ClipPlaneMargin);

            allowed = ReduceAllowedDistanceToPoint(allowed, pivotPos, corners.UpperLeft, cullingLayer, mode);
            allowed = ReduceAllowedDistanceToPoint(allowed, pivotPos, corners.UpperRight, cullingLayer, mode);

            if (upLookFactor <= 0.01f)
            {
                allowed = ReduceAllowedDistanceToPoint(allowed, pivotPos, corners.LowerLeft, cullingLayer, mode);
                allowed = ReduceAllowedDistanceToPoint(allowed, pivotPos, corners.LowerRight, cullingLayer, mode);
            }

            return allowed;
        }

        private float ReduceAllowedDistanceToPoint(
            float allowed,
            Vector3 origin,
            Vector3 target,
            LayerMask cullingLayer,
            FollowMode mode)
        {
            Vector3 offset = target - origin;
            float rayLength = offset.magnitude;
            if (rayLength < 0.001f)
            {
                return allowed;
            }

            return ReduceAllowedDistance(allowed, origin, offset, rayLength, 0f, cullingLayer, mode);
        }

        private float ReduceAllowedDistance(
            float allowed,
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            float sphereRadius,
            LayerMask cullingLayer,
            FollowMode mode)
        {
            if (TryOcclusionHit(origin, direction, maxDistance, sphereRadius, cullingLayer, mode, out float hitDistance))
            {
                return Mathf.Min(allowed, hitDistance);
            }

            return allowed;
        }

        /// <param name="sphereRadius">为 0 时使用 Raycast，否则 SphereCast。</param>
        private bool TryOcclusionHit(
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            float sphereRadius,
            LayerMask cullingLayer,
            FollowMode mode,
            out float hitDistance)
        {
            hitDistance = 0f;
            if (maxDistance <= 0.001f || direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            Vector3 dir = direction.normalized;
            RaycastHit hit;
            bool hasHit = sphereRadius > 0f
                ? Physics.SphereCast(
                    origin,
                    sphereRadius,
                    dir,
                    out hit,
                    maxDistance,
                    cullingLayer,
                    QueryTriggerInteraction.Ignore)
                : Physics.Raycast(
                    origin,
                    dir,
                    out hit,
                    maxDistance,
                    cullingLayer,
                    QueryTriggerInteraction.Ignore);

            if (!hasHit || IsIgnoredOcclusionCollider(hit.collider, mode))
            {
                return false;
            }

            hitDistance = hit.distance - OcclusionRayPadding;
            return true;
        }

        private float GetDefaultDistanceForMode(FollowMode mode)
        {
            switch (mode)
            {
                case FollowMode.Riding:
                    return m_DefaultDistance;
                case FollowMode.Ragdoll:
                    return m_RagdollModeDistanceTarget;
                default:
                    return m_WalkDefaultDistance;
            }
        }

        private float GetTargetPivotOffsetForMode(FollowMode mode)
        {
            switch (mode)
            {
                case FollowMode.Riding:
                    return m_RideTargetPivotOffset;
                case FollowMode.Ragdoll:
                    return m_BlendedPivotOffset;
                default:
                    return m_WalkTargetPivotOffset;
            }
        }

        private float GetHeightForMode(FollowMode mode)
        {
            switch (mode)
            {
                case FollowMode.Riding:
                    return m_RideHeight;
                case FollowMode.Ragdoll:
                    return m_BlendedHeight;
                default:
                    return m_WalkHeight;
            }
        }

        private Vector3 GetFollowPivotWorld(Transform target)
        {
            Vector3 position = target.position;
            return new Vector3(position.x, position.y + m_BlendedPivotOffset, position.z);
        }

        private Vector3 ResolveFollowPivotWorld()
        {
            if (m_FollowTarget == null)
            {
                return Vector3.zero;
            }

            if (m_FollowPivotTransitionRemaining > 0f && m_FollowPivotTransitionDuration > 0f)
            {
                float t = 1f - m_FollowPivotTransitionRemaining / m_FollowPivotTransitionDuration;
                Vector3 endPivot = GetFollowPivotWorld(m_FollowTarget);
                Vector3 blendedPivot = Vector3.Lerp(m_FollowPivotTransitionStartWorld, endPivot, t);
                m_FollowPivotTransitionRemaining -= Time.deltaTime;
                if (m_FollowPivotTransitionRemaining <= 0f)
                {
                    m_FollowPivotTransitionRemaining = 0f;
                }

                return blendedPivot;
            }

            Vector3 targetPos = GetFollowPivotWorld(m_FollowTarget);
            float blendT = m_SmoothFollow * GetRagdollRecoveryBlendFactor() * Time.deltaTime;
            targetPos += m_FollowPivotCompensation;
            m_FollowPivotCompensation = Vector3.Lerp(m_FollowPivotCompensation, Vector3.zero, blendT);
            return targetPos;
        }

        private void UpdateFollowModeTransition(FollowMode mode)
        {
            if (mode == m_LastFollowMode)
            {
                return;
            }

            if (mode == FollowMode.Ragdoll)
            {
                m_RagdollModeDistanceTarget = Mathf.Max(
                    m_Distance,
                    m_WalkDefaultDistance);
            }

        }

        private void UpdateRagdollRecoveryBlend(FollowMode mode)
        {
            if (m_FollowPivotTransitionRemaining > 0f)
            {
                return;
            }

            if (m_LastFollowMode == FollowMode.Ragdoll && mode != FollowMode.Ragdoll)
            {
                BeginRagdollRecoveryBlend();
            }
        }

        private float GetOcclusionMinDistance(FollowMode mode, float defaultDistance)
        {
            if (mode == FollowMode.Ragdoll)
            {
                return Mathf.Max(
                    CullingMinDist,
                    m_RagdollModeDistanceTarget * m_RagdollOcclusionMinDistanceFactor);
            }

            return CullingMinDist;
        }

        private void BeginRagdollRecoveryBlend()
        {
            float duration = m_RagdollRecoveryBlendDuration;
            if (duration <= 0f || m_RagdollRecoveryBlendRemaining > 0f)
            {
                return;
            }

            m_RagdollRecoveryStartDistance = m_Distance;
            m_RagdollRecoveryBlendRemaining = duration;
        }

        private float GetRagdollRecoveryBlendFactor()
        {
            if (m_RagdollRecoveryBlendRemaining <= 0f)
            {
                return 1f;
            }

            float duration = m_RagdollRecoveryBlendDuration;
            if (duration <= 0f)
            {
                m_RagdollRecoveryBlendRemaining = 0f;
                return 1f;
            }

            m_RagdollRecoveryBlendRemaining -= Time.deltaTime;
            if (m_RagdollRecoveryBlendRemaining <= 0f)
            {
                m_RagdollRecoveryBlendRemaining = 0f;
                return 1f;
            }

            float t = m_RagdollRecoveryBlendRemaining / duration;
            return Mathf.Lerp(
                m_RagdollRecoverySmoothFactor,
                1f,
                1f - t);
        }

        private void InitInvectorStateFromTarget(Transform target)
        {
            if (TryGetCyclistEntity(target, out CyclistEntity cyclist))
            {
                SnapCameraBehindCyclist(target, cyclist);
                return;
            }

            m_MouseX = target.eulerAngles.y;
            m_MouseY = target.eulerAngles.x;
            m_RagdollRecoveryBlendRemaining = 0f;
            m_FollowPivotCompensation = Vector3.zero;
            float startDist = m_WalkDefaultDistance;
            m_RagdollModeDistanceTarget = startDist;
            m_Distance = startDist;
            m_DistanceVelocity = 0f;
            m_BlendedPivotOffset = m_WalkTargetPivotOffset;
            m_BlendedHeight = m_WalkHeight;
            m_HasLastSubjectYaw = false;
            ResetSubjectPitchSyncState();

            if (m_TargetLookAt != null)
            {
                m_TargetLookAt.position = target.position;
                m_TargetLookAt.rotation = target.rotation;
            }
        }

        /// <summary>
        /// 进入关卡或首次绑定车手时：轨道角对齐角色/车体朝向，并立即把机位放到背后看向角色（无缓动）。
        /// 布偶与车手间切换应使用 <see cref="SetFollowCyclist(Transform, bool)"/> 且 snapCameraState=false，不会走此方法。
        /// </summary>
        private void SnapCameraBehindCyclist(Transform followTarget, CyclistEntity cyclist)
        {
            m_RagdollRecoveryBlendRemaining = 0f;
            m_FollowPivotCompensation = Vector3.zero;
            m_HasLastSubjectYaw = false;
            ResetSubjectPitchSyncState();
            m_DistanceVelocity = 0f;

            FollowMode mode = ResolveFollowMode();
            float defaultDistance = GetDefaultDistanceForMode(mode);
            m_RagdollModeDistanceTarget = defaultDistance;
            m_Distance = defaultDistance;
            m_BlendedPivotOffset = GetTargetPivotOffsetForMode(mode);
            m_BlendedHeight = GetHeightForMode(mode);

            Transform yawSource = cyclist.CachedTransform;
            if (mode == FollowMode.Riding)
            {
                BikeController bike = GetBikeFromFollowTarget(followTarget);
                if (bike != null)
                {
                    yawSource = bike.CachedTransform;
                    m_LastSubjectYaw = yawSource.eulerAngles.y;
                    m_HasLastSubjectYaw = true;

                    float pitch = GetBikePitchElevationDegrees(yawSource);
                    m_SmoothedSubjectPitch = pitch;
                    m_LastSubjectPitch = pitch;
                    m_HasLastSubjectPitch = true;
                }
            }

            m_MouseX = yawSource.eulerAngles.y;
            m_MouseY = 0f;

            if (m_TargetLookAt == null)
            {
                return;
            }

            Vector3 targetPos = GetFollowPivotWorld(followTarget);
            Vector3 pivotPos = targetPos + Vector3.up * m_BlendedHeight;
            m_TargetLookAt.position = pivotPos;
            m_TargetLookAt.rotation = Quaternion.Euler(m_MouseY, m_MouseX, 0f);

            Vector3 camDir = GetCameraArmDirection(m_RightOffset);
            Vector3 cameraPos = pivotPos + camDir * m_Distance;
            CachedTransform.SetPositionAndRotation(
                cameraPos,
                Quaternion.LookRotation(BuildLookPoint(pivotPos, camDir, m_Distance) - cameraPos));
        }

        private static bool TryGetCyclistEntity(Transform followTarget, out CyclistEntity cyclist)
        {
            cyclist = null;
            if (followTarget == null)
            {
                return false;
            }

            cyclist = followTarget.GetComponent<CyclistEntity>();
            if (cyclist == null)
            {
                cyclist = followTarget.GetComponentInParent<CyclistEntity>();
            }

            return cyclist != null;
        }

        private void EnsureTargetLookAt()
        {
            if (m_TargetLookAt != null)
            {
                return;
            }

            var go = new GameObject("targetLookAt");
            m_TargetLookAt = go.transform;
            m_TargetLookAt.hideFlags = HideFlags.HideInHierarchy;
        }

        private void DestroyTargetLookAt()
        {
            if (m_TargetLookAt == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(m_TargetLookAt.gameObject);
            }
            else
            {
                DestroyImmediate(m_TargetLookAt.gameObject);
            }

            m_TargetLookAt = null;
        }

        private static BikeController GetBikeFromFollowTarget(Transform follow)
        {
            if (follow == null)
            {
                return null;
            }

            BikeController onSelf = follow.GetComponent<BikeController>();
            if (onSelf != null)
            {
                return onSelf;
            }

            return follow.GetComponentInParent<BikeController>();
        }

        private bool IsIgnoredOcclusionCollider(Collider collider, FollowMode mode)
        {
            if (collider == null)
            {
                return true;
            }

            if (IsOcclusionExcludedLayer(collider.gameObject.layer))
            {
                return true;
            }

            if (m_FollowTarget != null && collider.transform.IsChildOf(m_FollowTarget))
            {
                return true;
            }

            if (mode == FollowMode.Ragdoll)
            {
                RagdollEntity ragdoll = m_FollowTarget != null
                    ? m_FollowTarget.GetComponentInParent<RagdollEntity>()
                    : null;
                if (ragdoll != null && collider.transform.IsChildOf(ragdoll.CachedTransform))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsOcclusionExcludedLayer(int layer)
        {
            return layer == Constant.Layer.CharacterLayerId
                || layer == Constant.Layer.NoCollideCharacterLayerId
                || layer == Constant.Layer.BikeLayerId;
        }

        private LayerMask GetCullingLayerMask()
        {
            int configured = m_CullingLayerMask.value;
            LayerMask mask = configured == 0 ? Physics.DefaultRaycastLayers : configured;
            mask &= ~GetOcclusionExcludedLayerMask();
            return mask;
        }

        private static LayerMask GetOcclusionExcludedLayerMask()
        {
            return (1 << Constant.Layer.CharacterLayerId)
                | (1 << Constant.Layer.NoCollideCharacterLayerId)
                | (1 << Constant.Layer.BikeLayerId);
        }

        private void UpdateCharacterVisibility(FollowMode mode, Vector3 targetPos)
        {
            if (m_FollowTarget == null)
            {
                return;
            }

            float hideDistance = m_CharacterHideDistance;
            if (hideDistance <= 0f)
            {
                RestoreCharacterRenderersIfHidden();
                return;
            }

            Transform hideRoot = ResolveCharacterHideRoot(mode);
            if (hideRoot == null)
            {
                RestoreCharacterRenderersIfHidden();
                return;
            }

            EnsureCharacterRenderersCached(hideRoot);
            if (m_CharacterRendererStates == null || m_CharacterRendererStates.Length == 0)
            {
                return;
            }

            float showDistance = Mathf.Max(hideDistance, m_CharacterShowDistance);
            float dist = Vector3.Distance(CachedTransform.position, targetPos);
            bool shouldHide = m_CharacterRenderersHiddenByCamera
                ? dist < showDistance
                : dist < hideDistance;

            if (shouldHide == m_CharacterRenderersHiddenByCamera)
            {
                return;
            }

            SetCharacterRenderersVisible(!shouldHide);
            m_CharacterRenderersHiddenByCamera = shouldHide;
        }

        private Transform ResolveCharacterHideRoot(FollowMode mode)
        {
            if (m_FollowTarget == null)
            {
                return null;
            }

            if (mode == FollowMode.Ragdoll)
            {
                RagdollEntity ragdoll = m_FollowTarget.GetComponentInParent<RagdollEntity>();
                return ragdoll != null ? ragdoll.CachedTransform : m_FollowTarget;
            }

            CyclistEntity cyclist = m_FollowTarget.GetComponent<CyclistEntity>();
            if (cyclist == null)
            {
                cyclist = m_FollowTarget.GetComponentInParent<CyclistEntity>();
            }

            if (cyclist != null)
            {
                if (!cyclist.gameObject.activeInHierarchy)
                {
                    return null;
                }

                return cyclist.CachedTransform;
            }

            return m_FollowTarget;
        }

        private void EnsureCharacterRenderersCached(Transform hideRoot)
        {
            if (m_CharacterHideRoot == hideRoot && m_CharacterRendererStates != null)
            {
                return;
            }

            m_CharacterHideRoot = hideRoot;
            Renderer[] renderers = hideRoot.GetComponentsInChildren<Renderer>(true);
            m_CharacterRendererStates = new RendererState[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                m_CharacterRendererStates[i] = new RendererState
                {
                    Renderer = renderer,
                    OriginalEnabled = renderer != null && renderer.enabled,
                };
            }

            m_CharacterRenderersHiddenByCamera = false;
        }

        private void SetCharacterRenderersVisible(bool visible)
        {
            if (m_CharacterRendererStates == null)
            {
                return;
            }

            for (int i = 0; i < m_CharacterRendererStates.Length; i++)
            {
                Renderer renderer = m_CharacterRendererStates[i].Renderer;
                if (renderer == null)
                {
                    continue;
                }

                renderer.enabled = visible && m_CharacterRendererStates[i].OriginalEnabled;
            }
        }

        private void RestoreCharacterRenderersIfHidden()
        {
            if (!m_CharacterRenderersHiddenByCamera)
            {
                return;
            }

            SetCharacterRenderersVisible(true);
            m_CharacterRenderersHiddenByCamera = false;
        }

        private void InvalidateCharacterHideCache()
        {
            m_CharacterHideRoot = null;
            m_CharacterRendererStates = null;
            m_CharacterRenderersHiddenByCamera = false;
        }

        /// <summary>
        /// 将骑行相机指定为世界空间 UI Canvas 的 Event Camera，否则世界 UI（如蓄力条）不会渲染。
        /// </summary>
        private void BindWorldUiEventCamera()
        {
            if (bicCamera == null || GameEntry.UI == null || GameEntry.UI.WorldUIRoot == null)
            {
                return;
            }

            Canvas canvas = GameEntry.UI.WorldUIRoot.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                canvas = GameEntry.UI.WorldUIRoot.GetComponent<Canvas>();
            }

            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace)
            {
                return;
            }

            canvas.worldCamera = bicCamera;
            m_BoundWorldUiCanvas = canvas;
        }

        private void ClearWorldUiEventCamera()
        {
            if (m_BoundWorldUiCanvas == null)
            {
                return;
            }

            if (m_BoundWorldUiCanvas.worldCamera == bicCamera)
            {
                m_BoundWorldUiCanvas.worldCamera = null;
            }

            m_BoundWorldUiCanvas = null;
        }
    }

    [Serializable]
    public class BicycleCameraData : EntityData
    {
        public BicycleCameraData(int entityId, int typeId) : base(entityId, typeId) { }

        [HideInInspector]
        public Transform target;

        public override void Clear()
        {
            base.Clear();
            target = null;
        }
    }
}
