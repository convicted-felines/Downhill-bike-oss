namespace MainGame
{
    /// <summary>
    /// 从场景放置点或运行时 Manifest 条目解析限时/总计时玩法的路径点与限时配置。
    /// </summary>
    public static class MiniGameSpotWaypointConfigUtility
    {
        public static bool IsWaypointChallengeType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.限时触发
                || miniGameType == MiniGameEnum.总计时触发;
        }

        public static bool TryResolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out float timeLimitSeconds,
            out MiniGameSpotWaypointData[] waypoints)
        {
            timeLimitSeconds = 0f;
            waypoints = null;

            if (spot == null || !IsWaypointChallengeType(miniGameType))
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                timeLimitSeconds = sceneSpot.TimeLimitSeconds;
                waypoints = sceneSpot.GetWaypointData();
                return waypoints != null && waypoints.Length > 0 && timeLimitSeconds > 0f;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                MiniGameSpotManifestEntry entry = runtimeSpot.Entry;
                timeLimitSeconds = entry.TimeLimitSeconds;
                waypoints = entry.Waypoints;
                return waypoints != null && waypoints.Length > 0 && timeLimitSeconds > 0f;
            }

            return false;
        }
    }
}
