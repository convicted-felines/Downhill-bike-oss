using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 跑酷关卡配置：路径点通关、线性存档点与摔落区域。
    /// 继承 <see cref="RacingLevelConfig"/> 的出生点、路径点与车型设置；跑酷默认仅需完成 1 圈路径点。
    /// </summary>
    public sealed class ParkourLevelConfig : RacingLevelConfig
    {
        [SerializeField]
        [Tooltip("存档点父物体；按子物体在层级中的顺序线性激活，每个存档点仅可触发一次。")]
        private Transform m_CheckpointsParent;

        [SerializeField]
        [Tooltip("存档点触发半径（仅在缺少碰撞体时用于自动创建 SphereCollider）。")]
        private float m_CheckpointTriggerRadius = 2f;

        [SerializeField]
        [Tooltip("摔落碰撞体父物体；其子物体均视为摔落区域（需带 Trigger 碰撞体）。")]
        private Transform m_FallTriggersParent;

        [SerializeField]
        [Tooltip("接触摔落区域后，布偶状态持续多久再恢复至最近存档点（秒）。")]
        private float m_FallRecoverDelaySeconds = 3f;

        public Transform CheckpointsParent => m_CheckpointsParent;

        public float CheckpointTriggerRadius => Mathf.Max(0.5f, m_CheckpointTriggerRadius);

        public Transform FallTriggersParent => m_FallTriggersParent;

        public float FallRecoverDelaySeconds => Mathf.Max(0.5f, m_FallRecoverDelaySeconds);

        public Transform[] GetCheckpoints()
        {
            if (m_CheckpointsParent == null)
            {
                return System.Array.Empty<Transform>();
            }

            int childCount = m_CheckpointsParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<Transform>();
            }

            Transform[] checkpoints = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                checkpoints[i] = m_CheckpointsParent.GetChild(i);
            }

            return checkpoints;
        }

        public Transform[] GetFallTriggers()
        {
            if (m_FallTriggersParent == null)
            {
                return System.Array.Empty<Transform>();
            }

            int childCount = m_FallTriggersParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<Transform>();
            }

            Transform[] triggers = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                triggers[i] = m_FallTriggersParent.GetChild(i);
            }

            return triggers;
        }
    }
}
