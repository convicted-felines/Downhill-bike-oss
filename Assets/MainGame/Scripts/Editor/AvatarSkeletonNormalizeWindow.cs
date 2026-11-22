#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public sealed class AvatarSkeletonNormalizeWindow : EditorWindow
    {
        [SerializeField]
        private UnityEngine.Object m_FbxAsset;

        [SerializeField]
        private string m_RootBoneName = "mixamorig:Hips";

        [SerializeField]
        private int m_RootBoneIndex;

        [SerializeField]
        private Vector2 m_ScrollPosition;

        private string[] m_BoneNames = System.Array.Empty<string>();
        private AvatarSkeletonNormalizeUtility.NormalizePreviewEntry[] m_PreviewEntries;
        private string m_StatusMessage;
        private MessageType m_StatusType = MessageType.Info;

        [MenuItem("Tools/角色/Avatar 骨骼批量规范化")]
        public static void Open()
        {
            AvatarSkeletonNormalizeWindow window = GetWindow<AvatarSkeletonNormalizeWindow>(false, "Avatar 骨骼规范化", true);
            window.minSize = new Vector2(480f, 460f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshBoneList();
            RefreshPreview();
        }

        private void OnSelectionChange()
        {
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Avatar 骨骼批量规范化", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "用于 Mixamo 等 FBX 导入 Humanoid 后，在 Configure Avatar 界面中批量修正骨骼局部变换。\n" +
                "从指定根骨骼起递归处理所有子骨骼：Scale 设为 (1,1,1)，Rotation 按欧拉角吸附到 0° / ±90° / 180°。\n" +
                "建议流程：打开 FBX 的 Configure Avatar → 在本窗口指定 FBX 与根骨骼 → 预览 → 应用 → 再手动微调。",
                MessageType.None);

            EditorGUILayout.Space(4f);
            DrawFbxField();
            DrawRootBoneField();
            DrawSelectionShortcuts();
            EditorGUILayout.Space(4f);
            DrawPreview();
            EditorGUILayout.Space(4f);
            DrawStatus();
            EditorGUILayout.Space(4f);
            DrawActions();
        }

        private void DrawFbxField()
        {
            EditorGUI.BeginChangeCheck();
            m_FbxAsset = EditorGUILayout.ObjectField(
                new GUIContent("FBX 模型", "Project 中的 FBX 资源（Rig 需为 Humanoid）"),
                m_FbxAsset,
                typeof(UnityEngine.Object),
                false);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshBoneList();
                RefreshPreview();
            }

            if (AvatarSkeletonNormalizeUtility.TryResolveModelImporter(m_FbxAsset, out ModelImporter importer, out _))
            {
                EditorGUILayout.LabelField(
                    "Rig 类型",
                    importer.animationType.ToString(),
                    EditorStyles.miniLabel);
            }
        }

        private void DrawRootBoneField()
        {
            EditorGUILayout.LabelField("根骨骼", EditorStyles.boldLabel);

            if (m_BoneNames.Length == 0)
            {
                EditorGUILayout.TextField("骨骼名称", m_RootBoneName);
                EditorGUILayout.LabelField("（请先指定 FBX，或点击「FBX ← 当前选择」）", EditorStyles.miniLabel);
                return;
            }

            string[] options = m_BoneNames;
            m_RootBoneIndex = Mathf.Clamp(m_RootBoneIndex, 0, options.Length - 1);

            EditorGUI.BeginChangeCheck();
            m_RootBoneIndex = EditorGUILayout.Popup("根骨骼", m_RootBoneIndex, options);
            if (EditorGUI.EndChangeCheck())
            {
                m_RootBoneName = options[m_RootBoneIndex];
                RefreshPreview();
            }
            else
            {
                m_RootBoneName = options[m_RootBoneIndex];
            }
        }

        private void DrawSelectionShortcuts()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("FBX ← 当前选择", GUILayout.Height(22f)))
            {
                FillFbxFromSelection();
            }

            if (GUILayout.Button("根骨骼 ← Hierarchy 选择", GUILayout.Height(22f)))
            {
                FillRootBoneFromSelection();
            }

            if (GUILayout.Button("刷新预览", GUILayout.Height(22f)))
            {
                RefreshBoneList();
                RefreshPreview();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("预览", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (m_PreviewEntries != null && m_PreviewEntries.Length > 0)
                {
                    EditorGUILayout.LabelField("摘要", AvatarSkeletonNormalizeUtility.FormatPreviewSummary(m_PreviewEntries));
                }

                m_ScrollPosition = EditorGUILayout.BeginScrollView(m_ScrollPosition, GUILayout.Height(240f));
                if (m_PreviewEntries != null && m_PreviewEntries.Length > 0)
                {
                    for (int i = 0; i < m_PreviewEntries.Length; i++)
                    {
                        DrawPreviewRow(m_PreviewEntries[i]);
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("（无预览数据，请指定 FBX 与根骨骼）");
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private static void DrawPreviewRow(AvatarSkeletonNormalizeUtility.NormalizePreviewEntry entry)
        {
            Color previousColor = GUI.color;
            if (!entry.WillChange)
            {
                GUI.color = new Color(0.75f, 0.75f, 0.75f);
            }

            EditorGUILayout.LabelField(entry.BoneName, entry.WillChange ? "将修改" : "无变化");
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField(
                "Scale",
                $"{FormatVector3(entry.OldScale)} → {FormatVector3(entry.NewScale)}",
                EditorStyles.miniLabel);
            EditorGUILayout.LabelField(
                "Rotation",
                $"{FormatQuaternion(entry.OldRotation)} → {FormatQuaternion(entry.NewRotation)}",
                EditorStyles.miniLabel);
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
            bool canApply = m_FbxAsset != null
                && !string.IsNullOrEmpty(m_RootBoneName)
                && m_PreviewEntries != null
                && m_PreviewEntries.Length > 0;

            EditorGUI.BeginDisabledGroup(!canApply);
            if (GUILayout.Button("批量规范化子骨骼", GUILayout.Height(32f)))
            {
                ApplyNormalize();
            }

            EditorGUI.EndDisabledGroup();
        }

        private void FillFbxFromSelection()
        {
            if (AvatarSkeletonNormalizeUtility.TryResolveModelImporterFromSelection(out _, out string assetPath))
            {
                m_FbxAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
                RefreshBoneList();
                RefreshPreview();
                SetStatus($"已填入 FBX：{assetPath}", MessageType.Info);
                return;
            }

            Transform activeTransform = Selection.activeTransform;
            if (activeTransform != null)
            {
                m_RootBoneName = activeTransform.name;
                SyncRootBoneIndex();
            }

            SetStatus("当前选择中未找到 FBX。若已在 Configure Avatar 中选中骨骼，根骨骼名称已尝试填入。", MessageType.Warning);
        }

        private void FillRootBoneFromSelection()
        {
            Transform activeTransform = Selection.activeTransform;
            if (activeTransform == null)
            {
                SetStatus("请先在 Hierarchy 或 Configure Avatar 窗口中选中一根骨骼。", MessageType.Warning);
                return;
            }

            m_RootBoneName = activeTransform.name;
            SyncRootBoneIndex();
            RefreshPreview();
            SetStatus($"根骨骼已设为：{m_RootBoneName}", MessageType.Info);
        }

        private void RefreshBoneList()
        {
            m_BoneNames = System.Array.Empty<string>();
            m_RootBoneIndex = 0;

            if (!AvatarSkeletonNormalizeUtility.TryResolveModelImporter(m_FbxAsset, out _, out string assetPath))
            {
                return;
            }

            m_BoneNames = AvatarSkeletonNormalizeUtility.CollectBoneNames(assetPath);
            SyncRootBoneIndex();
        }

        private void SyncRootBoneIndex()
        {
            if (m_BoneNames.Length == 0)
            {
                return;
            }

            for (int i = 0; i < m_BoneNames.Length; i++)
            {
                if (m_BoneNames[i] == m_RootBoneName)
                {
                    m_RootBoneIndex = i;
                    return;
                }
            }

            m_RootBoneIndex = 0;
            m_RootBoneName = m_BoneNames[0];
        }

        private void RefreshPreview()
        {
            m_PreviewEntries = null;

            if (!AvatarSkeletonNormalizeUtility.TryResolveModelImporter(m_FbxAsset, out ModelImporter importer, out _))
            {
                if (m_FbxAsset != null)
                {
                    m_StatusMessage = "目标不是有效的 FBX ModelImporter。";
                    m_StatusType = MessageType.Warning;
                }
                else
                {
                    m_StatusMessage = null;
                }

                Repaint();
                return;
            }

            if (string.IsNullOrEmpty(m_RootBoneName))
            {
                m_StatusMessage = "请指定根骨骼。";
                m_StatusType = MessageType.Warning;
                Repaint();
                return;
            }

            if (AvatarSkeletonNormalizeUtility.TryBuildPreview(importer, m_RootBoneName, out AvatarSkeletonNormalizeUtility.NormalizePreviewEntry[] entries, out string error))
            {
                m_PreviewEntries = entries;
                m_StatusMessage = AvatarSkeletonNormalizeUtility.FormatPreviewSummary(entries);
                m_StatusType = MessageType.Info;
            }
            else
            {
                m_StatusMessage = error;
                m_StatusType = MessageType.Error;
            }

            Repaint();
        }

        private void ApplyNormalize()
        {
            if (!AvatarSkeletonNormalizeUtility.TryResolveModelImporter(m_FbxAsset, out ModelImporter importer, out string assetPath))
            {
                SetStatus("无法解析 FBX ModelImporter。", MessageType.Error);
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "确认批量规范化",
                    $"将对「{assetPath}」中从「{m_RootBoneName}」起的所有子骨骼写入 HumanDescription，并重新导入。\n\n是否继续？",
                    "应用",
                    "取消"))
            {
                return;
            }

            if (!AvatarSkeletonNormalizeUtility.TryApply(importer, m_RootBoneName, out int modifiedCount, out string error))
            {
                SetStatus(error, MessageType.Error);
                RefreshPreview();
                return;
            }

            RefreshBoneList();
            RefreshPreview();
            SetStatus(modifiedCount > 0
                ? $"已修改 {modifiedCount} 个骨骼并重新导入。请在 Configure Avatar 中核对并手动微调。"
                : "所有骨骼已符合目标值，无需修改。",
                MessageType.Info);
            Debug.Log($"[Avatar 骨骼规范化] {assetPath}，根骨骼：{m_RootBoneName}，修改数量：{modifiedCount}");
        }

        private void SetStatus(string message, MessageType type)
        {
            m_StatusMessage = message;
            m_StatusType = type;
            Repaint();
        }

        private static string FormatVector3(Vector3 value)
        {
            return $"({value.x:F3}, {value.y:F3}, {value.z:F3})";
        }

        private static string FormatQuaternion(Quaternion value)
        {
            Vector3 euler = value.eulerAngles;
            return $"({euler.x:F1}, {euler.y:F1}, {euler.z:F1})";
        }
    }
}
#endif
