#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public sealed class AnimationCurveRiskScannerWindow : EditorWindow
    {
        enum RiskLevel
        {
            Low = 0,
            Medium = 1,
            High = 2
        }

        sealed class IssueRecord
        {
            public RiskLevel Level;
            public string Reason;
            public string PropertyName;
            public string BindingPath;
            public string BindingTypeName;
            public bool IsObjectReferenceCurve;
            public int KeyCount;
            public float MinValue;
            public float MaxValue;
            public bool HasNumericRange;
        }

        sealed class ClipScanResult
        {
            public AnimationClip Clip;
            public string ClipPath;
            public List<IssueRecord> Issues = new List<IssueRecord>();
            public bool Foldout = true;

            public int HighCount => Issues.Count(i => i.Level == RiskLevel.High);
            public int MediumCount => Issues.Count(i => i.Level == RiskLevel.Medium);
            public int LowCount => Issues.Count(i => i.Level == RiskLevel.Low);
            public int MaxRisk => Issues.Count == 0 ? 0 : (int)Issues.Max(i => i.Level);
        }

        const string WindowTitle = "动画风险扫描";

        readonly List<UnityEngine.Object> m_InputObjects = new List<UnityEngine.Object>();
        readonly List<ClipScanResult> m_Results = new List<ClipScanResult>();

        Vector2 m_InputScroll;
        Vector2 m_ResultScroll;
        bool m_OnlyShowRiskClips = true;
        bool m_ShowLowRisk = false;

        [MenuItem("Tools/动画风险扫描", priority = 131)]
        static void Open()
        {
            var window = GetWindow<AnimationCurveRiskScannerWindow>(WindowTitle);
            window.minSize = new Vector2(760f, 500f);
            window.Show();
        }

        void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("动画曲线风险扫描（IK/约束参数）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "拖入 AnimationClip、FBX 或文件夹，扫描动画是否写入约束相关字段（例如 m_Weight / m_Data.m_TargetPositionWeight / m_Data.m_TargetRotationWeight）。",
                MessageType.Info);

            DrawInputArea();
            EditorGUILayout.Space(8f);
            DrawScanOptions();
            EditorGUILayout.Space(8f);
            DrawActionButtons();
            EditorGUILayout.Space(8f);
            DrawResults();
        }

        void DrawInputArea()
        {
            EditorGUILayout.LabelField("扫描目标", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("从当前选择添加", GUILayout.Width(140f)))
                    AddSelectedObjects();

                if (GUILayout.Button("清空输入", GUILayout.Width(90f)))
                    m_InputObjects.Clear();
            }

            EditorGUILayout.Space(4f);
            Rect dropRect = GUILayoutUtility.GetRect(0f, 56f, GUILayout.ExpandWidth(true));
            GUI.Box(dropRect, "拖拽 AnimationClip / FBX / 文件夹 到此处");
            HandleDragAndDrop(dropRect);

            EditorGUILayout.Space(4f);
            m_InputScroll = EditorGUILayout.BeginScrollView(m_InputScroll, GUILayout.Height(120f));
            int removeIndex = -1;
            for (int i = 0; i < m_InputObjects.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    m_InputObjects[i] = EditorGUILayout.ObjectField(m_InputObjects[i], typeof(UnityEngine.Object), false);
                    if (GUILayout.Button("移除", GUILayout.Width(56f)))
                        removeIndex = i;
                }
            }

            if (removeIndex >= 0)
                m_InputObjects.RemoveAt(removeIndex);

            EditorGUILayout.EndScrollView();
        }

        void DrawScanOptions()
        {
            EditorGUILayout.LabelField("显示选项", EditorStyles.boldLabel);
            m_OnlyShowRiskClips = EditorGUILayout.ToggleLeft("仅显示有风险的 Clip", m_OnlyShowRiskClips);
            m_ShowLowRisk = EditorGUILayout.ToggleLeft("显示低风险项（默认隐藏）", m_ShowLowRisk);
        }

        void DrawActionButtons()
        {
            using (new EditorGUI.DisabledScope(!m_InputObjects.Any(o => o != null)))
            {
                if (GUILayout.Button("开始扫描", GUILayout.Height(32f)))
                    RunScan();
            }

            using (new EditorGUI.DisabledScope(m_Results.Count == 0))
            {
                if (GUILayout.Button("清空扫描结果", GUILayout.Height(26f)))
                    m_Results.Clear();
            }
        }

        void DrawResults()
        {
            EditorGUILayout.LabelField("扫描结果", EditorStyles.boldLabel);
            if (m_Results.Count == 0)
            {
                EditorGUILayout.HelpBox("暂无结果，先添加资源并点击“开始扫描”。", MessageType.None);
                return;
            }

            m_ResultScroll = EditorGUILayout.BeginScrollView(m_ResultScroll);
            foreach (var result in m_Results)
            {
                if (m_OnlyShowRiskClips && result.Issues.Count == 0)
                    continue;

                DrawClipResult(result);
                EditorGUILayout.Space(4f);
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawClipResult(ClipScanResult result)
        {
            Color previous = GUI.color;
            GUI.color = GetHeaderColor(result);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUI.color = previous;
                using (new EditorGUILayout.HorizontalScope())
                {
                    string label = $"{result.Clip.name}  (高:{result.HighCount} / 中:{result.MediumCount} / 低:{result.LowCount})";
                    result.Foldout = EditorGUILayout.Foldout(result.Foldout, label, true);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("定位Clip", GUILayout.Width(80f)))
                    {
                        EditorGUIUtility.PingObject(result.Clip);
                        Selection.activeObject = result.Clip;
                    }
                }

                EditorGUILayout.LabelField(result.ClipPath, EditorStyles.miniLabel);
                if (!result.Foldout)
                    return;

                if (result.Issues.Count == 0)
                {
                    EditorGUILayout.HelpBox("未发现明显风险曲线。", MessageType.Info);
                    return;
                }

                foreach (var issue in result.Issues)
                {
                    if (!m_ShowLowRisk && issue.Level == RiskLevel.Low)
                        continue;

                    DrawIssue(issue);
                }
            }
        }

        void DrawIssue(IssueRecord issue)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(GetRiskTag(issue.Level), GUILayout.Width(54f));
                    EditorGUILayout.LabelField(issue.Reason, EditorStyles.boldLabel);
                }

                EditorGUILayout.LabelField($"属性: {issue.PropertyName}");
                EditorGUILayout.LabelField($"路径: {(string.IsNullOrEmpty(issue.BindingPath) ? "<根节点>" : issue.BindingPath)}");
                EditorGUILayout.LabelField($"类型: {issue.BindingTypeName}");
                if (issue.HasNumericRange)
                    EditorGUILayout.LabelField($"关键帧: {issue.KeyCount}，值域: [{issue.MinValue:0.###}, {issue.MaxValue:0.###}]");
                else
                    EditorGUILayout.LabelField($"关键帧: {issue.KeyCount}（对象引用曲线）");
            }
        }

        void AddSelectedObjects()
        {
            foreach (var obj in Selection.objects)
                TryAddInputObject(obj);
        }

        void HandleDragAndDrop(Rect dropRect)
        {
            Event evt = Event.current;
            if (!dropRect.Contains(evt.mousePosition))
                return;

            if (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform)
                return;

            bool hasValid = DragAndDrop.objectReferences.Any(IsSupportedInputObject);
            DragAndDrop.visualMode = hasValid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (var obj in DragAndDrop.objectReferences)
                    TryAddInputObject(obj);
            }

            evt.Use();
        }

        void TryAddInputObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;

            if (!IsSupportedInputObject(obj))
                return;

            if (!m_InputObjects.Contains(obj))
                m_InputObjects.Add(obj);
        }

        bool IsSupportedInputObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return false;

            if (obj is AnimationClip)
                return true;

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path))
                return false;

            if (AssetDatabase.IsValidFolder(path))
                return true;

            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".fbx" || ext == ".anim";
        }

        void RunScan()
        {
            m_Results.Clear();
            var clips = CollectInputClips();
            int total = clips.Count;
            if (total == 0)
            {
                Debug.LogWarning("[AnimationCurveRiskScanner] 未找到可扫描的 AnimationClip。");
                return;
            }

            try
            {
                for (int i = 0; i < total; i++)
                {
                    var clip = clips[i];
                    string path = AssetDatabase.GetAssetPath(clip);
                    EditorUtility.DisplayProgressBar(WindowTitle, $"扫描 {i + 1}/{total}: {path}", (i + 1f) / total);
                    m_Results.Add(ScanSingleClip(clip, path));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            m_Results.Sort((a, b) =>
            {
                int riskCompare = b.MaxRisk.CompareTo(a.MaxRisk);
                if (riskCompare != 0)
                    return riskCompare;
                return string.Compare(a.ClipPath, b.ClipPath, StringComparison.OrdinalIgnoreCase);
            });

            int riskClips = m_Results.Count(r => r.Issues.Count > 0);
            Debug.Log($"[AnimationCurveRiskScanner] 扫描完成：{m_Results.Count} 个 Clip，发现风险 Clip {riskClips} 个。");
        }

        List<AnimationClip> CollectInputClips()
        {
            var clips = new List<AnimationClip>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var obj in m_InputObjects.Where(o => o != null))
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(path))
                    continue;

                if (obj is AnimationClip clip)
                {
                    TryAddClip(clips, visited, clip, path);
                    continue;
                }

                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { path }))
                    {
                        string clipPath = AssetDatabase.GUIDToAssetPath(guid);
                        var folderClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                        TryAddClip(clips, visited, folderClip, clipPath);
                    }
                    continue;
                }

                foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (subAsset is AnimationClip subClip)
                        TryAddClip(clips, visited, subClip, path);
                }
            }

            return clips;
        }

        static void TryAddClip(List<AnimationClip> clips, HashSet<string> visited, AnimationClip clip, string clipPath)
        {
            if (clip == null)
                return;

            if (clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                return;

            string key = $"{clipPath}|{clip.name}";
            if (visited.Add(key))
                clips.Add(clip);
        }

        static ClipScanResult ScanSingleClip(AnimationClip clip, string path)
        {
            var result = new ClipScanResult
            {
                Clip = clip,
                ClipPath = path
            };

            var floatBindings = AnimationUtility.GetCurveBindings(clip);
            foreach (var binding in floatBindings)
            {
                if (!TryEvaluateBindingRisk(binding, out RiskLevel level, out string reason))
                    continue;

                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var issue = new IssueRecord
                {
                    Level = level,
                    Reason = reason,
                    PropertyName = binding.propertyName,
                    BindingPath = binding.path,
                    BindingTypeName = binding.type != null ? binding.type.FullName : "<Unknown>",
                    IsObjectReferenceCurve = false,
                    KeyCount = curve != null ? curve.keys.Length : 0
                };
                FillCurveRange(curve, issue);
                result.Issues.Add(issue);
            }

            var objectBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            foreach (var binding in objectBindings)
            {
                if (!TryEvaluateBindingRisk(binding, out RiskLevel level, out string reason))
                    continue;

                var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                var issue = new IssueRecord
                {
                    Level = level,
                    Reason = reason,
                    PropertyName = binding.propertyName,
                    BindingPath = binding.path,
                    BindingTypeName = binding.type != null ? binding.type.FullName : "<Unknown>",
                    IsObjectReferenceCurve = true,
                    KeyCount = keys != null ? keys.Length : 0,
                    HasNumericRange = false
                };
                result.Issues.Add(issue);
            }

            return result;
        }

        static void FillCurveRange(AnimationCurve curve, IssueRecord issue)
        {
            if (curve == null || curve.keys == null || curve.keys.Length == 0)
            {
                issue.HasNumericRange = false;
                return;
            }

            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
            var keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                float value = keys[i].value;
                if (value < min) min = value;
                if (value > max) max = value;
            }

            issue.MinValue = min;
            issue.MaxValue = max;
            issue.HasNumericRange = true;
        }

        static bool TryEvaluateBindingRisk(EditorCurveBinding binding, out RiskLevel level, out string reason)
        {
            string prop = binding.propertyName ?? string.Empty;
            string typeName = binding.type != null ? binding.type.FullName ?? string.Empty : string.Empty;
            bool isRiggingType = typeName.Contains("UnityEngine.Animations.Rigging", StringComparison.Ordinal);
            bool ikPathHint = !string.IsNullOrEmpty(binding.path) &&
                              (binding.path.Contains("IK", StringComparison.OrdinalIgnoreCase) ||
                               binding.path.Contains("Rig", StringComparison.OrdinalIgnoreCase) ||
                               binding.path.Contains("Constraint", StringComparison.OrdinalIgnoreCase));

            if (prop.Contains("m_Data.m_TargetPositionWeight", StringComparison.Ordinal) ||
                prop.Contains("m_Data.m_TargetRotationWeight", StringComparison.Ordinal))
            {
                level = RiskLevel.High;
                reason = "直接驱动 IK 目标权重，极易覆盖运行时代码设置。";
                return true;
            }

            if (prop.Equals("m_Weight", StringComparison.Ordinal))
            {
                if (isRiggingType || ikPathHint)
                {
                    level = RiskLevel.High;
                    reason = "直接驱动约束/Rig 的权重（m_Weight），会与脚本改权重冲突。";
                }
                else
                {
                    level = RiskLevel.Medium;
                    reason = "驱动组件权重（m_Weight），可能影响运行时逻辑。";
                }
                return true;
            }

            if (prop.Contains("m_Data.m_HintWeight", StringComparison.Ordinal) ||
                prop.Contains("m_Data.m_ChainRotationWeight", StringComparison.Ordinal) ||
                prop.Contains("m_Data.m_TipRotationWeight", StringComparison.Ordinal))
            {
                level = RiskLevel.Medium;
                reason = "驱动 IK 约束内部权重参数，可能引发姿态异常。";
                return true;
            }

            if (prop.Equals("m_IsActive", StringComparison.Ordinal) && (isRiggingType || ikPathHint))
            {
                level = RiskLevel.High;
                reason = "动画切换组件激活状态，可能导致约束突然失效。";
                return true;
            }

            if (ikPathHint && (prop.Contains("weight", StringComparison.OrdinalIgnoreCase) ||
                               prop.Contains("Target", StringComparison.OrdinalIgnoreCase)))
            {
                level = RiskLevel.Low;
                reason = "路径/属性看起来与 IK 相关，建议人工复核。";
                return true;
            }

            level = RiskLevel.Low;
            reason = string.Empty;
            return false;
        }

        static string GetRiskTag(RiskLevel level)
        {
            switch (level)
            {
                case RiskLevel.High: return "[高风险]";
                case RiskLevel.Medium: return "[中风险]";
                default: return "[低风险]";
            }
        }

        static Color GetHeaderColor(ClipScanResult result)
        {
            if (result.HighCount > 0) return new Color(1f, 0.75f, 0.75f, 1f);
            if (result.MediumCount > 0) return new Color(1f, 0.9f, 0.7f, 1f);
            return new Color(0.86f, 0.93f, 1f, 1f);
        }
    }
}
#endif
