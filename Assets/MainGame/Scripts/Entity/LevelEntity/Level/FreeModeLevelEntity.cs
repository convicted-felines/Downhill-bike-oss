using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式主关卡实体：地形流式加载（以车手位置为准）、玩家出生与创建。
    /// </summary>
    public sealed class FreeModeLevelEntity : LevelEntityBase
    {
        private const float BikeRightOfCyclistOffset = 1f;

        private FreeModeLevelConfig m_Config;
        private TerrainChunkStreamer m_TerrainStreamer;
        private MiniGameSpotStreamer m_SpotStreamer;
        private bool m_WaitingTerrainReady;
        private bool m_PlayerSpawnRequested;
        private bool m_ChallengeTipShown;
        private long m_ChallengeTipMessageId;

        protected override void OnLevelShow()
        {
            m_Config = PrefabLevelConfig as FreeModeLevelConfig;
            if (m_Config == null)
            {
                Log.Error("FreeModeLevelEntity: missing {0}.", nameof(FreeModeLevelConfig));
                LevelHost?.NotifyLevelEntityLoadFailed("missing free mode config");
                if (GameEntry.Entity != null)
                {
                    GameEntry.Entity.HideEntity(this);
                }

                return;
            }

            base.OnLevelShow();
        }

        protected override void OnLevelBegin()
        {
            base.OnLevelBegin();

            if (m_Config.TerrainManifest == null)
            {
                Log.Error("FreeModeLevelEntity: TerrainManifest is not assigned.");
                LevelHost?.NotifyLevelEntityLoadFailed("missing terrain manifest");
                return;
            }

            DisableLegacyFreeModeGeometry();

            Transform defaultSpawn = m_Config.DefaultPlayerSpawn;
            Vector3 spawnPosition;
            Quaternion spawnRotation;
            if (!SpawnPointPersistenceUtility.TryResolveSpawnPose(m_Config.SpotManifest, out spawnPosition, out spawnRotation))
            {
                spawnPosition = defaultSpawn != null ? defaultSpawn.position : Vector3.zero;
                spawnRotation = defaultSpawn != null ? defaultSpawn.rotation : Quaternion.identity;
            }

            m_TerrainStreamer = new TerrainChunkStreamer();
            m_SpotStreamer = new MiniGameSpotStreamer();
            m_WaitingTerrainReady = true;
            m_PlayerSpawnRequested = false;
            m_ChallengeTipShown = false;
            m_ChallengeTipMessageId = 0;
            m_TerrainStreamer.Initialize(m_Config.TerrainManifest, spawnPosition, OnInitialTerrainReady);
            CableTransferTowerPersistenceUtility.ApplyAllMountedDropItemSpotConsumedStates(m_Config.SpotManifest);
            m_SpotStreamer.Initialize(m_Config.SpotManifest, spawnPosition, null);
            CableTransferTowerLinkUtility.SetSpotManifest(m_Config.SpotManifest);

            m_PendingSpawnPosition = spawnPosition;
            m_PendingSpawnRotation = spawnRotation;

            ShopFormGameplayBridge.ShopOpened += OnShopOpenedPauseTracking;
        }

        private Vector3 m_PendingSpawnPosition;
        private Quaternion m_PendingSpawnRotation;

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            m_TerrainStreamer?.UpdateTick(elapseSeconds, realElapseSeconds);
            m_SpotStreamer?.UpdateTick(elapseSeconds, realElapseSeconds);
        }

        private void FixedUpdate()
        {
            m_TerrainStreamer?.FixedUpdateTick();
            m_SpotStreamer?.FixedUpdateTick();
            TryBindTrackedTransform();
        }

        protected override void OnLevelHide(bool isShutdown)
        {
            ShopFormGameplayBridge.ShopOpened -= OnShopOpenedPauseTracking;
            CloseChallengeTip();
            CableTransferTowerLinkUtility.Clear();
            m_TerrainStreamer?.Shutdown();
            m_SpotStreamer?.Shutdown();
            m_TerrainStreamer = null;
            m_SpotStreamer = null;
            m_WaitingTerrainReady = false;
            m_PlayerSpawnRequested = false;
            m_ChallengeTipShown = false;
            m_Config = null;
            base.OnLevelHide(isShutdown);
        }

        protected override void OnPlayerEntityShowSuccess(ShowEntitySuccessEventArgs ne)
        {
            base.OnPlayerEntityShowSuccess(ne);

            if (ne.Entity.Id == m_CyclistId || ne.Entity.Id == m_BikeId)
            {
                TryBindTrackedTransform();
            }

            if (ne.Entity.Id == m_BikeId)
            {
                TryShowRemainingChallengeTip();
            }
        }

        private void TryShowRemainingChallengeTip()
        {
            if (m_ChallengeTipShown || m_Config == null)
            {
                return;
            }

            m_ChallengeTipShown = true;
            m_ChallengeTipMessageId = FreeModeChallengeProgressUtility.ShowRemainingChallengeTip(m_Config.SpotManifest);
        }

        private void CloseChallengeTip()
        {
            if (m_ChallengeTipMessageId == 0 || GameEntry.UI == null)
            {
                m_ChallengeTipMessageId = 0;
                return;
            }

            GameEntry.UI.CloseInfoMessage(m_ChallengeTipMessageId);
            m_ChallengeTipMessageId = 0;
        }

        private void OnShopOpenedPauseTracking()
        {
            m_TerrainStreamer?.SetTrackingPaused(true);
            m_SpotStreamer?.SetTrackingPaused(true);
        }

        private void OnInitialTerrainReady()
        {
            m_WaitingTerrainReady = false;
            TrySpawnPlayer();
        }

        private void TrySpawnPlayer()
        {
            if (m_PlayerSpawnRequested || m_WaitingTerrainReady)
            {
                return;
            }

            m_PlayerSpawnRequested = true;

            LevelHost?.RequestEarlyBicycleCamera();
            LevelHost?.SetInputMode(InputMode.Stunt);
            LevelHost?.SetBlockAllInput(true);
            BeginPlayerSpawnTracking();

            Vector3 bikeSpawnPos = EntityExtension.GetBikeSpawnPositionToRightOfCyclist(
                m_PendingSpawnPosition,
                m_PendingSpawnRotation,
                BikeRightOfCyclistOffset);
            m_CyclistId = LevelHost.SpawnCyclistFromLoadout(m_PendingSpawnPosition, m_PendingSpawnRotation);
            m_BikeId = LevelHost.SpawnBikeFromLoadout(bikeSpawnPos, m_PendingSpawnRotation);
        }

        private void TryBindTrackedTransform()
        {
            if (m_TerrainStreamer == null && m_SpotStreamer == null)
            {
                return;
            }

            if (GameEntry.BuiltinData == null)
            {
                return;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist != null)
            {
                m_TerrainStreamer?.SetTrackedTransform(cyclist.CachedTransform);
                m_TerrainStreamer?.SetTrackingPaused(false);
                m_SpotStreamer?.SetTrackedTransform(cyclist.CachedTransform);
                m_SpotStreamer?.SetTrackingPaused(false);
                return;
            }

            if (m_PlayerSpawnRequested)
            {
                m_TerrainStreamer?.SetTrackingPaused(true);
                m_SpotStreamer?.SetTrackingPaused(true);
            }
        }

        private static void DisableLegacyFreeModeGeometry()
        {
            MeshFilter[] meshFilters = Object.FindObjectsOfType<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter meshFilter = meshFilters[i];
                if (meshFilter == null)
                {
                    continue;
                }

                GameObject go = meshFilter.gameObject;
                string objectName = go.name;
                if (objectName.StartsWith("pb_Mesh") || objectName == "Cube")
                {
                    go.SetActive(false);
                }
            }
        }
    }
}
