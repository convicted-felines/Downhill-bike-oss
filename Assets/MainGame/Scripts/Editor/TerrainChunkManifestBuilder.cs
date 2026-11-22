#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public static class TerrainChunkManifestBuilder
    {
        private const string PrefabFolder = "Assets/MainGame/Model/Terrain/prefab";

        [MenuItem("Tools/地形/重建 Chunk Manifest 从 Prefab")]
        public static void RebuildSelectedOrDefaultManifest()
        {
            TerrainChunkManifest manifest = Selection.activeObject as TerrainChunkManifest;
            if (manifest == null)
            {
                manifest = AssetDatabase.LoadAssetAtPath<TerrainChunkManifest>("Assets/MainGame/DataTables/AssetConfig/TerrainChunkManifest.asset");
            }

            if (manifest == null)
            {
                Debug.LogError("TerrainChunkManifest asset not found. Create one at Assets/MainGame/DataTables/AssetConfig/TerrainChunkManifest.asset first.");
                return;
            }

            RebuildManifest(manifest);
        }

        public static void RebuildManifest(TerrainChunkManifest manifest)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            SerializedObject serializedObject = new SerializedObject(manifest);
            SerializedProperty entriesProperty = serializedObject.FindProperty("m_Entries");
            entriesProperty.ClearArray();

            int index = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (!TerrainChunkUtility.TryParsePrefabAssetName(fileName, out int chunkX, out int chunkZ))
                {
                    continue;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    continue;
                }

                entriesProperty.InsertArrayElementAtIndex(index);
                SerializedProperty element = entriesProperty.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("m_ChunkX").intValue = chunkX;
                element.FindPropertyRelative("m_ChunkZ").intValue = chunkZ;
                element.FindPropertyRelative("m_PrefabAssetName").stringValue = fileName;
                element.FindPropertyRelative("m_TerrainPrefab").objectReferenceValue = prefab;
                index++;
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            manifest.RebuildLookup();
            EditorUtility.SetDirty(manifest);
            AssetDatabase.SaveAssets();
            Debug.Log($"TerrainChunkManifest rebuilt with {index} entries (coord → prefab name → GF entity asset path).");
        }
    }
}
#endif
