using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 限时/总计时玩法会话子放置点：收集场景配置、导出 Manifest、运行时生成与回收。
    /// </summary>
    public static class MiniGameSpotChallengeSessionUtility
    {
        public static bool IsEmbeddedChallengeSessionSpot(MiniGameSpot spot)
        {
            if (spot == null)
            {
                return false;
            }

            Transform current = spot.transform.parent;
            while (current != null)
            {
                MiniGameSpot parentSpot = current.GetComponent<MiniGameSpot>();
                if (parentSpot != null
                    && MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(parentSpot.MiniGameType)
                    && parentSpot.ChallengeSessionSpotsParent != null
                    && spot.transform.IsChildOf(parentSpot.ChallengeSessionSpotsParent))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        public static MiniGameSpotChallengeSessionEntry[] CollectFromSceneSpot(MiniGameSpot spot)
        {
            if (spot == null || spot.ChallengeSessionSpotsParent == null)
            {
                return System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
            }

            Transform parent = spot.ChallengeSessionSpotsParent;
            int childCount = parent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
            }

            var entries = new List<MiniGameSpotChallengeSessionEntry>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                MiniGameSpot childSpot = child.GetComponent<MiniGameSpot>();
                if (childSpot == null)
                {
                    Log.Warning(
                        "MiniGameSpot '{0}': challenge session child '{1}' is missing {2}.",
                        spot.name,
                        child.name,
                        nameof(MiniGameSpot));
                    continue;
                }

                if (childSpot.MiniGameType == MiniGameEnum.Unknown)
                {
                    Log.Warning(
                        "MiniGameSpot '{0}': challenge session child '{1}' has Unknown MiniGameType.",
                        spot.name,
                        child.name);
                    continue;
                }

                entries.Add(CreateEntryFromSceneSpot(childSpot));
            }

            return entries.ToArray();
        }

        public static MiniGameSpotChallengeSessionEntry CreateEntryFromSceneSpot(MiniGameSpot spot)
        {
            Transform transform = spot.transform;
            var entry = new MiniGameSpotChallengeSessionEntry();
            entry.SetData(
                spot.MiniGameType,
                transform.position,
                transform.rotation,
                transform.lossyScale,
                spot.Reward,
                MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(spot.MiniGameType)
                    ? spot.CableTransferDuration
                    : 0f,
                MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(spot.MiniGameType)
                    ? spot.RollingStoneSpawnCooldownSeconds
                    : 0f,
                MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(spot.MiniGameType)
                    ? spot.GetRollingStoneSpawnData()
                    : null,
                MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(spot.MiniGameType)
                    ? spot.GetRollingStoneTriggerData()
                    : MiniGameSpotRollingStoneTriggerData.None,
                MiniGameSpotKickBallConfigUtility.IsKickBallType(spot.MiniGameType)
                    ? spot.GetKickBallBallData()
                    : null,
                MiniGameSpotKickBallConfigUtility.IsKickBallType(spot.MiniGameType)
                    ? spot.GetKickBallGoalData()
                    : MiniGameSpotKickBallGoalData.None);
            return entry;
        }

        public static MiniGameSpotChallengeSessionEntry[] Resolve(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType)
        {
            if (spot == null || !MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(miniGameType))
            {
                return System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                return CollectFromSceneSpot(sceneSpot);
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                return runtimeSpot.Entry.ChallengeSessionSpots;
            }

            return System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
        }

        public static int SpawnEntry(MiniGameSpotChallengeSessionEntry entry)
        {
            if (entry == null || entry.MiniGameType == MiniGameEnum.Unknown || GameEntry.Entity == null)
            {
                return 0;
            }

            DRMiniGame config = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)entry.MiniGameType);
            if (config == null)
            {
                Log.Warning(
                    "MiniGameSpotChallengeSessionUtility: missing config for {0}.",
                    entry.MiniGameType);
                return 0;
            }

            if (!MiniGameRegistry.TryGetLogicType(config, out System.Type logicType))
            {
                Log.Warning(
                    "MiniGameSpotChallengeSessionUtility: no logic registered for {0} (LogicId={1}).",
                    entry.MiniGameType,
                    MiniGameRegistry.ResolveLogicId(config));
                return 0;
            }

            var host = new MiniGameChallengeSessionSpotHost(entry.Reward);
            return GameEntry.Entity.ShowMiniGameEntity(
                logicType,
                host,
                config,
                entry.Position,
                entry.Rotation,
                entry.Scale,
                entry);
        }

        public static void HideSpawnedEntities(IList<int> entityIds)
        {
            if (entityIds == null || entityIds.Count == 0 || GameEntry.Entity == null)
            {
                return;
            }

            for (int i = 0; i < entityIds.Count; i++)
            {
                int entityId = entityIds[i];
                if (entityId != 0 && GameEntry.Entity.HasEntity(entityId))
                {
                    GameEntry.Entity.HideEntity(entityId);
                }
            }

            entityIds.Clear();
        }
    }
}
