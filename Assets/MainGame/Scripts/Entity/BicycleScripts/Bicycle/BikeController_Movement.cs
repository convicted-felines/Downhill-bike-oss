using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BikeController
    {
        #region 车辆控制

        private void UpdateMovement()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return;

            Rigidbody rb = bikePreCon.bikeRigigbody;
            if (rb == null)
                return;

            // 离地时不施加驱动/制动，避免空中特技按键（如 B）空转后轮并在触地瞬间带入倒车
            if (!m_PhysicsFrame.Grounded)
            {
                ApplyTorqueToWheels(0f, 0f);
                return;
            }

            // 根据输入模块给出的前进值、后退值、刹车值直接施加驱动力与制动
            float motorTorque = 0f;
            float brakeTorque = 0f;
            float currentSpeed = bikePreCon.speed;

            float maxSpeed = bikePreCon.maxSpeed;
            if (m_IsSprinting && bikePreCon.sprintMaxSpeedMultiplier > 1f)
            {
                maxSpeed *= bikePreCon.sprintMaxSpeedMultiplier;
            }

            if (m_forwardValue > 0f && currentSpeed < maxSpeed)
            {
                float speedRatioForMotor = maxSpeed > 1e-5f
                    ? Mathf.Clamp01(currentSpeed / maxSpeed)
                    : 0f;
                float accelerationMultiplier = bikePreCon.speedAccelerationCurve != null
                    ? bikePreCon.speedAccelerationCurve.Evaluate(speedRatioForMotor)
                    : 1f;
                float pitchDriveMultiplier = bikePreCon.EvaluatePitchDriveMultiplier(GetBikePitchElevationDegrees());
                motorTorque = m_forwardValue * bikePreCon.motorTorque * accelerationMultiplier * pitchDriveMultiplier;
                if (m_IsSprinting && bikePreCon.sprintMotorTorqueMultiplier > 1f)
                {
                    motorTorque *= bikePreCon.sprintMotorTorqueMultiplier;
                }
            }
            else if (m_backValue > 0f && currentSpeed < bikePreCon.reversingSpeed)
            {
                motorTorque = -m_backValue * bikePreCon.reverseMotorTorque;
            }

            if (m_brakeValue > 0f)
            {
                brakeTorque = m_brakeValue * bikePreCon.brakeForce;
                // 刹车时禁止叠驱动力；否则与 WheelCollider.brakeTorque 对顶，减速极慢
                motorTorque = 0f;
            }

            ApplyTorqueToWheels(motorTorque, brakeTorque);


        }

        /// <summary>
        /// 车身仰角（度）：相对水平面，车头抬高为正，低头为负（与空中俯仰控制约定一致）。
        /// </summary>
        private float GetBikePitchElevationDegrees()
        {
            return -Mathf.DeltaAngle(0f, transform.eulerAngles.x);
        }

        /// <summary>
        /// 将扭矩应用到车轮上
        /// </summary>
        /// <param name="motorTorque">驱动力矩</param>
        /// <param name="brakeTorque">制动力矩</param>
        private void ApplyTorqueToWheels(float motorTorque, float brakeTorque)
        {
            // 自行车为后轮驱动：仅后轮施加 motorTorque，前轮 motor 恒为 0（避免前轮与推进/刹车物理耦合异常）
            foreach (var rearWheel in bikePreCon.rearWheelColliders)
            {
                if (rearWheel != null)
                {
                    rearWheel.motorTorque = motorTorque;
                    rearWheel.brakeTorque = brakeTorque;
                }
            }

            foreach (var frontWheel in bikePreCon.frontWheelColliders)
            {
                if (frontWheel != null)
                {
                    frontWheel.motorTorque = 0f;
                    frontWheel.brakeTorque = brakeTorque;
                }
            }
        }

        private void UpdateSteering()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return;
            Rigidbody rb = bikePreCon.bikeRigigbody;
            if (rb == null)
                return;

            // 根据速度-转向角曲线计算转向角度
            float steerMultiplier = bikePreCon.speedSteerAngleCurve != null
                ? bikePreCon.speedSteerAngleCurve.Evaluate(bikePreCon.speedRatio)
                : 1f;
            float speed = m_PhysicsFrame.Speed;
            float lowSpeedRange = Mathf.Max(0.01f, bikePreCon.lowSpeedSteerAssistSpeed);
            float lowSpeedT = Mathf.Clamp01(speed / lowSpeedRange);
            float lowSpeedMultiplier = Mathf.Lerp(bikePreCon.lowSpeedSteerMultiplier, 1f, lowSpeedT);

            // 高横摆角速度自动限舵，抑制转向过度/原地打转。
            float yawRateDeg = Mathf.Abs(rb.angularVelocity.y * Mathf.Rad2Deg);
            float yawStart = bikePreCon.yawRateSteerLimitStart;
            float yawEnd = Mathf.Max(yawStart + 0.01f, bikePreCon.yawRateSteerLimitEnd);
            float yawT = Mathf.InverseLerp(yawStart, yawEnd, yawRateDeg);
            float yawLimitMultiplier = Mathf.Lerp(1f, bikePreCon.yawRateSteerMinMultiplier, yawT);

            float steerAngle = m_inputHorizontal * bikePreCon.maxSteerAngle * steerMultiplier * lowSpeedMultiplier * yawLimitMultiplier;

            // 应用转向到前轮
            foreach (var wheel in bikePreCon.frontWheelColliders)
            {
                if (wheel != null)
                {
                    wheel.steerAngle = Mathf.Lerp(wheel.steerAngle, steerAngle, Time.fixedDeltaTime * 10f);
                }
            }
        }

        private void UpdateJump()
        {
            if (bikePreCon == null)
                return;

            // 如果需要执行跳跃（至少一轮接地才生效，与 IsGrounded 一致）
            if (m_shouldJump && m_bunnyHopCharge > 0f)
            {
                if (!m_PhysicsFrame.Grounded)
                {
                    m_shouldJump = false;
                    m_bunnyHopCharge = 0f;
                    m_bunnyHopAnimatorJumpPending = false;
                    m_bunnyHopAnimatorJumpChargeNormalized = 0f;
                    return;
                }

                // Log.Info("Jump!"+m_bunnyHopCharge);
                Rigidbody rb = bikePreCon.bikeRigigbody;
                if (rb != null)
                {
                    // 沿世界竖直叠加速度（m/s）；倍数曲线横轴为 |前进速率|/maxSpeed，用于按速度修正轮体与纯刚体差异
                    float forwardSpeed = Mathf.Abs(m_PhysicsFrame.ForwardSpeed);
                    float forwardRatio = bikePreCon.maxSpeed > 1e-5f
                        ? Mathf.Clamp01(forwardSpeed / bikePreCon.maxSpeed)
                        : 0f;
                    float speedMul = bikePreCon.EvaluateBunnyHopSpeedMultiplier(forwardRatio);
                    float deltaV = m_bunnyHopCharge * speedMul;
                    rb.velocity += Vector3.up * deltaV;

                    float stickBoostMul = bikePreCon.bunnyHopStickBoostMultiplier;
                    if (stickBoostMul > 0f)
                    {
                        Vector2 stick = new Vector2(m_inputHorizontal, m_inputVertical);
                        float stickMag = stick.magnitude;
                        if (stickMag > 1e-5f)
                        {
                            stick /= stickMag;
                            stickMag = Mathf.Min(stickMag, 1f);

                            Vector3 flatForward = transform.forward;
                            flatForward.y = 0f;
                            if (flatForward.sqrMagnitude > 1e-6f)
                                flatForward.Normalize();
                            else
                                flatForward = Vector3.forward;

                            Vector3 flatRight = transform.right;
                            flatRight.y = 0f;
                            if (flatRight.sqrMagnitude > 1e-6f)
                                flatRight.Normalize();
                            else
                                flatRight = Vector3.right;

                            Vector3 stickPlanar = flatRight * stick.x + flatForward * stick.y;
                            if (stickPlanar.sqrMagnitude > 1e-6f)
                            {
                                stickPlanar.Normalize();
                                rb.velocity += stickPlanar * (deltaV * stickBoostMul * stickMag);
                            }
                        }
                    }

                    PlayBikeBunnyHopAnimation(m_bunnyHopAnimatorJumpChargeNormalized);
                    // 与强起跳动画同阈值：蓄力未达大跳百分比时不播放起跳音效
                    if (m_bunnyHopAnimatorJumpChargeNormalized > StrongBunnyHopChargeThreshold)
                    {
                        GameplaySoundUtility.PlayOneShot(SoundEnum.自行车起跳, this, 1f);
                    }
                }

                // 重置跳跃状态和蓄力值
                m_shouldJump = false;
                m_bunnyHopCharge = 0f;
            }
        }

        /// <summary>
        /// 是否在骑行并接受输入控制时车轮接地（任一轮）；供骑行 Animator 参数 Bike_IsGrounded 使用。
        /// </summary>
        public bool IsBikeGrounded => m_IsRiding && (m_UpdateFrame.Valid ? m_UpdateFrame.Grounded : QueryGrounded());

        /// <summary>
        /// 双轮均离地时，按摇杆竖直轴对根刚体施加俯仰扭矩。
        /// </summary>
        private void UpdateAirPitchControl()
        {
            if (bikePreCon == null || bikePreCon.maxAirPitchAngle <= 0f)
                return;

            Rigidbody rb = bikePreCon.bikeRigigbody;
            if (rb == null)
                return;

            float torqueGain = bikePreCon.airPitchTorque;
            if (torqueGain <= 0f)
                return;

            // 摇杆上：抬车头（Unity 根节点负 X）；摇杆下：压车头；无输入时目标为水平。
            float targetPitch = m_inputVertical * bikePreCon.maxAirPitchAngle;
            float currentPitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
            float pitchError = Mathf.DeltaAngle(currentPitch, targetPitch);

            if (Mathf.Abs(m_inputVertical) < 0.01f && Mathf.Abs(pitchError) < 0.5f)
                return;

            Vector3 pitchAxis = transform.right;
            float pitchOmega = Vector3.Dot(rb.angularVelocity, pitchAxis);
            float pitchAccel = pitchError * torqueGain * Mathf.Deg2Rad
                               - pitchOmega * bikePreCon.airPitchAngularDamping;

            float maxTorque = bikePreCon.airPitchMaxTorque;
            if (maxTorque > 0f)
                pitchAccel = Mathf.Clamp(pitchAccel, -maxTorque, maxTorque);

            rb.AddTorque(pitchAxis * pitchAccel, ForceMode.Acceleration);
        }

        #endregion
    }
}
