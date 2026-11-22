using System;
using System.Collections.Generic;

namespace MainGame
{
    /// <summary>
    /// 将配置表 <see cref="DRMiniGame.LogicId"/> 映射到小游戏实体逻辑类型。
    /// </summary>
    public static class MiniGameRegistry
    {
        private static readonly Dictionary<int, Type> s_LogicTypeById = new Dictionary<int, Type>
        {
            { MiniGameLogicIds.Pickup, typeof(PickupMiniGameEntity) },
            { MiniGameLogicIds.KickBall, typeof(KickBallMiniGameEntity) },
            { MiniGameLogicIds.TimeLimitedTrigger, typeof(TimeLimitedTriggerMiniGameEntity) },
            { MiniGameLogicIds.DropItem, typeof(DropItemMiniGameEntity) },
            { MiniGameLogicIds.CableTransferTower, typeof(CableTransferTowerMiniGameEntity) },
            { MiniGameLogicIds.StandingPlatform, typeof(StandingPlatformMiniGameEntity) },
            { MiniGameLogicIds.AchievementTrigger, typeof(AchievementTriggerMiniGameEntity) },
            { MiniGameLogicIds.TotalTimeLimitedTrigger, typeof(TotalTimeLimitedTriggerMiniGameEntity) },
            { MiniGameLogicIds.WaypointCollider, typeof(MiniGameWaypointColliderEntity) },
            { MiniGameLogicIds.CableTransferLinkEffect, typeof(CableTransferTowerCableEffectEntity) },
            { MiniGameLogicIds.GoldPickupEffect, typeof(GoldPickupEffectEntity) },
            { MiniGameLogicIds.FogEffect, typeof(FogEffectEntity) },
            { MiniGameLogicIds.RollingStoneTrigger, typeof(RollingStoneTriggerMiniGameEntity) },
            { MiniGameLogicIds.RollingStone, typeof(RollingStoneMiniGameEntity) },
            { MiniGameLogicIds.SpawnPoint, typeof(SpawnPointMiniGameEntity) },
            { MiniGameLogicIds.TimedKickBall, typeof(TimedKickBallMiniGameEntity) },
            { MiniGameLogicIds.StuntScoring, typeof(StuntScoringMiniGameEntity) },
        };

        public static int ResolveLogicId(DRMiniGame config)
        {
            if (config == null)
            {
                return 0;
            }

            return config.LogicId > 0 ? config.LogicId : config.Id;
        }

        public static bool TryGetLogicType(DRMiniGame config, out Type logicType)
        {
            logicType = null;
            if (config == null)
            {
                return false;
            }

            return TryGetLogicType(ResolveLogicId(config), out logicType);
        }

        public static bool TryGetLogicType(int logicId, out Type logicType)
        {
            return s_LogicTypeById.TryGetValue(logicId, out logicType);
        }
    }
}
