using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 踢球玩法放置点的足球配置，由场景 Spot 导出至 Manifest。
    /// </summary>
    [System.Serializable]
    public struct MiniGameSpotKickBallBallData
    {
        [SerializeField]
        private Vector3 m_Position;

        [SerializeField]
        private Quaternion m_Rotation;

        [SerializeField]
        private Vector3 m_Scale;

        public Vector3 Position => m_Position;

        public Quaternion Rotation => m_Rotation;

        /// <summary>世界空间缩放；旧数据未写入时回退为 (1,1,1)。</summary>
        public Vector3 Scale => m_Scale.sqrMagnitude > 0.0001f ? m_Scale : Vector3.one;

        public MiniGameSpotKickBallBallData(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            m_Position = position;
            m_Rotation = rotation;
            m_Scale = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one;
        }
    }
}
