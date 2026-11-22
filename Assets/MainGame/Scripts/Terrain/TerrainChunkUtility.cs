using UnityEngine;

namespace MainGame
{
    public static class TerrainChunkUtility
    {
        public static TerrainChunkCoord WorldToChunk(float worldX, float worldZ)
        {
            int chunkX = Mathf.FloorToInt(worldX / Constant.Terrain.ChunkSize);
            int chunkZ = Mathf.FloorToInt(worldZ / Constant.Terrain.ChunkSize);
            return new TerrainChunkCoord(chunkX, chunkZ);
        }

        public static TerrainChunkCoord WorldToChunk(Vector3 worldPosition)
        {
            return WorldToChunk(worldPosition.x, worldPosition.z);
        }

        public static Vector3 ChunkToWorldOrigin(TerrainChunkCoord coord)
        {
            return new Vector3(coord.X * Constant.Terrain.ChunkSize, 0f, coord.Z * Constant.Terrain.ChunkSize);
        }

        public static Vector3 ChunkToWorldOrigin(int chunkX, int chunkZ)
        {
            return ChunkToWorldOrigin(new TerrainChunkCoord(chunkX, chunkZ));
        }

        public static string BuildPrefabAssetName(int chunkX, int chunkZ)
        {
            return $"Terrain_({chunkX * Constant.Terrain.ChunkSize:0.00}, 0.00, {chunkZ * Constant.Terrain.ChunkSize:0.00})";
        }

        /// <summary>每块地形对应唯一、稳定的 GF 实体 Id（负数区间，与 PermanentId 正数区分）。</summary>
        public static int GetStableEntityId(TerrainChunkCoord coord)
        {
            const int offset = 512;
            return -2_000_000_000 - (coord.X + offset) * 1024 - (coord.Z + offset);
        }

        public static int GetStableEntityId(int chunkX, int chunkZ)
        {
            return GetStableEntityId(new TerrainChunkCoord(chunkX, chunkZ));
        }

        public static string BuildEntityAssetPath(TerrainChunkCoord coord)
        {
            return AssetUtility.GetTerrainChunkPrefab(BuildPrefabAssetName(coord.X, coord.Z));
        }

        public static string BuildEntityAssetPath(int chunkX, int chunkZ)
        {
            return BuildEntityAssetPath(new TerrainChunkCoord(chunkX, chunkZ));
        }

        /// <summary>每条边界墙（块坐标 + 朝向）对应唯一、稳定的 GF 实体 Id（与地形块区间分离）。</summary>
        public static int GetStableBoundaryWallEntityId(TerrainChunkCoord coord, TerrainBoundaryEdge edge)
        {
            const int offset = 512;
            return -1_900_000_000 - ((coord.X + offset) * 1024 + (coord.Z + offset)) * 4 - (int)edge;
        }

        public static void GetBoundaryWallWorldPose(
            TerrainChunkCoord coord,
            TerrainBoundaryEdge edge,
            out Vector3 position,
            out Quaternion rotation)
        {
            float size = Constant.Terrain.ChunkSize;
            float half = size * 0.5f;
            Vector3 origin = ChunkToWorldOrigin(coord);
            float y = Constant.Terrain.BoundaryWallCenterY;

            switch (edge)
            {
                case TerrainBoundaryEdge.South:
                    position = new Vector3(origin.x + half, y, origin.z);
                    rotation = Quaternion.identity;
                    break;
                case TerrainBoundaryEdge.North:
                    position = new Vector3(origin.x + half, y, origin.z + size);
                    rotation = Quaternion.identity;
                    break;
                case TerrainBoundaryEdge.West:
                    position = new Vector3(origin.x, y, origin.z + half);
                    rotation = Quaternion.Euler(0f, 90f, 0f);
                    break;
                case TerrainBoundaryEdge.East:
                    position = new Vector3(origin.x + size, y, origin.z + half);
                    rotation = Quaternion.Euler(0f, 90f, 0f);
                    break;
                default:
                    position = origin;
                    rotation = Quaternion.identity;
                    break;
            }
        }

        public static TerrainChunkCoord GetNeighborCoord(TerrainChunkCoord coord, TerrainBoundaryEdge edge)
        {
            switch (edge)
            {
                case TerrainBoundaryEdge.South:
                    return new TerrainChunkCoord(coord.X, coord.Z - 1);
                case TerrainBoundaryEdge.North:
                    return new TerrainChunkCoord(coord.X, coord.Z + 1);
                case TerrainBoundaryEdge.West:
                    return new TerrainChunkCoord(coord.X - 1, coord.Z);
                case TerrainBoundaryEdge.East:
                    return new TerrainChunkCoord(coord.X + 1, coord.Z);
                default:
                    return coord;
            }
        }

        public static bool TryParsePrefabAssetName(string assetName, out int chunkX, out int chunkZ)
        {
            chunkX = 0;
            chunkZ = 0;
            if (string.IsNullOrEmpty(assetName) || !assetName.StartsWith("Terrain_("))
            {
                return false;
            }

            int start = "Terrain_(".Length;
            int comma = assetName.IndexOf(',', start);
            int secondComma = comma >= 0 ? assetName.IndexOf(',', comma + 1) : -1;
            int end = assetName.IndexOf(')', secondComma >= 0 ? secondComma : start);
            if (comma < 0 || secondComma < 0 || end < 0)
            {
                return false;
            }

            string xText = assetName.Substring(start, comma - start).Trim();
            string zText = assetName.Substring(secondComma + 1, end - secondComma - 1).Trim();
            if (!float.TryParse(xText, out float worldX) || !float.TryParse(zText, out float worldZ))
            {
                return false;
            }

            chunkX = Mathf.RoundToInt(worldX / Constant.Terrain.ChunkSize);
            chunkZ = Mathf.RoundToInt(worldZ / Constant.Terrain.ChunkSize);
            return true;
        }
    }
}
