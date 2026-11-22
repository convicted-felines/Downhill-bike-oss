using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 小游戏开始确认触发器：将玩家进入/离开事件转发给 <see cref="ConfirmStartMiniGameEntityBase"/>。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class MiniGameStartPromptTrigger : MonoBehaviour
    {
        private ConfirmStartMiniGameEntityBase m_Owner;

        public void Bind(ConfirmStartMiniGameEntityBase owner)
        {
            m_Owner = owner;
        }

        public void Unbind()
        {
            m_Owner = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            m_Owner?.HandleStartTriggerEnter(other);
        }

        private void OnTriggerExit(Collider other)
        {
            m_Owner?.HandleStartTriggerExit(other);
        }
    }
}
