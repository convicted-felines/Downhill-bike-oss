using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在传送线缆塔预制体上，配置触发器与各部件槽位根节点。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CableTransferTowerMiniGamePrefabConfig : MonoBehaviour
    {
        [SerializeField]
        private Collider m_Trigger;

        [SerializeField]
        private Transform m_PostRoot;

        [SerializeField]
        private Transform m_CableRoot;

        [SerializeField]
        private Transform m_PulleyRoot;

        [SerializeField]
        private Transform m_TeleportRoot;

        [SerializeField]
        [Tooltip("线缆传送时角色根节点相对传送点（HandGripTarget）的局部偏移，可在 Inspector 中微调。")]
        private Vector3 m_CyclistRootOffsetFromTeleport;

        public Collider Trigger => m_Trigger;

        public Transform TeleportRoot => m_TeleportRoot != null ? m_TeleportRoot : transform;

        public Vector3 CyclistRootOffsetFromTeleport => m_CyclistRootOffsetFromTeleport;

        public Transform GetSlotRoot(CableTransferTowerPartSlot slot)
        {
            switch (slot)
            {
                case CableTransferTowerPartSlot.Post:
                    return m_PostRoot;
                case CableTransferTowerPartSlot.Cable:
                    return m_CableRoot;
                case CableTransferTowerPartSlot.Pulley:
                    return m_PulleyRoot;
                default:
                    return null;
            }
        }

        public bool TryResolveMissingReferences()
        {
            if (m_Trigger == null)
            {
                m_Trigger = FindTriggerCollider();
            }

            if (m_PostRoot == null)
            {
                m_PostRoot = FindChildTransform("postRoot", "塔身");
            }

            if (m_CableRoot == null)
            {
                m_CableRoot = FindChildTransform("cableRoot", "塔顶");
            }

            if (m_PulleyRoot == null)
            {
                m_PulleyRoot = FindChildTransform("pulleyRoot", "滑轮");
            }

            if (m_TeleportRoot == null)
            {
                m_TeleportRoot = FindChildTransform("teleportRoot", "传送点");
            }

            return m_Trigger != null && m_PostRoot != null && m_CableRoot != null && m_PulleyRoot != null;
        }

        private Collider FindTriggerCollider()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider != null && collider.isTrigger)
                {
                    return collider;
                }
            }

            return null;
        }

        private Transform FindChildTransform(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Transform child = transform.Find(names[i]);
                if (child != null)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
