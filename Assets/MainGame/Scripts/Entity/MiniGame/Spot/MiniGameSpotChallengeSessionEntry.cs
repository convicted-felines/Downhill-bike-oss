using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 限时/总计时玩法会话内子放置点数据：玩法开始时创建、结束后回收，不参与流式加载。
    /// </summary>
    [System.Serializable]
    public sealed class MiniGameSpotChallengeSessionEntry
    {
        [SerializeField]
        private MiniGameEnum m_MiniGameType = MiniGameEnum.Unknown;

        [SerializeField]
        private Vector3 m_Position;

        [SerializeField]
        private Quaternion m_Rotation = Quaternion.identity;

        [SerializeField]
        private Vector3 m_Scale = Vector3.one;

        [SerializeField]
        [Min(0)]
        private int m_Reward;

        [SerializeField]
        [Min(0.1f)]
        private float m_CableTransferDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;

        [SerializeField]
        [Min(0.1f)]
        private float m_RollingStoneSpawnCooldownSeconds = MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;

        [SerializeField]
        private MiniGameSpotRollingStoneSpawnData[] m_RollingStoneSpawns =
            System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();

        [SerializeField]
        private MiniGameSpotRollingStoneTriggerData m_RollingStoneTrigger;

        [SerializeField]
        private MiniGameSpotKickBallBallData[] m_KickBallBalls =
            System.Array.Empty<MiniGameSpotKickBallBallData>();

        [SerializeField]
        private MiniGameSpotKickBallGoalData m_KickBallGoal;

        public MiniGameEnum MiniGameType => m_MiniGameType;

        public Vector3 Position => m_Position;

        public Quaternion Rotation => m_Rotation;

        public Vector3 Scale => m_Scale;

        public int Reward => m_Reward;

        public float CableTransferDuration => m_CableTransferDuration;

        public float RollingStoneSpawnCooldownSeconds => m_RollingStoneSpawnCooldownSeconds;

        public MiniGameSpotRollingStoneSpawnData[] RollingStoneSpawns =>
            m_RollingStoneSpawns ?? System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();

        public MiniGameSpotRollingStoneTriggerData RollingStoneTrigger => m_RollingStoneTrigger;

        public MiniGameSpotKickBallBallData[] KickBallBalls =>
            m_KickBallBalls ?? System.Array.Empty<MiniGameSpotKickBallBallData>();

        public MiniGameSpotKickBallGoalData KickBallGoal => m_KickBallGoal;

        public void SetData(
            MiniGameEnum miniGameType,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            int reward = 0,
            float cableTransferDuration = 0f,
            float rollingStoneSpawnCooldownSeconds = 0f,
            MiniGameSpotRollingStoneSpawnData[] rollingStoneSpawns = null,
            MiniGameSpotRollingStoneTriggerData rollingStoneTrigger = default,
            MiniGameSpotKickBallBallData[] kickBallBalls = null,
            MiniGameSpotKickBallGoalData kickBallGoal = default)
        {
            m_MiniGameType = miniGameType;
            m_Position = position;
            m_Rotation = rotation;
            m_Scale = scale;
            m_Reward = reward;
            m_CableTransferDuration = cableTransferDuration > 0f
                ? cableTransferDuration
                : MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;
            m_RollingStoneSpawnCooldownSeconds = rollingStoneSpawnCooldownSeconds > 0f
                ? rollingStoneSpawnCooldownSeconds
                : MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;
            m_RollingStoneSpawns = rollingStoneSpawns ?? System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            m_RollingStoneTrigger = rollingStoneTrigger;
            m_KickBallBalls = kickBallBalls ?? System.Array.Empty<MiniGameSpotKickBallBallData>();
            m_KickBallGoal = kickBallGoal;
        }
    }
}
