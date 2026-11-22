using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 从场景放置点或运行时 Manifest 条目解析滚石触发器的生成点、冷却与子触发器布局。
    /// </summary>
    public static class MiniGameSpotRollingStoneConfigUtility
    {
        public const float DefaultSpawnCooldownSeconds = 5f;

        public static bool IsRollingStoneTriggerType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.滚石触发器;
        }

        public static bool IsRollingStoneType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.滚石1
                || miniGameType == MiniGameEnum.滚石2;
        }

        public static bool TryResolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out float spawnCooldownSeconds,
            out MiniGameSpotRollingStoneSpawnData[] spawnPoints)
        {
            return TryResolve(
                spot,
                miniGameType,
                out spawnCooldownSeconds,
                out spawnPoints,
                out _);
        }

        public static bool TryResolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out float spawnCooldownSeconds,
            out MiniGameSpotRollingStoneSpawnData[] spawnPoints,
            out MiniGameSpotRollingStoneTriggerData triggerLayout)
        {
            spawnCooldownSeconds = DefaultSpawnCooldownSeconds;
            spawnPoints = null;
            triggerLayout = MiniGameSpotRollingStoneTriggerData.None;

            if (spot == null || !IsRollingStoneTriggerType(miniGameType))
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                spawnCooldownSeconds = ResolveCooldown(sceneSpot.RollingStoneSpawnCooldownSeconds);
                spawnPoints = sceneSpot.GetRollingStoneSpawnData();
                triggerLayout = sceneSpot.GetRollingStoneTriggerData();
                return true;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                MiniGameSpotManifestEntry entry = runtimeSpot.Entry;
                spawnCooldownSeconds = ResolveCooldown(entry.RollingStoneSpawnCooldownSeconds);
                spawnPoints = entry.RollingStoneSpawns;
                triggerLayout = entry.RollingStoneTrigger;
                return true;
            }

            return false;
        }

        public static MiniGameSpotRollingStoneTriggerData CaptureTriggerData(Component host)
        {
            if (host == null)
            {
                return MiniGameSpotRollingStoneTriggerData.None;
            }

            RollingStoneTriggerMiniGamePrefabConfig prefabConfig =
                host.GetComponent<RollingStoneTriggerMiniGamePrefabConfig>();
            if (prefabConfig != null)
            {
                prefabConfig.TryResolveMissingReferences();
                if (prefabConfig.Trigger != null)
                {
                    return MiniGameSpotRollingStoneTriggerData.FromTrigger(host.transform, prefabConfig.Trigger);
                }
            }

            Transform namedTrigger = host.transform.Find("Trigger");
            if (namedTrigger != null)
            {
                Collider namedCollider = namedTrigger.GetComponent<Collider>();
                if (namedCollider != null && namedCollider.isTrigger)
                {
                    return MiniGameSpotRollingStoneTriggerData.FromTrigger(host.transform, namedCollider);
                }
            }

            Collider[] colliders = host.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider != null && collider.isTrigger)
                {
                    return MiniGameSpotRollingStoneTriggerData.FromTrigger(host.transform, collider);
                }
            }

            return MiniGameSpotRollingStoneTriggerData.None;
        }

        private static float ResolveCooldown(float configuredCooldownSeconds)
        {
            return configuredCooldownSeconds > 0f
                ? configuredCooldownSeconds
                : DefaultSpawnCooldownSeconds;
        }
    }
}
