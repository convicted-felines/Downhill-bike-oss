namespace MainGame
{
    public partial class BikeController
    {
        internal void TickGameplayUpdate(float elapseSeconds)
        {
            m_UpdateFrame.Valid = false;
            RefreshCapabilities();
            if (!m_Capabilities.GameplayUpdate)
            {
                return;
            }

            RefreshUpdateFrame(elapseSeconds);

            if (m_Capabilities.PlayerInput)
            {
                InputUpdate();
            }

            if (m_Capabilities.ConsumeActionInput)
            {
                TryExecutePendingInputActions();
            }

            if (m_Capabilities.VisualLean)
            {
                UpdateVisualRotation();
            }

            UpdateBikeGameplaySounds(elapseSeconds);
            UpdateSprintCharge(elapseSeconds);
        }

        internal void TickGameplayFixedUpdate()
        {
            m_PhysicsFrame.Valid = false;
            RefreshCapabilities();
            if (!m_Capabilities.PhysicsUpdate)
            {
                return;
            }

            RefreshPhysicsFrame();

            if (m_Capabilities.MotorAndSteering)
            {
                UpdateMovement();
                UpdateSteering();
            }

            if (m_Capabilities.BunnyHop)
            {
                UpdateJump();
            }

            if (m_Capabilities.AirPitchControl)
            {
                UpdateAirPitchControl();
            }

            if (m_Capabilities.EnforceRollZero)
            {
                EnforceRootRollZero();
            }

            if (m_Capabilities.StuntGroundContactCheck)
            {
                TryAbortBikeStuntByGroundContact();
            }
        }

        internal void TickWheelVisualLateUpdate()
        {
            RefreshCapabilities();
            if (m_Capabilities.WheelVisualSync)
            {
                UpdateWheelVisualsFromPhysics();
            }
        }
    }
}
