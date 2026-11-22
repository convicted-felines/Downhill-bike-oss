using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 踢球目标触发器：将球进入事件转发给 <see cref="KickBallMiniGameEntity"/>。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class MiniGameKickBallGoalTrigger : MonoBehaviour
    {
        private KickBallMiniGameEntity m_Owner;

        public void Bind(KickBallMiniGameEntity owner)
        {
            m_Owner = owner;
        }

        public void Unbind()
        {
            m_Owner = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_Owner == null || other == null)
            {
                return;
            }

            Rigidbody otherRigidbody = other.attachedRigidbody;
            if (otherRigidbody == null)
            {
                return;
            }

            m_Owner.HandleBallEnteredGoal(otherRigidbody);
        }
    }
}
