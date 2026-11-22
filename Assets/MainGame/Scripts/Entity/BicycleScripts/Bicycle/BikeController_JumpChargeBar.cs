using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BikeController
    {
        private static readonly Vector3 JumpChargeBarWorldOffset = new Vector3(0f, 1.5f, 0f);

        private int m_JumpChargeBarEntityId;
        private bool m_HasJumpChargeBar;

        private void TryShowJumpChargeBar()
        {
            if (m_HasJumpChargeBar || m_CurrentRider == null || GameEntry.Entity == null)
            {
                return;
            }

            if (GameEntry.UI == null || GameEntry.UI.WorldUIRoot == null)
            {
                Log.Warning("Cannot show jump charge bar: WorldUIRoot is not assigned.");
                return;
            }

            m_JumpChargeBarEntityId = CommonUtility.TemporaryId;
            JumpChargeBarEntityData data = new JumpChargeBarEntityData(m_JumpChargeBarEntityId)
            {
                Target = m_CurrentRider.CachedTransform,
                Bike = this,
                WorldOffset = JumpChargeBarWorldOffset,
            };

            GameEntry.Entity.ShowJumpChargeBar(data);
            m_HasJumpChargeBar = true;
        }

        private void TryHideJumpChargeBar()
        {
            if (!m_HasJumpChargeBar || GameEntry.Entity == null)
            {
                return;
            }

            GameEntry.Entity.HideEntity(m_JumpChargeBarEntityId);
            m_HasJumpChargeBar = false;
            m_JumpChargeBarEntityId = 0;
        }

        internal void CancelBunnyHopCharge()
        {
            m_isChargingJump = false;
            m_shouldJump = false;
            m_bunnyHopCharge = 0f;
            m_bunnyHopAnimatorJumpPending = false;
            m_bunnyHopAnimatorJumpChargeNormalized = 0f;
            TryHideJumpChargeBar();
        }
    }
}
