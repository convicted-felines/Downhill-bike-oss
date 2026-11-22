using System;
using System.Collections.Generic;

namespace MainGame
{
    /// <summary>
    /// 将 <see cref="DRGameLevel.EntityLogicId"/> 映射到关卡实体逻辑类型。
    /// </summary>
    public static class LevelEntityRegistry
    {
        private static readonly Dictionary<int, Type> s_LogicTypeById = new Dictionary<int, Type>
        {
            { LevelEntityLogicalTypeIds.FreeMode, typeof(FreeModeLevelEntity) },
            { LevelEntityLogicalTypeIds.Tutorial, typeof(TutorialLevelEntity) },
            { LevelEntityLogicalTypeIds.LevelGame, typeof(TrackTutorialLevelEntity) },
            { LevelEntityLogicalTypeIds.OffRoadTutorial, typeof(OffRoadTutorialLevelEntity) },
            { LevelEntityLogicalTypeIds.StuntTutorial, typeof(StuntTutorialLevelEntity) },
            { LevelEntityLogicalTypeIds.Racing, typeof(RacingLevelEntity) },
            { LevelEntityLogicalTypeIds.Parkour, typeof(ParkourLevelEntity) },
        };

        public static bool TryGetLogicType(int logicId, out Type logicType)
        {
            return s_LogicTypeById.TryGetValue(logicId, out logicType);
        }
    }
}
