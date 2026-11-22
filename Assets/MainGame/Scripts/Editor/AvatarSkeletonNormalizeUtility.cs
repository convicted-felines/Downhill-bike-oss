#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public static class AvatarSkeletonNormalizeUtility
    {
        public struct NormalizePreviewEntry
        {
            public string BoneName;
            public Vector3 OldScale;
            public Vector3 NewScale;
            public Quaternion OldRotation;
            public Quaternion NewRotation;
            public bool WillChange;
        }

        public static bool TryResolveModelImporter(UnityEngine.Object target, out ModelImporter importer, out string assetPath)
        {
            importer = null;
            assetPath = null;

            if (target == null)
            {
                return false;
            }

            assetPath = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            if (!assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            return importer != null;
        }

        public static bool TryResolveModelImporterFromSelection(out ModelImporter importer, out string assetPath)
        {
            importer = null;
            assetPath = null;

            UnityEngine.Object[] selected = Selection.objects;
            if (selected == null || selected.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < selected.Length; i++)
            {
                if (TryResolveModelImporter(selected[i], out importer, out assetPath))
                {
                    return true;
                }
            }

            return false;
        }

        public static string[] CollectBoneNames(string assetPath)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null)
            {
                return Array.Empty<string>();
            }

            List<string> names = new List<string>();
            CollectBoneNamesRecursive(model.transform, names);
            return names.ToArray();
        }

        public static bool TryCollectSubtreeBoneNames(string assetPath, string rootBoneName, out string[] boneNames, out string error)
        {
            boneNames = Array.Empty<string>();
            error = null;

            if (string.IsNullOrEmpty(assetPath))
            {
                error = "未指定 FBX 资源路径。";
                return false;
            }

            if (string.IsNullOrEmpty(rootBoneName))
            {
                error = "未指定根骨骼。";
                return false;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null)
            {
                error = $"无法加载模型：{assetPath}";
                return false;
            }

            Transform root = FindTransformByName(model.transform, rootBoneName);
            if (root == null)
            {
                error = $"在模型中未找到骨骼：{rootBoneName}";
                return false;
            }

            List<string> names = new List<string>();
            CollectBoneNamesRecursive(root, names);
            boneNames = names.ToArray();
            return true;
        }

        public static bool TryBuildPreview(
            ModelImporter importer,
            string rootBoneName,
            out NormalizePreviewEntry[] entries,
            out string error)
        {
            entries = Array.Empty<NormalizePreviewEntry>();
            error = null;

            if (importer == null)
            {
                error = "ModelImporter 无效。";
                return false;
            }

            if (!TryCollectSubtreeBoneNames(importer.assetPath, rootBoneName, out string[] boneNames, out error))
            {
                return false;
            }

            HumanDescription description = importer.humanDescription;
            SkeletonBone[] skeleton = description.skeleton;
            if (skeleton == null || skeleton.Length == 0)
            {
                error = "HumanDescription 中没有骨骼数据，请先在 Rig 页签 Configure Avatar。";
                return false;
            }

            Dictionary<string, int> indexByName = BuildSkeletonIndex(skeleton);
            List<NormalizePreviewEntry> preview = new List<NormalizePreviewEntry>(boneNames.Length);

            for (int i = 0; i < boneNames.Length; i++)
            {
                string boneName = boneNames[i];
                if (!indexByName.TryGetValue(boneName, out int index))
                {
                    error = $"HumanDescription 中缺少骨骼：{boneName}";
                    return false;
                }

                SkeletonBone bone = skeleton[index];
                Vector3 newScale = Vector3.one;
                Quaternion newRotation = SnapRotation(bone.rotation);
                bool willChange = !IsNearlyEqual(bone.scale, newScale) || !IsNearlyEqual(bone.rotation, newRotation);

                preview.Add(new NormalizePreviewEntry
                {
                    BoneName = boneName,
                    OldScale = bone.scale,
                    NewScale = newScale,
                    OldRotation = bone.rotation,
                    NewRotation = newRotation,
                    WillChange = willChange,
                });
            }

            entries = preview.ToArray();
            return true;
        }

        public static bool TryApply(
            ModelImporter importer,
            string rootBoneName,
            out int modifiedCount,
            out string error)
        {
            modifiedCount = 0;
            error = null;

            if (importer == null)
            {
                error = "ModelImporter 无效。";
                return false;
            }

            if (!TryCollectSubtreeBoneNames(importer.assetPath, rootBoneName, out string[] boneNames, out error))
            {
                return false;
            }

            HumanDescription description = importer.humanDescription;
            SkeletonBone[] skeleton = description.skeleton;
            if (skeleton == null || skeleton.Length == 0)
            {
                error = "HumanDescription 中没有骨骼数据。";
                return false;
            }

            Dictionary<string, int> indexByName = BuildSkeletonIndex(skeleton);
            HashSet<int> modifiedIndices = new HashSet<int>();

            for (int i = 0; i < boneNames.Length; i++)
            {
                string boneName = boneNames[i];
                if (!indexByName.TryGetValue(boneName, out int index))
                {
                    error = $"HumanDescription 中缺少骨骼：{boneName}";
                    return false;
                }

                SkeletonBone bone = skeleton[index];
                Vector3 newScale = Vector3.one;
                Quaternion newRotation = SnapRotation(bone.rotation);

                if (IsNearlyEqual(bone.scale, newScale) && IsNearlyEqual(bone.rotation, newRotation))
                {
                    continue;
                }

                bone.scale = newScale;
                bone.rotation = newRotation;
                skeleton[index] = bone;
                modifiedIndices.Add(index);
            }

            modifiedCount = modifiedIndices.Count;
            if (modifiedCount == 0)
            {
                return true;
            }

            description.skeleton = skeleton;
            importer.humanDescription = description;
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            return true;
        }

        public static string FormatPreviewSummary(NormalizePreviewEntry[] entries)
        {
            if (entries == null || entries.Length == 0)
            {
                return "无预览数据。";
            }

            int changed = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].WillChange)
                {
                    changed++;
                }
            }

            return $"共 {entries.Length} 个骨骼，其中 {changed} 个将被修改。";
        }

        public static Quaternion SnapRotation(Quaternion rotation)
        {
            Vector3 euler = rotation.eulerAngles;
            Vector3 snapped = new Vector3(
                SnapEulerAxis(euler.x),
                SnapEulerAxis(euler.y),
                SnapEulerAxis(euler.z));
            return Quaternion.Euler(snapped);
        }

        private static float SnapEulerAxis(float degrees)
        {
            float normalized = Mathf.Repeat(degrees + 180f, 360f) - 180f;
            float abs = Mathf.Abs(normalized);
            if (abs <= 45f)
            {
                return 0f;
            }

            if (abs <= 135f)
            {
                return normalized >= 0f ? 90f : -90f;
            }

            return 180f;
        }

        private static void CollectBoneNamesRecursive(Transform transform, List<string> names)
        {
            names.Add(transform.name);
            for (int i = 0; i < transform.childCount; i++)
            {
                CollectBoneNamesRecursive(transform.GetChild(i), names);
            }
        }

        private static Transform FindTransformByName(Transform root, string boneName)
        {
            if (root.name == boneName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindTransformByName(root.GetChild(i), boneName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Dictionary<string, int> BuildSkeletonIndex(SkeletonBone[] skeleton)
        {
            Dictionary<string, int> indexByName = new Dictionary<string, int>(skeleton.Length);
            for (int i = 0; i < skeleton.Length; i++)
            {
                indexByName[skeleton[i].name] = i;
            }

            return indexByName;
        }

        private static bool IsNearlyEqual(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude <= 1e-8f;
        }

        private static bool IsNearlyEqual(Quaternion a, Quaternion b)
        {
            return Quaternion.Dot(a, b) >= 0.999999f;
        }
    }
}
#endif
