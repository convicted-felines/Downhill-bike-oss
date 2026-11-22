using System;
using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    [Serializable]
    public sealed class TerrainChunkManifestEntry
    {
        [SerializeField]
        private int m_ChunkX;

        [SerializeField]
        private int m_ChunkZ;

        [SerializeField]
        [Tooltip("与 Assets/MainGame/Model/Terrain/prefab 下 Prefab 文件名一致，用于 GF 按资源名 Show/Get。")]
        private string m_PrefabAssetName;

        [SerializeField]
        private GameObject m_TerrainPrefab;

        public int ChunkX => m_ChunkX;

        public int ChunkZ => m_ChunkZ;

        public GameObject TerrainPrefab => m_TerrainPrefab;

        public TerrainChunkCoord Coord => new TerrainChunkCoord(m_ChunkX, m_ChunkZ);

        /// <summary>Prefab 文件名（不含路径），如 Terrain_(0.00, 0.00, 0.00)。</summary>
        public string PrefabAssetName
        {
            get
            {
                if (!string.IsNullOrEmpty(m_PrefabAssetName))
                {
                    return m_PrefabAssetName;
                }

                return m_TerrainPrefab != null ? m_TerrainPrefab.name : string.Empty;
            }
        }

        /// <summary>GF 实体资源完整路径，用于 ShowEntity / HasEntity / GetEntity。</summary>
        public string EntityAssetPath => AssetUtility.GetTerrainChunkPrefab(PrefabAssetName);
    }

    [CreateAssetMenu(menuName = "Bike/Terrain Chunk Manifest", fileName = "TerrainChunkManifest")]
    public sealed class TerrainChunkManifest : ScriptableObject
    {
        [SerializeField]
        private List<TerrainChunkManifestEntry> m_Entries = new List<TerrainChunkManifestEntry>();

        private Dictionary<TerrainChunkCoord, TerrainChunkManifestEntry> m_Lookup;
        private Dictionary<string, TerrainChunkManifestEntry> m_AssetPathLookup;

        public IReadOnlyList<TerrainChunkManifestEntry> Entries => m_Entries;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            m_Lookup = new Dictionary<TerrainChunkCoord, TerrainChunkManifestEntry>();
            m_AssetPathLookup = new Dictionary<string, TerrainChunkManifestEntry>();
            for (int i = 0; i < m_Entries.Count; i++)
            {
                TerrainChunkManifestEntry entry = m_Entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.PrefabAssetName))
                {
                    continue;
                }

                m_Lookup[entry.Coord] = entry;
                m_AssetPathLookup[entry.EntityAssetPath] = entry;
            }
        }

        public bool TryGetEntry(TerrainChunkCoord coord, out TerrainChunkManifestEntry entry)
        {
            if (m_Lookup == null)
            {
                RebuildLookup();
            }

            return m_Lookup.TryGetValue(coord, out entry);
        }

        /// <summary>
        /// 按 <see cref="Entries"/> 数组下标取条目（关卡配置 <c>TerrainId</c> 直接对应此下标）。
        /// </summary>
        public bool TryGetEntryAt(int index, out TerrainChunkManifestEntry entry)
        {
            entry = null;
            if (index < 0 || index >= m_Entries.Count)
            {
                return false;
            }

            entry = m_Entries[index];
            return entry != null && !string.IsNullOrEmpty(entry.PrefabAssetName);
        }

        public bool TryGetEntryByEntityAssetPath(string entityAssetPath, out TerrainChunkManifestEntry entry)
        {
            if (m_AssetPathLookup == null)
            {
                RebuildLookup();
            }

            return m_AssetPathLookup.TryGetValue(entityAssetPath, out entry);
        }

        public bool HasChunk(TerrainChunkCoord coord)
        {
            return TryGetEntry(coord, out _);
        }
    }
}
