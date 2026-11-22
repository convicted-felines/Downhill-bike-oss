using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        /// <summary> 本帧允许执行的自行车控制能力（由 <see cref="RefreshCapabilities"/> 统一推导）。 </summary>
        private struct BikeCapabilities
        {
            public bool GameplayUpdate;
            public bool PhysicsUpdate;
            public bool PlayerInput;
            public bool ConsumeActionInput;
            public bool AirborneStuntInput;
            public bool MotorAndSteering;
            public bool BunnyHop;
            public bool AirPitchControl;
            public bool EnforceRollZero;
            public bool StuntGroundContactCheck;
            public bool VisualLean;
            public bool WheelVisualSync;
        }

        /// <summary> FixedUpdate 内刷新一次，供物理读取。 </summary>
        private struct BikePhysicsFrame
        {
            public bool Valid;
            public bool Grounded;
            public bool FrontWheelGrounded;
            public bool RearWheelGrounded;
            public bool BothWheelsGrounded;
            public bool SingleWheelGrounded;
            public float Speed;
            public float ForwardSpeed;
            public float VerticalSpeed;
            public Vector3 Velocity;
        }

        /// <summary> OnUpdate 内刷新一次，供输入/视觉读取。 </summary>
        private struct BikeUpdateFrame
        {
            public bool Valid;
            public bool Grounded;
            public float ForwardSpeed;
            public float Speed;
            public float DeltaTime;
        }

        private BikeCapabilities m_Capabilities;
        private BikePhysicsFrame m_PhysicsFrame;
        private BikeUpdateFrame m_UpdateFrame;

        private void RefreshCapabilities()
        {
            m_Capabilities = default;

            if (bikePreCon == null)
            {
                return;
            }

            m_Capabilities.WheelVisualSync = bikePreCon.hasBikeObjects && !m_IsMountSequencePhysicsLocked;

            // 未骑行也需更新：下车后车体仍可能惯性滑动。
            m_Capabilities.GameplayUpdate = true;

            if (!m_IsRiding)
            {
                return;
            }

            m_Capabilities.PhysicsUpdate = true;
            m_Capabilities.PlayerInput = true;
            m_Capabilities.MotorAndSteering = true;
            m_Capabilities.BunnyHop = true;
            m_Capabilities.VisualLean = true;
            m_Capabilities.EnforceRollZero = !m_IsBikeStuntPhysicalAnimation;
            m_Capabilities.StuntGroundContactCheck = m_IsBikeStuntExecuting;
            m_Capabilities.AirPitchControl = QueryFullyAirborne() && !m_IsBikeStuntExecuting;

            if (!m_IsBikeStuntExecuting)
            {
                m_Capabilities.ConsumeActionInput = true;
                m_Capabilities.AirborneStuntInput = !QueryGrounded();
            }
        }

        private void RefreshPhysicsFrame()
        {
            m_PhysicsFrame.Valid = true;
            m_PhysicsFrame.FrontWheelGrounded = QueryFrontWheelGrounded();
            m_PhysicsFrame.RearWheelGrounded = QueryRearWheelGrounded();
            m_PhysicsFrame.Grounded = m_PhysicsFrame.FrontWheelGrounded || m_PhysicsFrame.RearWheelGrounded;
            m_PhysicsFrame.BothWheelsGrounded = m_PhysicsFrame.FrontWheelGrounded && m_PhysicsFrame.RearWheelGrounded;
            m_PhysicsFrame.SingleWheelGrounded = m_PhysicsFrame.Grounded && !m_PhysicsFrame.BothWheelsGrounded;

            Rigidbody rb = bikePreCon != null ? bikePreCon.bikeRigigbody : null;
            if (rb != null)
            {
                m_PhysicsFrame.Velocity = rb.velocity;
                m_PhysicsFrame.Speed = rb.velocity.magnitude;
                m_PhysicsFrame.ForwardSpeed = Vector3.Dot(rb.velocity, transform.forward);
                m_PhysicsFrame.VerticalSpeed = rb.velocity.y;
            }
            else
            {
                m_PhysicsFrame.Velocity = Vector3.zero;
                m_PhysicsFrame.Speed = 0f;
                m_PhysicsFrame.ForwardSpeed = 0f;
                m_PhysicsFrame.VerticalSpeed = 0f;
            }
        }

        private void RefreshUpdateFrame(float deltaTime)
        {
            m_UpdateFrame.Valid = true;
            m_UpdateFrame.DeltaTime = deltaTime;
            m_UpdateFrame.Grounded = QueryGrounded();

            Rigidbody rb = bikePreCon != null ? bikePreCon.bikeRigigbody : null;
            if (rb != null)
            {
                m_UpdateFrame.ForwardSpeed = Vector3.Dot(rb.velocity, transform.forward);
                m_UpdateFrame.Speed = rb.velocity.magnitude;
            }
            else
            {
                m_UpdateFrame.ForwardSpeed = 0f;
                m_UpdateFrame.Speed = 0f;
            }
        }

        /// <summary> 双轮均离地。 </summary>
        private bool QueryFullyAirborne()
        {
            return !QueryGrounded();
        }

        /// <summary> 前后轴各至少一轮接地。 </summary>
        private bool QueryBothWheelsGrounded()
        {
            return QueryFrontWheelGrounded() && QueryRearWheelGrounded();
        }

        private bool QueryFrontWheelGrounded()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return false;

            foreach (WheelCollider wheel in bikePreCon.frontWheelColliders)
            {
                if (wheel != null && wheel.isGrounded)
                    return true;
            }

            return false;
        }

        private bool QueryRearWheelGrounded()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return false;

            foreach (WheelCollider wheel in bikePreCon.rearWheelColliders)
            {
                if (wheel != null && wheel.isGrounded)
                    return true;
            }

            return false;
        }

        /// <summary> 实时查询接地（供外部 API / Control 空中判定）；帧内逻辑优先读 <see cref="m_PhysicsFrame"/> / <see cref="m_UpdateFrame"/>。 </summary>
        private bool QueryGrounded()
        {
            return QueryFrontWheelGrounded() || QueryRearWheelGrounded();
        }

        private bool IsGrounded()
        {
            if (m_PhysicsFrame.Valid)
            {
                return m_PhysicsFrame.Grounded;
            }

            if (m_UpdateFrame.Valid)
            {
                return m_UpdateFrame.Grounded;
            }

            return QueryGrounded();
        }
    }
}
