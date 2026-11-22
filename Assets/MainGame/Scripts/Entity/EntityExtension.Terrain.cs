using UnityGameFramework.Runtime;

namespace MainGame
{
    public static partial class EntityExtension
    {
        /// <summary>
        /// 按 Manifest 登记的资源路径 Show 地形块实体（Terrain 组，Hide 后可被对象池复用）。
        /// </summary>
        public static void ShowTerrainChunkEntity(
            this EntityComponent entityComponent,
            TerrainChunkEntityData data,
            string entityAssetPath)
        {
            if (entityComponent == null || data == null)
            {
                Log.Warning("ShowTerrainChunkEntity: invalid argument.");
                return;
            }

            if (string.IsNullOrEmpty(entityAssetPath))
            {
                Log.Warning("ShowTerrainChunkEntity: entityAssetPath is empty for chunk {0}.", data.ChunkCoord);
                return;
            }

            entityComponent.ShowEntity(
                data.Id,
                typeof(TerrainChunkEntity),
                entityAssetPath,
                Constant.EntityGroup.Terrain,
                Constant.AssetPriority.Other,
                data);
        }

        /// <summary>
        /// Show 地形边界墙（Terrain 组，同一预制体多实例，按稳定 Id 区分）。
        /// </summary>
        public static void ShowTerrainBoundaryWallEntity(
            this EntityComponent entityComponent,
            TerrainBoundaryWallEntityData data)
        {
            if (entityComponent == null || data == null)
            {
                Log.Warning("ShowTerrainBoundaryWallEntity: invalid argument.");
                return;
            }

            entityComponent.ShowEntity(
                data.Id,
                typeof(TerrainBoundaryWallEntity),
                AssetUtility.GetTerrainBoundaryWallPrefab(),
                Constant.EntityGroup.Terrain,
                Constant.AssetPriority.Other,
                data);
        }

        /// <summary>
        /// 按 GF 实体资源路径（完整 Asset 路径）获取已 Show 的地形块逻辑实体。
        /// </summary>
        public static bool TryGetTerrainChunkEntity(
            this EntityComponent entityComponent,
            string entityAssetPath,
            out TerrainChunkEntity terrainChunkEntity)
        {
            terrainChunkEntity = null;
            if (entityComponent == null || string.IsNullOrEmpty(entityAssetPath))
            {
                return false;
            }

            if (!entityComponent.HasEntity(entityAssetPath))
            {
                return false;
            }

            UnityGameFramework.Runtime.Entity entity = entityComponent.GetEntity(entityAssetPath);
            if (entity == null)
            {
                return false;
            }

            terrainChunkEntity = entityComponent.GetGameEntity(entity.Id) as TerrainChunkEntity;
            return terrainChunkEntity != null;
        }

        /// <summary>
        /// 按稳定实体 Id 获取已 Show 的地形块逻辑实体。
        /// </summary>
        public static bool TryGetTerrainChunkEntity(
            this EntityComponent entityComponent,
            int entityId,
            out TerrainChunkEntity terrainChunkEntity)
        {
            terrainChunkEntity = null;
            if (entityComponent == null || !entityComponent.HasEntity(entityId))
            {
                return false;
            }

            terrainChunkEntity = entityComponent.GetGameEntity(entityId) as TerrainChunkEntity;
            return terrainChunkEntity != null;
        }
    }
}
