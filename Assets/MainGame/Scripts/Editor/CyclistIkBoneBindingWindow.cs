#if UNITY_EDITOR
using MainGame;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public class CyclistIkBoneBindingWindow : EditorWindow
    {
        [SerializeField]
        private UnityEngine.Object m_Target;

        [SerializeField]
        private Vector2 m_ScrollPosition;

        private CyclistIkBoneBindingUtility.BindingPreviewEntry[] m_PreviewEntries;
        private string m_StatusMessage;
        private MessageType m_StatusType = MessageType.Info;

        [MenuItem("Tools/角色/骑行者 IK 骨骼绑定工具")]
        public static void Open()
        {
            CyclistIkBoneBindingWindow window = GetWindow<CyclistIkBoneBindingWindow>(false, "骑行者 IK 骨骼", true);
            window.minSize = new Vector2(460f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshPreview();
        }

        private void OnSelectionChange()
        {
            if (m_Target != null)
            {
                return;
            }

            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("骑行者 IK 骨骼自动绑定", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "针对 CharBase 变体预制体（如 CyclistModel1）：读取 Animator 上的 Humanoid Avatar 映射，\n" +
                "自动为「人物基础IK控制器」填入对应骨骼（不依赖 mixamorig 等固定命名）。\n" +
                "写入后请在 Inspector 展开各 IK 节点，核对 Root / Mid / Tip 是否正确。",
                MessageType.None);

            EditorGUILayout.Space(4f);
            DrawTargetField();
            DrawAvatarInfo();
            DrawSelectionShortcut();
            EditorGUILayout.Space(4f);
            DrawPreview();
            EditorGUILayout.Space(4f);
            DrawStatus();
            EditorGUILayout.Space(4f);
            DrawActions();
        }

        private void DrawTargetField()
        {
            EditorGUI.BeginChangeCheck();
            m_Target = EditorGUILayout.ObjectField(
                new GUIContent("骑行者预制体", "含 CyclistPrefabConfig 的根节点，如 CyclistModel1"),
                m_Target,
                typeof(UnityEngine.Object),
                false);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshPreview();
            }
        }

        private void DrawAvatarInfo()
        {
            GameObject root = CyclistIkBoneBindingUtility.ResolveCyclistRoot(m_Target);
            if (root == null)
            {
                return;
            }

            EditorGUILayout.LabelField("Avatar 来源", CyclistIkBoneBindingUtility.GetAvatarSummary(root), EditorStyles.miniLabel);
        }

        private void DrawSelectionShortcut()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("目标 ← 当前选择", GUILayout.Height(22f)))
            {
                FillTargetFromSelection();
            }

            if (GUILayout.Button("刷新预览", GUILayout.Height(22f)))
            {
                RefreshPreview();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("绑定预览", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (m_PreviewEntries != null && m_PreviewEntries.Length > 0)
                {
                    EditorGUILayout.LabelField("摘要", CyclistIkBoneBindingUtility.FormatPreviewSummary(m_PreviewEntries));
                }

                m_ScrollPosition = EditorGUILayout.BeginScrollView(m_ScrollPosition, GUILayout.Height(220f));
                if (m_PreviewEntries != null && m_PreviewEntries.Length > 0)
                {
                    for (int i = 0; i < m_PreviewEntries.Length; i++)
                    {
                        DrawPreviewRow(m_PreviewEntries[i]);
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("（无预览数据，请指定骑行者预制体并刷新）");
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private static void DrawPreviewRow(CyclistIkBoneBindingUtility.BindingPreviewEntry entry)
        {
            string resolvedName = entry.Resolved != null ? entry.Resolved.name : "— 未找到 —";
            string currentName = entry.Current != null ? entry.Current.name : "（空）";
            string status;
            Color previousColor = GUI.color;

            if (entry.IsMissing)
            {
                status = "缺失";
                GUI.color = new Color(1f, 0.45f, 0.45f);
            }
            else if (entry.WillChange)
            {
                status = "将更新";
                GUI.color = new Color(1f, 0.85f, 0.35f);
            }
            else
            {
                status = "已匹配";
                GUI.color = Color.white;
            }

            EditorGUILayout.LabelField($"[{status}] {entry.Slot}");
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField($"Avatar 映射：{entry.Expected}");
            EditorGUILayout.LabelField($"当前引用：{currentName}");
            EditorGUILayout.LabelField($"解析结果：{resolvedName}");
            EditorGUI.indentLevel--;
            GUI.color = previousColor;
        }

        private void DrawStatus()
        {
            if (!string.IsNullOrEmpty(m_StatusMessage))
            {
                EditorGUILayout.HelpBox(m_StatusMessage, m_StatusType);
            }
        }

        private void DrawActions()
        {
            bool canApply = m_Target != null && m_PreviewEntries != null && m_PreviewEntries.Length > 0;
            EditorGUI.BeginDisabledGroup(!canApply);
            if (GUILayout.Button("自动绑定 IK 骨骼", GUILayout.Height(32f)))
            {
                ApplyBinding();
            }

            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(m_Target == null);
            if (GUILayout.Button("在 Inspector 中打开", GUILayout.Height(24f)))
            {
                GameObject root = CyclistIkBoneBindingUtility.ResolveCyclistRoot(m_Target);
                if (root != null)
                {
                    Selection.activeObject = root;
                    EditorGUIUtility.PingObject(root);
                }
            }

            EditorGUI.EndDisabledGroup();
        }

        private void FillTargetFromSelection()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                SetStatus("请先在 Hierarchy 或 Project 中选中骑行者预制体。", MessageType.Warning);
                return;
            }

            for (int i = 0; i < selected.Length; i++)
            {
                GameObject root = CyclistIkBoneBindingUtility.ResolveCyclistRoot(selected[i]);
                if (root != null)
                {
                    m_Target = root;
                    RefreshPreview();
                    SetStatus($"已填入目标：{root.name}", MessageType.Info);
                    return;
                }
            }

            SetStatus("当前选择中未找到含 CyclistPrefabConfig 的对象。", MessageType.Warning);
        }

        private void RefreshPreview()
        {
            m_PreviewEntries = null;
            GameObject root = CyclistIkBoneBindingUtility.ResolveCyclistRoot(m_Target);
            if (root == null)
            {
                if (m_Target != null)
                {
                    m_StatusMessage = "目标上未找到 CyclistPrefabConfig。";
                    m_StatusType = MessageType.Warning;
                }
                else
                {
                    m_StatusMessage = null;
                }

                Repaint();
                return;
            }

            if (CyclistIkBoneBindingUtility.TryBuildPreview(root, out CyclistIkBoneBindingUtility.BindingPreviewEntry[] entries, out string error))
            {
                m_PreviewEntries = entries;
                m_StatusMessage = CyclistIkBoneBindingUtility.FormatPreviewSummary(entries);
                m_StatusType = MessageType.Info;
            }
            else
            {
                m_StatusMessage = error;
                m_StatusType = MessageType.Error;
            }

            Repaint();
        }

        private void ApplyBinding()
        {
            GameObject root = CyclistIkBoneBindingUtility.ResolveCyclistRoot(m_Target);
            if (!CyclistIkBoneBindingUtility.TryApply(root, out string errorMessage, out string infoMessage))
            {
                SetStatus(errorMessage, MessageType.Error);
                RefreshPreview();
                return;
            }

            RefreshPreview();
            SetStatus($"{infoMessage} → 「{root.name}」", MessageType.Info);
            Debug.Log($"[骑行者 IK 骨骼] {infoMessage} 目标：{root.name}");
        }

        private void SetStatus(string message, MessageType type)
        {
            m_StatusMessage = message;
            m_StatusType = type;
            Repaint();
        }
    }
}
#endif
