using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在关卡预制体根或子物体：Inspector 配置本关引用与参数；实体通过 <see cref="LevelEntityBase.PrefabLevelConfig"/> 读取。
    /// </summary>
    public abstract class LevelEntityConfigBase : MonoBehaviour
    {
        [Tooltip("通关金币奖励基数，0 表示不在预制体层覆盖。")]
        [SerializeField]
        private int m_GoldReward;

        [Tooltip("TerrainChunkManifest.Entries 数组下标；0 表示 Entries[0]。负数表示不单独创建地形（自由模式请保持负数，走流式加载）。")]
        [SerializeField]
        private int m_TerrainId = -1;

        [Tooltip("TerrainId >= 0 时使用的地形清单；可与自由模式共用同一份 TerrainChunkManifest。")]
        [SerializeField]
        private TerrainChunkManifest m_TerrainManifest;

        public int GoldReward => Mathf.Max(0, m_GoldReward);

        /// <summary>
        /// 地形在 <see cref="TerrainChunkManifest.Entries"/> 中的数组下标（含 0）；
        /// 负数表示本关不单独创建地形。
        /// </summary>
        public int TerrainId => m_TerrainId;

        public TerrainChunkManifest TerrainManifest => m_TerrainManifest;
    }
}
