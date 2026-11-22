using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        #region 控制输入

        private void InputUpdate()
        {
            bool isGrounded = m_UpdateFrame.Grounded;

            // 空中不写入驱动，避免特技键/扳机在落地瞬间带入倒车。
            if (!isGrounded)
            {
                m_forwardValue = 0f;
                m_backValue = 0f;
                m_brakeValue = 0f;
            }
            else
            {
                ApplyGroundDriveInput();
            }

            float rawHorizontal = GameEntry.Control.GetInputAxis("Horizontal");
            float steerDeadzone = bikePreCon != null ? bikePreCon.steerInputDeadzone : 0.08f;
            float steerExponent = bikePreCon != null ? bikePreCon.steerInputExponent : 1.6f;
            float steerRiseRate = bikePreCon != null ? bikePreCon.steerInputRiseRate : 8f;
            float steerFallRate = bikePreCon != null ? bikePreCon.steerInputFallRate : 12f;

            // 输入整形：死区 + 指数曲线 + 变化速率限制，避免低速/接地瞬间出现突发满舵导致甩转。
            float absRawHorizontal = Mathf.Abs(rawHorizontal);
            float shapedHorizontal = 0f;
            if (absRawHorizontal > steerDeadzone)
            {
                float normalized = Mathf.InverseLerp(steerDeadzone, 1f, absRawHorizontal);
                normalized = Mathf.Pow(normalized, Mathf.Max(1f, steerExponent));
                shapedHorizontal = Mathf.Sign(rawHorizontal) * normalized;
            }

            float targetFiltered = shapedHorizontal;
            float moveRate = Mathf.Abs(targetFiltered) > Mathf.Abs(m_steerInputFiltered) ? steerRiseRate : steerFallRate;
            m_steerInputFiltered = Mathf.MoveTowards(m_steerInputFiltered, targetFiltered, moveRate * Time.deltaTime);
            m_inputHorizontal = m_steerInputFiltered;
            m_inputVertical = GameEntry.Control.GetInputAxis("Vertical");

            // 处理跳跃输入（仅接地时可蓄力，空中按住会取消已有蓄力）
            if (GameEntry.Control.GetKey(KeyCode.X))
            {
                if (m_UpdateFrame.Grounded)
                {
                    if (!m_isChargingJump)
                    {
                        m_isChargingJump = true;
                        m_bunnyHopAnimatorJumpPending = false;
                        m_bunnyHopAnimatorJumpChargeNormalized = 0f;
                        TryShowJumpChargeBar();
                    }

                    if (bikePreCon != null)
                    {
                        m_bunnyHopCharge += bikePreCon.bunnyHopChargeUpStrength * Time.deltaTime;
                        m_bunnyHopCharge = Mathf.Clamp(m_bunnyHopCharge, 0f, bikePreCon.maxBunnyHopStrength);
                    }
                }
                else if (m_isChargingJump || m_bunnyHopCharge > 0f)
                {
                    CancelBunnyHopCharge();
                }
            }
            else if (GameEntry.Control.GetKeyUp(KeyCode.X))
            {
                    if (m_isChargingJump && m_bunnyHopCharge > 0f && m_UpdateFrame.Grounded)
                {
                    m_isChargingJump = false;
                    m_shouldJump = true;
                    m_bunnyHopAnimatorJumpPending = true;
                    m_bunnyHopAnimatorJumpChargeNormalized = BunnyHopChargeNormalized;
                    TryHideJumpChargeBar();
                }
                else
                {
                    CancelBunnyHopCharge();
                }
            }
        }

        /// <summary>
        /// 骑行动力：摇杆模式用左摇杆竖直轴；扳机模式用 RT 前进、LT 后退。
        /// 反向输入且当前速度超过阈值时先刹车，低于阈值后再切入倒车/前进。
        /// </summary>
        private void ApplyGroundDriveInput()
        {
            float brakeThreshold = bikePreCon != null ? bikePreCon.forwardSpeedBrakeThreshold : 0.5f;
            float forwardSpeed = m_UpdateFrame.ForwardSpeed;
            float driveDeadzone = bikePreCon != null ? bikePreCon.steerInputDeadzone : 0.08f;

            float forwardInput;
            float reverseInput;
            if (UIExtension.ResolveUseJoystickForwardControl())
            {
                float vertical = GameEntry.Control.GetInputAxis("Vertical");
                forwardInput = Mathf.Max(0f, vertical);
                reverseInput = Mathf.Max(0f, -vertical);
            }
            else
            {
                forwardInput = Mathf.Clamp01(GameEntry.Control.GetInputAxis("RT"));
                reverseInput = Mathf.Clamp01(GameEntry.Control.GetInputAxis("LT"));
            }

            if (forwardInput < driveDeadzone)
            {
                forwardInput = 0f;
            }

            if (reverseInput < driveDeadzone)
            {
                reverseInput = 0f;
            }

            float netDrive = forwardInput - reverseInput;
            m_brakeValue = 0f;
            m_forwardValue = 0f;
            m_backValue = 0f;

            if (netDrive > 0.01f)
            {
                if (forwardSpeed < -brakeThreshold)
                {
                    m_brakeValue = Mathf.Clamp01(netDrive);
                }
                else
                {
                    m_forwardValue = Mathf.Clamp01(netDrive);
                }
            }
            else if (netDrive < -0.01f)
            {
                if (forwardSpeed > brakeThreshold)
                {
                    m_brakeValue = Mathf.Clamp01(-netDrive);
                }
                else
                {
                    m_backValue = Mathf.Clamp01(-netDrive);
                }
            }
        }

        #endregion
    }
}
