using System;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public static partial class EntityExtension
    {
        /// <summary>
        /// 创建关卡实体：预制体位于 <c>Assets/MainGame/Entities/Levels/</c>，根或子物体上须挂
        /// <see cref="LevelEntityConfigBase"/>。
        /// </summary>
        public static void ShowLevelEntity(this EntityComponent entityComponent, Type logicType, LevelEntityBootstrapData data)
        {
            if (entityComponent == null || logicType == null || data == null)
            {
                Log.Warning("ShowLevelEntity: invalid argument.");
                return;
            }

            if (string.IsNullOrEmpty(data.PrefabAssetName))
            {
                Log.Warning("ShowLevelEntity: PrefabAssetName is empty.");
                return;
            }

            string assetPath = AssetUtility.GetLevelEntityPrefab(data.PrefabAssetName);
            entityComponent.ShowEntity(data.Id, logicType, assetPath, Constant.EntityGroup.Level, Constant.AssetPriority.Other, data);
        }
    }
}
