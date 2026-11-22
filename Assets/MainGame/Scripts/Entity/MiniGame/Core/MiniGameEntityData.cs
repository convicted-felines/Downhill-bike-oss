using UnityEngine;

namespace MainGame
{
    public sealed class MiniGameEntityData : EntityData
    {
        public MiniGameEntityData(int entityId, int configId) : base(entityId, configId)
        {
        }

        public MiniGameEnum MiniGameType { get; set; }

        public int SpotId { get; set; }

        /// <summary>
        /// 目标放置点 Id（如传送塔单向指向的目标 SpotId）。
        /// </summary>
        public int LinkedSpotId { get; set; }

        /// <summary>
        /// 线缆传送塔：沿线缆滑到目标塔的秒数。
        /// </summary>
        public float CableTransferDuration { get; set; }

        /// <summary>
        /// 线缆传送塔：是否配置了组装完成展示机位点。
        /// </summary>
        public bool HasShowcaseCameraPoint { get; set; }

        /// <summary>
        /// 线缆传送塔：组装完成展示机位世界坐标。
        /// </summary>
        public Vector3 ShowcaseCameraPosition { get; set; }

        /// <summary>
        /// 线缆传送塔：组装完成展示机位世界旋转。
        /// </summary>
        public Quaternion ShowcaseCameraRotation { get; set; }

        /// <summary>
        /// 线缆传送塔：组装完成展示时连接线延长秒数。
        /// </summary>
        public float CableRevealDuration { get; set; }

        /// <summary>
        /// 线缆传送塔：组装完成展示时摄像机缓动秒数。
        /// </summary>
        public float ShowcaseCameraMoveDuration { get; set; }

        public int Reward { get; set; }

        /// <summary>
        /// 弹出确认窗玩法点击开始时扣除的体力；0 表示不扣。
        /// </summary>
        public int StaminaCost { get; set; }

        /// <summary>
        /// 开始确认弹窗描述文案对应的 UITranslation 枚举；Unknown 表示不显示描述。
        /// </summary>
        public UITranslationEnum DescriptionTranslation { get; set; }

        public int RefreshTime { get; set; }

        public IMiniGameSpotHost Spot { get; set; }

        /// <summary>
        /// 由传送线缆塔创建时，所属塔的实体 Id；普通放置点为 0。
        /// </summary>
        public int TowerEntityId { get; set; }

        /// <summary>
        /// 由传送线缆塔创建时，挂载的槽位。
        /// </summary>
        public CableTransferTowerPartSlot TowerMountSlot { get; set; }

        /// <summary>
        /// 限时触发/总计时触发/限时踢球/特技计分：每段或总限时秒数。
        /// </summary>
        public float TimeLimitSeconds { get; set; }

        /// <summary>
        /// 特技计分玩法：过关所需分数。
        /// </summary>
        public int RequiredScore { get; set; }

        /// <summary>
        /// 限时触发/总计时触发：路径点列表。
        /// </summary>
        public MiniGameSpotWaypointData[] Waypoints { get; set; }

        /// <summary>
        /// 滚石触发器：生成冷却时间（秒）。
        /// </summary>
        public float RollingStoneSpawnCooldownSeconds { get; set; }

        /// <summary>
        /// 滚石触发器：滚石生成点列表。
        /// </summary>
        public MiniGameSpotRollingStoneSpawnData[] RollingStoneSpawns { get; set; }

        /// <summary>
        /// 滚石触发器：子触发器相对实体根的局部位姿与尺寸。
        /// </summary>
        public MiniGameSpotRollingStoneTriggerData RollingStoneTrigger { get; set; }

        /// <summary>
        /// 踢球玩法：足球位置/旋转/尺寸列表。
        /// </summary>
        public MiniGameSpotKickBallBallData[] KickBallBalls { get; set; }

        /// <summary>
        /// 踢球玩法：球门相对实体根的局部位姿与尺寸。
        /// </summary>
        public MiniGameSpotKickBallGoalData KickBallGoal { get; set; }

        /// <summary>
        /// 限时触发/总计时触发：玩法会话内子放置点，开始玩法时创建、结束后回收。
        /// </summary>
        public MiniGameSpotChallengeSessionEntry[] ChallengeSessionSpots { get; set; }

        public override void Clear()
        {
            base.Clear();
            MiniGameType = MiniGameEnum.Unknown;
            SpotId = 0;
            LinkedSpotId = 0;
            CableTransferDuration = 0f;
            HasShowcaseCameraPoint = false;
            ShowcaseCameraPosition = Vector3.zero;
            ShowcaseCameraRotation = Quaternion.identity;
            CableRevealDuration = 0f;
            ShowcaseCameraMoveDuration = 0f;
            Reward = 0;
            StaminaCost = 0;
            DescriptionTranslation = UITranslationEnum.Unknown;
            RefreshTime = 0;
            Spot = null;
            TowerEntityId = 0;
            TowerMountSlot = default;
            TimeLimitSeconds = 0f;
            RequiredScore = 0;
            Waypoints = null;
            RollingStoneSpawnCooldownSeconds = 0f;
            RollingStoneSpawns = null;
            RollingStoneTrigger = MiniGameSpotRollingStoneTriggerData.None;
            KickBallBalls = null;
            KickBallGoal = MiniGameSpotKickBallGoalData.None;
            ChallengeSessionSpots = null;
        }
    }
}
