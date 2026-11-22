namespace MainGame
{
    public static partial class Constant
    {
        public static class MiniGame
        {
            /// <summary>以车手为中心的小游戏加载半径（ChunkSize * 0.8 = 800m）。</summary>
            public const float LoadRadius = Terrain.ChunkSize * 0.8f;
            public const float HideDelaySeconds = 6f;

            /// <summary>
            /// 车手相对上次查询点移动超过该距离（米）后，才重新刷新 Spot 激活窗口。
            /// 使用固定小阈值，避免短加载距离的放置点因 maxQueryRadius 过大而漏刷。
            /// </summary>
            public const float SpotQueryMoveThreshold = 20f;

            /// <summary>
            /// 单次流式查询最多激活的放置点数。半径内 Spot 可超过此值（例如密集碰撞体区），
            /// Streamer 会优先保留距离最近的条目。
            /// </summary>
            public const int MaxSpotsPerQuery = 64;
        }
    }
}
