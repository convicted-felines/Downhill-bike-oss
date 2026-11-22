using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在滚石触发器子触发器上，将进入事件转发给 <see cref="RollingStoneTriggerMiniGameEntity"/>。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class RollingStoneTriggerRelay : MonoBehaviour
    {
        private RollingStoneTriggerMiniGameEntity m_Owner;

        public void Bind(RollingStoneTriggerMiniGameEntity owner)
        {
            m_Owner = owner;
        }

        public void Unbind()
        {
            m_Owner = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            m_Owner?.HandleRollingStoneTriggerEnter(other);
        }
    }
}
