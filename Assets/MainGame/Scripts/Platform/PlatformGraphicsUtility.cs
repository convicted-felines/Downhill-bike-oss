using UnityEngine;
using UnityEngine.Rendering;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 按平台切换 QualitySettings 质量层与小游戏限帧。
    /// 质量层与管线资源由编辑器菜单 Main Game/Graphics/Ensure MiniGame Quality Levels 注册。
    /// </summary>
    public static class PlatformGraphicsUtility
    {
        /// <summary>
        /// 按当前平台应用画质：抖音 → DouYin，微信 → WeChat；其它平台不改质量层。
        /// 小游戏平台额外限帧并关闭 VSync。
        /// </summary>
        public static void ApplyForPlatform(PlatformType platformType)
        {
            switch (platformType)
            {
                case PlatformType.DouYinMiniGame:
                    TrySetQualityLevel(Constant.Graphics.DouYinQualityName);
                    ApplyMiniGameFramePacing();
                    break;
                case PlatformType.WeChatMiniGame:
                    TrySetQualityLevel(Constant.Graphics.WeChatQualityName);
                    ApplyMiniGameFramePacing();
                    break;
            }
        }

        public static void ApplyMiniGameFramePacing()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Constant.Graphics.MiniGameTargetFrameRate;
            Log.Info(
                "Platform graphics: mini-game frame pacing applied. targetFrameRate={0}, vSyncCount={1}",
                Application.targetFrameRate,
                QualitySettings.vSyncCount);
        }

        public static bool TrySetQualityLevel(string qualityName)
        {
            if (string.IsNullOrEmpty(qualityName))
            {
                return false;
            }

            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] != qualityName)
                {
                    continue;
                }

                if (QualitySettings.GetQualityLevel() != i)
                {
                    QualitySettings.SetQualityLevel(i, true);
                }

                RenderPipelineAsset pipeline = QualitySettings.renderPipeline;
                Log.Info(
                    "Platform graphics: quality '{0}' (index={1}) applied. pipeline={2}",
                    qualityName,
                    i,
                    pipeline != null ? pipeline.name : "null");
                return true;
            }

            Log.Warning(
                "Platform graphics: quality level '{0}' not found. Run menu 'Main Game/Graphics/Ensure MiniGame Quality Levels' in Editor, then rebuild.",
                qualityName);
            return false;
        }
    }
}
