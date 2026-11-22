#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    /// <summary>
    /// 选中场景物体时，在 Scene 视图中高亮其自身及所有子物体上的 MiniGameSpot。
    /// 使用屏幕近似恒定尺寸的标记，远距离也能看清分布密度。
    /// </summary>
    [InitializeOnLoad]
    public static class MiniGameSpotSelectionHighlight
    {
        private const string PrefEnabled = "MainGame.MiniGameSpotSelectionHighlight.Enabled";
        private const string PrefMarkerScale = "MainGame.MiniGameSpotSelectionHighlight.MarkerScale";
        private const string PrefMinWorldRadius = "MainGame.MiniGameSpotSelectionHighlight.MinWorldRadius";
        private const string PrefShowLabels = "MainGame.MiniGameSpotSelectionHighlight.ShowLabels";

        private const float DefaultMarkerScale = 0.45f;
        private const float DefaultMinWorldRadius = 2.5f;

        private static MiniGameSpot[] s_CachedSpots = System.Array.Empty<MiniGameSpot>();
        private static readonly HashSet<int> s_SeenInstanceIds = new HashSet<int>();
        private static readonly List<MiniGameSpot> s_CollectBuffer = new List<MiniGameSpot>(256);
        private static GUIStyle s_OverlayStyle;
        private static GUIStyle s_SpotLabelStyle;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefEnabled, true);
            set
            {
                if (Enabled == value)
                {
                    return;
                }

                EditorPrefs.SetBool(PrefEnabled, value);
                RefreshCache();
                SceneView.RepaintAll();
            }
        }

        public static float MarkerScale
        {
            get => EditorPrefs.GetFloat(PrefMarkerScale, DefaultMarkerScale);
            set
            {
                float clamped = Mathf.Clamp(value, 0.1f, 2f);
                if (Mathf.Approximately(MarkerScale, clamped))
                {
                    return;
                }

                EditorPrefs.SetFloat(PrefMarkerScale, clamped);
                SceneView.RepaintAll();
            }
        }

        public static float MinWorldRadius
        {
            get => EditorPrefs.GetFloat(PrefMinWorldRadius, DefaultMinWorldRadius);
            set
            {
                float clamped = Mathf.Clamp(value, 0.5f, 50f);
                if (Mathf.Approximately(MinWorldRadius, clamped))
                {
                    return;
                }

                EditorPrefs.SetFloat(PrefMinWorldRadius, clamped);
                SceneView.RepaintAll();
            }
        }

        public static bool ShowLabels
        {
            get => EditorPrefs.GetBool(PrefShowLabels, false);
            set
            {
                if (ShowLabels == value)
                {
                    return;
                }

                EditorPrefs.SetBool(PrefShowLabels, value);
                SceneView.RepaintAll();
            }
        }

        public static int CachedSpotCount => s_CachedSpots != null ? s_CachedSpots.Length : 0;

        static MiniGameSpotSelectionHighlight()
        {
            Selection.selectionChanged += RefreshCache;
            EditorApplication.hierarchyChanged += RefreshCache;
            SceneView.duringSceneGui += OnSceneGUI;
            RefreshCache();
        }

        [MenuItem("Tools/局内小游戏/选中高亮 MiniGameSpot", priority = 145)]
        private static void ToggleEnabledMenu()
        {
            Enabled = !Enabled;
            Debug.Log(Enabled
                ? "[MiniGameSpot] 选中高亮已开启：选中物体后会高亮其下所有 MiniGameSpot。"
                : "[MiniGameSpot] 选中高亮已关闭。");
        }

        [MenuItem("Tools/局内小游戏/选中高亮 MiniGameSpot", true)]
        private static bool ToggleEnabledMenuValidate()
        {
            Menu.SetChecked("Tools/局内小游戏/选中高亮 MiniGameSpot", Enabled);
            return true;
        }

        public static void RefreshCache()
        {
            s_CollectBuffer.Clear();
            s_SeenInstanceIds.Clear();

            if (!Enabled)
            {
                s_CachedSpots = System.Array.Empty<MiniGameSpot>();
                return;
            }

            GameObject[] selectedObjects = Selection.gameObjects;
            if (selectedObjects == null || selectedObjects.Length == 0)
            {
                s_CachedSpots = System.Array.Empty<MiniGameSpot>();
                return;
            }

            for (int i = 0; i < selectedObjects.Length; i++)
            {
                GameObject selected = selectedObjects[i];
                if (selected == null)
                {
                    continue;
                }

                MiniGameSpot[] spots = selected.GetComponentsInChildren<MiniGameSpot>(true);
                for (int j = 0; j < spots.Length; j++)
                {
                    MiniGameSpot spot = spots[j];
                    if (spot == null || !s_SeenInstanceIds.Add(spot.GetInstanceID()))
                    {
                        continue;
                    }

                    s_CollectBuffer.Add(spot);
                }
            }

            s_CachedSpots = s_CollectBuffer.Count > 0
                ? s_CollectBuffer.ToArray()
                : System.Array.Empty<MiniGameSpot>();
            SceneView.RepaintAll();
        }

        public static void DrawSettingsGui()
        {
            EditorGUILayout.LabelField("选中高亮 MiniGameSpot", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "选中任意物体时，高亮其自身及所有子物体上的 MiniGameSpot。\n" +
                "标记按视距放大，远距离也能看清分布密度。",
                MessageType.Info);

            bool enabled = EditorGUILayout.ToggleLeft("启用选中高亮", Enabled);
            if (enabled != Enabled)
            {
                Enabled = enabled;
            }

            using (new EditorGUI.DisabledScope(!Enabled))
            {
                MarkerScale = EditorGUILayout.Slider(
                    new GUIContent("标记缩放", "相对 Handle 尺寸的比例，越大越醒目。"),
                    MarkerScale,
                    0.1f,
                    2f);
                MinWorldRadius = EditorGUILayout.Slider(
                    new GUIContent("最小世界半径", "近处也保持的最小球体半径（米）。"),
                    MinWorldRadius,
                    0.5f,
                    50f);
                ShowLabels = EditorGUILayout.ToggleLeft(
                    new GUIContent("显示 SpotId 标签", "点位很多时建议关闭以免遮挡。"),
                    ShowLabels);

                EditorGUILayout.LabelField("当前选中范围内 Spot 数量", CachedSpotCount.ToString());
            }
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            if (!Enabled || s_CachedSpots == null || s_CachedSpots.Length == 0)
            {
                return;
            }

            Camera camera = sceneView.camera;
            Vector3 cameraForward = camera != null ? camera.transform.forward : Vector3.forward;
            float markerScale = MarkerScale;
            float minWorldRadius = MinWorldRadius;
            bool showLabels = ShowLabels;

            for (int i = 0; i < s_CachedSpots.Length; i++)
            {
                MiniGameSpot spot = s_CachedSpots[i];
                if (spot == null)
                {
                    continue;
                }

                Vector3 position = spot.transform.position;
                Color color = ResolveColor(spot.MiniGameType);
                float handleSize = HandleUtility.GetHandleSize(position);
                float radius = Mathf.Max(minWorldRadius, handleSize * markerScale);

                Handles.color = new Color(color.r, color.g, color.b, 0.35f);
                Handles.DrawSolidDisc(position, Vector3.up, radius);

                Handles.color = new Color(color.r, color.g, color.b, 0.9f);
                Handles.SphereHandleCap(0, position, Quaternion.identity, radius * 1.6f, EventType.Repaint);

                Handles.color = Color.white;
                Handles.DrawWireDisc(position, Vector3.up, radius);
                Handles.DrawWireDisc(position, cameraForward, radius * 0.85f);

                Handles.color = new Color(color.r, color.g, color.b, 0.95f);
                Handles.DrawLine(position, position + Vector3.up * (radius * 2.5f));

                if (showLabels)
                {
                    EnsureSpotLabelStyle();
                    Handles.Label(
                        position + Vector3.up * (radius * 2.8f),
                        $"{spot.SpotId}:{spot.MiniGameType}",
                        s_SpotLabelStyle);
                }
            }

            DrawOverlay();
        }

        private static void DrawOverlay()
        {
            EnsureOverlayStyle();
            Handles.BeginGUI();
            Rect rect = new Rect(12f, 12f, 320f, 44f);
            GUI.Label(rect, $"MiniGameSpot 高亮：{s_CachedSpots.Length} 个", s_OverlayStyle);
            Handles.EndGUI();
        }

        private static void EnsureOverlayStyle()
        {
            if (s_OverlayStyle != null)
            {
                return;
            }

            s_OverlayStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(1f, 0.92f, 0.2f, 1f) },
            };
        }

        private static void EnsureSpotLabelStyle()
        {
            if (s_SpotLabelStyle != null)
            {
                return;
            }

            s_SpotLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.LowerCenter,
                normal = { textColor = Color.white },
            };
        }

        private static Color ResolveColor(MiniGameEnum miniGameType)
        {
            switch (miniGameType)
            {
                case MiniGameEnum.金币拾取:
                    return new Color(1f, 0.85f, 0.1f, 1f);
                case MiniGameEnum.特技计分:
                    return new Color(1f, 0.55f, 0.2f, 1f);
                case MiniGameEnum.拾取物塔身:
                case MiniGameEnum.拾取物塔顶:
                case MiniGameEnum.拾取物滑轮:
                    return new Color(0.35f, 1f, 0.45f, 1f);
                case MiniGameEnum.踢球玩法:
                case MiniGameEnum.限时踢球玩法:
                    return new Color(0.2f, 0.75f, 1f, 1f);
                case MiniGameEnum.限时触发:
                case MiniGameEnum.总计时触发:
                case MiniGameEnum.路径点触发器:
                    return new Color(1f, 0.35f, 0.85f, 1f);
                case MiniGameEnum.线缆传送塔:
                    return new Color(0.4f, 0.95f, 1f, 1f);
                case MiniGameEnum.滚石触发器:
                case MiniGameEnum.滚石1:
                case MiniGameEnum.滚石2:
                    return new Color(1f, 0.45f, 0.15f, 1f);
                case MiniGameEnum.出生点:
                    return new Color(0.6f, 1f, 0.6f, 1f);
                default:
                    return new Color(1f, 0.25f, 0.25f, 1f);
            }
        }
    }
}
#endif
