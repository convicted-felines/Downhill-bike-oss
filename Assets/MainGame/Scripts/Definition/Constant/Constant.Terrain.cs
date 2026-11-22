namespace MainGame
{
    public static partial class Constant
    {
        public static class Terrain
        {
            /// <summary>单块地形边长（米）。Prefab 命名、流式坐标、TerrainData Scale 均与此一致。</summary>
            public const float ChunkSize = 1000f;

            /// <summary>与 TerrainData.preset 中 m_Heightmap.m_Resolution 一致。</summary>
            public const int HeightmapResolution = 513;

            /// <summary>TerrainData.m_Heightmap.m_Scale.x/z，满足 (HeightmapResolution - 1) * Scale = ChunkSize。</summary>
            public const float TerrainDataScaleXZ = ChunkSize / (HeightmapResolution - 1);

            public const int ActiveRadius = 1;
            public const float HideDelaySeconds = 6f;
            public const int ChunkEntityTypeId = 3001;

            /// <summary>边界墙实体类型 Id（不走 Entity 表，Show 时直接指定资源路径）。</summary>
            public const int BoundaryWallEntityTypeId = 3002;

            /// <summary>边界墙预制体文件名（位于 Model/Terrain/prefab）。</summary>
            public const string BoundaryWallAssetName = "边界墙";

            /// <summary>边界墙碰撞体中心高度；预制体 BoxCollider 高度约 100，中心取 50 使底部贴近地面。</summary>
            public const float BoundaryWallCenterY = 50f;
        }
    }
}
