namespace MainGame
{
    /// <summary>
    /// 从场景放置点或运行时 Manifest 条目解析特技计分玩法的限时与过关分数。
    /// </summary>
    public static class MiniGameSpotStuntScoringConfigUtility
    {
        public const float DefaultTimeLimitSeconds = 30f;
        public const int DefaultRequiredScore = 100;

        public static bool IsStuntScoringType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.特技计分;
        }

        public static bool TryResolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out float timeLimitSeconds,
            out int requiredScore)
        {
            timeLimitSeconds = DefaultTimeLimitSeconds;
            requiredScore = DefaultRequiredScore;

            if (spot == null || !IsStuntScoringType(miniGameType))
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                timeLimitSeconds = ResolveTimeLimit(sceneSpot.TimeLimitSeconds);
                requiredScore = ResolveRequiredScore(sceneSpot.RequiredScore);
                return true;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                MiniGameSpotManifestEntry entry = runtimeSpot.Entry;
                timeLimitSeconds = ResolveTimeLimit(entry.TimeLimitSeconds);
                requiredScore = ResolveRequiredScore(entry.RequiredScore);
                return true;
            }

            return false;
        }

        public static float ResolveTimeLimit(float configuredTimeLimitSeconds)
        {
            return configuredTimeLimitSeconds > 0f
                ? configuredTimeLimitSeconds
                : DefaultTimeLimitSeconds;
        }

        public static int ResolveRequiredScore(int configuredRequiredScore)
        {
            return configuredRequiredScore > 0
                ? configuredRequiredScore
                : DefaultRequiredScore;
        }
    }
}
