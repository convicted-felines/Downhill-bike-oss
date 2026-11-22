using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 路径点触发器宿主：限时触发、总计时触发等玩法实体实现。
    /// </summary>
    public interface IMiniGameWaypointHost
    {
        void HandleWaypointTriggerEnter(int waypointIndex, Collider other);
    }

    /// <summary>    /// 路径点触发器：将玩家进入事件转发给实现 <see cref="IMiniGameWaypointHost"/> 的小游戏实体。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class MiniGameWaypointTrigger : MonoBehaviour
    {
        private IMiniGameWaypointHost m_Owner;
        private int m_WaypointIndex = -1;

        public void Bind(IMiniGameWaypointHost owner, int waypointIndex)
        {
            m_Owner = owner;
            m_WaypointIndex = waypointIndex;
        }

        public void Unbind()
        {
            m_Owner = null;
            m_WaypointIndex = -1;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_Owner == null || m_WaypointIndex < 0)
            {
                return;
            }

            m_Owner.HandleWaypointTriggerEnter(m_WaypointIndex, other);
        }
    }
}
