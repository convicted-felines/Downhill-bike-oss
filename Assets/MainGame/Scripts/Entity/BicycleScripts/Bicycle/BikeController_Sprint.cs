using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        private float m_SprintCharge;
        private bool m_IsSprinting;

        /// <summary> 当前冲刺蓄力值。 </summary>
        public float SprintCharge => m_SprintCharge;

        /// <summary> 最大冲刺蓄力值（来自预制体配置）。 </summary>
        public float MaxSprintCharge => bikePreCon != null ? bikePreCon.maxSprintCharge : 0f;

        /// <summary> 冲刺蓄力进度（0~1）。 </summary>
        public float SprintChargeNormalized
        {
            get
            {
                float max = MaxSprintCharge;
                return max > 1e-5f ? Mathf.Clamp01(m_SprintCharge / max) : 0f;
            }
        }

        /// <summary> 是否处于冲刺状态。 </summary>
        public bool IsSprinting => m_IsSprinting;

        /// <summary> 蓄力是否已满，可按下 R 进入冲刺。 </summary>
        public bool IsSprintChargeFull
        {
            get
            {
                float max = MaxSprintCharge;
                return max > 1e-5f && m_SprintCharge >= max - 1e-4f;
            }
        }

        /// <summary> 增加冲刺蓄力（供特技奖励等扩展）；不会超过最大值。 </summary>
        public void AddSprintCharge(float amount)
        {
            if (amount <= 0f || bikePreCon == null)
            {
                return;
            }

            float max = bikePreCon.maxSprintCharge;
            if (max <= 0f)
            {
                return;
            }

            m_SprintCharge = Mathf.Clamp(m_SprintCharge + amount, 0f, max);
        }

        internal void UpdateSprintCharge(float deltaTime)
        {
            if (!m_IsRiding || bikePreCon == null || deltaTime <= 0f)
            {
                return;
            }

            if (m_IsSprinting)
            {
                DrainSprintCharge(deltaTime);
                return;
            }

            RecoverSprintCharge(deltaTime);
            TryStartSprintFromInput();
        }

        internal void ResetSprintCharge()
        {
            m_IsSprinting = false;
            m_SprintCharge = 0f;
        }

        private void RecoverSprintCharge(float deltaTime)
        {
            float recoverPerSecond = bikePreCon.sprintChargeRecoverPerSecond;
            if (recoverPerSecond <= 0f)
            {
                return;
            }

            float max = bikePreCon.maxSprintCharge;
            if (max <= 0f)
            {
                return;
            }

            m_SprintCharge = Mathf.Clamp(m_SprintCharge + recoverPerSecond * deltaTime, 0f, max);
        }

        private void DrainSprintCharge(float deltaTime)
        {
            float drainPerSecond = bikePreCon.sprintChargeDrainPerSecond;
            if (IsForwardInputHeld())
            {
                drainPerSecond += bikePreCon.sprintChargeForwardExtraDrainPerSecond;
            }

            if (drainPerSecond <= 0f)
            {
                return;
            }

            m_SprintCharge = Mathf.Max(0f, m_SprintCharge - drainPerSecond * deltaTime);
            if (m_SprintCharge <= 1e-4f)
            {
                m_SprintCharge = 0f;
                StopSprint();
            }
        }

        private void TryStartSprintFromInput()
        {
            if (GameEntry.Control == null || !GameEntry.Control.GetKeyDown(KeyCode.R))
            {
                return;
            }

            if (!IsSprintChargeFull)
            {
                return;
            }

            m_IsSprinting = true;
        }

        private void StopSprint()
        {
            m_IsSprinting = false;
        }

        private bool IsForwardInputHeld()
        {
            return m_forwardValue > 0.01f;
        }
    }
}
