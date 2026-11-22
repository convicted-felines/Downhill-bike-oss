#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using GameFramework.Event;
using MainGame;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    /// <summary>
    /// 运行中快速设置车手世界坐标。直接拖动带刚体的车手会被物理拉回，本窗口通过 <see cref="CyclistEntity.SetCyclistWorldPose"/> 正确写入位姿。
    /// 编辑模式下可从选中物体记录多个世界坐标书签，进入 Play 后直接应用到车手。
    /// </summary>
    public sealed class CyclistPositionToolWindow : EditorWindow
    {
        const string WindowTitle = "车手位置工具";
        const string PrefsPrefix = "MainGame.CyclistPositionTool.";
        const string BookmarksPrefsKey = PrefsPrefix + "Bookmarks";

        [Serializable]
        sealed class PoseBookmark
        {
            public string Name;
            public Vector3 Position;
            public Vector3 RotationEuler;
            public string SourceObjectName;
        }

        [Serializable]
        sealed class PoseBookmarkStore
        {
            public PoseBookmark[] Items = Array.Empty<PoseBookmark>();
        }

        [SerializeField]
        CyclistEntity m_Cyclist;

        [SerializeField]
        Transform m_TargetTransform;

        [SerializeField]
        Vector3 m_WorldPosition;

        [SerializeField]
        Vector3 m_WorldRotationEuler;

        [SerializeField]
        bool m_ApplyRotation = true;

        [SerializeField]
        bool m_OnlyPosition;

        [SerializeField]
        string m_NewBookmarkName = string.Empty;

        readonly List<PoseBookmark> m_Bookmarks = new List<PoseBookmark>();
        Vector2 m_BookmarkScroll;
        bool m_SubscribedToCyclistCreated;

        [MenuItem("Tools/角色/车手位置工具", priority = 120)]
        static void Open()
        {
            CyclistPositionToolWindow window = GetWindow<CyclistPositionToolWindow>(false, WindowTitle, true);
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        [MenuItem("GameObject/车手位置工具/打开窗口", false, 49)]
        static void OpenFromGameObjectMenu()
        {
            Open();
        }

        [MenuItem("GameObject/车手位置工具/将当前选择设为车手", false, 50)]
        static void SetCyclistFromSelectionMenu()
        {
            CyclistPositionToolWindow window = GetWindow<CyclistPositionToolWindow>(false, WindowTitle, true);
            window.TryAssignCyclistFromSelection();
            window.Show();
        }

        [MenuItem("GameObject/车手位置工具/将当前选择设为车手", true)]
        static bool ValidateSetCyclistFromSelectionMenu()
        {
            return Application.isPlaying && TryFindCyclistFromSelection(Selection.activeGameObject) != null;
        }

        [MenuItem("GameObject/车手位置工具/记录当前位置到书签", false, 51)]
        static void RecordSelectionToBookmarkMenu()
        {
            CyclistPositionToolWindow window = GetWindow<CyclistPositionToolWindow>(false, WindowTitle, true);
            window.LoadBookmarks();
            window.RecordBookmarkFromSelection();
            window.Show();
        }

        [MenuItem("GameObject/车手位置工具/记录当前位置到书签", true)]
        static bool ValidateRecordSelectionToBookmarkMenu()
        {
            return Selection.activeTransform != null;
        }

        void OnEnable()
        {
            m_OnlyPosition = EditorPrefs.GetBool(PrefsPrefix + nameof(m_OnlyPosition), false);
            m_ApplyRotation = EditorPrefs.GetBool(PrefsPrefix + nameof(m_ApplyRotation), true);
            LoadBookmarks();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            TrySubscribeToCyclistCreatedEvent();
        }

        void OnDisable()
        {
            EditorPrefs.SetBool(PrefsPrefix + nameof(m_OnlyPosition), m_OnlyPosition);
            EditorPrefs.SetBool(PrefsPrefix + nameof(m_ApplyRotation), m_ApplyRotation);
            SaveBookmarks();
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            UnsubscribeFromCyclistCreatedEvent();
        }

        void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                TrySubscribeToCyclistCreatedEvent();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                UnsubscribeFromCyclistCreatedEvent();
                m_Cyclist = null;
            }
        }

        void TrySubscribeToCyclistCreatedEvent()
        {
            if (m_SubscribedToCyclistCreated || !Application.isPlaying)
            {
                return;
            }

            if (GameEntry.Event == null)
            {
                EditorApplication.update += WaitForGameEntryAndSubscribe;
                return;
            }

            GameEntry.Event.Subscribe(CyclistEntityCreatedEvent.EventId, OnCyclistEntityCreated);
            m_SubscribedToCyclistCreated = true;
            TryAutoFillExistingMainCyclist();
        }

        void WaitForGameEntryAndSubscribe()
        {
            if (!Application.isPlaying)
            {
                EditorApplication.update -= WaitForGameEntryAndSubscribe;
                return;
            }

            if (GameEntry.Event == null)
            {
                return;
            }

            EditorApplication.update -= WaitForGameEntryAndSubscribe;
            TrySubscribeToCyclistCreatedEvent();
        }

        void UnsubscribeFromCyclistCreatedEvent()
        {
            EditorApplication.update -= WaitForGameEntryAndSubscribe;
            if (!m_SubscribedToCyclistCreated)
            {
                return;
            }

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Unsubscribe(CyclistEntityCreatedEvent.EventId, OnCyclistEntityCreated);
            }

            m_SubscribedToCyclistCreated = false;
        }

        void OnCyclistEntityCreated(object sender, GameEventArgs e)
        {
            CyclistEntityCreatedEvent ne = e as CyclistEntityCreatedEvent;
            if (ne == null || ne.EntityId == 0 || GameEntry.Entity == null || !GameEntry.Entity.HasEntity(ne.EntityId))
            {
                return;
            }

            CyclistEntity cyclist = GameEntry.Entity.GetGameEntity(ne.EntityId) as CyclistEntity;
            if (cyclist == null)
            {
                return;
            }

            AssignCyclist(cyclist, log: true);
        }

        void TryAutoFillExistingMainCyclist()
        {
            if (m_Cyclist != null || GameEntry.BuiltinData == null)
            {
                return;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist != null)
            {
                AssignCyclist(cyclist, log: false);
            }
        }

        void AssignCyclist(CyclistEntity cyclist, bool log)
        {
            if (cyclist == null)
            {
                return;
            }

            m_Cyclist = cyclist;
            ReadPoseFromCyclist(cyclist);
            Repaint();

            if (log)
            {
                Debug.Log($"[车手位置工具] 已自动填充最新车手「{cyclist.name}」");
            }
        }

        void OnSelectionChange()
        {
            Repaint();
        }

        void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(WindowTitle, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "编辑模式：在 Hierarchy 选中场景物体，将世界坐标记录到书签列表（可存多个，跨 Play 持久化）。\n" +
                "运行中：选中车手后点「应用位姿」，或在书签列表点「应用到车手」。\n" +
                "车手会在角色创建时自动填充；会通过 SetCyclistWorldPose 同步刚体，避免拖动后回弹。",
                MessageType.Info);

            DrawCyclistSection();
            EditorGUILayout.Space(8f);
            DrawPoseSection();
            EditorGUILayout.Space(8f);
            DrawApplySection();
            EditorGUILayout.Space(8f);
            DrawBookmarkSection();

            if (!Application.isPlaying)
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox("「应用到车手」需进入 Play 模式；记录书签可在编辑模式下完成。", MessageType.Warning);
            }
        }

        void DrawCyclistSection()
        {
            EditorGUILayout.LabelField("车手", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            m_Cyclist = (CyclistEntity)EditorGUILayout.ObjectField("CyclistEntity", m_Cyclist, typeof(CyclistEntity), true);
            if (EditorGUI.EndChangeCheck() && m_Cyclist != null)
            {
                ReadPoseFromCyclist(m_Cyclist);
            }

            GameObject selected = Selection.activeGameObject;
            using (new EditorGUI.DisabledScope(selected == null))
            {
                EditorGUILayout.ObjectField("Hierarchy 当前选择", selected, typeof(GameObject), true);
            }

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("使用当前选择", GUILayout.Height(24f)))
                {
                    TryAssignCyclistFromSelection();
                }

                if (GUILayout.Button("定位主车手", GUILayout.Height(24f)))
                {
                    TryAssignMainCyclist();
                }
            }
            EditorGUILayout.EndHorizontal();

            if (m_Cyclist != null)
            {
                EditorGUILayout.LabelField("状态", m_Cyclist.cyclistState.ToString(), EditorStyles.miniLabel);
                EditorGUILayout.LabelField("当前坐标", m_Cyclist.CachedTransform.position.ToString("F3"), EditorStyles.miniLabel);
            }
        }

        void DrawPoseSection()
        {
            EditorGUILayout.LabelField("目标位姿", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            m_TargetTransform = (Transform)EditorGUILayout.ObjectField(
                new GUIContent("参考物体", "读取或使用该 Transform 的世界位姿"),
                m_TargetTransform,
                typeof(Transform),
                true);
            if (EditorGUI.EndChangeCheck() && m_TargetTransform != null)
            {
                ReadPoseFromTransform(m_TargetTransform);
            }

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(Selection.activeTransform == null))
            {
                if (GUILayout.Button("使用当前选择", GUILayout.Height(22f)))
                {
                    TryAssignTargetFromSelection();
                }
            }

            using (new EditorGUI.DisabledScope(m_TargetTransform == null))
            {
                if (GUILayout.Button("从参考物体读取", GUILayout.Height(22f)))
                {
                    ReadPoseFromTransform(m_TargetTransform);
                }
            }

            using (new EditorGUI.DisabledScope(m_Cyclist == null))
            {
                if (GUILayout.Button("读取车手当前位姿", GUILayout.Height(22f)))
                {
                    ReadPoseFromCyclist(m_Cyclist);
                }
            }
            EditorGUILayout.EndHorizontal();

            m_WorldPosition = EditorGUILayout.Vector3Field("世界坐标", m_WorldPosition);

            m_OnlyPosition = EditorGUILayout.Toggle(new GUIContent("仅移动位置", "勾选后应用时保留车手当前朝向"), m_OnlyPosition);
            using (new EditorGUI.DisabledScope(m_OnlyPosition))
            {
                m_ApplyRotation = EditorGUILayout.Toggle("应用旋转", m_ApplyRotation);
                m_WorldRotationEuler = EditorGUILayout.Vector3Field("世界旋转 (Euler)", m_WorldRotationEuler);
            }
        }

        void DrawApplySection()
        {
            bool canApply = Application.isPlaying && m_Cyclist != null;
            using (new EditorGUI.DisabledScope(!canApply))
            {
                if (GUILayout.Button("应用位姿", GUILayout.Height(32f)))
                {
                    ApplyPoseToCyclist();
                }
            }

            if (Application.isPlaying && m_Cyclist == null)
            {
                EditorGUILayout.HelpBox("请先指定车手。", MessageType.Warning);
            }
        }

        void DrawBookmarkSection()
        {
            EditorGUILayout.LabelField("位置书签", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "编辑模式下选中物体后点「从当前选择记录」即可保存；进入 Play 后对书签点「应用到车手」。",
                MessageType.None);

            m_NewBookmarkName = EditorGUILayout.TextField(
                new GUIContent("书签名称", "留空则使用物体名或自动编号"),
                m_NewBookmarkName);

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(Selection.activeTransform == null))
            {
                if (GUILayout.Button("从当前选择记录", GUILayout.Height(24f)))
                {
                    RecordBookmarkFromSelection();
                }
            }

            using (new EditorGUI.DisabledScope(m_TargetTransform == null))
            {
                if (GUILayout.Button("从参考物体记录", GUILayout.Height(24f)))
                {
                    RecordBookmarkFromTransform(m_TargetTransform);
                }
            }

            if (GUILayout.Button("从目标位姿记录", GUILayout.Height(24f)))
            {
                RecordBookmark(m_WorldPosition, m_WorldRotationEuler, "目标位姿", m_NewBookmarkName);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"已存 {m_Bookmarks.Count} 个", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(m_Bookmarks.Count == 0))
            {
                if (GUILayout.Button("清空全部", GUILayout.Width(72f)))
                {
                    if (EditorUtility.DisplayDialog(WindowTitle, "确定清空全部位置书签？", "清空", "取消"))
                    {
                        m_Bookmarks.Clear();
                        SaveBookmarks();
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            if (m_Bookmarks.Count == 0)
            {
                EditorGUILayout.HelpBox("暂无书签。选中场景物体后点击「从当前选择记录」。", MessageType.Info);
                return;
            }

            m_BookmarkScroll = EditorGUILayout.BeginScrollView(m_BookmarkScroll, GUILayout.MinHeight(120f), GUILayout.MaxHeight(260f));
            for (int i = 0; i < m_Bookmarks.Count; i++)
            {
                DrawBookmarkItem(i);
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawBookmarkItem(int index)
        {
            PoseBookmark bookmark = m_Bookmarks[index];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            bookmark.Name = EditorGUILayout.TextField("名称", bookmark.Name);
            if (EditorGUI.EndChangeCheck())
            {
                SaveBookmarks();
            }

            EditorGUILayout.LabelField("坐标", bookmark.Position.ToString("F3"), EditorStyles.miniLabel);
            EditorGUILayout.LabelField("旋转", bookmark.RotationEuler.ToString("F1"), EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(bookmark.SourceObjectName))
            {
                EditorGUILayout.LabelField("来源", bookmark.SourceObjectName, EditorStyles.miniLabel);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("加载到位姿", GUILayout.Height(22f)))
            {
                m_WorldPosition = bookmark.Position;
                m_WorldRotationEuler = bookmark.RotationEuler;
            }

            bool canApply = Application.isPlaying && m_Cyclist != null;
            using (new EditorGUI.DisabledScope(!canApply))
            {
                if (GUILayout.Button("应用到车手", GUILayout.Height(22f)))
                {
                    ApplyBookmarkToCyclist(bookmark);
                }
            }

            if (GUILayout.Button("删除", GUILayout.Width(48f), GUILayout.Height(22f)))
            {
                m_Bookmarks.RemoveAt(index);
                SaveBookmarks();
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        void TryAssignTargetFromSelection()
        {
            Transform target = Selection.activeTransform;
            if (target == null)
            {
                EditorUtility.DisplayDialog(WindowTitle, "请先在 Hierarchy 中选中参考物体。", "确定");
                return;
            }

            m_TargetTransform = target;
            ReadPoseFromTransform(target);
        }

        void RecordBookmarkFromSelection()
        {
            Transform target = Selection.activeTransform;
            if (target == null)
            {
                EditorUtility.DisplayDialog(WindowTitle, "请先在 Hierarchy 中选中要记录的物体。", "确定");
                return;
            }

            RecordBookmarkFromTransform(target);
        }

        void RecordBookmarkFromTransform(Transform target)
        {
            if (target == null)
            {
                return;
            }

            RecordBookmark(target.position, target.rotation.eulerAngles, target.name, m_NewBookmarkName);
            m_TargetTransform = target;
            ReadPoseFromTransform(target);
        }

        void RecordBookmark(Vector3 position, Vector3 rotationEuler, string sourceObjectName, string preferredName)
        {
            string name = string.IsNullOrWhiteSpace(preferredName)
                ? BuildDefaultBookmarkName(sourceObjectName)
                : preferredName.Trim();

            PoseBookmark bookmark = new PoseBookmark
            {
                Name = name,
                Position = position,
                RotationEuler = rotationEuler,
                SourceObjectName = sourceObjectName ?? string.Empty,
            };

            m_Bookmarks.Add(bookmark);
            m_NewBookmarkName = string.Empty;
            SaveBookmarks();
            Debug.Log($"[车手位置工具] 已记录书签「{bookmark.Name}」→ pos={bookmark.Position} rot={bookmark.RotationEuler}");
            Repaint();
        }

        string BuildDefaultBookmarkName(string sourceObjectName)
        {
            string baseName = string.IsNullOrWhiteSpace(sourceObjectName) ? "书签" : sourceObjectName.Trim();
            int index = m_Bookmarks.Count + 1;
            return $"{baseName}_{index}";
        }

        void ApplyBookmarkToCyclist(PoseBookmark bookmark)
        {
            if (bookmark == null)
            {
                return;
            }

            m_WorldPosition = bookmark.Position;
            m_WorldRotationEuler = bookmark.RotationEuler;
            ApplyPoseToCyclist();
        }

        void LoadBookmarks()
        {
            m_Bookmarks.Clear();
            string json = EditorPrefs.GetString(BookmarksPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            try
            {
                PoseBookmarkStore loaded = JsonUtility.FromJson<PoseBookmarkStore>(json);
                if (loaded?.Items == null || loaded.Items.Length == 0)
                {
                    return;
                }

                m_Bookmarks.AddRange(loaded.Items);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[车手位置工具] 读取书签失败，已重置。{exception.Message}");
                m_Bookmarks.Clear();
            }
        }

        void SaveBookmarks()
        {
            PoseBookmarkStore store = new PoseBookmarkStore
            {
                Items = m_Bookmarks.ToArray(),
            };
            EditorPrefs.SetString(BookmarksPrefsKey, JsonUtility.ToJson(store));
        }

        void TryAssignCyclistFromSelection()
        {
            CyclistEntity cyclist = TryFindCyclistFromSelection(Selection.activeGameObject);
            if (cyclist == null)
            {
                EditorUtility.DisplayDialog(WindowTitle, "当前选择及其父级中未找到 CyclistEntity。", "确定");
                return;
            }

            AssignCyclist(cyclist, log: false);
        }

        void TryAssignMainCyclist()
        {
            if (!Application.isPlaying || GameEntry.BuiltinData == null)
            {
                EditorUtility.DisplayDialog(WindowTitle, "请在运行中且 GameEntry 已初始化后使用。", "确定");
                return;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist == null)
            {
                EditorUtility.DisplayDialog(WindowTitle, "未找到 mainCyclist，请确认关卡已生成玩家。", "确定");
                return;
            }

            AssignCyclist(cyclist, log: false);
            Selection.activeGameObject = cyclist.gameObject;
        }

        void ReadPoseFromCyclist(CyclistEntity cyclist)
        {
            if (cyclist == null)
            {
                return;
            }

            Transform transform = cyclist.CachedTransform;
            m_WorldPosition = transform.position;
            m_WorldRotationEuler = transform.rotation.eulerAngles;
        }

        void ReadPoseFromTransform(Transform target)
        {
            if (target == null)
            {
                return;
            }

            m_WorldPosition = target.position;
            m_WorldRotationEuler = target.rotation.eulerAngles;
        }

        void ApplyPoseToCyclist()
        {
            if (m_Cyclist == null)
            {
                return;
            }

            Vector3 position = m_WorldPosition;
            Quaternion rotation = m_OnlyPosition || !m_ApplyRotation
                ? m_Cyclist.CachedTransform.rotation
                : Quaternion.Euler(m_WorldRotationEuler);

            if (!TryPrepareCyclistForPose(m_Cyclist, position, rotation, out string error, out bool poseAlreadyApplied))
            {
                EditorUtility.DisplayDialog("应用失败", error, "确定");
                return;
            }

            if (!poseAlreadyApplied)
            {
                m_Cyclist.SetCyclistWorldPose(position, rotation);
            }

            Debug.Log($"[车手位置工具] 已移动「{m_Cyclist.name}」→ pos={position} rot={rotation.eulerAngles}");
        }

        static bool TryPrepareCyclistForPose(
            CyclistEntity cyclist,
            Vector3 position,
            Quaternion rotation,
            out string error,
            out bool poseAlreadyApplied)
        {
            error = null;
            poseAlreadyApplied = false;
            if (cyclist == null)
            {
                error = "车手无效。";
                return false;
            }

            if (cyclist.cyclistState == CyclistState.摔落)
            {
                if (!cyclist.TryAbortRagdollFallToWalkAt(position, rotation))
                {
                    error = "车手处于摔落状态，无法中断布偶并复位。";
                    return false;
                }

                poseAlreadyApplied = true;
                return true;
            }

            if (cyclist.cyclistState == CyclistState.骑行)
            {
                cyclist.ForceExitCyclingToWalk();
            }

            return true;
        }

        static CyclistEntity TryFindCyclistFromSelection(GameObject selected)
        {
            if (selected == null)
            {
                return null;
            }

            return selected.GetComponentInParent<CyclistEntity>();
        }
    }
}
#endif
