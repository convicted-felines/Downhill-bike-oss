#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using MainGame;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace MainGame.Editor
{
    public static class CyclistIkBoneBindingUtility
    {
        public struct BindingPreviewEntry
        {
            public string Slot;
            public string Expected;
            public Transform Current;
            public Transform Resolved;
            public bool WillChange;
            public bool IsMissing => Resolved == null;
        }

        private static readonly HumanBodyBones ChestChainTipBone = HumanBodyBones.Chest;

        private static readonly HumanBodyBones[] RagdollCameraFollowCandidates =
        {
            HumanBodyBones.UpperChest,
            HumanBodyBones.Chest,
            HumanBodyBones.Spine,
        };

        public static GameObject ResolveCyclistRoot(UnityEngine.Object target)
        {
            if (target == null)
            {
                return null;
            }

            if (target is GameObject gameObject)
            {
                return gameObject.GetComponent<CyclistPrefabConfig>() != null
                    ? gameObject
                    : gameObject.GetComponentInParent<CyclistPrefabConfig>()?.gameObject;
            }

            if (target is Component component)
            {
                CyclistPrefabConfig config = component.GetComponent<CyclistPrefabConfig>()
                    ?? component.GetComponentInParent<CyclistPrefabConfig>();
                return config != null ? config.gameObject : component.gameObject;
            }

            return null;
        }

        public static string GetAvatarSummary(GameObject cyclistRoot)
        {
            if (!TryResolveAnimator(cyclistRoot, out Animator animator, out string error))
            {
                return error;
            }

            Avatar avatar = animator.avatar;
            return $"Avatar：{avatar.name}（Humanoid，映射骨骼 {avatar.humanDescription.human.Length} 项）";
        }

        public static bool TryBuildPreview(
            GameObject cyclistRoot,
            out BindingPreviewEntry[] entries,
            out string errorMessage)
        {
            entries = null;
            errorMessage = null;

            if (cyclistRoot == null)
            {
                errorMessage = "请指定包含 CyclistPrefabConfig 的骑行者预制体根节点。";
                return false;
            }

            if (!cyclistRoot.TryGetComponent(out CyclistPrefabConfig config))
            {
                errorMessage = $"「{cyclistRoot.name}」上未找到 CyclistPrefabConfig。";
                return false;
            }

            if (!AvatarBoneLookup.TryCreate(cyclistRoot, out AvatarBoneLookup lookup, out errorMessage))
            {
                return false;
            }

            List<BindingPreviewEntry> list = new List<BindingPreviewEntry>(24);
            AppendConstraintPreviews(list, lookup, config);
            AppendRagdollPreviews(list, lookup, config);
            entries = list.ToArray();
            return true;
        }

        public static bool TryApply(
            GameObject cyclistRoot,
            out string errorMessage,
            out string infoMessage)
        {
            errorMessage = null;
            infoMessage = null;

            if (!TryBuildPreview(cyclistRoot, out BindingPreviewEntry[] entries, out errorMessage))
            {
                return false;
            }

            int missingCount = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].IsMissing)
                {
                    missingCount++;
                }
            }

            if (missingCount > 0)
            {
                errorMessage = $"有 {missingCount} 项骨骼未能通过 Avatar 映射解析，请在 Animator 的 Avatar Configure 中检查 Humanoid 映射是否完整。";
                return false;
            }

            if (!cyclistRoot.TryGetComponent(out CyclistPrefabConfig config))
            {
                errorMessage = "未找到 CyclistPrefabConfig。";
                return false;
            }

            if (!AvatarBoneLookup.TryCreate(cyclistRoot, out AvatarBoneLookup lookup, out errorMessage))
            {
                return false;
            }

            Undo.RecordObject(cyclistRoot, "骑行者 IK 骨骼绑定");

            int appliedCount = ApplyConstraintBindings(lookup, config);
            appliedCount += ApplyRagdollBindings(lookup, config);

            EditorUtility.SetDirty(cyclistRoot);
            if (PrefabUtility.IsPartOfPrefabAsset(cyclistRoot))
            {
                PrefabUtility.SavePrefabAsset(cyclistRoot);
            }

            AssetDatabase.SaveAssets();
            infoMessage = $"已写入 {appliedCount} 处 IK / 布偶引用。请在 Inspector 中核对各约束骨骼是否正确。";
            return true;
        }

        private static bool TryResolveAnimator(GameObject cyclistRoot, out Animator animator, out string errorMessage)
        {
            animator = cyclistRoot.GetComponent<Animator>();
            if (animator == null)
            {
                animator = cyclistRoot.GetComponentInChildren<Animator>(true);
            }

            if (animator == null)
            {
                errorMessage = "预制体上未找到 Animator 组件。";
                return false;
            }

            if (animator.avatar == null)
            {
                errorMessage = "Animator 未指定 Avatar，请先在预制体上配置 Avatar 引用。";
                return false;
            }

            if (!animator.avatar.isValid)
            {
                errorMessage = $"Avatar「{animator.avatar.name}」无效，请重新 Configure 或重新导入模型。";
                return false;
            }

            if (!animator.avatar.isHuman)
            {
                errorMessage = $"Avatar「{animator.avatar.name}」不是 Humanoid 类型，当前工具仅支持 Humanoid 映射。";
                return false;
            }

            errorMessage = null;
            return true;
        }

        private static void AppendConstraintPreviews(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            AppendTwoBonePreview(list, lookup, "FootIK_Left", config.FootIK_Left,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            AppendTwoBonePreview(list, lookup, "FootIK_Right", config.FootIK_Right,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            AppendTwoBonePreview(list, lookup, "HandIK_Left", config.HandIK_Left,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            AppendTwoBonePreview(list, lookup, "HandIK_Right", config.HandIK_Right,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);

            AppendChainPreview(list, lookup, "ChestIK", config.chestIK);
            AppendMultiParentPreview(list, lookup, "HipIK", config.hipIK);
            AppendMultiAimPreview(list, lookup, "HeadIK", config.headIK);
            AppendIdleFootPreview(list, lookup, config);
        }

        private static void AppendRagdollPreviews(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            SerializedObject so = new SerializedObject(config);
            SerializedProperty ragRootProp = so.FindProperty("m_ragBoneRoot");
            SerializedProperty ragCameraProp = so.FindProperty("m_ragDollCameraFollowTarget");

            Transform hips = lookup.Get(HumanBodyBones.Hips);
            Transform cameraFollow = lookup.GetFirst(RagdollCameraFollowCandidates);

            list.Add(CreateEntry(
                "布偶根骨骼",
                lookup.Describe(HumanBodyBones.Hips),
                ragRootProp != null ? ragRootProp.objectReferenceValue as GameObject : null,
                hips));

            list.Add(CreateEntry(
                "布偶相机跟随",
                lookup.DescribeFirst(RagdollCameraFollowCandidates),
                ragCameraProp != null ? ragCameraProp.objectReferenceValue as GameObject : null,
                cameraFollow));
        }

        private static void AppendTwoBonePreview(
            List<BindingPreviewEntry> list,
            AvatarBoneLookup lookup,
            string label,
            GameObject ikObject,
            HumanBodyBones rootBone,
            HumanBodyBones midBone,
            HumanBodyBones tipBone)
        {
            TwoBoneIKConstraint constraint = ikObject != null ? ikObject.GetComponent<TwoBoneIKConstraint>() : null;
            if (constraint == null)
            {
                return;
            }

            TwoBoneIKConstraintData data = constraint.data;
            list.Add(CreateEntry($"{label} / Root", lookup.Describe(rootBone), data.root, lookup.Get(rootBone)));
            list.Add(CreateEntry($"{label} / Mid", lookup.Describe(midBone), data.mid, lookup.Get(midBone)));
            list.Add(CreateEntry($"{label} / Tip", lookup.Describe(tipBone), data.tip, lookup.Get(tipBone)));
        }

        private static void AppendChainPreview(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, string label, GameObject ikObject)
        {
            ChainIKConstraint constraint = ikObject != null ? ikObject.GetComponent<ChainIKConstraint>() : null;
            if (constraint == null)
            {
                return;
            }

            ChainIKConstraintData data = constraint.data;
            list.Add(CreateEntry($"{label} / Root", lookup.Describe(HumanBodyBones.Hips), data.root, lookup.Get(HumanBodyBones.Hips)));
            list.Add(CreateEntry($"{label} / Tip", lookup.Describe(ChestChainTipBone), data.tip,
                lookup.Get(ChestChainTipBone)));
        }

        private static void AppendMultiParentPreview(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, string label, GameObject ikObject)
        {
            MultiParentConstraint constraint = ikObject != null ? ikObject.GetComponent<MultiParentConstraint>() : null;
            if (constraint == null)
            {
                return;
            }

            MultiParentConstraintData data = constraint.data;
            list.Add(CreateEntry($"{label} / Constrained", lookup.Describe(HumanBodyBones.Hips), data.constrainedObject,
                lookup.Get(HumanBodyBones.Hips)));
        }

        private static void AppendMultiAimPreview(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, string label, GameObject ikObject)
        {
            MultiAimConstraint constraint = ikObject != null ? ikObject.GetComponent<MultiAimConstraint>() : null;
            if (constraint == null)
            {
                return;
            }

            MultiAimConstraintData data = constraint.data;
            list.Add(CreateEntry($"{label} / Constrained", lookup.Describe(HumanBodyBones.Head), data.constrainedObject,
                lookup.Get(HumanBodyBones.Head)));
        }

        private static void AppendIdleFootPreview(List<BindingPreviewEntry> list, AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            if (config.globalRigRoot == null)
            {
                return;
            }

            Transform idleFoot = config.globalRigRoot.transform.Find("FootIK_Idle_Left");
            if (idleFoot == null)
            {
                return;
            }

            TwoBoneIKConstraint constraint = idleFoot.GetComponent<TwoBoneIKConstraint>();
            if (constraint == null)
            {
                return;
            }

            TwoBoneIKConstraintData data = constraint.data;
            list.Add(CreateEntry("FootIK_Idle_Left / Root", lookup.Describe(HumanBodyBones.LeftUpperLeg), data.root,
                lookup.Get(HumanBodyBones.LeftUpperLeg)));
            list.Add(CreateEntry("FootIK_Idle_Left / Mid", lookup.Describe(HumanBodyBones.LeftLowerLeg), data.mid,
                lookup.Get(HumanBodyBones.LeftLowerLeg)));
            list.Add(CreateEntry("FootIK_Idle_Left / Tip", lookup.Describe(HumanBodyBones.LeftFoot), data.tip,
                lookup.Get(HumanBodyBones.LeftFoot)));
        }

        private static int ApplyConstraintBindings(AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            int count = 0;
            count += ApplyTwoBone(lookup, config.FootIK_Left,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            count += ApplyTwoBone(lookup, config.FootIK_Right,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            count += ApplyTwoBone(lookup, config.HandIK_Left,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            count += ApplyTwoBone(lookup, config.HandIK_Right,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            count += ApplyChain(lookup, config.chestIK);
            count += ApplyMultiParent(lookup, config.hipIK);
            count += ApplyMultiAim(lookup, config.headIK);
            count += ApplyIdleFoot(lookup, config);
            return count;
        }

        private static int ApplyRagdollBindings(AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            int count = 0;
            SerializedObject so = new SerializedObject(config);
            SerializedProperty ragRootProp = so.FindProperty("m_ragBoneRoot");
            SerializedProperty ragCameraProp = so.FindProperty("m_ragDollCameraFollowTarget");

            Transform hips = lookup.Get(HumanBodyBones.Hips);
            Transform cameraFollow = lookup.GetFirst(RagdollCameraFollowCandidates);

            if (ragRootProp != null && hips != null)
            {
                ragRootProp.objectReferenceValue = hips.gameObject;
                count++;
            }

            if (ragCameraProp != null && cameraFollow != null)
            {
                ragCameraProp.objectReferenceValue = cameraFollow.gameObject;
                count++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return count;
        }

        private static int ApplyTwoBone(
            AvatarBoneLookup lookup,
            GameObject ikObject,
            HumanBodyBones rootBone,
            HumanBodyBones midBone,
            HumanBodyBones tipBone)
        {
            TwoBoneIKConstraint constraint = ikObject != null ? ikObject.GetComponent<TwoBoneIKConstraint>() : null;
            if (constraint == null)
            {
                return 0;
            }

            Transform root = lookup.Get(rootBone);
            Transform mid = lookup.Get(midBone);
            Transform tip = lookup.Get(tipBone);
            if (root == null || mid == null || tip == null)
            {
                return 0;
            }

            Undo.RecordObject(constraint, "骑行者 IK 骨骼绑定");
            TwoBoneIKConstraintData data = constraint.data;
            data.root = root;
            data.mid = mid;
            data.tip = tip;
            constraint.data = data;
            EditorUtility.SetDirty(constraint);
            return 3;
        }

        private static int ApplyChain(AvatarBoneLookup lookup, GameObject ikObject)
        {
            ChainIKConstraint constraint = ikObject != null ? ikObject.GetComponent<ChainIKConstraint>() : null;
            if (constraint == null)
            {
                return 0;
            }

            Transform root = lookup.Get(HumanBodyBones.Hips);
            Transform tip = lookup.Get(ChestChainTipBone);
            if (root == null || tip == null)
            {
                return 0;
            }

            Undo.RecordObject(constraint, "骑行者 IK 骨骼绑定");
            ChainIKConstraintData data = constraint.data;
            data.root = root;
            data.tip = tip;
            constraint.data = data;
            EditorUtility.SetDirty(constraint);
            return 2;
        }

        private static int ApplyMultiParent(AvatarBoneLookup lookup, GameObject ikObject)
        {
            MultiParentConstraint constraint = ikObject != null ? ikObject.GetComponent<MultiParentConstraint>() : null;
            if (constraint == null)
            {
                return 0;
            }

            Transform hips = lookup.Get(HumanBodyBones.Hips);
            if (hips == null)
            {
                return 0;
            }

            Undo.RecordObject(constraint, "骑行者 IK 骨骼绑定");
            MultiParentConstraintData data = constraint.data;
            data.constrainedObject = hips;
            constraint.data = data;
            EditorUtility.SetDirty(constraint);
            return 1;
        }

        private static int ApplyMultiAim(AvatarBoneLookup lookup, GameObject ikObject)
        {
            MultiAimConstraint constraint = ikObject != null ? ikObject.GetComponent<MultiAimConstraint>() : null;
            if (constraint == null)
            {
                return 0;
            }

            Transform head = lookup.Get(HumanBodyBones.Head);
            if (head == null)
            {
                return 0;
            }

            Undo.RecordObject(constraint, "骑行者 IK 骨骼绑定");
            MultiAimConstraintData data = constraint.data;
            data.constrainedObject = head;
            constraint.data = data;
            EditorUtility.SetDirty(constraint);
            return 1;
        }

        private static int ApplyIdleFoot(AvatarBoneLookup lookup, CyclistPrefabConfig config)
        {
            if (config.globalRigRoot == null)
            {
                return 0;
            }

            Transform idleFoot = config.globalRigRoot.transform.Find("FootIK_Idle_Left");
            if (idleFoot == null)
            {
                return 0;
            }

            return ApplyTwoBone(lookup, idleFoot.gameObject,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
        }

        private static BindingPreviewEntry CreateEntry(string slot, string expected, Transform current, Transform resolved)
        {
            return new BindingPreviewEntry
            {
                Slot = slot,
                Expected = expected,
                Current = current,
                Resolved = resolved,
                WillChange = resolved != null && current != resolved,
            };
        }

        private static BindingPreviewEntry CreateEntry(string slot, string expected, GameObject current, Transform resolved)
        {
            return CreateEntry(slot, expected, current != null ? current.transform : null, resolved);
        }

        private sealed class AvatarBoneLookup
        {
            private readonly Animator m_Animator;
            private readonly Transform m_SearchRoot;
            private readonly Dictionary<HumanBodyBones, Transform> m_Bones = new Dictionary<HumanBodyBones, Transform>();
            private readonly Dictionary<HumanBodyBones, string> m_AvatarBoneNames = new Dictionary<HumanBodyBones, string>();

            public static bool TryCreate(GameObject cyclistRoot, out AvatarBoneLookup lookup, out string errorMessage)
            {
                lookup = null;
                errorMessage = null;

                if (!TryResolveAnimatorStatic(cyclistRoot, out Animator animator, out errorMessage))
                {
                    return false;
                }

                lookup = new AvatarBoneLookup(cyclistRoot, animator);
                if (lookup.m_Bones.Count == 0)
                {
                    errorMessage = "未能从 Avatar 解析任何 Humanoid 骨骼，请检查 Avatar Configure 映射。";
                    lookup = null;
                    return false;
                }

                return true;
            }

            private AvatarBoneLookup(GameObject cyclistRoot, Animator animator)
            {
                m_Animator = animator;
                m_SearchRoot = cyclistRoot.transform;
                BuildAvatarBoneNameMap(animator.avatar);
                BuildBoneTransformMap();
            }

            public Transform Get(HumanBodyBones bone)
            {
                return m_Bones.TryGetValue(bone, out Transform transform) ? transform : null;
            }

            public Transform GetFirst(params HumanBodyBones[] candidates)
            {
                if (candidates == null)
                {
                    return null;
                }

                for (int i = 0; i < candidates.Length; i++)
                {
                    Transform transform = Get(candidates[i]);
                    if (transform != null)
                    {
                        return transform;
                    }
                }

                return null;
            }

            public string Describe(HumanBodyBones bone)
            {
                string humanName = HumanTrait.BoneName[(int)bone];
                if (m_AvatarBoneNames.TryGetValue(bone, out string skeletonName) && !string.IsNullOrEmpty(skeletonName))
                {
                    return $"{humanName} → {skeletonName}";
                }

                return humanName;
            }

            public string DescribeFirst(params HumanBodyBones[] candidates)
            {
                if (candidates == null || candidates.Length == 0)
                {
                    return string.Empty;
                }

                for (int i = 0; i < candidates.Length; i++)
                {
                    if (Get(candidates[i]) != null)
                    {
                        return Describe(candidates[i]);
                    }
                }

                return Describe(candidates[0]);
            }

            private void BuildAvatarBoneNameMap(Avatar avatar)
            {
                HumanBone[] humanBones = avatar.humanDescription.human;
                for (int i = 0; i < humanBones.Length; i++)
                {
                    HumanBone humanBone = humanBones[i];
                    if (string.IsNullOrEmpty(humanBone.humanName) || string.IsNullOrEmpty(humanBone.boneName))
                    {
                        continue;
                    }

                    int humanIndex = Array.IndexOf(HumanTrait.BoneName, humanBone.humanName);
                    if (humanIndex < 0)
                    {
                        continue;
                    }

                    m_AvatarBoneNames[(HumanBodyBones)humanIndex] = humanBone.boneName;
                }
            }

            private void BuildBoneTransformMap()
            {
                for (int i = 0; i < HumanTrait.BoneCount; i++)
                {
                    HumanBodyBones humanBone = (HumanBodyBones)i;
                    Transform transform = ResolveBoneTransform(humanBone);
                    if (transform != null)
                    {
                        m_Bones[humanBone] = transform;
                    }
                }
            }

            private Transform ResolveBoneTransform(HumanBodyBones humanBone)
            {
                Transform transform = m_Animator.GetBoneTransform(humanBone);
                if (transform != null)
                {
                    return transform;
                }

                if (!m_AvatarBoneNames.TryGetValue(humanBone, out string skeletonBoneName)
                    || string.IsNullOrEmpty(skeletonBoneName))
                {
                    return null;
                }

                return FindTransformByName(m_SearchRoot, skeletonBoneName);
            }

            private static Transform FindTransformByName(Transform root, string boneName)
            {
                if (root == null || string.IsNullOrEmpty(boneName))
                {
                    return null;
                }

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

            private static bool TryResolveAnimatorStatic(GameObject cyclistRoot, out Animator animator, out string errorMessage)
            {
                return TryResolveAnimator(cyclistRoot, out animator, out errorMessage);
            }
        }

        public static string FormatPreviewSummary(BindingPreviewEntry[] entries)
        {
            if (entries == null || entries.Length == 0)
            {
                return "无预览数据。";
            }

            int missing = 0;
            int willChange = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].IsMissing)
                {
                    missing++;
                }
                else if (entries[i].WillChange)
                {
                    willChange++;
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append($"共 {entries.Length} 项；");
            sb.Append(willChange > 0 ? $"将更新 {willChange} 项；" : "无需更新；");
            sb.Append(missing > 0 ? $"缺失 {missing} 项。" : "全部可匹配。");
            return sb.ToString();
        }
    }
}
#endif
