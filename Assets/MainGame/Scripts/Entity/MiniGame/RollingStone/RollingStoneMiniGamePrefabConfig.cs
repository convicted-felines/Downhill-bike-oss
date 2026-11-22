using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在滚石预制体上，配置刚体引用与存在时长等参数。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RollingStoneMiniGamePrefabConfig : MonoBehaviour
    {
        [SerializeField]
        private Rigidbody m_Rigidbody;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("滚石生成后自动消失的秒数。")]
        private float m_LifetimeSeconds = 30f;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("撞击玩家所需的最小速度（米/秒）。")]
        private float m_MinImpactSpeed = 2f;

        public Rigidbody Rigidbody => m_Rigidbody;

        public float LifetimeSeconds => m_LifetimeSeconds;

        public float MinImpactSpeed => m_MinImpactSpeed;

        public bool TryResolveMissingReferences()
        {
            if (m_Rigidbody == null)
            {
                m_Rigidbody = GetComponentInChildren<Rigidbody>(true);
            }

            return m_Rigidbody != null;
        }
    }
}
