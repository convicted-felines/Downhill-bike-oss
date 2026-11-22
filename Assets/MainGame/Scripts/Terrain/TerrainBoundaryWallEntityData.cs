namespace MainGame
{
    public sealed class TerrainBoundaryWallEntityData : EntityData
    {
        public TerrainBoundaryWallEntityData(int entityId)
            : base(entityId, Constant.Terrain.BoundaryWallEntityTypeId)
        {
        }

        public TerrainChunkCoord ChunkCoord { get; set; }

        public TerrainBoundaryEdge Edge { get; set; }

        public override void Clear()
        {
            base.Clear();
            ChunkCoord = default;
            Edge = TerrainBoundaryEdge.South;
        }
    }
}
