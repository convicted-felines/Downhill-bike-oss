using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 滚石触发器放置点的滚石生成配置，由场景 Spot 导出至 Manifest。
    /// </summary>
    [System.Serializable]
    public struct MiniGameSpotRollingStoneSpawnData
    {
        [SerializeField]
        private Vector3 m_Position;

        [SerializeField]
        private Quaternion m_Rotation;

        [SerializeField]
        private Vector3 m_Scale;

        [SerializeField]
        private MiniGameEnum m_RockType;

        [SerializeField]
        [Min(0f)]
        private float m_InitialSpeed;

        [SerializeField]
        private Vector3 m_VelocityDirection;

        public Vector3 Position => m_Position;

        public Quaternion Rotation => m_Rotation;

        /// <summary>世界空间缩放；旧数据未写入时回退为 (1,1,1)。</summary>
        public Vector3 Scale => m_Scale.sqrMagnitude > 0.0001f ? m_Scale : Vector3.one;

        public MiniGameEnum RockType => m_RockType;

        public float InitialSpeed => m_InitialSpeed;

        public Vector3 VelocityDirection => m_VelocityDirection;

        public MiniGameSpotRollingStoneSpawnData(
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            MiniGameEnum rockType,
            float initialSpeed,
            Vector3 velocityDirection)
        {
            m_Position = position;
            m_Rotation = rotation;
            m_Scale = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one;
            m_RockType = rockType;
            m_InitialSpeed = initialSpeed;
            m_VelocityDirection = velocityDirection.sqrMagnitude > 0.0001f
                ? velocityDirection.normalized
                : Vector3.zero;
        }

        public Vector3 ResolveInitialVelocity()
        {
            if (m_InitialSpeed <= 0f)
            {
                return Vector3.zero;
            }

            Vector3 direction = m_VelocityDirection.sqrMagnitude > 0.0001f
                ? m_VelocityDirection.normalized
                : m_Rotation * Vector3.forward;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return Vector3.zero;
            }

            return direction.normalized * m_InitialSpeed;
        }
    }
}
