using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 路径点竞速关卡配置：出生点、路径点、生成车型与需完成的圈数。
    /// <see cref="SpawnBikeType"/> 为 <see cref="BikeEnum.Unknown"/> 时使用存档中当前装备车辆。
    /// </summary>
    public class RacingLevelConfig : LevelEntityConfigBase
    {
        [SerializeField]
        private Transform m_PlayerSpawn;

        [SerializeField]
        [Tooltip("路径点父物体；将按子物体在层级中的顺序依次作为路径点（仅一层，不递归）。")]
        private Transform m_WaypointsParent;

        [SerializeField]
        [Tooltip("路径点触发半径（仅在路径点缺少碰撞体时用于自动创建 SphereCollider）。")]
        private float m_WaypointTriggerRadius = 2f;

        [SerializeField]
        [Tooltip("Unknown 表示使用存档中当前装备车辆；否则生成指定车型。")]
        private BikeEnum m_SpawnBikeType = BikeEnum.Unknown;

        [SerializeField]
        [Tooltip("需要依次经过全部路径点的圈数；最小为 1。")]
        private int m_RequiredLapCount = 1;

        public Transform PlayerSpawn => m_PlayerSpawn;

        public Transform WaypointsParent => m_WaypointsParent;

        public float WaypointTriggerRadius => Mathf.Max(0.5f, m_WaypointTriggerRadius);

        public BikeEnum SpawnBikeType => m_SpawnBikeType;

        public int RequiredLapCount => Mathf.Max(1, m_RequiredLapCount);

        public Transform[] GetWaypoints()
        {
            if (m_WaypointsParent == null)
            {
                return System.Array.Empty<Transform>();
            }

            int childCount = m_WaypointsParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<Transform>();
            }

            Transform[] waypoints = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                waypoints[i] = m_WaypointsParent.GetChild(i);
            }

            return waypoints;
        }
    }
}
