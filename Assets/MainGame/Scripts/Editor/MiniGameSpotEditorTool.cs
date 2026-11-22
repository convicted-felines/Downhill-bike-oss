#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MainGame.Editor
{
    /// <summary>
    /// 开发期 MiniGameSpot 工具：保留无冲突 SpotId、仅修复无效/重复项，并检查重复 SpotId。
    /// </summary>
    public sealed class MiniGameSpotEditorTool : EditorWindow
    {
        private const string WindowTitle = "MiniGameSpot 工具";
        private const string SpotIdPropertyName = "m_SpotId";

        private Vector2 m_ScrollPosition;

        private void OnSelectionChange()
        {
            Repaint();
        }

        private void OnFocus()
        {
            Repaint();
        }

        [MenuItem("Tools/局内小游戏/MiniGameSpot 工具", priority = 140)]
        private static void Open()
        {
            MiniGameSpotEditorTool window = GetWindow<MiniGameSpotEditorTool>(false, WindowTitle, true);
            window.minSize = new Vector2(420f, 420f);
            window.Show();
        }

        [MenuItem("Tools/局内小游戏/MiniGameSpot 自动递增编号", priority = 141)]
        private static void AutoAssignSpotIdsMenu()
        {
            AutoAssignSpotIds();
        }

        [MenuItem("Tools/局内小游戏/MiniGameSpot 检查重复 SpotId", priority = 142)]
        private static void CheckDuplicateSpotIdsMenu()
        {
            CheckDuplicateSpotIds();
        }

        [MenuItem("Tools/局内小游戏/自动对齐选中玩法的路径点门角度", priority = 144)]
        private static void AlignSelectedWaypointGatesMenu()
        {
            AlignSelectedWaypointGates();
        }

        private void OnGUI()
        {
            m_ScrollPosition = EditorGUILayout.BeginScrollView(m_ScrollPosition);

            EditorGUILayout.LabelField("MiniGameSpot 开发工具", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "作用于当前已加载场景（含未激活物体）。\n" +
                "自动编号：合法且无冲突的 SpotId 尽量保留；仅对 SpotId≤0 或重复冲突的放置点分配空闲编号。\n" +
                "冲突时优先保留已有物体（Manifest 位置匹配 / 场景内更早创建的物体），改新放入或复制出来的物体 Id。\n" +
                "重复检查会在 Console 输出重复 SpotId 及对应物体名称与路径。\n" +
                "导出会将当前已加载场景中的 Spot 写入 MiniGameSpotManifest.asset。",
                MessageType.Info);

            EditorGUILayout.Space(8f);

            if (GUILayout.Button("修复/分配 SpotId（保留无冲突）", GUILayout.Height(32f)))
            {
                AutoAssignSpotIds();
            }

            if (GUILayout.Button("检查重复 SpotId", GUILayout.Height(32f)))
            {
                CheckDuplicateSpotIds();
            }

            EditorGUILayout.Space(8f);

            if (GUILayout.Button("导出到 Spot Manifest", GUILayout.Height(32f)))
            {
                MiniGameSpotManifestBuilder.ExportSelectedOrDefaultManifest();
            }

            EditorGUILayout.Space(8f);
            MiniGameSpotSelectionHighlight.DrawSettingsGui();

            EditorGUILayout.Space(8f);
            DrawSelectionInfo();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("路径点门对齐", EditorStyles.boldLabel);
            bool yawOnly = EditorGUILayout.ToggleLeft(
                new GUIContent("仅 Y 轴转向（XZ 归零，无俯仰）", "开启后只改门板 Y 角，并对齐时把世界旋转 X/Z 归零；关闭则允许沿坡俯仰。"),
                MiniGameWaypointOrientationUtility.YawOnly);
            if (yawOnly != MiniGameWaypointOrientationUtility.YawOnly)
            {
                MiniGameWaypointOrientationUtility.YawOnly = yawOnly;
            }

            if (yawOnly)
            {
                EditorGUILayout.HelpBox("当前：仅绕 Y 轴。对齐时水平投影赛道方向，并将全部门板世界旋转的 X、Z 归零。", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox("当前：允许俯仰。门板 +X 可跟随赛道坡度倾斜。", MessageType.None);
            }

            MiniGameSpot[] selectedWaypointSpots = GetSelectedWaypointChallengeSpots();
            using (new EditorGUI.DisabledScope(selectedWaypointSpots.Length == 0))
            {
                if (GUILayout.Button("自动对齐选中玩法的路径点门角度", GUILayout.Height(32f)))
                {
                    AlignSelectedWaypointGates();
                }
            }

            EditorGUILayout.Space(8f);
            int spotCount = CollectSpotsInLoadedScenes().Count;
            int exportableSpotCount = CollectExportableSpotsInLoadedScenes().Count;
            EditorGUILayout.LabelField("当前已加载场景中的 MiniGameSpot 数量", spotCount.ToString());
            EditorGUILayout.LabelField("可导出到 Manifest 的放置点数量", exportableSpotCount.ToString());

            EditorGUILayout.EndScrollView();
        }

        private static void DrawSelectionInfo()
        {
            EditorGUILayout.LabelField("当前选中", EditorStyles.boldLabel);

            MiniGameSpot[] selectedSpots = Selection.GetFiltered<MiniGameSpot>(SelectionMode.Editable);
            if (selectedSpots == null || selectedSpots.Length == 0)
            {
                EditorGUILayout.HelpBox("未选中 MiniGameSpot。请在 Hierarchy 中选中限时/总计时玩法放置点。", MessageType.Warning);
                return;
            }

            if (selectedSpots.Length > 1)
            {
                int waypointChallengeCount = selectedSpots.Count(
                    spot => spot != null && MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(spot.MiniGameType));
                EditorGUILayout.HelpBox(
                    $"已选中 {selectedSpots.Length} 个 MiniGameSpot，其中路径点挑战玩法 {waypointChallengeCount} 个。\n" +
                    "对齐将作用于全部路径点挑战玩法；下方逐条列出各选中项。",
                    MessageType.Info);
            }

            for (int i = 0; i < selectedSpots.Length; i++)
            {
                MiniGameSpot spot = selectedSpots[i];
                if (spot == null)
                {
                    continue;
                }

                DrawSingleSpotSelectionInfo(spot, selectedSpots.Length > 1);
            }
        }

        private static void DrawSingleSpotSelectionInfo(MiniGameSpot spot, bool compact)
        {
            MiniGameEnum miniGameType = spot.MiniGameType;
            bool isWaypointChallenge = MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(miniGameType);
            bool isTotalTime = miniGameType == MiniGameEnum.总计时触发;
            bool isTimeLimited = miniGameType == MiniGameEnum.限时触发;

            Transform waypointsParent = spot.WaypointsParent;
            int waypointCount = waypointsParent != null ? waypointsParent.childCount : 0;
            string waypointsParentName = waypointsParent != null ? waypointsParent.name : "未指定";

            string typeLabel;
            MessageType messageType;
            if (isTotalTime)
            {
                typeLabel = "是 · 总计时触发";
                messageType = MessageType.Info;
            }
            else if (isTimeLimited)
            {
                typeLabel = "是 · 限时触发";
                messageType = MessageType.Info;
            }
            else if (isWaypointChallenge)
            {
                typeLabel = $"是 · {miniGameType}";
                messageType = MessageType.Info;
            }
            else
            {
                typeLabel = $"否 · 当前为 {miniGameType}";
                messageType = MessageType.Warning;
            }

            if (compact)
            {
                EditorGUILayout.LabelField(spot.name, EditorStyles.miniBoldLabel);
            }
            else
            {
                EditorGUILayout.LabelField("物体", spot.name);
            }

            EditorGUILayout.LabelField("SpotId", spot.SpotId.ToString());
            EditorGUILayout.LabelField("是否路径点挑战玩法", typeLabel);
            EditorGUILayout.LabelField("玩法类型", miniGameType.ToString());

            if (isWaypointChallenge)
            {
                EditorGUILayout.LabelField("WaypointsParent", waypointsParentName);
                EditorGUILayout.LabelField("路径点数量", waypointCount.ToString());
                EditorGUILayout.LabelField("限时秒数", spot.TimeLimitSeconds.ToString("0.##"));

                if (waypointsParent == null)
                {
                    EditorGUILayout.HelpBox("未指定 WaypointsParent，无法对齐路径点门角度。", MessageType.Warning);
                }
                else if (waypointCount == 0)
                {
                    EditorGUILayout.HelpBox("WaypointsParent 下没有路径点子物体。", MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        $"可对齐 {waypointCount} 个路径点门（+X 朝向来车方向）。",
                        messageType);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("该玩法不是限时/总计时触发，对齐按钮对其无效。", MessageType.Warning);
            }

            if (compact)
            {
                EditorGUILayout.Space(4f);
            }
        }

        private static MiniGameSpot[] GetSelectedWaypointChallengeSpots()
        {
            MiniGameSpot[] selectedSpots = Selection.GetFiltered<MiniGameSpot>(SelectionMode.Editable);
            if (selectedSpots == null || selectedSpots.Length == 0)
            {
                return System.Array.Empty<MiniGameSpot>();
            }

            return selectedSpots
                .Where(spot => spot != null && MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(spot.MiniGameType))
                .ToArray();
        }

        private static void AutoAssignSpotIds()
        {
            List<MiniGameSpot> spots = CollectSpotsInLoadedScenes()
                .Where(spot => !MiniGameSpotChallengeSessionUtility.IsEmbeddedChallengeSessionSpot(spot))
                .ToList();
            if (spots.Count == 0)
            {
                Debug.Log("[MiniGameSpot] 当前已加载场景中未找到 MiniGameSpot。");
                return;
            }

            MiniGameSpotManifest manifest = LoadDefaultManifest();
            HashSet<int> claimedIds = new HashSet<int>();
            List<MiniGameSpot> spotsNeedingReassign = new List<MiniGameSpot>();
            List<MiniGameSpot> validSpots = new List<MiniGameSpot>(spots.Count);

            // 无效 Id 一律改号；合法 Id 先分组，冲突时只改「较新」的物体。
            for (int i = 0; i < spots.Count; i++)
            {
                MiniGameSpot spot = spots[i];
                if (spot == null)
                {
                    continue;
                }

                if (spot.SpotId <= 0)
                {
                    spotsNeedingReassign.Add(spot);
                }
                else
                {
                    validSpots.Add(spot);
                }
            }

            foreach (IGrouping<int, MiniGameSpot> group in validSpots.GroupBy(spot => spot.SpotId))
            {
                List<MiniGameSpot> groupSpots = group.ToList();
                claimedIds.Add(group.Key);

                if (groupSpots.Count == 1)
                {
                    continue;
                }

                MiniGameSpot keeper = SelectConflictKeeper(groupSpots, group.Key, manifest);
                for (int i = 0; i < groupSpots.Count; i++)
                {
                    MiniGameSpot spot = groupSpots[i];
                    if (spot != keeper)
                    {
                        spotsNeedingReassign.Add(spot);
                    }
                }
            }

            if (spotsNeedingReassign.Count == 0)
            {
                Debug.Log($"[MiniGameSpot] 共 {spots.Count} 个放置点，SpotId 均合法且无冲突，无需改动。");
                return;
            }

            // 待改号物体按稳定性排序，保证空闲 Id 分配结果可预期。
            spotsNeedingReassign.Sort(CompareSpotForAutoNumbering);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("MiniGameSpot Auto Assign SpotId");

            HashSet<Scene> dirtyScenes = new HashSet<Scene>();
            int nextSpotId = 1;
            int changedCount = 0;

            for (int i = 0; i < spotsNeedingReassign.Count; i++)
            {
                MiniGameSpot spot = spotsNeedingReassign[i];
                if (spot == null)
                {
                    continue;
                }

                while (claimedIds.Contains(nextSpotId))
                {
                    nextSpotId++;
                }

                int assignedId = nextSpotId;
                claimedIds.Add(assignedId);
                nextSpotId++;

                if (spot.SpotId == assignedId)
                {
                    continue;
                }

                SerializedObject serializedSpot = new SerializedObject(spot);
                SerializedProperty spotIdProperty = serializedSpot.FindProperty(SpotIdPropertyName);
                if (spotIdProperty == null)
                {
                    Debug.LogError($"[MiniGameSpot] 无法在 '{GetDisplayName(spot.gameObject)}' 上找到字段 {SpotIdPropertyName}。");
                    continue;
                }

                Undo.RecordObject(spot, "MiniGameSpot Auto Assign SpotId");
                spotIdProperty.intValue = assignedId;
                serializedSpot.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(spot);
                changedCount++;

                Scene scene = spot.gameObject.scene;
                if (scene.IsValid())
                {
                    dirtyScenes.Add(scene);
                }
            }

            Undo.CollapseUndoOperations(undoGroup);

            foreach (Scene scene in dirtyScenes)
            {
                if (scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }

            int keptCount = spots.Count - spotsNeedingReassign.Count;
            Debug.Log(
                $"[MiniGameSpot] 自动编号完成：共 {spots.Count} 个放置点，保留 {keptCount} 个，改动 {changedCount} 个" +
                $"（无效或冲突；冲突时优先改新物体）。");
        }

        private static MiniGameSpotManifest LoadDefaultManifest()
        {
            return AssetDatabase.LoadAssetAtPath<MiniGameSpotManifest>(
                "Assets/MainGame/DataTables/AssetConfig/MiniGameSpotManifest.asset");
        }

        /// <summary>
        /// 冲突组内选出应保留原 SpotId 的物体：
        /// 若 Manifest 中有该 Id，优先保留仍靠近导出位置的物体；否则保留场景中更早创建的物体。
        /// </summary>
        private static MiniGameSpot SelectConflictKeeper(
            List<MiniGameSpot> candidates,
            int spotId,
            MiniGameSpotManifest manifest)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            List<MiniGameSpot> pool = candidates;
            if (manifest != null && manifest.TryGetEntry(spotId, out MiniGameSpotManifestEntry entry))
            {
                // 仅把「仍在导出位置附近」的物体视为已有点位，避免误伤已挪走的旧物体。
                const float matchRadiusSqr = 1f;
                List<MiniGameSpot> nearExported = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    MiniGameSpot spot = candidates[i];
                    if (spot == null)
                    {
                        continue;
                    }

                    if ((spot.transform.position - entry.Position).sqrMagnitude > matchRadiusSqr)
                    {
                        continue;
                    }

                    if (nearExported == null)
                    {
                        nearExported = new List<MiniGameSpot>();
                    }

                    nearExported.Add(spot);
                }

                if (nearExported != null && nearExported.Count > 0)
                {
                    pool = nearExported;
                }
            }

            MiniGameSpot keeper = null;
            for (int i = 0; i < pool.Count; i++)
            {
                MiniGameSpot candidate = pool[i];
                if (candidate == null)
                {
                    continue;
                }

                if (keeper == null || CompareSpotStability(candidate, keeper) < 0)
                {
                    keeper = candidate;
                }
            }

            return keeper;
        }

        /// <summary>
        /// 越小越「旧」、越应保留原 Id：场景名 → 本地 fileId → 层级路径。
        /// </summary>
        private static int CompareSpotStability(MiniGameSpot left, MiniGameSpot right)
        {
            if (ReferenceEquals(left, right))
            {
                return 0;
            }

            if (left == null)
            {
                return 1;
            }

            if (right == null)
            {
                return -1;
            }

            Scene leftScene = left.gameObject.scene;
            Scene rightScene = right.gameObject.scene;
            int sceneCompare = string.Compare(leftScene.name, rightScene.name, System.StringComparison.Ordinal);
            if (sceneCompare != 0)
            {
                return sceneCompare;
            }

            ulong leftFileId = GetSceneLocalFileId(left);
            ulong rightFileId = GetSceneLocalFileId(right);
            int fileIdCompare = leftFileId.CompareTo(rightFileId);
            if (fileIdCompare != 0)
            {
                return fileIdCompare;
            }

            return string.Compare(
                GetHierarchyPath(left.gameObject),
                GetHierarchyPath(right.gameObject),
                System.StringComparison.Ordinal);
        }

        private static ulong GetSceneLocalFileId(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return ulong.MaxValue;
            }

            GlobalObjectId globalId = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            return globalId.targetObjectId;
        }

        private static void CheckDuplicateSpotIds()
        {
            List<MiniGameSpot> spots = CollectSpotsInLoadedScenes()
                .Where(spot => !MiniGameSpotChallengeSessionUtility.IsEmbeddedChallengeSessionSpot(spot))
                .ToList();
            if (spots.Count == 0)
            {
                Debug.Log("[MiniGameSpot] 当前已加载场景中未找到 MiniGameSpot。");
                return;
            }

            IEnumerable<IGrouping<int, MiniGameSpot>> duplicateGroups = spots
                .Where(spot => spot != null && spot.SpotId > 0)
                .GroupBy(spot => spot.SpotId)
                .Where(group => group.Count() > 1)
                .OrderBy(group => group.Key);

            bool hasDuplicate = false;
            StringBuilder report = new StringBuilder();
            report.AppendLine("[MiniGameSpot] 重复 SpotId 检查结果：");

            foreach (IGrouping<int, MiniGameSpot> group in duplicateGroups)
            {
                hasDuplicate = true;
                report.AppendLine($"  SpotId = {group.Key}（共 {group.Count()} 个）");
                foreach (MiniGameSpot spot in group)
                {
                    report.AppendLine($"    - {GetDisplayName(spot.gameObject)}");
                }
            }

            List<MiniGameSpot> invalidSpots = spots
                .Where(spot => spot != null && spot.SpotId <= 0)
                .ToList();

            if (invalidSpots.Count > 0)
            {
                report.AppendLine("  SpotId <= 0（运行时不会生成实体）：");
                for (int i = 0; i < invalidSpots.Count; i++)
                {
                    report.AppendLine($"    - {GetDisplayName(invalidSpots[i].gameObject)} (SpotId = {invalidSpots[i].SpotId})");
                }
            }

            if (!hasDuplicate && invalidSpots.Count == 0)
            {
                Debug.Log($"[MiniGameSpot] 未发现重复 SpotId（共检查 {spots.Count} 个放置点）。");
                return;
            }

            if (hasDuplicate)
            {
                Debug.LogWarning(report.ToString());
            }
            else
            {
                Debug.Log(report.ToString());
            }
        }

        private static void AlignSelectedWaypointGates()
        {
            MiniGameSpot[] selectedSpots = Selection.GetFiltered<MiniGameSpot>(SelectionMode.Editable);
            if (selectedSpots == null || selectedSpots.Length == 0)
            {
                Debug.LogWarning("[路径点朝向] 请先选中限时触发或总计时触发的 MiniGameSpot。");
                return;
            }

            int totalAligned = 0;
            int handledSpots = 0;
            for (int i = 0; i < selectedSpots.Length; i++)
            {
                MiniGameSpot spot = selectedSpots[i];
                if (spot == null || !MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(spot.MiniGameType))
                {
                    continue;
                }

                totalAligned += MiniGameWaypointOrientationUtility.AlignWaypointGates(spot);
                handledSpots++;
            }

            if (handledSpots == 0)
            {
                Debug.LogWarning("[路径点朝向] 选中物体中没有限时/总计时玩法的 MiniGameSpot。");
                return;
            }

            Debug.Log($"[路径点朝向] 已处理 {handledSpots} 个玩法，共对齐 {totalAligned} 个路径点门。");
        }

        internal static List<MiniGameSpot> CollectSpotsInLoadedScenes()
        {
            MiniGameSpot[] spots = Object.FindObjectsOfType<MiniGameSpot>(true);
            return spots.Where(spot => spot != null).ToList();
        }

        internal static List<MiniGameSpot> CollectExportableSpotsInLoadedScenes()
        {
            return CollectSpotsInLoadedScenes()
                .Where(spot => spot.SpotId > 0
                    && spot.MiniGameType != MiniGameEnum.Unknown
                    && !MiniGameSpotChallengeSessionUtility.IsEmbeddedChallengeSessionSpot(spot))
                .ToList();
        }

        private static int CompareSpotForAutoNumbering(MiniGameSpot left, MiniGameSpot right)
        {
            return CompareSpotStability(left, right);
        }

        private static string GetDisplayName(GameObject gameObject)
        {
            if (gameObject == null)
            {
                return "<null>";
            }

            Scene scene = gameObject.scene;
            string scenePrefix = scene.IsValid() ? $"[{scene.name}] " : string.Empty;
            return $"{scenePrefix}{gameObject.name}  ({GetHierarchyPath(gameObject)})";
        }

        private static string GetHierarchyPath(GameObject gameObject)
        {
            if (gameObject == null)
            {
                return string.Empty;
            }

            string path = gameObject.name;
            Transform parent = gameObject.transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }
    }
}
#endif
