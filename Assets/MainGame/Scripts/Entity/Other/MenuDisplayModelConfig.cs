using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在 <c>MenuDisplayModel</c> 预制体根节点：配置菜单展示用地形（与关卡 <see cref="LevelEntityConfigBase"/> 同约定）。
    /// </summary>
    public sealed class MenuDisplayModelConfig : MonoBehaviour
    {
        [Tooltip("TerrainChunkManifest.Entries 数组下标；0 表示 Entries[0]。负数表示不创建地形。")]
        [SerializeField]
        private int m_TerrainId = -1;

        [Tooltip("TerrainId >= 0 时使用的地形清单。")]
        [SerializeField]
        private TerrainChunkManifest m_TerrainManifest;

        /// <summary>
        /// 地形在 <see cref="TerrainChunkManifest.Entries"/> 中的数组下标（含 0）；
        /// 负数表示不创建地形。
        /// </summary>
        public int TerrainId => m_TerrainId;

        public TerrainChunkManifest TerrainManifest => m_TerrainManifest;
    }
}
