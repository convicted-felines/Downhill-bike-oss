using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 步行状态：输入、刚体移动、地面检测与动画（原 CyclistThirdPersonMotor）。
    /// </summary>
    public class CyclistAction_walk : CyclistActionMode
    {
        private const float AnimRunningSpeed = 1f;

        private bool m_RuntimeInitialized;
        private bool m_UseRootMotion;
        private bool m_RotateByWorld;
        private bool m_JumpAndRotate = true;

        private Vector3 m_Input;
        private Vector3 m_InputSmooth;
        private Vector3 m_MoveDirection;
        private bool m_IsJumping;
        private bool m_IsGrounded;
        private bool m_StopMove;
        private float m_InputMagnitude;
        private float m_MoveSpeed;
        private float m_GroundDistance;
        private RaycastHit m_GroundHit;
        private Transform m_RotateTarget;

        private PhysicMaterial m_FrictionPhysics;
        private PhysicMaterial m_MaxFrictionPhysics;
        private PhysicMaterial m_SlippyPhysics;
        private float m_JumpCounter;
        private float m_ColliderHeight;
        private float m_HeightReached;
        private float m_FootstepCooldown;
        private bool m_WasGroundedForAudio;

        /// <summary> 步行时是否允许上车（接地且未处于跳跃中）。 </summary>
        public bool CanMountBike => m_IsGrounded && !m_IsJumping;

        public CyclistAction_walk(CyclistEntity cyclistEntity) : base(cyclistEntity) { }

        public override CyclistState State => CyclistState.行走;

        private CyclistPrefabConfig Config => _CyclistEntity.CyclistPrefabConfig;
        private Transform Transform => _CyclistEntity.CachedTransform;
        private Animator Animator => _CyclistEntity.CyclistAnimator;
        private Rigidbody Rigidbody => _CyclistEntity.WalkRigidbody;
        private CapsuleCollider Capsule => _CyclistEntity.WalkCapsuleCollider;

        private CyclistMovementSpeed FreeSpeed => Config.freeSpeed;
        private float JumpTimer => Config.jumpTimer;
        private float JumpHeight => Config.jumpHeight;
        private float AirSpeed => Config.airSpeed;
        private float AirSmooth => Config.airSmooth;
        private float ExtraGravity => Config.extraGravity;
        private float SlopeLimit => Config.slopeLimit;
        private float GroundMinDistance => Config.groundMinDistance;
        private float GroundMaxDistance => Config.groundMaxDistance;

        private int GroundLayer =>
            Config.groundLayerMask.value == 0 ? Physics.DefaultRaycastLayers : Config.groundLayerMask;

        public override void OnEnter(object userData = null)
        {
            EnsureWalkRuntimeInitialized();
            ResetWalkState();
            ResetCyclingAnimatorParametersForWalk();
            _CyclistEntity.ForceApplyIkWeightsImmediate("步行");

            if (userData == CyclistEntity.CableTransferTeleportExitReason)
            {
                _CyclistEntity.DisableWalkPhysics();
                return;
            }

            // 下车流程中 IK 由 OffBike → idle 的 CyclistIKStateBehaviour 缓动，不在此立即归零。
            if (!_CyclistEntity.IsDismountPositionShifting)
            {
                _CyclistEntity.EnableWalkPhysics();
            }
        }

        /// <summary>传送塔线缆到达塔顶后：以空中状态启用重力下落。</summary>
        internal void BeginAirborneFall()
        {
            m_IsGrounded = false;
            m_GroundDistance = GroundMaxDistance;
            m_IsJumping = false;
            m_StopMove = false;
        }

        /// <summary>
        /// 进入步行后不再由骑行逻辑驱动 Animator；清掉骑行层参数，防止 AnyState(Bike_Charge) 把状态机拉回 onbike_charge。
        /// </summary>
        private void ResetCyclingAnimatorParametersForWalk()
        {
            if (Animator == null)
            {
                return;
            }

            Animator.SetBool("Bike_Charge", false);
            Animator.SetFloat("BikeSpeed", 0f);
            Animator.SetBool("Bike_Sprint", false);
            Animator.SetBool("Bike_IsGrounded", false);
        }

        /// <summary>起身动画播放期间仅应用重力与地面检测，不响应玩家移动输入。</summary>
        internal void TickStandUpGravityPhysics()
        {
            EnsureWalkRuntimeInitialized();
            UpdateMotorPhysics();

            if (Animator != null)
            {
                Animator.SetBool("IsGrounded", m_IsGrounded);
            }
        }

        public override void OnExit(object userData = null)
        {
            if (userData == CyclistEntity.EntityRecycleExitReason)
            {
                return;
            }

            _CyclistEntity.DisableWalkPhysics();
        }

        public override void OnUpdate(float deltaTime)
        {
            if (_CyclistEntity.IsCableTransferTeleportInProgress)
            {
                return;
            }

            if (TryMountBikeFromWalkState())
            {
                return;
            }

            if (Rigidbody == null || Animator == null)
            {
                return;
            }

            PollMoveInput();
            PollJumpInput();
            PollDropItemInput();
            UpdateMoveDirectionFromCamera();
            UpdateWalkAnimator();
            UpdateFootstepSound(deltaTime);
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
            if (Rigidbody == null || !Rigidbody.gameObject.activeInHierarchy || Rigidbody.isKinematic)
            {
                return;
            }

            UpdateMotorPhysics();
            ControlLocomotion();
            ControlRotation();
        }

        public override void OnLateUpdate(float deltaTime)
        {
        }

        private void EnsureWalkRuntimeInitialized()
        {
            if (m_RuntimeInitialized || Config == null)
            {
                return;
            }

            if (Animator != null)
            {
                Animator.updateMode = AnimatorUpdateMode.AnimatePhysics;
            }

            CreatePhysicsMaterials();
            CacheColliderDimensions();
            m_IsGrounded = true;
            m_RuntimeInitialized = true;
        }

        private void ResetWalkState()
        {
            m_Input = Vector3.zero;
            m_InputSmooth = Vector3.zero;
            m_MoveDirection = Vector3.zero;
            m_IsJumping = false;
            m_JumpCounter = 0f;
            m_StopMove = false;
            m_InputMagnitude = 0f;
            m_IsGrounded = true;
            m_GroundDistance = 0f;
            m_GroundHit = default;
            m_FootstepCooldown = 0f;
            m_WasGroundedForAudio = true;

            if (Rigidbody != null && !Rigidbody.isKinematic)
            {
                Vector3 v = Rigidbody.velocity;
                v.x = 0f;
                v.z = 0f;
                Rigidbody.velocity = v;
            }
        }

        private void PollMoveInput()
        {
            float horizontal = GameEntry.Control.GetInputAxis("Horizontal");
            float vertical = GameEntry.Control.GetInputAxis("Vertical");
            m_Input = new Vector3(horizontal, 0f, vertical);
        }

        private void PollJumpInput()
        {
            if (GameEntry.Control.GetKeyDown(KeyCode.X) && CanJump())
            {
                Jump();
            }
        }

        private void PollDropItemInput()
        {
            if (GameEntry.Control == null)
            {
                return;
            }

            _CyclistEntity.PollDropItemPickupInput();

            if (GameEntry.Control.GetKeyDown(KeyCode.B))
            {
                _CyclistEntity.TryDropCarriedItemInPlace();
            }
        }

        private void UpdateMoveDirectionFromCamera()
        {
            Transform cameraRef = null;
            if (GameEntry.Control != null
                && GameEntry.Control.bicycleCamera != null
                && GameEntry.Control.bicycleCamera.TryGetMoveReferenceTransform(out cameraRef))
            {
                m_RotateTarget = cameraRef;
            }
            else if (Camera.main != null)
            {
                m_RotateTarget = Camera.main.transform;
            }

            UpdateMoveDirection(m_RotateTarget);
        }

        private void UpdateMoveDirection(Transform referenceTransform)
        {
            if (m_Input.magnitude <= 0.01f)
            {
                float decel = FreeSpeed.GetMoveBlendFactor(false, Time.deltaTime);
                m_MoveDirection = Vector3.Lerp(m_MoveDirection, Vector3.zero, decel);
                return;
            }

            if (referenceTransform != null && !m_RotateByWorld)
            {
                Vector3 right = referenceTransform.right;
                right.y = 0f;
                Vector3 forward = Quaternion.AngleAxis(-90f, Vector3.up) * right;
                m_MoveDirection = m_InputSmooth.x * right + m_InputSmooth.z * forward;
            }
            else
            {
                m_MoveDirection = new Vector3(m_InputSmooth.x, 0f, m_InputSmooth.z);
            }
        }

        private void Jump()
        {
            m_JumpCounter = JumpTimer;
            m_IsJumping = true;
            Animator?.SetTrigger("Jump");
            GameplaySoundUtility.PlayOneShot(SoundEnum.角色起跳, _CyclistEntity, 1f);
        }

        private bool CanJump()
        {
            return m_IsGrounded && GroundAngle() < SlopeLimit && !m_IsJumping && !m_StopMove;
        }

        private void UpdateWalkAnimator()
        {
            if (Animator == null || !Animator.enabled)
            {
                return;
            }

            Animator.SetBool("IsGrounded", m_IsGrounded);
            Animator.SetFloat("ManSpeed", m_StopMove ? 0f : m_InputMagnitude, FreeSpeed.animBlendTime, Time.deltaTime);
        }

        /// <summary>接地且有足够水平速度时按固定间隔播脚步；走 GameplaySoundUtility + Sound 表。</summary>
        private void UpdateFootstepSound(float deltaTime)
        {
            if (GameEntry.Base != null && GameEntry.Base.IsGamePaused)
            {
                return;
            }

            if (!m_IsGrounded || m_IsJumping || m_StopMove || m_MoveSpeed < GameplaySoundTuning.FootstepMinSpeed)
            {
                m_FootstepCooldown = 0f;
                return;
            }

            m_FootstepCooldown -= deltaTime;
            if (m_FootstepCooldown > 0f)
            {
                return;
            }

            GameplaySoundUtility.PlayOneShot(SoundEnum.脚步默认地面, _CyclistEntity, 1f);
            m_FootstepCooldown = GameplaySoundTuning.FootstepIntervalSeconds;
        }

        private void UpdateMotorPhysics()
        {
            if (!m_RuntimeInitialized)
            {
                return;
            }

            CheckGround();
            UpdateLandingSound();
            CheckSlopeLimit();
            ControlJumpBehaviour();
            AirControl();
        }

        /// <summary>空中→接地时播落地音；进入步行态时已置为接地，避免首帧误播。</summary>
        private void UpdateLandingSound()
        {
            if (!m_WasGroundedForAudio && m_IsGrounded)
            {
                GameplaySoundUtility.PlayOneShot(SoundEnum.角色起跳落地, _CyclistEntity, 1f);
            }

            m_WasGroundedForAudio = m_IsGrounded;
        }

        private void ControlLocomotion()
        {
            if (!m_RuntimeInitialized)
            {
                return;
            }

            float fixedDt = Time.fixedDeltaTime;
            SetControllerMoveSpeed(FreeSpeed, fixedDt);
            SetAnimatorMoveSpeed();

            if (!m_UseRootMotion)
            {
                MoveCharacter(m_MoveDirection, fixedDt);
            }
        }

        private void ControlRotation()
        {
            if (!m_RuntimeInitialized)
            {
                return;
            }

            bool validInput = m_Input != Vector3.zero
                || (FreeSpeed.rotateWithCamera && m_RotateTarget != null);

            if (!validInput)
            {
                return;
            }

            float blend = FreeSpeed.GetMoveBlendFactor(m_Input.sqrMagnitude > 0.01f, Time.fixedDeltaTime);
            m_InputSmooth = Vector3.Lerp(m_InputSmooth, m_Input, blend);

            Vector3 dir = FreeSpeed.rotateWithCamera && m_Input == Vector3.zero && m_RotateTarget != null
                ? m_RotateTarget.forward
                : m_MoveDirection;
            RotateToDirection(dir);
        }

        private void SetControllerMoveSpeed(CyclistMovementSpeed speed, float deltaTime)
        {
            bool hasMoveInput = m_Input.sqrMagnitude > 0.01f;
            float target = hasMoveInput
                ? (speed.walkByDefault ? speed.walkSpeed : speed.runningSpeed)
                : 0f;
            float blend = speed.GetMoveBlendFactor(hasMoveInput, deltaTime);
            m_MoveSpeed = Mathf.Lerp(m_MoveSpeed, target, blend);
        }

        private void SetAnimatorMoveSpeed()
        {
            Vector3 relativeInput = Transform.InverseTransformDirection(m_MoveDirection);
            Vector2 newInput = new Vector2(relativeInput.z, relativeInput.x);
            m_InputMagnitude = Mathf.Clamp(newInput.magnitude, 0f, AnimRunningSpeed);
        }

        private void MoveCharacter(Vector3 direction, float deltaTime)
        {
            bool hasMoveInput = m_Input.sqrMagnitude > 0.01f;
            float blend = FreeSpeed.GetMoveBlendFactor(hasMoveInput, deltaTime);
            m_InputSmooth = Vector3.Lerp(m_InputSmooth, m_Input, blend);

            if (!m_IsGrounded || m_IsJumping || Rigidbody == null)
            {
                return;
            }

            direction.y = 0f;
            direction.x = Mathf.Clamp(direction.x, -1f, 1f);
            direction.z = Mathf.Clamp(direction.z, -1f, 1f);
            if (direction.magnitude > 1f)
            {
                direction.Normalize();
            }

            Vector3 origin = m_UseRootMotion && Animator != null ? Animator.rootPosition : Rigidbody.position;
            Vector3 targetPosition = origin + direction * (m_StopMove ? 0f : m_MoveSpeed) * deltaTime;
            Vector3 targetVelocity = (targetPosition - Transform.position) / deltaTime;
            targetVelocity.y = Rigidbody.velocity.y;
            Rigidbody.velocity = targetVelocity;
        }

        private void CheckSlopeLimit()
        {
            if (m_Input.sqrMagnitude < 0.1f || Capsule == null)
            {
                m_StopMove = false;
                return;
            }

            Vector3 castOrigin = Transform.position + Vector3.up * (Capsule.height * 0.5f);
            if (Physics.Linecast(
                    castOrigin,
                    Transform.position + m_MoveDirection.normalized * (Capsule.radius + 0.2f),
                    out RaycastHit hitInfo,
                    GroundLayer))
            {
                float hitAngle = Vector3.Angle(Vector3.up, hitInfo.normal);
                Vector3 targetPoint = hitInfo.point + m_MoveDirection.normalized * Capsule.radius;
                if (hitAngle > SlopeLimit
                    && Physics.Linecast(castOrigin, targetPoint, out hitInfo, GroundLayer))
                {
                    hitAngle = Vector3.Angle(Vector3.up, hitInfo.normal);
                    if (hitAngle > SlopeLimit && hitAngle < 85f)
                    {
                        m_StopMove = true;
                        return;
                    }
                }
            }

            m_StopMove = false;
        }

        private void RotateToDirection(Vector3 direction)
        {
            if (!m_JumpAndRotate && !m_IsGrounded)
            {
                return;
            }

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 desiredForward = Vector3.RotateTowards(
                Transform.forward,
                direction.normalized,
                FreeSpeed.rotationSpeed * Time.deltaTime,
                0.1f);
            Transform.rotation = Quaternion.LookRotation(desiredForward);
        }

        private void ControlJumpBehaviour()
        {
            if (!m_IsJumping || Rigidbody == null)
            {
                return;
            }

            m_JumpCounter -= Time.deltaTime;
            if (m_JumpCounter <= 0f)
            {
                m_JumpCounter = 0f;
                m_IsJumping = false;
            }

            Vector3 vel = Rigidbody.velocity;
            vel.y = JumpHeight;
            Rigidbody.velocity = vel;
        }

        private void AirControl()
        {
            if ((m_IsGrounded && !m_IsJumping) || Rigidbody == null)
            {
                return;
            }

            if (Transform.position.y > m_HeightReached)
            {
                m_HeightReached = Transform.position.y;
            }

            m_InputSmooth = Vector3.Lerp(m_InputSmooth, m_Input, AirSmooth * Time.deltaTime);

            Vector3 airDir = m_MoveDirection;
            airDir.y = 0f;
            airDir.x = Mathf.Clamp(airDir.x, -1f, 1f);
            airDir.z = Mathf.Clamp(airDir.z, -1f, 1f);

            Vector3 targetPosition = Rigidbody.position + airDir * AirSpeed * Time.deltaTime;
            Vector3 targetVelocity = (targetPosition - Transform.position) / Time.deltaTime;
            targetVelocity.y = Rigidbody.velocity.y;
            Rigidbody.velocity = Vector3.Lerp(Rigidbody.velocity, targetVelocity, AirSmooth * Time.deltaTime);
        }

        private void CheckGround()
        {
            CheckGroundDistance();
            ControlMaterialPhysics();

            if (Rigidbody == null)
            {
                return;
            }

            if (m_GroundDistance <= GroundMinDistance)
            {
                m_IsGrounded = true;
                if (!m_IsJumping && m_GroundDistance > 0.05f)
                {
                    Rigidbody.AddForce(Transform.up * (ExtraGravity * 2f * Time.deltaTime), ForceMode.VelocityChange);
                }

                m_HeightReached = Transform.position.y;
            }
            else if (m_GroundDistance >= GroundMaxDistance)
            {
                m_IsGrounded = false;
                if (!m_IsJumping)
                {
                    Rigidbody.AddForce(Transform.up * ExtraGravity * Time.deltaTime, ForceMode.VelocityChange);
                }
            }
            else if (!m_IsJumping)
            {
                Rigidbody.AddForce(Transform.up * (ExtraGravity * 2f * Time.deltaTime), ForceMode.VelocityChange);
            }
        }

        private void ControlMaterialPhysics()
        {
            if (Capsule == null)
            {
                return;
            }

            if (m_IsGrounded && m_Input == Vector3.zero)
            {
                Capsule.material = m_MaxFrictionPhysics;
            }
            else if (m_IsGrounded)
            {
                Capsule.material = m_FrictionPhysics;
            }
            else
            {
                Capsule.material = m_SlippyPhysics;
            }
        }

        private void CheckGroundDistance()
        {
            if (Capsule == null)
            {
                return;
            }

            float radius = Capsule.radius * 0.9f;
            float dist = 10f;
            Ray rayDown = new Ray(Transform.position + new Vector3(0f, m_ColliderHeight * 0.5f, 0f), Vector3.down);

            if (Physics.Raycast(rayDown, out m_GroundHit, (m_ColliderHeight * 0.5f) + dist, GroundLayer)
                && !m_GroundHit.collider.isTrigger)
            {
                dist = Transform.position.y - m_GroundHit.point.y;
            }

            if (dist >= GroundMinDistance)
            {
                Vector3 pos = Transform.position + Vector3.up * Capsule.radius;
                Ray ray = new Ray(pos, Vector3.down);
                if (Physics.SphereCast(
                        ray,
                        radius,
                        out m_GroundHit,
                        Capsule.radius + GroundMaxDistance,
                        GroundLayer)
                    && !m_GroundHit.collider.isTrigger)
                {
                    Physics.Linecast(
                        m_GroundHit.point + Vector3.up * 0.1f,
                        m_GroundHit.point + Vector3.down * 0.15f,
                        out m_GroundHit,
                        GroundLayer);
                    float newDist = Transform.position.y - m_GroundHit.point.y;
                    if (dist > newDist)
                    {
                        dist = newDist;
                    }
                }
            }

            m_GroundDistance = Mathf.Round(dist * 100f) * 0.01f;
        }

        private float GroundAngle()
        {
            return m_GroundHit.collider == null ? 0f : Vector3.Angle(m_GroundHit.normal, Vector3.up);
        }

        private void CreatePhysicsMaterials()
        {
            m_FrictionPhysics = new PhysicMaterial("frictionPhysics")
            {
                staticFriction = 0.25f,
                dynamicFriction = 0.25f,
                frictionCombine = PhysicMaterialCombine.Multiply,
            };

            m_MaxFrictionPhysics = new PhysicMaterial("maxFrictionPhysics")
            {
                staticFriction = 1f,
                dynamicFriction = 1f,
                frictionCombine = PhysicMaterialCombine.Maximum,
            };

            m_SlippyPhysics = new PhysicMaterial("slippyPhysics")
            {
                staticFriction = 0f,
                dynamicFriction = 0f,
                frictionCombine = PhysicMaterialCombine.Minimum,
            };
        }

        private void CacheColliderDimensions()
        {
            if (Capsule == null)
            {
                return;
            }

            m_ColliderHeight = Capsule.height;
        }

        private bool TryMountBikeFromWalkState()
        {
            if (!_CyclistEntity.TryConsumeMountTogglePress())
            {
                return false;
            }

            var bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (bike == null)
            {
                return false;
            }

            bool interruptedBikeTransfer = CableTransferTowerTeleportUtility.TryInterruptBikeTransferForMount(_CyclistEntity, bike);
            return _CyclistEntity.TryEnterCycling(bike, ignoreWalkMountGroundCheck: interruptedBikeTransfer);
        }
    }
}
