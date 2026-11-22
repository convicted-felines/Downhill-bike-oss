using System;
using System.Collections.Generic;
using System.Globalization;
using GameFramework;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public enum AccessoryType
    {
        Unknown = 0,
        Hat = 1,
        Clothes = 2,
        Pants = 3,
        Shoes = 4,
    }

    public enum AccessoryAttachType
    {
        Child = 0,
        SkinnedMesh = 1,
    }

    public static class AccessoryConfigUtility
    {
        public static AccessoryType ParseAccessoryType(string rawType)
        {
            if (string.IsNullOrEmpty(rawType))
            {
                return AccessoryType.Unknown;
            }

            switch (rawType.Trim())
            {
                case "帽子":
                case "Hat":
                case "hat":
                    return AccessoryType.Hat;
                case "衣服":
                case "Clothes":
                case "clothes":
                    return AccessoryType.Clothes;
                case "裤子":
                case "Pants":
                case "pants":
                    return AccessoryType.Pants;
                case "鞋子":
                case "Shoes":
                case "shoes":
                    return AccessoryType.Shoes;
                default:
                    return AccessoryType.Unknown;
            }
        }

        public static AccessoryAttachType ParseAttachType(string rawType)
        {
            if (string.IsNullOrEmpty(rawType))
            {
                return AccessoryAttachType.Child;
            }

            switch (rawType.Trim())
            {
                case "骨骼权重":
                case "SkinnedMesh":
                case "Skinned":
                case "BoneWeight":
                    return AccessoryAttachType.SkinnedMesh;
                default:
                    return AccessoryAttachType.Child;
            }
        }

        /// <summary>
        /// <paramref name="allowedCyclistIdsCsv"/> 与存档 Id 列表相同：逗号分隔的 Cyclist 配置表 Id；为空或仅空白表示不限制角色。
        /// </summary>
        public static bool IsAccessoryAllowedForCyclist(string allowedCyclistIdsCsv, int cyclistTableId)
        {
            if (string.IsNullOrWhiteSpace(allowedCyclistIdsCsv))
            {
                return true;
            }

            string[] parts = allowedCyclistIdsCsv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id == cyclistTableId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 基于饰品配置行判断是否允许装备（不在 DR 生成类中定义，避免导出覆盖）。
        /// </summary>
        public static bool IsAccessoryAllowedForCyclist(DRAccessories row, int cyclistTableId)
        {
            if (row == null)
            {
                return false;
            }

            return IsAccessoryAllowedForCyclist(row.AllowedCyclistIds, cyclistTableId);
        }

        /// <summary>
        /// 衣服 / 裤子为必穿槽位：不可卸下，只能被同类型饰品替换。
        /// </summary>
        public static bool IsRequiredWearSlot(AccessoryType accessoryType)
        {
            return accessoryType == AccessoryType.Clothes || accessoryType == AccessoryType.Pants;
        }

        /// <summary>
        /// 衣服 / 裤子为必穿槽位：不可卸下，只能被同类型饰品替换。
        /// </summary>
        public static bool IsRequiredWearSlot(DRAccessories row)
        {
            return row != null && IsRequiredWearSlot(ParseAccessoryType(row.Type));
        }

        /// <summary>
        /// 衣服 / 裤子为必穿槽位：不可卸下，只能被同类型饰品替换。
        /// </summary>
        public static bool IsRequiredWearSlot(int accessoryTableId)
        {
            if (accessoryTableId <= 0 || GameEntry.DataTable == null)
            {
                return false;
            }

            return IsRequiredWearSlot(GameEntry.DataTable.GetDataRow<DRAccessories>(accessoryTableId));
        }

        /// <summary>
        /// 从 owner 上的 <see cref="CyclistPrefabConfig"/> 解析饰品挂接相对路径；挂接点未配置时返回 null（挂到根节点）。
        /// </summary>
        public static string GetAccessoryAttachPath(CyclistPrefabConfig config, Transform ownerRoot, AccessoryType accessoryType)
        {
            if (config == null || ownerRoot == null)
            {
                return null;
            }

            Transform attachTransform = config.GetAccessoryAttachTransform(accessoryType);
            if (attachTransform == null)
            {
                return null;
            }

            return GetRelativePathFromRoot(ownerRoot, attachTransform);
        }

        /// <summary>
        /// 从 owner 实体解析 <see cref="CyclistPrefabConfig"/>。
        /// </summary>
        public static CyclistPrefabConfig ResolveCyclistPrefabConfig(Entity owner)
        {
            if (owner == null)
            {
                return null;
            }

            if (owner is CyclistEntity cyclist)
            {
                return cyclist.CyclistPrefabConfig;
            }

            return owner.GetComponent<CyclistPrefabConfig>()
                ?? owner.GetComponentInChildren<CyclistPrefabConfig>();
        }

        /// <summary>
        /// 计算 target 相对 root 的子路径，供 <see cref="EntityComponent.AttachEntity"/> 使用。
        /// </summary>
        public static string GetRelativePathFromRoot(Transform root, Transform target)
        {
            if (root == null || target == null)
            {
                return null;
            }

            if (target == root)
            {
                return null;
            }

            var parts = new List<string>();
            Transform current = target;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            if (current != root)
            {
                return null;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>
        /// 将配置表路径规范为 <see cref="EntityComponent.AttachEntity"/> 可用的相对路径。
        /// Copy Path 会带上预制体根节点名，此处会去掉与 owner 根节点同名的首段。
        /// </summary>
        public static string NormalizeAttachPathForOwner(string configuredPath, Transform ownerRoot)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                return null;
            }

            string path = configuredPath.Trim();
            if (ownerRoot != null && path.StartsWith(ownerRoot.name + "/", StringComparison.Ordinal))
            {
                path = path.Substring(ownerRoot.name.Length + 1);
            }

            return string.IsNullOrEmpty(path) ? null : path;
        }
    }

    [Serializable]
    public class AccessoryEntityData : EntityData
    {
        public int OwnerEntityId;
        public string Type;
        public string AttachType;
        public string AttachPath;

        public AccessoryEntityData(int entityId, int typeId) : base(entityId, typeId)
        {
        }

        public AccessoryType AccessoryType => AccessoryConfigUtility.ParseAccessoryType(Type);

        public AccessoryAttachType ParsedAttachType => AccessoryConfigUtility.ParseAttachType(AttachType);

        public override void Clear()
        {
            base.Clear();
            OwnerEntityId = 0;
            Type = null;
            AttachType = null;
            AttachPath = null;
        }
    }

    public class AccessoriesEntity : Entity
    {
        private AccessoryEntityData m_Data;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_Data = userData as AccessoryEntityData;
            if (m_Data == null)
            {
                Log.Error("AccessoryEntityData is invalid.");
                return;
            }

            Entity owner = GameEntry.Entity.GetGameEntity(m_Data.OwnerEntityId);
            if (owner == null)
            {
                Log.Warning("AccessoriesEntity: owner entity {0} not found.", m_Data.OwnerEntityId.ToString());
                GameEntry.Entity.HideEntity(this);
                return;
            }

            string attachPath = AccessoryConfigUtility.NormalizeAttachPathForOwner(m_Data.AttachPath, owner.CachedTransform);
            GameEntry.Entity.AttachEntity(this, owner, attachPath);
        }

        protected override void OnAttachTo(EntityLogic parentEntity, Transform parentTransform, object userData)
        {
            base.OnAttachTo(parentEntity, parentTransform, userData);
            CachedTransform.localPosition = Vector3.zero;
            CachedTransform.localRotation = Quaternion.identity;
            CachedTransform.localScale = Vector3.one;

            if (m_Data != null && m_Data.ParsedAttachType == AccessoryAttachType.SkinnedMesh)
            {
                RebindSkinnedMeshBones(parentEntity);
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            m_Data = null;
            base.OnHide(isShutdown, userData);
        }

        private void RebindSkinnedMeshBones(EntityLogic ownerEntity)
        {
            if (ownerEntity == null)
            {
                return;
            }

            Transform ownerRoot = ownerEntity.CachedTransform;
            if (ownerRoot == null)
            {
                return;
            }

            Dictionary<string, Transform> ownerBones = BuildBoneMap(ownerRoot);
            SkinnedMeshRenderer[] accessoryRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < accessoryRenderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = accessoryRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (!TryGetSourceBoneNames(renderer, out string[] sourceBoneNames, out string sourceRootBoneName))
                {
                    Log.Warning(
                        "AccessoriesEntity: '{0}' 未配置 AccessorySkinnedMeshBoneBinding 或骨骼名为空。请参阅 Assets/MainGame/DataTables/Md/蒙皮服装饰品预制体制作规范.md",
                        renderer.gameObject.name);
                    continue;
                }

                Mesh mesh = renderer.sharedMesh;
                if (mesh != null && mesh.bindposeCount > 0 && mesh.bindposeCount != sourceBoneNames.Length)
                {
                    Log.Warning(
                        "AccessoriesEntity: '{0}' 骨骼数量({1})与网格 bindpose 数量({2})不一致。请用菜单 MainGame/饰品/从 SkinnedMeshRenderer 写入骨骼名到 Binding，详见 DataTables/Md/蒙皮服装饰品预制体制作规范.md",
                        renderer.gameObject.name,
                        sourceBoneNames.Length.ToString(),
                        mesh.bindposeCount.ToString());
                }

                Transform[] remappedBones = new Transform[sourceBoneNames.Length];
                int mappedCount = 0;
                for (int j = 0; j < sourceBoneNames.Length; j++)
                {
                    string boneName = sourceBoneNames[j];
                    if (!string.IsNullOrEmpty(boneName) && ownerBones.TryGetValue(boneName, out Transform targetBone))
                    {
                        remappedBones[j] = targetBone;
                        mappedCount++;
                    }
                }

                if (mappedCount == 0)
                {
                    Log.Warning(
                        "AccessoriesEntity: '{0}' 未能在角色骨架上匹配任何骨骼，请确认骨骼名与 Cyclist 模型一致。",
                        renderer.gameObject.name);
                    continue;
                }

                renderer.bones = remappedBones;

                string rootBoneName = sourceRootBoneName;
                if (string.IsNullOrEmpty(rootBoneName) && sourceBoneNames.Length > 0)
                {
                    rootBoneName = sourceBoneNames[0];
                }

                if (!string.IsNullOrEmpty(rootBoneName) && ownerBones.TryGetValue(rootBoneName, out Transform targetRoot))
                {
                    renderer.rootBone = targetRoot;
                }
            }
        }

        private static bool TryGetSourceBoneNames(SkinnedMeshRenderer renderer, out string[] boneNames, out string rootBoneName)
        {
            boneNames = null;
            rootBoneName = null;
            if (renderer == null)
            {
                return false;
            }

            AccessorySkinnedMeshBoneBinding binding = renderer.GetComponent<AccessorySkinnedMeshBoneBinding>();
            if (binding == null)
            {
                binding = renderer.GetComponentInParent<AccessorySkinnedMeshBoneBinding>();
            }

            if (binding != null && binding.BoneNames != null && binding.BoneNames.Length > 0)
            {
                boneNames = binding.BoneNames;
                rootBoneName = binding.RootBoneName;
                return true;
            }

            return false;
        }

        private static Dictionary<string, Transform> BuildBoneMap(Transform root)
        {
            Dictionary<string, Transform> map = new Dictionary<string, Transform>();
            CacheBoneRecursive(root, map);
            return map;
        }

        private static void CacheBoneRecursive(Transform node, Dictionary<string, Transform> map)
        {
            if (node == null)
            {
                return;
            }

            map[node.name] = node;
            for (int i = 0; i < node.childCount; i++)
            {
                CacheBoneRecursive(node.GetChild(i), map);
            }
        }
    }
}
