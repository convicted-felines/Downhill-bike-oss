#if UNITY_EDITOR
using System.Collections.Generic;
using MainGame;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public static class AccessorySkinnedMeshBoneBindingUtility
    {
        public const string DocPath = "Assets/MainGame/DataTables/Md/蒙皮服装饰品预制体制作规范.md";

        public static SkinnedMeshRenderer ResolveSourceRenderer(Object source)
        {
            if (source == null)
            {
                return null;
            }

            if (source is SkinnedMeshRenderer skinnedRenderer)
            {
                return skinnedRenderer;
            }

            if (source is GameObject gameObject)
            {
                return gameObject.GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            if (source is Component component)
            {
                return component.GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            return null;
        }

        public static GameObject ResolveTargetRoot(Object target)
        {
            if (target == null)
            {
                return null;
            }

            if (target is GameObject gameObject)
            {
                return gameObject;
            }

            if (target is Component component)
            {
                return component.gameObject;
            }

            return null;
        }

        public static string[] CollectBoneNames(SkinnedMeshRenderer renderer)
        {
            if (renderer == null)
            {
                return null;
            }

            Transform[] bones = renderer.bones;
            if (bones != null && bones.Length > 0)
            {
                bool hasAny = false;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null)
                    {
                        hasAny = true;
                        break;
                    }
                }

                if (hasAny)
                {
                    return ToBoneNameArray(bones);
                }
            }

            return CollectBoneNamesFromModelAsset(renderer);
        }

        /// <summary>
        /// 写入 Binding 时以目标预制体上的 Mesh 为准（与旧菜单逻辑一致）；
        /// 源仅在其骨骼数量与目标 bindpose 一致时作为备用。
        /// </summary>
        public static bool TryResolveBoneNamesForBinding(
            SkinnedMeshRenderer targetRenderer,
            SkinnedMeshRenderer optionalSourceRenderer,
            out string[] boneNames,
            out SkinnedMeshRenderer rootBoneReferenceRenderer,
            out string resolveHint)
        {
            boneNames = null;
            rootBoneReferenceRenderer = null;
            resolveHint = null;

            if (targetRenderer == null)
            {
                return false;
            }

            int bindposeCount = GetBindposeCount(targetRenderer);

            if (TryGetBoneNamesFromModelAsset(targetRenderer, out rootBoneReferenceRenderer, out boneNames)
                && boneNames != null
                && boneNames.Length > 0
                && (bindposeCount == 0 || boneNames.Length == bindposeCount))
            {
                resolveHint = "已从目标 Mesh 所在 FBX 子资源读取骨骼名。";
                return true;
            }

            if (optionalSourceRenderer != null)
            {
                string[] fromSource = CollectBoneNames(optionalSourceRenderer);
                if (fromSource != null
                    && fromSource.Length > 0
                    && (bindposeCount == 0 || fromSource.Length == bindposeCount))
                {
                    boneNames = fromSource;
                    rootBoneReferenceRenderer = optionalSourceRenderer;
                    resolveHint = "已从源蒙皮网格读取骨骼名。";
                    return true;
                }

                if (fromSource != null && bindposeCount > 0 && fromSource.Length != bindposeCount)
                {
                    resolveHint = $"源骨骼数({fromSource.Length})与目标 bindpose({bindposeCount})不一致，已忽略源。请展开「{GetMeshAssetName(targetRenderer)}」所在 FBX，选用服装蒙皮子物体作为源，或仅指定目标后重试。";
                }
            }

            if (boneNames != null && boneNames.Length > 0)
            {
                return true;
            }

            return false;
        }

        public static string GetDefaultRootBoneName(SkinnedMeshRenderer renderer, string[] boneNames)
        {
            if (renderer != null && renderer.rootBone != null)
            {
                return renderer.rootBone.name;
            }

            if (boneNames != null && boneNames.Length > 0)
            {
                return boneNames[0];
            }

            return "Hips";
        }

        public static int GetBindposeCount(SkinnedMeshRenderer renderer)
        {
            return renderer != null && renderer.sharedMesh != null ? renderer.sharedMesh.bindposeCount : 0;
        }

        public static bool TryApply(
            SkinnedMeshRenderer optionalSourceRenderer,
            GameObject targetRoot,
            string rootBoneName,
            out string errorMessage,
            out string infoMessage)
        {
            errorMessage = null;
            infoMessage = null;

            if (targetRoot == null)
            {
                errorMessage = "请指定目标服装饰品预制体根节点。";
                return false;
            }

            SkinnedMeshRenderer targetRenderer = targetRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (targetRenderer == null)
            {
                errorMessage = "目标预制体上未找到 SkinnedMeshRenderer。";
                return false;
            }

            if (!TryResolveBoneNamesForBinding(targetRenderer, optionalSourceRenderer, out string[] names, out SkinnedMeshRenderer rootRefRenderer, out string resolveHint))
            {
                errorMessage = "未能解析骨骼名。请指定目标预制体；若仍失败，请在 Project 中展开目标 Mesh 所在 FBX，将服装蒙皮子物体拖入「源」后重试。";
                if (!string.IsNullOrEmpty(resolveHint))
                {
                    errorMessage += "\n" + resolveHint;
                }

                return false;
            }

            int bindposeCount = GetBindposeCount(targetRenderer);
            if (bindposeCount > 0 && names.Length != bindposeCount)
            {
                errorMessage = $"骨骼数量({names.Length})与目标网格 bindpose 数量({bindposeCount})不一致。";
                return false;
            }

            AccessorySkinnedMeshBoneBinding binding = targetRoot.GetComponent<AccessorySkinnedMeshBoneBinding>();
            if (binding == null)
            {
                binding = targetRoot.AddComponent<AccessorySkinnedMeshBoneBinding>();
            }

            string rootName = string.IsNullOrWhiteSpace(rootBoneName)
                ? GetDefaultRootBoneName(rootRefRenderer != null ? rootRefRenderer : optionalSourceRenderer, names)
                : rootBoneName.Trim();

            SerializedObject so = new SerializedObject(binding);
            SerializedProperty boneNamesProp = so.FindProperty("m_BoneNames");
            boneNamesProp.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                boneNamesProp.GetArrayElementAtIndex(i).stringValue = names[i];
            }

            so.FindProperty("m_RootBoneName").stringValue = rootName;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(binding);
            if (PrefabUtility.IsPartOfPrefabAsset(targetRoot))
            {
                PrefabUtility.SavePrefabAsset(targetRoot);
            }

            AssetDatabase.SaveAssets();
            infoMessage = string.IsNullOrEmpty(resolveHint)
                ? $"已写入 {names.Length} 根骨骼。"
                : $"{resolveHint} 已写入 {names.Length} 根骨骼。";
            return true;
        }

        private static string GetMeshAssetName(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null)
            {
                return "目标网格";
            }

            string path = AssetDatabase.GetAssetPath(renderer.sharedMesh);
            return string.IsNullOrEmpty(path) ? renderer.sharedMesh.name : path;
        }

        private static string[] CollectBoneNamesFromModelAsset(SkinnedMeshRenderer renderer)
        {
            return TryGetBoneNamesFromModelAsset(renderer, out _, out string[] names) ? names : null;
        }

        private static bool TryGetBoneNamesFromModelAsset(
            SkinnedMeshRenderer renderer,
            out SkinnedMeshRenderer assetRendererWithBones,
            out string[] boneNames)
        {
            assetRendererWithBones = null;
            boneNames = null;

            if (renderer == null || renderer.sharedMesh == null)
            {
                return false;
            }

            string meshPath = AssetDatabase.GetAssetPath(renderer.sharedMesh);
            if (string.IsNullOrEmpty(meshPath))
            {
                return false;
            }

            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(meshPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is not SkinnedMeshRenderer assetRenderer || assetRenderer.sharedMesh != renderer.sharedMesh)
                {
                    continue;
                }

                Transform[] bones = assetRenderer.bones;
                if (bones == null || bones.Length == 0)
                {
                    continue;
                }

                bool hasAny = false;
                for (int j = 0; j < bones.Length; j++)
                {
                    if (bones[j] != null)
                    {
                        hasAny = true;
                        break;
                    }
                }

                if (!hasAny)
                {
                    continue;
                }

                assetRendererWithBones = assetRenderer;
                boneNames = ToBoneNameArray(bones);
                return boneNames != null && boneNames.Length > 0;
            }

            return false;
        }

        private static string[] ToBoneNameArray(Transform[] bones)
        {
            if (bones == null || bones.Length == 0)
            {
                return null;
            }

            string[] names = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                names[i] = bones[i] != null ? bones[i].name : string.Empty;
            }

            return names;
        }
    }
}
#endif
