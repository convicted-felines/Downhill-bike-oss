namespace MainGame
{
    /// <summary>
    /// 小游戏配置表 <see cref="DRMiniGame.LogicId"/> 编号，与配置行 Id 无关。
    /// </summary>
    public static class MiniGameLogicIds
    {
        /// <summary>拾取类：进入触发器后隐藏并发奖。</summary>
        public const int Pickup = 1;

        /// <summary>踢球玩法。</summary>
        public const int KickBall = 2;

        /// <summary>限时触发玩法。</summary>
        public const int TimeLimitedTrigger = 3;

        /// <summary>可拾取掉落物（行走状态下拾取/放下）。</summary>
        public const int DropItem = 4;

        /// <summary>传送线缆塔（组装支柱/线缆/滑轮）。</summary>
        public const int CableTransferTower = 5;

        /// <summary>站立平台（静态建筑，无玩法逻辑）。</summary>
        public const int StandingPlatform = 6;

        /// <summary>成就触发（碰撞一次解锁成就，RefreshTime=-1）。</summary>
        public const int AchievementTrigger = 7;

        /// <summary>总计时触发：单次总倒计时内触发全部路径点。</summary>
        public const int TotalTimeLimitedTrigger = 8;

        /// <summary>路径点碰撞体（限时/总计时玩法按需生成）。</summary>
        public const int WaypointCollider = 9;

        /// <summary>传送塔线缆视觉效果（LineRenderer，仅代码内生成，无配置表行）。</summary>
        public const int CableTransferLinkEffect = 100;

        /// <summary>金币拾取粒子特效（仅代码内生成，无配置表行）。</summary>
        public const int GoldPickupEffect = 101;

        /// <summary>踢球进门雾气特效（仅代码内生成，无配置表行）。</summary>
        public const int FogEffect = 102;

        /// <summary>滚石触发器：玩家进入后在配置点生成滚石。</summary>
        public const int RollingStoneTrigger = 10;

        /// <summary>滚石：物理滚落，撞击玩家后使其进入布偶摔落状态。</summary>
        public const int RollingStone = 11;

        /// <summary>出生点：玩家确认后设为自由模式默认出生位置。</summary>
        public const int SpawnPoint = 12;

        /// <summary>限时踢球玩法：确认后生成踢球实体并倒计时。</summary>
        public const int TimedKickBall = 14;

        /// <summary>特技计分玩法：确认后限时累计完整特技分数。</summary>
        public const int StuntScoring = 15;
    }
}
