using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 路径点碰撞体实体，复用 <see cref="MiniGameEnum.路近点触发器"/> 的视觉资源。
    /// 对应 <see cref="MiniGameLogicIds.WaypointCollider"/>。
    /// </summary>
    public sealed class MiniGameWaypointColliderEntity : Entity
    {
        private MiniGameWaypointColliderEntityData m_Data;
        private MiniGameWaypointTrigger m_Relay;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_Data = userData as MiniGameWaypointColliderEntityData;
            if (m_Data == null)
            {
                Log.Error("{0}: userData is not {1}.", nameof(MiniGameWaypointColliderEntity), nameof(MiniGameWaypointColliderEntityData));
                return;
            }

            CachedTransform.localScale = m_Data.Scale;
            BindRelay();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            UnbindRelay();
            m_Data = null;
            base.OnHide(isShutdown, userData);
        }

        private void BindRelay()
        {
            if (m_Data?.Host == null)
            {
                return;
            }

            Collider collider = GetComponent<Collider>();
            if (collider == null)
            {
                Log.Warning("{0}: missing trigger collider.", nameof(MiniGameWaypointColliderEntity));
                return;
            }

            m_Relay = collider.GetComponent<MiniGameWaypointTrigger>();
            if (m_Relay == null)
            {
                m_Relay = collider.gameObject.AddComponent<MiniGameWaypointTrigger>();
            }

            m_Relay.Bind(m_Data.Host, m_Data.WaypointIndex);
        }

        private void UnbindRelay()
        {
            if (m_Relay != null)
            {
                m_Relay.Unbind();
            }
        }
    }
}
