using UnityEngine;

namespace MainGame
{
    public sealed class TerrainChunkEntityData : EntityData
    {
        public TerrainChunkEntityData(int entityId) : base(entityId, Constant.Terrain.ChunkEntityTypeId)
        {
        }

        public TerrainChunkCoord ChunkCoord { get; set; }

        public string PrefabAssetName { get; set; }

        public override void Clear()
        {
            base.Clear();
            ChunkCoord = default;
            PrefabAssetName = null;
        }
    }
}
