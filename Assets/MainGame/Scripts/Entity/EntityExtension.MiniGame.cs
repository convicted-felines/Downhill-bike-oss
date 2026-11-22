using System;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public static partial class EntityExtension
    {
        public static int ShowMiniGameEntity(
            this EntityComponent entityComponent,
            Type logicType,
            IMiniGameSpotHost spot,
            DRMiniGame config,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale)
        {
            return entityComponent.ShowMiniGameEntity(
                logicType,
                spot,
                config,
                position,
                rotation,
                scale,
                null);
        }

        public static int ShowMiniGameEntity(
            this EntityComponent entityComponent,
            Type logicType,
            IMiniGameSpotHost spot,
            DRMiniGame config,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            MiniGameSpotChallengeSessionEntry sessionEntryOverride)
        {
            if (entityComponent == null || logicType == null || spot == null || config == null)
            {
                Log.Warning("ShowMiniGameEntity: invalid argument.");
                return 0;
            }

            if (string.IsNullOrEmpty(config.AssetName))
            {
                Log.Warning("ShowMiniGameEntity: AssetName is empty for config {0}.", config.Id);
                return 0;
            }

            int entityId = CommonUtility.PermanentId;
            var data = new MiniGameEntityData(entityId, config.Id)
            {
                AssetName = config.AssetName,
                EntityName = config.Name,
                MiniGameType = (MiniGameEnum)config.Id,
                SpotId = spot.SpotId,
                LinkedSpotId = spot.LinkedSpotId,
                Reward = spot.Reward,
                StaminaCost = spot.StaminaCost,
                DescriptionTranslation = ResolveDescriptionTranslation(spot),
                RefreshTime = spot.RefreshTime,
                Spot = spot,
                Position = position,
                Rotation = rotation,
                Scale = scale,
            };

            if (MiniGameSpotWaypointConfigUtility.TryResolve(
                    spot,
                    (MiniGameEnum)config.Id,
                    out float timeLimitSeconds,
                    out MiniGameSpotWaypointData[] waypoints))
            {
                data.TimeLimitSeconds = timeLimitSeconds;
                data.Waypoints = waypoints;
                data.ChallengeSessionSpots = MiniGameSpotChallengeSessionUtility.Resolve(
                    spot,
                    (MiniGameEnum)config.Id);
            }

            if (MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType((MiniGameEnum)config.Id))
            {
                MiniGameEnum towerType = (MiniGameEnum)config.Id;
                data.CableTransferDuration = MiniGameSpotCableTransferConfigUtility.ResolveCableTransferDuration(
                    spot,
                    towerType);
                data.CableRevealDuration = MiniGameSpotCableTransferConfigUtility.ResolveCableRevealDuration(
                    spot,
                    towerType);
                data.ShowcaseCameraMoveDuration =
                    MiniGameSpotCableTransferConfigUtility.ResolveShowcaseCameraMoveDuration(spot, towerType);
                if (MiniGameSpotCableTransferConfigUtility.TryResolveShowcaseCamera(
                        spot,
                        towerType,
                        out Vector3 showcaseCameraPosition,
                        out Quaternion showcaseCameraRotation))
                {
                    data.HasShowcaseCameraPoint = true;
                    data.ShowcaseCameraPosition = showcaseCameraPosition;
                    data.ShowcaseCameraRotation = showcaseCameraRotation;
                }
            }

            if (sessionEntryOverride != null
                && MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType((MiniGameEnum)config.Id))
            {
                data.CableTransferDuration = sessionEntryOverride.CableTransferDuration;
            }

            if (MiniGameSpotRollingStoneConfigUtility.TryResolve(
                    spot,
                    (MiniGameEnum)config.Id,
                    out float spawnCooldownSeconds,
                    out MiniGameSpotRollingStoneSpawnData[] rollingStoneSpawns,
                    out MiniGameSpotRollingStoneTriggerData rollingStoneTrigger))
            {
                data.RollingStoneSpawnCooldownSeconds = spawnCooldownSeconds;
                data.RollingStoneSpawns = rollingStoneSpawns;
                data.RollingStoneTrigger = rollingStoneTrigger;
            }

            if (sessionEntryOverride != null
                && MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType((MiniGameEnum)config.Id))
            {
                data.RollingStoneSpawnCooldownSeconds = sessionEntryOverride.RollingStoneSpawnCooldownSeconds;
                data.RollingStoneSpawns = sessionEntryOverride.RollingStoneSpawns;
                data.RollingStoneTrigger = sessionEntryOverride.RollingStoneTrigger;
            }

            if (MiniGameSpotKickBallConfigUtility.TryResolve(
                    spot,
                    (MiniGameEnum)config.Id,
                    out MiniGameSpotKickBallBallData[] kickBallBalls,
                    out MiniGameSpotKickBallGoalData kickBallGoal))
            {
                data.KickBallBalls = kickBallBalls;
                data.KickBallGoal = kickBallGoal;
            }

            if (MiniGameSpotKickBallConfigUtility.TryResolveTimeLimit(
                    spot,
                    (MiniGameEnum)config.Id,
                    out float kickBallTimeLimitSeconds))
            {
                data.TimeLimitSeconds = kickBallTimeLimitSeconds;
            }

            if (MiniGameSpotStuntScoringConfigUtility.TryResolve(
                    spot,
                    (MiniGameEnum)config.Id,
                    out float stuntTimeLimitSeconds,
                    out int requiredScore))
            {
                data.TimeLimitSeconds = stuntTimeLimitSeconds;
                data.RequiredScore = requiredScore;
            }

            if (sessionEntryOverride != null
                && MiniGameSpotKickBallConfigUtility.IsKickBallType((MiniGameEnum)config.Id))
            {
                data.KickBallBalls = sessionEntryOverride.KickBallBalls;
                data.KickBallGoal = sessionEntryOverride.KickBallGoal;
            }

            entityComponent.ShowEntity(
                logicType,
                Constant.EntityGroup.MiniGameSpot,
                AssetUtility.GetMiniGameEntityAsset(config.AssetName),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        public static int ShowMiniGameWaypointCollider(
            this EntityComponent entityComponent,
            IMiniGameWaypointHost host,
            int waypointIndex,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale)
        {
            if (entityComponent == null || host == null)
            {
                Log.Warning("ShowMiniGameWaypointCollider: invalid argument.");
                return 0;
            }

            DRMiniGame waypointConfig = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)MiniGameEnum.路径点触发器);
            if (waypointConfig == null || string.IsNullOrEmpty(waypointConfig.AssetName))
            {
                Log.Warning("ShowMiniGameWaypointCollider: missing config for {0}.", MiniGameEnum.路径点触发器);
                return 0;
            }

            if (!MiniGameRegistry.TryGetLogicType(waypointConfig, out Type logicType))
            {
                Log.Warning(
                    "ShowMiniGameWaypointCollider: no logic registered for config {0} (LogicId={1}).",
                    waypointConfig.Id,
                    MiniGameRegistry.ResolveLogicId(waypointConfig));
                return 0;
            }

            int entityId = CommonUtility.PermanentId;
            var data = new MiniGameWaypointColliderEntityData(entityId, waypointConfig.Id)
            {
                AssetName = waypointConfig.AssetName,
                EntityName = waypointConfig.Name,
                Host = host,
                WaypointIndex = waypointIndex,
                Position = position,
                Rotation = rotation,
                Scale = scale,
            };

            entityComponent.ShowEntity(
                logicType,
                Constant.EntityGroup.MiniGameDynamic,
                AssetUtility.GetMiniGameEntityAsset(waypointConfig.AssetName),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        public static int ShowTowerMountedDropItem(
            this EntityComponent entityComponent,
            CableTransferTowerMiniGameEntity tower,
            CableTransferTowerPartSlot slot,
            DRMiniGame config,
            Vector3 position,
            Quaternion rotation)
        {
            if (entityComponent == null || tower == null || config == null)
            {
                Log.Warning("ShowTowerMountedDropItem: invalid argument.");
                return 0;
            }

            if (string.IsNullOrEmpty(config.AssetName))
            {
                Log.Warning("ShowTowerMountedDropItem: AssetName is empty for config {0}.", config.Id);
                return 0;
            }

            int entityId = CommonUtility.PermanentId;
            var data = new MiniGameEntityData(entityId, config.Id)
            {
                AssetName = config.AssetName,
                EntityName = config.Name,
                MiniGameType = (MiniGameEnum)config.Id,
                SpotId = 0,
                Reward = 0,
                RefreshTime = 0,
                Spot = null,
                Position = position,
                Rotation = rotation,
                Scale = Vector3.one,
                TowerEntityId = tower.Id,
                TowerMountSlot = slot,
            };

            entityComponent.ShowEntity(
                typeof(DropItemMiniGameEntity),
                Constant.EntityGroup.MiniGameDynamic,
                AssetUtility.GetMiniGameEntityAsset(config.AssetName),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        public static int ShowRollingStone(
            this EntityComponent entityComponent,
            MiniGameEnum rockType,
            Vector3 position,
            Quaternion rotation,
            Vector3 initialVelocity,
            float lifetimeSeconds = 0f)
        {
            return entityComponent.ShowRollingStone(
                rockType,
                position,
                rotation,
                Vector3.one,
                initialVelocity,
                lifetimeSeconds);
        }

        public static int ShowRollingStone(
            this EntityComponent entityComponent,
            MiniGameEnum rockType,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            Vector3 initialVelocity,
            float lifetimeSeconds = 0f)
        {
            if (entityComponent == null || !MiniGameSpotRollingStoneConfigUtility.IsRollingStoneType(rockType))
            {
                Log.Warning("ShowRollingStone: invalid argument.");
                return 0;
            }

            DRMiniGame config = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)rockType);
            if (config == null || string.IsNullOrEmpty(config.AssetName))
            {
                Log.Warning("ShowRollingStone: missing config for {0}.", rockType);
                return 0;
            }

            if (!MiniGameRegistry.TryGetLogicType(config, out Type logicType))
            {
                Log.Warning(
                    "ShowRollingStone: no logic registered for config {0} (LogicId={1}).",
                    rockType,
                    MiniGameRegistry.ResolveLogicId(config));
                return 0;
            }

            Vector3 resolvedScale = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one;
            int entityId = CommonUtility.PermanentId;
            var data = new RollingStoneMiniGameEntityData(entityId, config.Id)
            {
                AssetName = config.AssetName,
                EntityName = config.Name,
                Position = position,
                Rotation = rotation,
                Scale = resolvedScale,
                InitialVelocity = initialVelocity,
                LifetimeSeconds = lifetimeSeconds,
            };

            entityComponent.ShowEntity(
                logicType,
                Constant.EntityGroup.MiniGameDynamic,
                AssetUtility.GetMiniGameEntityAsset(config.AssetName),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        public static void ShowPickupTip(this EntityComponent entityComponent, PickupTipEntityData data)
        {
            if (entityComponent == null || data == null)
            {
                Log.Warning("ShowPickupTip: invalid argument.");
                return;
            }

            entityComponent.ShowEntity(
                typeof(PickupTipEntity),
                Constant.EntityGroup.UIWorld,
                AssetUtility.GetOtherAsset("PickupTip"),
                Constant.AssetPriority.Other,
                data);
        }

        private static UITranslationEnum ResolveDescriptionTranslation(IMiniGameSpotHost spot)
        {
            if (spot is MiniGameSpot sceneSpot)
            {
                return sceneSpot.DescriptionTranslation;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                return runtimeSpot.Entry.DescriptionTranslation;
            }

            return UITranslationEnum.Unknown;
        }

        public static int ShowCableTransferLinkEffect(
            this EntityComponent entityComponent,
            int spotIdA,
            int spotIdB,
            int revealSourceSpotId = 0,
            float revealDuration = 0f)
        {
            if (entityComponent == null || spotIdA <= 0 || spotIdB <= 0)
            {
                Log.Warning("ShowCableTransferLinkEffect: invalid argument.");
                return 0;
            }

            int entityId = CommonUtility.PermanentId;
            var data = new CableTransferTowerCableEffectEntityData(entityId, MiniGameLogicIds.CableTransferLinkEffect)
            {
                SpotIdA = spotIdA,
                SpotIdB = spotIdB,
                RevealSourceSpotId = revealSourceSpotId,
                RevealDuration = revealDuration,
                Position = Vector3.zero,
                Rotation = Quaternion.identity,
                Scale = Vector3.one,
            };

            entityComponent.ShowEntity(
                typeof(CableTransferTowerCableEffectEntity),
                Constant.EntityGroup.Effect,
                AssetUtility.GetMiniGameEntityAsset("CableEffect"),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        /// <summary>
        /// 在指定世界坐标生成金币拾取特效（预制体：MiniGameEntity/金币特效）。
        /// </summary>
        public static int ShowGoldPickupEffect(this EntityComponent entityComponent, Vector3 position)
        {
            if (entityComponent == null)
            {
                Log.Warning("ShowGoldPickupEffect: invalid argument.");
                return 0;
            }

            int entityId = CommonUtility.TemporaryId;
            var data = new GoldPickupEffectEntityData(entityId, MiniGameLogicIds.GoldPickupEffect)
            {
                Position = position,
                Rotation = Quaternion.identity,
                Scale = Vector3.one,
            };

            entityComponent.ShowEntity(
                typeof(GoldPickupEffectEntity),
                Constant.EntityGroup.Effect,
                AssetUtility.GetMiniGameEntityAsset("金币特效"),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }

        /// <summary>
        /// 在指定世界坐标生成雾气特效（预制体：MiniGameEntity/雾气特效），尺寸由 scale 指定。
        /// </summary>
        public static int ShowFogEffect(this EntityComponent entityComponent, Vector3 position, Vector3 scale)
        {
            if (entityComponent == null)
            {
                Log.Warning("ShowFogEffect: invalid argument.");
                return 0;
            }

            int entityId = CommonUtility.TemporaryId;
            var data = new FogEffectEntityData(entityId, MiniGameLogicIds.FogEffect)
            {
                Position = position,
                Rotation = Quaternion.identity,
                Scale = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one,
            };

            entityComponent.ShowEntity(
                typeof(FogEffectEntity),
                Constant.EntityGroup.Effect,
                AssetUtility.GetMiniGameEntityAsset("雾气特效"),
                Constant.AssetPriority.Other,
                data);
            return entityId;
        }
    }
}
