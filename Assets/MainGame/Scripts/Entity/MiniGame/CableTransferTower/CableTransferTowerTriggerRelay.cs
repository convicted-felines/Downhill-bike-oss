using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在传送塔子触发器上，将进入/停留/离开事件转发给 <see cref="CableTransferTowerMiniGameEntity"/>。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CableTransferTowerTriggerRelay : MonoBehaviour
    {
        private CableTransferTowerMiniGameEntity m_Owner;

        public void Bind(CableTransferTowerMiniGameEntity owner)
        {
            m_Owner = owner;
        }

        public void Unbind()
        {
            m_Owner = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            m_Owner?.HandleTowerTriggerEnter(other);
        }

        private void OnTriggerStay(Collider other)
        {
            m_Owner?.HandleTowerTriggerStay(other);
        }

        private void OnTriggerExit(Collider other)
        {
            m_Owner?.HandleTowerTriggerExit(other);
        }
    }
}
