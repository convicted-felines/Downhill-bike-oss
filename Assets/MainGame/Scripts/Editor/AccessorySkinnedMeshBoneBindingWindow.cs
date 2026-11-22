#if UNITY_EDITOR
using MainGame;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public class AccessorySkinnedMeshBoneBindingWindow : EditorWindow
    {
        [SerializeField]
        private UnityEngine.Object m_Source;

        [SerializeField]
        private UnityEngine.Object m_Target;

        [SerializeField]
        private string m_RootBoneName = "Hips";

        [SerializeField]
        private Vector2 m_ScrollPosition;

        private string[] m_PreviewBoneNames;
        private string m_StatusMessage;
        private MessageType m_StatusType = MessageType.Info;

        // 上次自动识别值：若当前字段仍等于它，换目标时可继续自动刷新
        private string m_AutoRootBoneName;
        private UnityEngine.Object m_LastTargetForRoot;

        [MenuItem("Tools/饰品/服装饰品骨骼 Binding 工具")]
        public static void Open()
        {
            AccessorySkinnedMeshBoneBindingWindow window = GetWindow<AccessorySkinnedMeshBoneBindingWindow>(false, "服装饰品骨骼", true);
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshPreview();
        }

        private void OnSelectionChange()
        {
            if (m_Source != null && m_Target != null)
            {
                return;
            }

            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("服装饰品骨骼 Binding", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "写入时以「目标」预制体上的 Mesh 为准，从其所在 FBX 子资源读取骨骼名（与旧版菜单一致）。\n" +
                "「源」可选：仅当需指定 FBX 内服装蒙皮子物体且自动解析失败时填写（勿拖整条人偶 FBX）。\n" +
                "规范：" + AccessorySkinnedMeshBoneBindingUtility.DocPath,
                MessageType.None);

            EditorGUILayout.Space(4f);
            DrawObjectFields();
            DrawSelectionShortcuts();
            EditorGUILayout.Space(4f);
            DrawRootBoneField();
            EditorGUILayout.Space(4f);
            DrawPreview();
            EditorGUILayout.Space(4f);
            DrawStatus();
            EditorGUILayout.Space(4f);
            DrawActions();
        }

        private void DrawObjectFields()
        {
            EditorGUI.BeginChangeCheck();
            m_Source = EditorGUILayout.ObjectField(
                new GUIContent("源（可选）", "可选。请拖入与目标 Mesh 同款的 FBX 蒙皮子物体；不要拖整条 maya 人偶"),
                m_Source,
                typeof(UnityEngine.Object),
                false);
            m_Target = EditorGUILayout.ObjectField(
                new GUIContent("目标（饰品预制体）", "Entities/Accessories 下的服装饰品根节点"),
                m_Target,
                typeof(UnityEngine.Object),
                false);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshPreview();
            }
        }

        private void DrawSelectionShortcuts()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("源 ← 当前选择", GUILayout.Height(22f)))
            {
                FillSourceFromSelection();
            }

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

        private void DrawRootBoneField()
        {
            EditorGUI.BeginChangeCheck();
            m_RootBoneName = EditorGUILayout.TextField(
                new GUIContent("Root Bone Name", "留空则使用源 SkinnedMeshRenderer.rootBone 或首个骨骼"),
                m_RootBoneName);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshPreview();
            }
        }

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("骨骼预览", EditorStyles.boldLabel);

            SkinnedMeshRenderer sourceRenderer = AccessorySkinnedMeshBoneBindingUtility.ResolveSourceRenderer(m_Source);
            GameObject targetRoot = AccessorySkinnedMeshBoneBindingUtility.ResolveTargetRoot(m_Target);
            SkinnedMeshRenderer targetRenderer = targetRoot != null
                ? targetRoot.GetComponentInChildren<SkinnedMeshRenderer>(true)
                : null;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("目标网格", targetRenderer != null && targetRenderer.sharedMesh != null
                    ? targetRenderer.sharedMesh.name
                    : "—");
                EditorGUILayout.LabelField("将写入骨骼数", m_PreviewBoneNames != null ? m_PreviewBoneNames.Length.ToString() : "—");

                int bindposeCount = targetRenderer != null
                    ? AccessorySkinnedMeshBoneBindingUtility.GetBindposeCount(targetRenderer)
                    : 0;
                EditorGUILayout.LabelField("目标 bindpose", bindposeCount > 0 ? bindposeCount.ToString() : "—");

                bool countMatch = m_PreviewBoneNames != null && bindposeCount > 0 && m_PreviewBoneNames.Length == bindposeCount;
                bool countKnown = m_PreviewBoneNames != null && m_PreviewBoneNames.Length > 0;
                if (countKnown && bindposeCount > 0)
                {
                    EditorGUILayout.LabelField("数量校验", countMatch ? "一致" : "不一致", countMatch ? EditorStyles.label : EditorStyles.boldLabel);
                }

                m_ScrollPosition = EditorGUILayout.BeginScrollView(m_ScrollPosition, GUILayout.Height(160f));
                if (m_PreviewBoneNames != null && m_PreviewBoneNames.Length > 0)
                {
                    for (int i = 0; i < m_PreviewBoneNames.Length; i++)
                    {
                        EditorGUILayout.LabelField($"[{i}] {m_PreviewBoneNames[i]}");
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("（无预览数据，请指定目标并刷新）");
                }

                EditorGUILayout.EndScrollView();
            }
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
            EditorGUI.BeginDisabledGroup(m_Target == null);
            if (GUILayout.Button("写入 Binding", GUILayout.Height(32f)))
            {
                ApplyBinding();
            }

            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("打开制作规范文档"))
            {
                UnityEngine.Object doc = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AccessorySkinnedMeshBoneBindingUtility.DocPath);
                if (doc != null)
                {
                    AssetDatabase.OpenAsset(doc);
                }
                else
                {
                    EditorUtility.DisplayDialog("提示", "未找到文档：" + AccessorySkinnedMeshBoneBindingUtility.DocPath, "确定");
                }
            }
        }

        private void FillSourceFromSelection()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                SetStatus("请先在 Hierarchy 或 Project 中选中 FBX 蒙皮子物体。", MessageType.Warning);
                return;
            }

            for (int i = 0; i < selected.Length; i++)
            {
                SkinnedMeshRenderer renderer = selected[i].GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (renderer != null && HasAnyBone(renderer))
                {
                    m_Source = selected[i];
                    RefreshPreview();
                    SetStatus($"已填入源：{selected[i].name}", MessageType.Info);
                    return;
                }
            }

            SetStatus("当前选择中未找到带骨骼的 SkinnedMeshRenderer。", MessageType.Warning);
        }

        private void FillTargetFromSelection()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                SetStatus("请先选中服装饰品预制体根节点。", MessageType.Warning);
                return;
            }

            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i].GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                {
                    m_Target = selected[i];
                    RefreshPreview();
                    SetStatus($"已填入目标：{selected[i].name}", MessageType.Info);
                    return;
                }
            }

            SetStatus("当前选择中未找到含 SkinnedMeshRenderer 的对象。", MessageType.Warning);
        }

        private void RefreshPreview()
        {
            SkinnedMeshRenderer sourceRenderer = AccessorySkinnedMeshBoneBindingUtility.ResolveSourceRenderer(m_Source);
            GameObject targetRoot = AccessorySkinnedMeshBoneBindingUtility.ResolveTargetRoot(m_Target);
            SkinnedMeshRenderer targetRenderer = targetRoot != null
                ? targetRoot.GetComponentInChildren<SkinnedMeshRenderer>(true)
                : null;

            bool targetChanged = m_Target != m_LastTargetForRoot;
            m_LastTargetForRoot = m_Target;

            m_PreviewBoneNames = null;
            if (targetRenderer != null
                && AccessorySkinnedMeshBoneBindingUtility.TryResolveBoneNamesForBinding(
                    targetRenderer,
                    sourceRenderer,
                    out string[] names,
                    out SkinnedMeshRenderer rootRef,
                    out string hint))
            {
                m_PreviewBoneNames = names;
                if (!string.IsNullOrEmpty(hint))
                {
                    m_StatusMessage = hint;
                    m_StatusType = MessageType.Info;
                }
                else
                {
                    m_StatusMessage = null;
                }

                UpdateRootBoneNameIfNeeded(targetRoot, rootRef != null ? rootRef : sourceRenderer, names, targetChanged);
            }
            else if (targetRenderer != null)
            {
                m_StatusMessage = "未能从目标解析骨骼名，可指定与目标同款 FBX 内的服装蒙皮子物体作为源。";
                m_StatusType = MessageType.Warning;
            }

            Repaint();
        }

        // 目标切换，或当前仍是自动/默认值时刷新 Root Bone；手改且未换目标时保留
        private void UpdateRootBoneNameIfNeeded(
            GameObject targetRoot,
            SkinnedMeshRenderer rootRefRenderer,
            string[] boneNames,
            bool targetChanged)
        {
            string resolvedRoot = AccessorySkinnedMeshBoneBindingUtility.GetDefaultRootBoneName(rootRefRenderer, boneNames);

            if (targetRoot != null)
            {
                AccessorySkinnedMeshBoneBinding existing = targetRoot.GetComponent<AccessorySkinnedMeshBoneBinding>();
                if (existing != null && !string.IsNullOrWhiteSpace(existing.RootBoneName))
                {
                    resolvedRoot = existing.RootBoneName;
                }
            }

            bool stillAutoValue = string.IsNullOrWhiteSpace(m_RootBoneName)
                || m_RootBoneName == "Hips"
                || (!string.IsNullOrEmpty(m_AutoRootBoneName) && m_RootBoneName == m_AutoRootBoneName);

            if (targetChanged || stillAutoValue)
            {
                m_RootBoneName = resolvedRoot;
            }

            m_AutoRootBoneName = resolvedRoot;
        }

        private void ApplyBinding()
        {
            SkinnedMeshRenderer sourceRenderer = AccessorySkinnedMeshBoneBindingUtility.ResolveSourceRenderer(m_Source);
            GameObject targetRoot = AccessorySkinnedMeshBoneBindingUtility.ResolveTargetRoot(m_Target);

            if (!AccessorySkinnedMeshBoneBindingUtility.TryApply(
                    sourceRenderer,
                    targetRoot,
                    m_RootBoneName,
                    out string errorMessage,
                    out string infoMessage))
            {
                SetStatus(errorMessage, MessageType.Error);
                return;
            }

            RefreshPreview();
            SetStatus($"{infoMessage} → 「{targetRoot.name}」", MessageType.Info);
            Debug.Log($"[服装饰品骨骼] {infoMessage} 目标：{targetRoot.name}");
        }

        private void SetStatus(string message, MessageType type)
        {
            m_StatusMessage = message;
            m_StatusType = type;
            Repaint();
        }

        private static bool HasAnyBone(SkinnedMeshRenderer renderer)
        {
            Transform[] bones = renderer.bones;
            if (bones == null)
            {
                return false;
            }

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    return true;
                }
            }

            return AccessorySkinnedMeshBoneBindingUtility.CollectBoneNames(renderer) != null;
        }
    }
}
#endif
