using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 运行时流式加载的小游戏放置点，由 <see cref="MiniGameSpotStreamer"/> 管理。
    /// </summary>
    public sealed class MiniGameRuntimeSpot : IMiniGameSpotHost
    {
        private readonly MiniGameSpotManifestEntry m_Entry;
        private int m_SpawnedEntityId;
        private bool m_WaitingRefresh;
        private int m_RefreshTimeMinutes;
        private float m_NextRefreshCheckTime;

        public MiniGameRuntimeSpot(MiniGameSpotManifestEntry entry)
        {
            m_Entry = entry;
        }

        public int SpotId => m_Entry != null ? m_Entry.SpotId : 0;

        public int LinkedSpotId => m_Entry != null ? m_Entry.LinkedSpotId : 0;

        public int Reward => m_Entry != null ? m_Entry.Reward : 0;

        public int StaminaCost => m_Entry != null ? m_Entry.StaminaCost : 0;

        public int RefreshTime => m_Entry != null ? m_Entry.RefreshTime : 0;

        public MiniGameSpotManifestEntry Entry => m_Entry;

        public bool IsWaitingRefresh => m_WaitingRefresh;

        public bool BlocksStreamingHide()
        {
            return MiniGameStreamingUtility.BlocksStreamingHide(m_SpawnedEntityId);
        }

        public void HideSpawned()
        {
            if (BlocksStreamingHide())
            {
                return;
            }

            ClearSpawnedEntity();
            m_WaitingRefresh = false;
            m_RefreshTimeMinutes = 0;
            m_NextRefreshCheckTime = 0f;
        }

        public void TrySpawn()
        {
            if (m_Entry == null || m_Entry.MiniGameType == MiniGameEnum.Unknown)
            {
                return;
            }

            if (m_SpawnedEntityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(m_SpawnedEntityId))
            {
                return;
            }

            DRMiniGame config = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)m_Entry.MiniGameType);
            if (config == null)
            {
                Log.Warning("MiniGameRuntimeSpot {0}: missing config for {1}.", m_Entry.SpotId, m_Entry.MiniGameType);
                return;
            }

            if (!MiniGameRefreshUtility.CanSpawn(m_Entry.SpotId, m_Entry.RefreshTime))
            {
                return;
            }

            if (!MiniGameRegistry.TryGetLogicType(config, out System.Type logicType))
            {
                Log.Warning(
                    "MiniGameRuntimeSpot {0}: no logic registered for config {1} (LogicId={2}).",
                    m_Entry.SpotId,
                    m_Entry.MiniGameType,
                    MiniGameRegistry.ResolveLogicId(config));
                return;
            }

            m_SpawnedEntityId = GameEntry.Entity.ShowMiniGameEntity(
                logicType,
                this,
                config,
                m_Entry.Position,
                m_Entry.Rotation,
                m_Entry.Scale);
        }

        public void NotifyEntityTriggered(int refreshTime)
        {
            MiniGameRefreshUtility.MarkCollected(m_Entry.SpotId, refreshTime);
            ClearSpawnedEntity();
            BeginRefreshAfterTrigger(refreshTime, refreshDelaySeconds: 0f);
        }

        public void NotifyEntityTriggeredDeferredHide(int refreshTime, float refreshDelaySeconds)
        {
            MiniGameRefreshUtility.MarkCollected(m_Entry.SpotId, refreshTime);
            m_SpawnedEntityId = 0;
            BeginRefreshAfterTrigger(refreshTime, refreshDelaySeconds);
        }

        public void ReleaseSpawnedEntityOwnership(int entityId)
        {
            if (entityId != 0 && m_SpawnedEntityId == entityId)
            {
                m_SpawnedEntityId = 0;
            }
        }

        private void BeginRefreshAfterTrigger(int refreshTime, float refreshDelaySeconds)
        {
            if (refreshTime < 0)
            {
                m_WaitingRefresh = false;
                return;
            }

            if (refreshTime == 0)
            {
                m_WaitingRefresh = true;
                m_RefreshTimeMinutes = 0;
                m_NextRefreshCheckTime = refreshDelaySeconds > 0f
                    ? Time.realtimeSinceStartup + refreshDelaySeconds
                    : 0f;
                return;
            }

            m_WaitingRefresh = true;
            m_RefreshTimeMinutes = refreshTime;
            m_NextRefreshCheckTime = Time.realtimeSinceStartup + 1f;
        }

        public void UpdateRefresh(float realElapseSeconds)
        {
            if (!m_WaitingRefresh)
            {
                return;
            }

            if (m_RefreshTimeMinutes == 0)
            {
                if (Time.realtimeSinceStartup < m_NextRefreshCheckTime)
                {
                    return;
                }

                m_WaitingRefresh = false;
                TrySpawn();
                return;
            }

            if (Time.realtimeSinceStartup < m_NextRefreshCheckTime)
            {
                return;
            }

            m_NextRefreshCheckTime = Time.realtimeSinceStartup + 1f;
            if (MiniGameRefreshUtility.CanSpawn(m_Entry.SpotId, m_RefreshTimeMinutes))
            {
                m_WaitingRefresh = false;
                TrySpawn();
            }
        }

        private void ClearSpawnedEntity()
        {
            if (m_SpawnedEntityId == 0 || GameEntry.Entity == null)
            {
                m_SpawnedEntityId = 0;
                return;
            }

            if (GameEntry.Entity.HasEntity(m_SpawnedEntityId))
            {
                GameEntry.Entity.HideEntity(m_SpawnedEntityId);
            }

            m_SpawnedEntityId = 0;
        }
    }
}
