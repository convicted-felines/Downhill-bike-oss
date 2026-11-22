using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 关卡实体基类：由流程按 <see cref="DRGameLevel"/> 加载；配置挂在 <see cref="LevelEntityConfigBase"/>；
    /// 结束时调用 <see cref="RequestLevelComplete"/> / <see cref="RequestLevelFailed"/>。
    /// </summary>
    public abstract class LevelEntityBase : Entity
    {
        private LevelEntityBootstrapData m_BootstrapData;
        private LevelEntityConfigBase m_PrefabLevelConfig;
        private bool m_EndRequested;
        protected int m_CyclistId;
        protected int m_BikeId;
        private bool m_SubscribedShowEntitySuccess;
        private int m_LevelTerrainEntityId;
        private bool m_WaitingLevelTerrain;
        private bool m_SubscribedLevelTerrainEvents;

        protected LevelEntityBootstrapData BootstrapData => m_BootstrapData;

        protected LevelEntityConfigBase PrefabLevelConfig => m_PrefabLevelConfig;

        protected ILevelEntityHost LevelHost => m_BootstrapData?.LevelHost;

        protected int CyclistEntityId => m_CyclistId;

        protected int BikeEntityId => m_BikeId;

        protected sealed override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_BootstrapData = userData as LevelEntityBootstrapData;
            m_EndRequested = false;
            m_PrefabLevelConfig = null;
            m_CyclistId = 0;
            m_BikeId = 0;
            m_LevelTerrainEntityId = 0;
            m_WaitingLevelTerrain = false;

            if (m_BootstrapData == null)
            {
                Log.Error("{0}: userData is not LevelEntityBootstrapData.", GetType().Name);
                FailLevelEntityStartup("invalid bootstrap data");
                return;
            }

            if (m_BootstrapData.LevelHost == null)
            {
                Log.Error("{0}: LevelHost is null.", GetType().Name);
                FailLevelEntityStartup("level host is null");
                return;
            }

            m_PrefabLevelConfig = gameObject.GetComponent<LevelEntityConfigBase>()
                ?? gameObject.GetComponentInChildren<LevelEntityConfigBase>(true);
            if (m_PrefabLevelConfig == null)
            {
                Log.Error("{0}: 预制体上未找到 {1}。", GetType().Name, nameof(LevelEntityConfigBase));
                FailLevelEntityStartup("missing level config");
                return;
            }

            m_BootstrapData.LevelHost.NotifyLevelEntityReady(this, m_PrefabLevelConfig);
            if (TryBeginLevelTerrainLoad())
            {
                return;
            }

            OnLevelShow();
        }

        /// <summary>Config 与 Host 就绪后调用。</summary>
        protected virtual void OnLevelShow()
        {
            OnLevelBegin();
        }

        /// <summary>关卡逻辑开始（默认在 <see cref="OnLevelShow"/> 末尾调用一次）。</summary>
        protected virtual void OnLevelBegin()
        {
        }

        public virtual void OnLevelTriggerRelay(LevelEntityTriggerRelay relay, Collider other)
        {
        }

        protected void RequestLevelComplete(object userData = null)
        {
            if (m_EndRequested || m_BootstrapData?.LevelHost == null)
            {
                return;
            }

            if (m_BootstrapData.LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            m_EndRequested = true;
            m_BootstrapData.LevelHost.NotifyLevelComplete(userData);
        }

        protected void RequestLevelFailed(object userData = null)
        {
            if (m_EndRequested || m_BootstrapData?.LevelHost == null)
            {
                return;
            }

            if (m_BootstrapData.LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            m_EndRequested = true;
            m_BootstrapData.LevelHost.NotifyLevelFailed(userData);
        }

        protected void BeginPlayerSpawnTracking()
        {
            if (m_SubscribedShowEntitySuccess || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            m_SubscribedShowEntitySuccess = true;
        }

        protected void EndPlayerSpawnTracking()
        {
            if (!m_SubscribedShowEntitySuccess || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            m_SubscribedShowEntitySuccess = false;
        }

        /// <summary>
        /// 在指定 Transform 创建车手与自行车，并写入 mainCyclist / mainBike。
        /// </summary>
        protected void SpawnPlayerPairAt(Transform spawnPoint, InputMode inputMode, bool spawnBikeImmediately = true)
        {
            if (spawnPoint == null)
            {
                Log.Warning("{0}: spawn point is null, skip player spawn.", GetType().Name);
                return;
            }

            if (LevelHost == null)
            {
                return;
            }

            Vector3 spawnPosition = spawnPoint.position;
            Quaternion spawnRotation = spawnPoint.rotation;
            LevelHost.RequestEarlyBicycleCamera();
            LevelHost.SetInputMode(inputMode);
            LevelHost.SetBlockAllInput(true);
            BeginPlayerSpawnTracking();

            m_CyclistId = LevelHost.SpawnCyclistFromLoadout(spawnPosition, spawnRotation);
            if (spawnBikeImmediately)
            {
                Vector3 bikeSpawnPos = EntityExtension.GetBikeSpawnPositionSeparatedFromCyclist(spawnPosition, spawnRotation);
                m_BikeId = LevelHost.SpawnBikeFromLoadout(bikeSpawnPos, spawnRotation);
            }
        }

        protected void SpawnCyclistOnlyAt(Transform spawnPoint, InputMode inputMode)
        {
            if (spawnPoint == null || LevelHost == null)
            {
                return;
            }

            LevelHost.RequestEarlyBicycleCamera();
            LevelHost.SetInputMode(inputMode);
            LevelHost.SetBlockAllInput(true);
            BeginPlayerSpawnTracking();
            m_CyclistId = LevelHost.SpawnCyclistFromLoadout(spawnPoint.position, spawnPoint.rotation);
        }

        protected void SpawnBikeAt(Transform spawnPoint)
        {
            if (spawnPoint == null || LevelHost == null)
            {
                return;
            }

            m_BikeId = LevelHost.SpawnBikeFromLoadout(spawnPoint.position, spawnPoint.rotation);
        }

        protected static bool TryGetColliderEntity(Collider other, out Entity entity)
        {
            entity = other != null
                ? other.GetComponent<Entity>() ?? other.GetComponentInParent<Entity>()
                : null;
            return entity != null;
        }

        protected bool IsMainBikeEntity(Entity entity)
        {
            return entity != null && m_BikeId != 0 && entity.Id == m_BikeId;
        }

        protected bool IsMainCyclistEntity(Entity entity)
        {
            return entity != null && m_CyclistId != 0 && entity.Id == m_CyclistId;
        }

        public static bool TryGetMainBikeEntityId(out int bikeEntityId)
        {
            bikeEntityId = 0;
            if (GameEntry.BuiltinData == null)
            {
                return false;
            }

            BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (bike == null)
            {
                return false;
            }

            bikeEntityId = bike.Id;
            return bikeEntityId != 0;
        }

        public static bool TryGetMainCyclistEntityId(out int cyclistEntityId)
        {
            cyclistEntityId = 0;
            if (GameEntry.BuiltinData == null)
            {
                return false;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist == null)
            {
                return false;
            }

            cyclistEntityId = cyclist.Id;
            return cyclistEntityId != 0;
        }

        protected void BindTriggerRelay(LevelEntityTriggerRelay relay)
        {
            if (relay != null)
            {
                relay.BindLevelEntity(this);
            }
        }

        private void OnShowEntitySuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null)
            {
                return;
            }

            OnPlayerEntityShowSuccess(ne);
        }

        protected virtual void OnPlayerEntityShowSuccess(ShowEntitySuccessEventArgs ne)
        {
            if (ne.EntityLogicType == typeof(DisplayModel) || ne.EntityLogicType == typeof(ShopDisplayModel))
            {
                return;
            }

            if (ne.Entity.Id == m_CyclistId)
            {
                Entity cyclist = GameEntry.Entity.GetGameEntity(ne.Entity.Id);
                GameEntry.BuiltinData.SetGlobalTemporaryData("mainCyclist", cyclist);
                LevelHost?.RetargetBicycleCameraTo(cyclist);
            }

            if (ne.Entity.Id == m_BikeId)
            {
                Entity bike = GameEntry.Entity.GetGameEntity(ne.Entity.Id);
                GameEntry.BuiltinData.SetGlobalTemporaryData("mainBike", bike);
                LevelHost?.SetBlockAllInput(false);
            }
        }

        private void FailLevelEntityStartup(string reason)
        {
            m_BootstrapData?.LevelHost?.NotifyLevelEntityLoadFailed(reason);
            if (GameEntry.Entity != null)
            {
                GameEntry.Entity.HideEntity(this);
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            OnLevelHide(isShutdown);
            EndPlayerSpawnTracking();
            HideLevelTerrainEntity(isShutdown);
            m_BootstrapData = null;
            m_PrefabLevelConfig = null;
            m_EndRequested = false;
            m_CyclistId = 0;
            m_BikeId = 0;
            m_WaitingLevelTerrain = false;
            base.OnHide(isShutdown, userData);
        }

        protected virtual void OnLevelHide(bool isShutdown)
        {
        }

        /// <summary>
        /// TerrainId &gt;= 0 时从 Manifest 按数组下标单独 Show 地形实体，避免关卡预制体直接引用地形导致跨 AB 加载失败。
        /// 负数不创建；自由模式应保持负数，由其自身的 TerrainChunkStreamer 负责地形。
        /// </summary>
        private bool TryBeginLevelTerrainLoad()
        {
            int terrainId = m_PrefabLevelConfig.TerrainId;
            if (terrainId < 0)
            {
                return false;
            }

            TerrainChunkManifest manifest = m_PrefabLevelConfig.TerrainManifest;
            if (manifest == null)
            {
                Log.Error("{0}: TerrainId={1} 但未指定 TerrainManifest。", GetType().Name, terrainId);
                FailLevelEntityStartup("missing terrain manifest");
                return true;
            }

            if (!manifest.TryGetEntryAt(terrainId, out TerrainChunkManifestEntry entry))
            {
                Log.Error(
                    "{0}: TerrainId={1} 在 TerrainChunkManifest 中无效（Entries.Count={2}）。",
                    GetType().Name,
                    terrainId,
                    manifest.Entries.Count);
                FailLevelEntityStartup($"invalid terrain id {terrainId}");
                return true;
            }

            string entityAssetPath = entry.EntityAssetPath;
            int entityId = TerrainChunkUtility.GetStableEntityId(entry.Coord);
            if (GameEntry.Entity != null &&
                (GameEntry.Entity.HasEntity(entityId) || GameEntry.Entity.HasEntity(entityAssetPath)))
            {
                m_LevelTerrainEntityId = entityId;
                return false;
            }

            m_LevelTerrainEntityId = entityId;
            m_WaitingLevelTerrain = true;
            BeginLevelTerrainTracking();

            TerrainChunkEntityData data = new TerrainChunkEntityData(entityId)
            {
                ChunkCoord = entry.Coord,
                PrefabAssetName = entry.PrefabAssetName,
                Position = TerrainChunkUtility.ChunkToWorldOrigin(entry.Coord),
                Rotation = Quaternion.identity,
            };

            GameEntry.Entity.ShowTerrainChunkEntity(data, entityAssetPath);
            return true;
        }

        private void BeginLevelTerrainTracking()
        {
            if (m_SubscribedLevelTerrainEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnLevelTerrainShowSuccess);
            GameEntry.Event.Subscribe(ShowEntityFailureEventArgs.EventId, OnLevelTerrainShowFailure);
            m_SubscribedLevelTerrainEvents = true;
        }

        private void EndLevelTerrainTracking()
        {
            if (!m_SubscribedLevelTerrainEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnLevelTerrainShowSuccess);
            GameEntry.Event.Unsubscribe(ShowEntityFailureEventArgs.EventId, OnLevelTerrainShowFailure);
            m_SubscribedLevelTerrainEvents = false;
        }

        private void OnLevelTerrainShowSuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null || !m_WaitingLevelTerrain || ne.Entity.Id != m_LevelTerrainEntityId)
            {
                return;
            }

            m_WaitingLevelTerrain = false;
            EndLevelTerrainTracking();
            OnLevelShow();
        }

        private void OnLevelTerrainShowFailure(object sender, GameEventArgs e)
        {
            ShowEntityFailureEventArgs ne = e as ShowEntityFailureEventArgs;
            if (ne == null || !m_WaitingLevelTerrain || ne.EntityId != m_LevelTerrainEntityId)
            {
                return;
            }

            m_WaitingLevelTerrain = false;
            EndLevelTerrainTracking();
            m_LevelTerrainEntityId = 0;
            Log.Error("{0}: 关卡地形实体加载失败：{1}", GetType().Name, ne.ErrorMessage);
            FailLevelEntityStartup($"level terrain load failed: {ne.ErrorMessage}");
        }

        private void HideLevelTerrainEntity(bool isShutdown)
        {
            EndLevelTerrainTracking();
            if (m_LevelTerrainEntityId == 0 || GameEntry.Entity == null)
            {
                m_LevelTerrainEntityId = 0;
                return;
            }

            if (!isShutdown && GameEntry.Entity.HasEntity(m_LevelTerrainEntityId))
            {
                GameEntry.Entity.HideEntity(m_LevelTerrainEntityId);
            }

            m_LevelTerrainEntityId = 0;
        }
    }
}
