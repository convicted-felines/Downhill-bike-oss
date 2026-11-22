using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 地形边界墙实体：碰撞墙预制体，按滑动窗口外缘 Show/Hide，Hide 后进入 Terrain 组对象池。
    /// </summary>
    public sealed class TerrainBoundaryWallEntity : Entity
    {
        public TerrainChunkCoord ChunkCoord { get; private set; }

        public TerrainBoundaryEdge Edge { get; private set; }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            TerrainBoundaryWallEntityData data = userData as TerrainBoundaryWallEntityData;
            if (data == null)
            {
                Log.Error("{0}: userData is not TerrainBoundaryWallEntityData.", GetType().Name);
                return;
            }

            ChunkCoord = data.ChunkCoord;
            Edge = data.Edge;
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            ChunkCoord = default;
            Edge = TerrainBoundaryEdge.South;
            base.OnHide(isShutdown, userData);
        }
    }
}
