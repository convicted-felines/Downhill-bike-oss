using System;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式小游戏流式加载：按车手位置以四叉树查询附近放置点，进入范围 Show、离开范围延迟 Hide。
    /// </summary>
    public sealed class MiniGameSpotStreamer
    {
        private sealed class SpotRecord
        {
            public MiniGameRuntimeSpot RuntimeSpot;
            public float HideAtTime = -1f;
        }

        private MiniGameSpotManifest m_Manifest;
        private float m_QueryRadius;
        private Transform m_TrackedTransform;
        private Vector3 m_LastQueryPosition;
        private bool m_TrackingPaused;
        private bool m_Initialized;
        private bool m_InitialLoadComplete;
        private Action m_OnInitialLoadComplete;
        private readonly Dictionary<int, SpotRecord> m_ActiveSpots = new Dictionary<int, SpotRecord>();
        private readonly HashSet<int> m_ActiveWindow = new HashSet<int>();
        private readonly List<MiniGameSpotManifestEntry> m_QueryResults = new List<MiniGameSpotManifestEntry>();

        public bool IsTrackingPaused => m_TrackingPaused;

        public void Initialize(MiniGameSpotManifest manifest, Vector3 spawnWorldPosition, Action onInitialLoadComplete)
        {
            Shutdown();

            m_OnInitialLoadComplete = onInitialLoadComplete;
            if (manifest == null)
            {
                Log.Warning("MiniGameSpotStreamer: manifest is null.");
                CompleteInitialLoad();
                return;
            }

            m_Manifest = manifest;
            m_Manifest.RebuildLookup();
            m_QueryRadius = m_Manifest.GetMaxQueryRadius();
            m_LastQueryPosition = spawnWorldPosition;
            m_Initialized = true;
            RefreshActiveWindow();
            CompleteInitialLoad();
        }

        public void SetTrackedTransform(Transform trackedTransform)
        {
            m_TrackedTransform = trackedTransform;
        }

        public void SetTrackingPaused(bool paused)
        {
            m_TrackingPaused = paused;
            if (paused)
            {
                m_TrackedTransform = null;
            }
        }

        public void FixedUpdateTick()
        {
            if (!m_Initialized || m_TrackingPaused || m_TrackedTransform == null)
            {
                return;
            }

            Vector3 position = m_TrackedTransform.position;
            float dx = position.x - m_LastQueryPosition.x;
            float dz = position.z - m_LastQueryPosition.z;
            float moveThreshold = Constant.MiniGame.SpotQueryMoveThreshold;
            if (dx * dx + dz * dz < moveThreshold * moveThreshold)
            {
                return;
            }

            m_LastQueryPosition = position;
            RefreshActiveWindow();
        }

        public void UpdateTick(float elapseSeconds, float realElapseSeconds)
        {
            if (!m_Initialized)
            {
                return;
            }

            ProcessScheduledHides();
            UpdateRefreshStates(realElapseSeconds);
        }

        public void Shutdown()
        {
            foreach (KeyValuePair<int, SpotRecord> pair in m_ActiveSpots)
            {
                pair.Value.RuntimeSpot?.HideSpawned();
            }

            m_ActiveSpots.Clear();
            m_ActiveWindow.Clear();
            m_QueryResults.Clear();
            m_Manifest = null;
            m_QueryRadius = 0f;
            m_TrackedTransform = null;
            m_TrackingPaused = false;
            m_OnInitialLoadComplete = null;
            m_Initialized = false;
            m_InitialLoadComplete = false;
        }

        private void RefreshActiveWindow()
        {
            if (m_Manifest == null)
            {
                return;
            }

            Vector3 queryCenter = m_TrackedTransform != null ? m_TrackedTransform.position : m_LastQueryPosition;
            m_Manifest.QueryNear(queryCenter, m_QueryRadius, m_QueryResults);

            // 四叉树查询顺序不稳定；半径内 Spot 超过 MaxSpotsPerQuery 时必须先按距离排序，
            // 否则最近的放置点（如密集碰撞体）会被更远的条目挤掉而永不加载。
            m_QueryResults.Sort((a, b) => CompareDistanceSqr(queryCenter, a, b));

            HashSet<int> nextWindow = new HashSet<int>();
            int shown = 0;
            for (int i = 0; i < m_QueryResults.Count; i++)
            {
                if (shown >= Constant.MiniGame.MaxSpotsPerQuery)
                {
                    break;
                }

                MiniGameSpotManifestEntry entry = m_QueryResults[i];
                if (entry == null || entry.SpotId <= 0)
                {
                    continue;
                }

                if (!IsWithinLoadDistance(queryCenter, entry))
                {
                    continue;
                }

                nextWindow.Add(entry.SpotId);
                CancelScheduledHide(entry.SpotId);
                RequestShowSpot(entry);
                shown++;
            }

            foreach (int oldSpotId in m_ActiveWindow)
            {
                if (!nextWindow.Contains(oldSpotId))
                {
                    ScheduleHide(oldSpotId);
                }
            }

            PinActiveSessionSpots(nextWindow);

            m_ActiveWindow.Clear();
            foreach (int spotId in nextWindow)
            {
                m_ActiveWindow.Add(spotId);
            }
        }

        private static int CompareDistanceSqr(Vector3 queryCenter, MiniGameSpotManifestEntry a, MiniGameSpotManifestEntry b)
        {
            if (ReferenceEquals(a, b))
            {
                return 0;
            }

            if (a == null)
            {
                return 1;
            }

            if (b == null)
            {
                return -1;
            }

            float da = DistanceSqrXZ(queryCenter, a.Position);
            float db = DistanceSqrXZ(queryCenter, b.Position);
            int cmp = da.CompareTo(db);
            return cmp != 0 ? cmp : a.SpotId.CompareTo(b.SpotId);
        }

        private static float DistanceSqrXZ(Vector3 center, Vector3 position)
        {
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            return dx * dx + dz * dz;
        }

        private static bool IsWithinLoadDistance(Vector3 queryCenter, MiniGameSpotManifestEntry entry)
        {
            float loadDistance = entry.ResolveLoadDistance();
            return DistanceSqrXZ(queryCenter, entry.Position) <= loadDistance * loadDistance;
        }

        private void RequestShowSpot(MiniGameSpotManifestEntry entry)
        {
            if (!m_ActiveSpots.TryGetValue(entry.SpotId, out SpotRecord record))
            {
                record = new SpotRecord
                {
                    RuntimeSpot = new MiniGameRuntimeSpot(entry),
                    HideAtTime = -1f,
                };
                m_ActiveSpots[entry.SpotId] = record;
            }

            record.RuntimeSpot.TrySpawn();
        }

        private void ProcessScheduledHides()
        {
            if (m_ActiveSpots.Count == 0)
            {
                return;
            }

            float now = Time.time;
            List<int> toHide = null;
            foreach (KeyValuePair<int, SpotRecord> pair in m_ActiveSpots)
            {
                SpotRecord record = pair.Value;
                if (record.HideAtTime < 0f || record.HideAtTime > now)
                {
                    continue;
                }

                if (m_ActiveWindow.Contains(pair.Key) || record.RuntimeSpot?.BlocksStreamingHide() == true)
                {
                    record.HideAtTime = -1f;
                    continue;
                }

                toHide ??= new List<int>();
                toHide.Add(pair.Key);
            }

            if (toHide == null)
            {
                return;
            }

            for (int i = 0; i < toHide.Count; i++)
            {
                int spotId = toHide[i];
                if (m_ActiveSpots.TryGetValue(spotId, out SpotRecord record))
                {
                    record.RuntimeSpot?.HideSpawned();
                    m_ActiveSpots.Remove(spotId);
                }
            }
        }

        private void UpdateRefreshStates(float realElapseSeconds)
        {
            foreach (KeyValuePair<int, SpotRecord> pair in m_ActiveSpots)
            {
                MiniGameRuntimeSpot runtimeSpot = pair.Value.RuntimeSpot;
                if (runtimeSpot != null && runtimeSpot.IsWaitingRefresh)
                {
                    runtimeSpot.UpdateRefresh(realElapseSeconds);
                }
            }
        }

        private void ScheduleHide(int spotId)
        {
            if (!m_ActiveSpots.TryGetValue(spotId, out SpotRecord record))
            {
                return;
            }

            if (record.RuntimeSpot?.BlocksStreamingHide() == true)
            {
                return;
            }

            record.HideAtTime = Time.time + Constant.MiniGame.HideDelaySeconds;
        }

        private void PinActiveSessionSpots(HashSet<int> nextWindow)
        {
            foreach (KeyValuePair<int, SpotRecord> pair in m_ActiveSpots)
            {
                if (pair.Value.RuntimeSpot?.BlocksStreamingHide() != true)
                {
                    continue;
                }

                nextWindow.Add(pair.Key);
                CancelScheduledHide(pair.Key);
            }
        }

        private void CancelScheduledHide(int spotId)
        {
            if (m_ActiveSpots.TryGetValue(spotId, out SpotRecord record))
            {
                record.HideAtTime = -1f;
            }
        }

        private void CompleteInitialLoad()
        {
            if (m_InitialLoadComplete)
            {
                return;
            }

            m_InitialLoadComplete = true;
            Action callback = m_OnInitialLoadComplete;
            m_OnInitialLoadComplete = null;
            callback?.Invoke();
        }
    }
}
