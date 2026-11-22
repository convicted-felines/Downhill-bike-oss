using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 挂在关卡预制体子物体上，将 Trigger 碰撞转发给 <see cref="LevelEntityBase"/>。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class LevelEntityTriggerRelay : MonoBehaviour
    {
        [SerializeField]
        private LevelEntityBase m_LevelEntity;

        public void BindLevelEntity(LevelEntityBase levelEntity)
        {
            m_LevelEntity = levelEntity;
        }

        public LevelEntityBase LevelEntity => m_LevelEntity;

        private void OnTriggerEnter(Collider other)
        {
            if (m_LevelEntity == null)
            {
                return;
            }

            m_LevelEntity.OnLevelTriggerRelay(this, other);
        }
    }
}
