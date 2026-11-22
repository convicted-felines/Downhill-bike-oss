using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 从场景放置点或运行时 Manifest 条目解析踢球玩法的足球列表与球门布局。
    /// </summary>
    public static class MiniGameSpotKickBallConfigUtility
    {
        public const float DefaultTimeLimitSeconds = 30f;

        public static bool IsKickBallType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.踢球玩法
                || miniGameType == MiniGameEnum.限时踢球玩法;
        }

        public static bool IsTimedKickBallType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.限时踢球玩法;
        }

        public static bool TryResolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out MiniGameSpotKickBallBallData[] balls,
            out MiniGameSpotKickBallGoalData goalLayout)
        {
            balls = null;
            goalLayout = MiniGameSpotKickBallGoalData.None;

            if (spot == null || !IsKickBallType(miniGameType))
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                balls = sceneSpot.GetKickBallBallData();
                goalLayout = sceneSpot.GetKickBallGoalData();
                return true;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                MiniGameSpotManifestEntry entry = runtimeSpot.Entry;
                balls = entry.KickBallBalls;
                goalLayout = entry.KickBallGoal;
                return true;
            }

            return false;
        }

        public static bool TryResolveTimeLimit(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out float timeLimitSeconds)
        {
            timeLimitSeconds = DefaultTimeLimitSeconds;

            if (spot == null || !IsTimedKickBallType(miniGameType))
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                timeLimitSeconds = ResolveTimeLimit(sceneSpot.TimeLimitSeconds);
                return true;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                timeLimitSeconds = ResolveTimeLimit(runtimeSpot.Entry.TimeLimitSeconds);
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

        public static MiniGameSpotKickBallGoalData CaptureGoalData(Component host)
        {
            if (host == null)
            {
                return MiniGameSpotKickBallGoalData.None;
            }

            KickBallMiniGamePrefabConfig prefabConfig = host.GetComponent<KickBallMiniGamePrefabConfig>();
            if (prefabConfig != null)
            {
                prefabConfig.TryResolveMissingReferences();
                if (prefabConfig.GoalTrigger != null)
                {
                    return MiniGameSpotKickBallGoalData.FromTrigger(host.transform, prefabConfig.GoalTrigger);
                }
            }

            Collider namedGoal = FindNamedGoalCollider(host.transform);
            if (namedGoal != null)
            {
                return MiniGameSpotKickBallGoalData.FromTrigger(host.transform, namedGoal);
            }

            Collider[] colliders = host.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider != null && collider.isTrigger)
                {
                    return MiniGameSpotKickBallGoalData.FromTrigger(host.transform, collider);
                }
            }

            return MiniGameSpotKickBallGoalData.None;
        }

        private static Collider FindNamedGoalCollider(Transform root)
        {
            if (root == null)
            {
                return null;
            }

            Transform namedGoal = root.Find("Goal");
            if (namedGoal == null)
            {
                namedGoal = root.Find("球门");
            }

            if (namedGoal == null)
            {
                return null;
            }

            Collider namedCollider = namedGoal.GetComponent<Collider>();
            if (namedCollider != null && namedCollider.isTrigger)
            {
                return namedCollider;
            }

            return null;
        }
    }
}
