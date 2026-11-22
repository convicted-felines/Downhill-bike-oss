using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 摔落瞬间从角色骨骼层级采集的姿态快照，供布偶实体异步创建后还原。
    /// 根骨骼（髋部）记录世界空间位姿；子骨同时记录世界与局部旋转。
    /// 连接式布偶缓动时仅用局部旋转，散架布偶缓动时用各骨世界位姿收拢分离零件。
    /// 使用相对骨骼根的路径（如 Male_Spine1/Male_LeftArm/ybot13）匹配节点，避免左右对称部位网格同名导致姿态错乱。
    /// </summary>
    public sealed class RagdollBonePoseSnapshot
    {
        private const string RootPath = "";

        private struct BonePose
        {
            /// <summary>相对骨骼根的路径，根节点为空字符串。</summary>
            public string BonePath;
            public bool IsRoot;
            public Vector3 WorldPosition;
            public Quaternion WorldRotation;
            public Quaternion LocalRotation;
        }

        private readonly List<BonePose> m_Bones = new List<BonePose>(48);

        public bool IsValid => m_Bones.Count > 0;

        public void Clear()
        {
            m_Bones.Clear();
        }

        /// <summary>复制一份独立快照，避免 EntityData 回收 Clear 时影响仍在异步加载中的数据。</summary>
        public RagdollBonePoseSnapshot Clone()
        {
            var clone = new RagdollBonePoseSnapshot();
            clone.m_Bones.AddRange(m_Bones);
            return clone;
        }

        /// <summary>
        /// 从指定骨骼根（如 B-hips）向下递归采集：根骨世界位姿 + 子骨局部旋转。
        /// </summary>
        public static RagdollBonePoseSnapshot CaptureFromHierarchy(Transform characterRoot, string boneRootName)
        {
            var snapshot = new RagdollBonePoseSnapshot();
            if (characterRoot == null || string.IsNullOrEmpty(boneRootName))
            {
                return snapshot;
            }

            Transform boneRoot = FindChildRecursive(characterRoot, boneRootName);
            if (boneRoot == null)
            {
                return snapshot;
            }

            snapshot.CaptureRecursive(boneRoot, isRoot: true, RootPath);
            return snapshot;
        }

        /// <summary>
        /// 将快照应用到布偶：髋部对齐世界位姿，其余骨骼仅同步局部旋转（保留布偶骨长）。
        /// </summary>
        public bool TryApplyToRagdoll(Transform ragdollRoot, string boneRootName)
        {
            return TryLerpApplyToRagdoll(ragdollRoot, boneRootName, this, 1f);
        }

        /// <summary>
        /// 将本快照（起始姿势）与目标快照按 t 插值后应用到布偶骨骼层级。
        /// 散架模式（<paramref name="blendDetachedLimbs"/>）下各零件关节已断，需对世界位姿逐骨插值才能收拢。
        /// </summary>
        public bool TryLerpApplyToRagdoll(
            Transform ragdollRoot,
            string boneRootName,
            RagdollBonePoseSnapshot target,
            float t,
            bool blendDetachedLimbs = false)
        {
            if (!IsValid || target == null || !target.IsValid || ragdollRoot == null || string.IsNullOrEmpty(boneRootName))
            {
                return false;
            }

            Transform hips = FindChildRecursive(ragdollRoot, boneRootName);
            if (hips == null)
            {
                return false;
            }

            var startMap = BuildPathMap();
            var targetMap = target.BuildPathMap();
            if (!startMap.TryGetValue(RootPath, out BonePose startHips) || !startHips.IsRoot
                || !targetMap.TryGetValue(RootPath, out BonePose targetHips) || !targetHips.IsRoot)
            {
                return false;
            }

            t = Mathf.Clamp01(t);
            Vector3 blendedPosition = Vector3.Lerp(startHips.WorldPosition, targetHips.WorldPosition, t);
            Quaternion blendedRotation = Quaternion.Slerp(startHips.WorldRotation, targetHips.WorldRotation, t);
            hips.SetPositionAndRotation(blendedPosition, blendedRotation);

            int appliedCount = 1;
            if (blendDetachedLimbs)
            {
                appliedCount += ApplyLerpWorldPoses(hips, startMap, targetMap, t);
            }
            else
            {
                appliedCount += ApplyLerpLocalRotationsRecursive(hips, startMap, targetMap, RootPath, t);
            }

            return appliedCount > 0;
        }

        private Dictionary<string, BonePose> BuildPathMap()
        {
            var pathToPose = new Dictionary<string, BonePose>(m_Bones.Count);
            for (int i = 0; i < m_Bones.Count; i++)
            {
                pathToPose[m_Bones[i].BonePath] = m_Bones[i];
            }

            return pathToPose;
        }

        private static int ApplyLerpLocalRotationsRecursive(
            Transform bone,
            Dictionary<string, BonePose> startMap,
            Dictionary<string, BonePose> targetMap,
            string pathFromRoot,
            float t)
        {
            int appliedCount = 0;
            for (int i = 0; i < bone.childCount; i++)
            {
                Transform child = bone.GetChild(i);
                string childPath = BuildChildPath(pathFromRoot, child.name);
                bool hasStart = startMap.TryGetValue(childPath, out BonePose startPose) && !startPose.IsRoot;
                bool hasTarget = targetMap.TryGetValue(childPath, out BonePose targetPose) && !targetPose.IsRoot;
                if (hasStart && hasTarget)
                {
                    child.localRotation = Quaternion.Slerp(startPose.LocalRotation, targetPose.LocalRotation, t);
                    appliedCount++;
                }
                else if (hasTarget)
                {
                    child.localRotation = targetPose.LocalRotation;
                    appliedCount++;
                }
                else if (hasStart)
                {
                    child.localRotation = startPose.LocalRotation;
                    appliedCount++;
                }

                appliedCount += ApplyLerpLocalRotationsRecursive(child, startMap, targetMap, childPath, t);
            }

            return appliedCount;
        }

        /// <summary>散架布偶：按路径逐骨插值世界位姿，使分离的刚体零件收拢到目标骨架。</summary>
        private static int ApplyLerpWorldPoses(
            Transform hips,
            Dictionary<string, BonePose> startMap,
            Dictionary<string, BonePose> targetMap,
            float t)
        {
            int appliedCount = 0;
            foreach (KeyValuePair<string, BonePose> entry in targetMap)
            {
                string path = entry.Key;
                if (path == RootPath)
                {
                    continue;
                }

                Transform bone = FindBoneByPathFromHips(hips, path);
                if (bone == null)
                {
                    continue;
                }

                BonePose targetPose = entry.Value;
                if (startMap.TryGetValue(path, out BonePose startPose))
                {
                    Vector3 blendedPosition = Vector3.Lerp(startPose.WorldPosition, targetPose.WorldPosition, t);
                    Quaternion blendedRotation = Quaternion.Slerp(startPose.WorldRotation, targetPose.WorldRotation, t);
                    bone.SetPositionAndRotation(blendedPosition, blendedRotation);
                    appliedCount++;
                }
                else
                {
                    bone.SetPositionAndRotation(targetPose.WorldPosition, targetPose.WorldRotation);
                    appliedCount++;
                }
            }

            return appliedCount;
        }

        private static Transform FindBoneByPathFromHips(Transform hips, string pathFromRoot)
        {
            if (hips == null)
            {
                return null;
            }

            if (string.IsNullOrEmpty(pathFromRoot))
            {
                return hips;
            }

            Transform current = hips;
            int start = 0;
            while (start < pathFromRoot.Length)
            {
                int slash = pathFromRoot.IndexOf('/', start);
                string segment = slash < 0
                    ? pathFromRoot.Substring(start)
                    : pathFromRoot.Substring(start, slash - start);

                Transform next = null;
                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child.name == segment)
                    {
                        next = child;
                        break;
                    }
                }

                if (next == null)
                {
                    return null;
                }

                current = next;
                start = slash < 0 ? pathFromRoot.Length : slash + 1;
            }

            return current;
        }

        private void CaptureRecursive(Transform bone, bool isRoot, string pathFromRoot)
        {
            m_Bones.Add(new BonePose
            {
                BonePath = pathFromRoot,
                IsRoot = isRoot,
                WorldPosition = bone.position,
                WorldRotation = bone.rotation,
                LocalRotation = bone.localRotation
            });

            for (int i = 0; i < bone.childCount; i++)
            {
                Transform child = bone.GetChild(i);
                string childPath = BuildChildPath(pathFromRoot, child.name);
                CaptureRecursive(child, isRoot: false, childPath);
            }
        }

        private static string BuildChildPath(string parentPath, string childName)
        {
            return string.IsNullOrEmpty(parentPath) ? childName : parentPath + "/" + childName;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
