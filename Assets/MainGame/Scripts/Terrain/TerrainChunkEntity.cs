using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 地形块实体逻辑：实体资源即为 <c>Model/Terrain/prefab/Terrain_(X,0,Z)</c> 预制体本身，Hide 后整棵进入 GF 对象池复用。
    /// </summary>
    public sealed class TerrainChunkEntity : Entity
    {
        public TerrainChunkCoord ChunkCoord { get; private set; }

        public string PrefabAssetName { get; private set; }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            TerrainChunkEntityData data = userData as TerrainChunkEntityData;
            if (data == null)
            {
                Log.Error("{0}: userData is not TerrainChunkEntityData.", GetType().Name);
                return;
            }

            ChunkCoord = data.ChunkCoord;
            PrefabAssetName = data.PrefabAssetName;
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            ChunkCoord = default;
            PrefabAssetName = null;
            base.OnHide(isShutdown, userData);
        }
    }
}
