namespace MainGame
{
    public static partial class Constant
    {
        /// <summary>
        /// 小游戏平台画质 / 渲染管线相关常量。
        /// </summary>
        public static class Graphics
        {
            public const string DouYinQualityName = "DouYin";
            public const string WeChatQualityName = "WeChat";

            public const string DouYinPipelineAssetPath = "Assets/Settings/douyin_PipelineAsset.asset";
            public const string WeChatPipelineAssetPath = "Assets/Settings/wechat_PipelineAsset.asset";
            public const string DouYinForwardRendererPath = "Assets/Settings/douyin_PipelineAsset_ForwardRenderer.asset";
            public const string WeChatForwardRendererPath = "Assets/Settings/wechat_PipelineAsset_ForwardRenderer.asset";

            /// <summary>抖音 / 微信小游戏推荐目标帧率。</summary>
            public const int MiniGameTargetFrameRate = 30;
        }
    }
}
