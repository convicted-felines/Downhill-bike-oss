using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 限时/总计时玩法的路径点数据，由场景 Spot 导出至 Manifest，运行时用于生成路径点实体。
    /// </summary>
    [System.Serializable]
    public struct MiniGameSpotWaypointData
    {
        [SerializeField]
        private Vector3 m_Position;

        [SerializeField]
        private Quaternion m_Rotation;

        [SerializeField]
        private Vector3 m_Scale;

        public Vector3 Position => m_Position;

        public Quaternion Rotation => m_Rotation;

        public Vector3 Scale => m_Scale;

        public MiniGameSpotWaypointData(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            m_Position = position;
            m_Rotation = rotation;
            m_Scale = scale;
        }
    }
}
