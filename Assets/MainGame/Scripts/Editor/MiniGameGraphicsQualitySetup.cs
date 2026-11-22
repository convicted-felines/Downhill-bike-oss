using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MainGame.Editor
{
    /// <summary>
    /// 为抖音 / 微信注册独立 URP 管线与 QualitySettings 质量层。
    /// 管线 .asset 可先入库；Unity 生成 .meta 后执行本菜单完成 Renderer 绑定与质量层写入。
    /// </summary>
    public static class MiniGameGraphicsQualitySetup
    {
        private const string WebGlPipelinePath = "Assets/Settings/webgl_PipelineAsset.asset";
        private const string WebGlForwardRendererPath = "Assets/Settings/webgl_PipelineAsset_ForwardRenderer.asset";
        private const string QualitySettingsPath = "ProjectSettings/QualitySettings.asset";

        [MenuItem("Tools/Graphics/Ensure MiniGame Quality Levels", false, 200)]
        public static void EnsureMiniGameQualityLevels()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                EnsureForwardRenderer(Constant.Graphics.DouYinForwardRendererPath, "douyin_PipelineAsset_ForwardRenderer");
                EnsureForwardRenderer(Constant.Graphics.WeChatForwardRendererPath, "wechat_PipelineAsset_ForwardRenderer");
                EnsurePipelineAsset(
                    Constant.Graphics.DouYinPipelineAssetPath,
                    Constant.Graphics.DouYinForwardRendererPath,
                    "douyin_PipelineAsset",
                    shadowDistance: 40f);
                EnsurePipelineAsset(
                    Constant.Graphics.WeChatPipelineAssetPath,
                    Constant.Graphics.WeChatForwardRendererPath,
                    "wechat_PipelineAsset",
                    shadowDistance: 50f);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            UniversalRenderPipelineAsset douyinPipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Constant.Graphics.DouYinPipelineAssetPath);
            UniversalRenderPipelineAsset wechatPipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Constant.Graphics.WeChatPipelineAssetPath);

            if (douyinPipeline == null || wechatPipeline == null)
            {
                EditorUtility.DisplayDialog(
                    "MiniGame Quality",
                    "未能加载抖音/微信 PipelineAsset。请确认 Assets/Settings 下资源已导入后再执行一次。",
                    "OK");
                return;
            }

            // webgl 档通常是 index 1，用作模板
            int templateIndex = FindQualityIndex("webgl");
            if (templateIndex < 0)
            {
                templateIndex = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, QualitySettings.names.Length - 1);
            }

            EnsureQualityLevel(Constant.Graphics.DouYinQualityName, douyinPipeline, templateIndex, shadowDistance: 40f);
            EnsureQualityLevel(Constant.Graphics.WeChatQualityName, wechatPipeline, templateIndex, shadowDistance: 50f);

            AssetDatabase.SaveAssets();

            Debug.Log(
                "[MiniGameGraphicsQualitySetup] Quality levels ready: " +
                Constant.Graphics.DouYinQualityName + ", " +
                Constant.Graphics.WeChatQualityName +
                ". Commit QualitySettings.asset and Settings/*.meta after Unity import.");
            EditorUtility.DisplayDialog(
                "MiniGame Quality",
                "已注册质量层 DouYin / WeChat，并绑定对应 URP 管线。\n请提交 QualitySettings.asset 与 Settings 下新生成的 .meta。",
                "OK");
        }

        private static void EnsureForwardRenderer(string assetPath, string objectName)
        {
            if (!File.Exists(ToFullPath(assetPath)))
            {
                if (!File.Exists(ToFullPath(WebGlForwardRendererPath)))
                {
                    Debug.LogError("[MiniGameGraphicsQualitySetup] Missing source renderer: " + WebGlForwardRendererPath);
                    return;
                }

                AssetDatabase.CopyAsset(WebGlForwardRendererPath, assetPath);
            }

            ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(assetPath);
            if (renderer == null)
            {
                return;
            }

            renderer.name = objectName;
            SerializedObject so = new SerializedObject(renderer);
            SerializedProperty receive = so.FindProperty("m_ShadowTransparentReceive");
            if (receive != null)
            {
                receive.boolValue = false;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
        }

        private static void EnsurePipelineAsset(
            string pipelinePath,
            string forwardRendererPath,
            string objectName,
            float shadowDistance)
        {
            if (!File.Exists(ToFullPath(pipelinePath)))
            {
                if (!File.Exists(ToFullPath(WebGlPipelinePath)))
                {
                    Debug.LogError("[MiniGameGraphicsQualitySetup] Missing source pipeline: " + WebGlPipelinePath);
                    return;
                }

                AssetDatabase.CopyAsset(WebGlPipelinePath, pipelinePath);
            }

            UniversalRenderPipelineAsset pipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            ScriptableRendererData renderer =
                AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(forwardRendererPath);
            if (pipeline == null)
            {
                return;
            }

            pipeline.name = objectName;
            SerializedObject so = new SerializedObject(pipeline);

            SerializedProperty rendererList = so.FindProperty("m_RendererDataList");
            if (rendererList != null && renderer != null)
            {
                rendererList.arraySize = 1;
                rendererList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            }

            SetBool(so, "m_RequireDepthTexture", false);
            SetBool(so, "m_SupportsHDR", false);
            SetInt(so, "m_MSAA", 1);
            SetFloat(so, "m_RenderScale", 1f);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetInt(so, "m_MainLightShadowmapResolution", 512);
            SetInt(so, "m_AdditionalLightsRenderingMode", 0);
            SetInt(so, "m_AdditionalLightsShadowmapResolution", 512);
            SetBool(so, "m_ReflectionProbeBlending", false);
            SetBool(so, "m_ReflectionProbeBoxProjection", false);
            SetFloat(so, "m_ShadowDistance", shadowDistance);
            SetInt(so, "m_ShadowCascadeCount", 2);
            SetBool(so, "m_SoftShadowsSupported", false);
            SetInt(so, "m_SoftShadowQuality", 0);
            SetBool(so, "m_SupportDataDrivenLensFlare", false);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
        }

        private static void EnsureQualityLevel(
            string qualityName,
            RenderPipelineAsset pipelineAsset,
            int templateIndex,
            float shadowDistance)
        {
            Object qualityAsset = AssetDatabase.LoadMainAssetAtPath(QualitySettingsPath);
            if (qualityAsset == null)
            {
                Debug.LogError("[MiniGameGraphicsQualitySetup] Cannot load " + QualitySettingsPath);
                return;
            }

            SerializedObject qualitySo = new SerializedObject(qualityAsset);
            SerializedProperty settings = qualitySo.FindProperty("m_QualitySettings");
            if (settings == null || !settings.isArray)
            {
                Debug.LogError("[MiniGameGraphicsQualitySetup] m_QualitySettings missing.");
                return;
            }

            int index = FindQualityIndexInSerialized(settings, qualityName);
            if (index < 0)
            {
                int copyFrom = Mathf.Clamp(templateIndex, 0, settings.arraySize - 1);
                settings.arraySize++;
                index = settings.arraySize - 1;
                CopyQualityElement(settings, copyFrom, index);
            }

            SerializedProperty level = settings.GetArrayElementAtIndex(index);
            level.FindPropertyRelative("name").stringValue = qualityName;
            SetRelativeInt(level, "vSyncCount", 0);
            SetRelativeInt(level, "antiAliasing", 0);
            SetRelativeInt(level, "shadowCascades", 2);
            SetRelativeFloat(level, "shadowDistance", shadowDistance);
            SetRelativeBool(level, "realtimeReflectionProbes", false);
            SetRelativeBool(level, "enableLODCrossFade", false);

            SerializedProperty pipelineProp = level.FindPropertyRelative("customRenderPipeline");
            if (pipelineProp != null)
            {
                pipelineProp.objectReferenceValue = pipelineAsset;
            }

            qualitySo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(qualityAsset);

            Debug.Log("[MiniGameGraphicsQualitySetup] Quality '" + qualityName + "' -> " + pipelineAsset.name);
        }

        private static int FindQualityIndex(string qualityName)
        {
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == qualityName)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindQualityIndexInSerialized(SerializedProperty settings, string qualityName)
        {
            for (int i = 0; i < settings.arraySize; i++)
            {
                SerializedProperty nameProp = settings.GetArrayElementAtIndex(i).FindPropertyRelative("name");
                if (nameProp != null && nameProp.stringValue == qualityName)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void CopyQualityElement(SerializedProperty settings, int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= settings.arraySize || to >= settings.arraySize)
            {
                return;
            }

            SerializedProperty src = settings.GetArrayElementAtIndex(from);
            SerializedProperty dst = settings.GetArrayElementAtIndex(to);
            string[] paths =
            {
                "pixelLightCount", "shadows", "shadowResolution", "shadowProjection", "shadowCascades",
                "shadowDistance", "shadowNearPlaneOffset", "shadowmaskMode", "skinWeights",
                "anisotropicTextures", "antiAliasing", "softParticles", "softVegetation",
                "realtimeReflectionProbes", "billboardsFaceCameraPosition", "vSyncCount",
                "lodBias", "maximumLODLevel", "enableLODCrossFade", "particleRaycastBudget",
                "customRenderPipeline", "realtimeGICPUUsage", "streamingMipmapsActive"
            };

            for (int i = 0; i < paths.Length; i++)
            {
                SerializedProperty a = src.FindPropertyRelative(paths[i]);
                SerializedProperty b = dst.FindPropertyRelative(paths[i]);
                if (a == null || b == null)
                {
                    continue;
                }

                switch (a.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        b.intValue = a.intValue;
                        break;
                    case SerializedPropertyType.Boolean:
                        b.boolValue = a.boolValue;
                        break;
                    case SerializedPropertyType.Float:
                        b.floatValue = a.floatValue;
                        break;
                    case SerializedPropertyType.Enum:
                        b.enumValueIndex = a.enumValueIndex;
                        break;
                    case SerializedPropertyType.ObjectReference:
                        b.objectReferenceValue = a.objectReferenceValue;
                        break;
                }
            }
        }

        private static string ToFullPath(string assetPath)
        {
            if (assetPath.StartsWith("Assets/") || assetPath.StartsWith("Assets\\"))
            {
                return Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            }

            return assetPath;
        }

        private static void SetBool(SerializedObject so, string propertyName, bool value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null)
            {
                property.boolValue = value;
            }
        }

        private static void SetInt(SerializedObject so, string propertyName, int value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null)
            {
                property.intValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string propertyName, float value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null)
            {
                property.floatValue = value;
            }
        }

        private static void SetRelativeInt(SerializedProperty level, string name, int value)
        {
            SerializedProperty property = level.FindPropertyRelative(name);
            if (property != null)
            {
                property.intValue = value;
            }
        }

        private static void SetRelativeFloat(SerializedProperty level, string name, float value)
        {
            SerializedProperty property = level.FindPropertyRelative(name);
            if (property != null)
            {
                property.floatValue = value;
            }
        }

        private static void SetRelativeBool(SerializedProperty level, string name, bool value)
        {
            SerializedProperty property = level.FindPropertyRelative(name);
            if (property != null)
            {
                property.boolValue = value;
            }
        }
    }
}
