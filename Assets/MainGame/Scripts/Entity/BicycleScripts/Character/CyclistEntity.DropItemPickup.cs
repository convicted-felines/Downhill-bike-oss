using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class CyclistEntity
    {
        private DropItemMiniGameEntity m_NearbyDropItem;
        private DropItemMiniGameEntity m_CarriedDropItem;

        public DropItemMiniGameEntity CarriedDropItem => m_CarriedDropItem;

        public bool IsWalkingState => cyclistState == CyclistState.行走;

        public bool IsRidingState => cyclistState == CyclistState.骑行;

        public bool CanRegisterDropItemProximity =>
            (IsWalkingState || IsRidingState) && m_CarriedDropItem == null;

        public bool CanPickupNearbyDropItem =>
            CanRegisterDropItemProximity && m_NearbyDropItem != null;

        public bool CanDropCarriedItem => IsWalkingState && m_CarriedDropItem != null;

        public void PollDropItemPickupInput()
        {
            if (GameEntry.Control == null)
            {
                return;
            }

            if (GameEntry.Control.GetKeyDown(KeyCode.A))
            {
                TryPickupNearbyDropItem();
            }
        }

        public void RegisterNearbyDropItem(DropItemMiniGameEntity dropItem)
        {
            if (dropItem == null || m_CarriedDropItem != null || m_CarriedDropItem == dropItem)
            {
                return;
            }

            m_NearbyDropItem = dropItem;
        }

        public void UnregisterNearbyDropItem(DropItemMiniGameEntity dropItem)
        {
            if (dropItem == null || m_NearbyDropItem != dropItem)
            {
                return;
            }

            m_NearbyDropItem = null;
        }

        public bool TryPickupNearbyDropItem()
        {
            if (!CanPickupNearbyDropItem)
            {
                return false;
            }

            Transform attachPoint = CyclistPrefabConfig != null ? CyclistPrefabConfig.DropItemAttachTransform : null;
            if (attachPoint == null)
            {
                Log.Warning("{0}: DropItemAttachTransform is not assigned.", name);
                return false;
            }

            DropItemMiniGameEntity dropItem = m_NearbyDropItem;
            if (dropItem == null || !dropItem.TryBeginPickup(this, attachPoint))
            {
                return false;
            }

            m_NearbyDropItem = null;
            m_CarriedDropItem = dropItem;
            return true;
        }

        public bool TryDropCarriedItemInPlace()
        {
            if (!CanDropCarriedItem)
            {
                return false;
            }

            return DropCarriedItemInPlaceInternal();
        }

        internal void ForceDropCarriedItemIfAny()
        {
            DropCarriedItemInPlaceInternal();
        }

        private bool DropCarriedItemInPlaceInternal()
        {
            if (m_CarriedDropItem == null)
            {
                return false;
            }

            DropItemMiniGameEntity dropItem = m_CarriedDropItem;
            m_CarriedDropItem = null;
            dropItem.DropInPlace(this);
            return true;
        }

        internal void NotifyDropItemPickupReleased(DropItemMiniGameEntity dropItem)
        {
            if (m_CarriedDropItem == dropItem)
            {
                m_CarriedDropItem = null;
            }
        }

        private void ClearDropItemNearbyState()
        {
            m_NearbyDropItem = null;
        }
    }
}
