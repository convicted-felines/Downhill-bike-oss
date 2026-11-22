using System;
using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式 3×3 地形滑动窗口。按车手所在区块切换加载；跟踪暂停时不更新当前区块；离开窗口后延迟 HideEntity 回收。
    /// 边界墙仅贴当前加载窗口（忽略延迟回收块）外缘，完整窗口至多 12 面。
    /// </summary>
    public sealed class TerrainChunkStreamer
    {
        private enum ChunkLoadState
        {
            Loading = 0,
            Shown = 1,
        }

        private sealed class ChunkRecord
        {
            public TerrainChunkCoord Coord;
            public int EntityId;
            public string EntityAssetPath;
            public ChunkLoadState State;
            public float HideAtTime = -1f;
        }

        private readonly struct BoundaryWallKey : IEquatable<BoundaryWallKey>
        {
            public readonly TerrainChunkCoord Coord;
            public readonly TerrainBoundaryEdge Edge;

            public BoundaryWallKey(TerrainChunkCoord coord, TerrainBoundaryEdge edge)
            {
                Coord = coord;
                Edge = edge;
            }

            public bool Equals(BoundaryWallKey other)
            {
                return Coord == other.Coord && Edge == other.Edge;
            }

            public override bool Equals(object obj)
            {
                return obj is BoundaryWallKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (Coord.GetHashCode() * 397) ^ (int)Edge;
                }
            }
        }

        private sealed class BoundaryWallRecord
        {
            public BoundaryWallKey Key;
            public int EntityId;
        }

        private TerrainChunkManifest m_Manifest;
        private Transform m_TrackedTransform;
        private TerrainChunkCoord m_CurrentChunk;
        private bool m_TrackingPaused;
        private bool m_Initialized;
        private bool m_InitialLoadComplete;
        private int m_PendingInitialLoads;
        private Action m_OnInitialLoadComplete;
        private bool m_SubscribedEvents;
        private readonly Dictionary<TerrainChunkCoord, ChunkRecord> m_Chunks = new Dictionary<TerrainChunkCoord, ChunkRecord>();
        private readonly HashSet<TerrainChunkCoord> m_ActiveWindow = new HashSet<TerrainChunkCoord>();
        private readonly Dictionary<BoundaryWallKey, BoundaryWallRecord> m_BoundaryWalls = new Dictionary<BoundaryWallKey, BoundaryWallRecord>();
        private readonly HashSet<BoundaryWallKey> m_ActiveBoundaryWalls = new HashSet<BoundaryWallKey>();
        private readonly List<BoundaryWallKey> m_BoundaryWallRemoveBuffer = new List<BoundaryWallKey>();

        public TerrainChunkCoord CurrentChunk => m_CurrentChunk;

        public bool IsTrackingPaused => m_TrackingPaused;

        public void Initialize(TerrainChunkManifest manifest, Vector3 spawnWorldPosition, Action onInitialLoadComplete)
        {
            Shutdown();

            if (manifest == null)
            {
                Log.Error("TerrainChunkStreamer: manifest is null.");
                onInitialLoadComplete?.Invoke();
                return;
            }

            m_Manifest = manifest;
            m_Manifest.RebuildLookup();
            m_OnInitialLoadComplete = onInitialLoadComplete;
            m_CurrentChunk = TerrainChunkUtility.WorldToChunk(spawnWorldPosition);
            m_InitialLoadComplete = false;
            m_PendingInitialLoads = 0;
            m_Initialized = true;

            SubscribeEvents();
            RefreshActiveWindow(isInitialLoad: true);

            if (m_PendingInitialLoads <= 0)
            {
                CompleteInitialLoad();
            }
        }

        public void SetTrackedTransform(Transform trackedTransform)
        {
            m_TrackedTransform = trackedTransform;
        }

        /// <summary>暂停区块判定（如关内商店回收车手时），保留 <see cref="CurrentChunk"/> 与已加载窗口。</summary>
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

            TerrainChunkCoord chunk = TerrainChunkUtility.WorldToChunk(m_TrackedTransform.position);
            if (chunk == m_CurrentChunk)
            {
                return;
            }

            m_CurrentChunk = chunk;
            RefreshActiveWindow(isInitialLoad: false);
        }

        public void UpdateTick(float elapseSeconds, float realElapseSeconds)
        {
            if (!m_Initialized)
            {
                return;
            }

            ProcessScheduledHides();
        }

        public void Shutdown()
        {
            UnsubscribeEvents();

            foreach (KeyValuePair<TerrainChunkCoord, ChunkRecord> pair in m_Chunks)
            {
                HideChunkEntity(pair.Value);
            }

            foreach (KeyValuePair<BoundaryWallKey, BoundaryWallRecord> pair in m_BoundaryWalls)
            {
                HideBoundaryWallEntity(pair.Value);
            }

            m_Chunks.Clear();
            m_ActiveWindow.Clear();
            m_BoundaryWalls.Clear();
            m_ActiveBoundaryWalls.Clear();
            m_BoundaryWallRemoveBuffer.Clear();
            m_Manifest = null;
            m_TrackedTransform = null;
            m_TrackingPaused = false;
            m_OnInitialLoadComplete = null;
            m_Initialized = false;
            m_InitialLoadComplete = false;
            m_PendingInitialLoads = 0;
        }

        private void SubscribeEvents()
        {
            if (m_SubscribedEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            GameEntry.Event.Subscribe(ShowEntityFailureEventArgs.EventId, OnShowEntityFailure);
            m_SubscribedEvents = true;
        }

        private void UnsubscribeEvents()
        {
            if (!m_SubscribedEvents || GameEntry.Event == null)
            {
                m_SubscribedEvents = false;
                return;
            }

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            GameEntry.Event.Unsubscribe(ShowEntityFailureEventArgs.EventId, OnShowEntityFailure);
            m_SubscribedEvents = false;
        }

        private void RefreshActiveWindow(bool isInitialLoad)
        {
            HashSet<TerrainChunkCoord> nextWindow = BuildWindow(m_CurrentChunk);
            foreach (TerrainChunkCoord coord in nextWindow)
            {
                CancelScheduledHide(coord);
                RequestShowChunk(coord, isInitialLoad);
            }

            foreach (TerrainChunkCoord oldCoord in m_ActiveWindow)
            {
                if (!nextWindow.Contains(oldCoord))
                {
                    ScheduleHide(oldCoord);
                }
            }

            m_ActiveWindow.Clear();
            foreach (TerrainChunkCoord coord in nextWindow)
            {
                m_ActiveWindow.Add(coord);
            }

            RefreshBoundaryWalls();
        }

        /// <summary>
        /// 仅按当前加载窗口（不含延迟回收块）中实际存在的地形块外缘放置边界墙，完整 3×3 为 12 面，缺块时更少。
        /// </summary>
        private void RefreshBoundaryWalls()
        {
            HashSet<TerrainChunkCoord> loadedWindow = BuildLoadedActiveWindow();
            m_ActiveBoundaryWalls.Clear();

            foreach (TerrainChunkCoord coord in loadedWindow)
            {
                TryRequestBoundaryWall(coord, TerrainBoundaryEdge.South, loadedWindow);
                TryRequestBoundaryWall(coord, TerrainBoundaryEdge.North, loadedWindow);
                TryRequestBoundaryWall(coord, TerrainBoundaryEdge.West, loadedWindow);
                TryRequestBoundaryWall(coord, TerrainBoundaryEdge.East, loadedWindow);
            }

            m_BoundaryWallRemoveBuffer.Clear();
            foreach (KeyValuePair<BoundaryWallKey, BoundaryWallRecord> pair in m_BoundaryWalls)
            {
                if (!m_ActiveBoundaryWalls.Contains(pair.Key))
                {
                    m_BoundaryWallRemoveBuffer.Add(pair.Key);
                }
            }

            for (int i = 0; i < m_BoundaryWallRemoveBuffer.Count; i++)
            {
                BoundaryWallKey key = m_BoundaryWallRemoveBuffer[i];
                if (m_BoundaryWalls.TryGetValue(key, out BoundaryWallRecord record))
                {
                    HideBoundaryWallEntity(record);
                    m_BoundaryWalls.Remove(key);
                }
            }
        }

        private HashSet<TerrainChunkCoord> BuildLoadedActiveWindow()
        {
            HashSet<TerrainChunkCoord> loaded = new HashSet<TerrainChunkCoord>();
            if (m_Manifest == null)
            {
                return loaded;
            }

            foreach (TerrainChunkCoord coord in m_ActiveWindow)
            {
                if (m_Manifest.HasChunk(coord))
                {
                    loaded.Add(coord);
                }
            }

            return loaded;
        }

        private void TryRequestBoundaryWall(
            TerrainChunkCoord coord,
            TerrainBoundaryEdge edge,
            HashSet<TerrainChunkCoord> loadedWindow)
        {
            TerrainChunkCoord neighbor = TerrainChunkUtility.GetNeighborCoord(coord, edge);
            if (loadedWindow.Contains(neighbor))
            {
                return;
            }

            BoundaryWallKey key = new BoundaryWallKey(coord, edge);
            m_ActiveBoundaryWalls.Add(key);

            int entityId = TerrainChunkUtility.GetStableBoundaryWallEntityId(coord, edge);
            if (GameEntry.Entity != null && GameEntry.Entity.HasEntity(entityId))
            {
                EnsureBoundaryWallRecord(key, entityId);
                return;
            }

            if (m_BoundaryWalls.ContainsKey(key) || GameEntry.Entity == null)
            {
                return;
            }

            TerrainChunkUtility.GetBoundaryWallWorldPose(coord, edge, out Vector3 position, out Quaternion rotation);
            TerrainBoundaryWallEntityData data = new TerrainBoundaryWallEntityData(entityId)
            {
                ChunkCoord = coord,
                Edge = edge,
                Position = position,
                Rotation = rotation,
            };

            m_BoundaryWalls[key] = new BoundaryWallRecord
            {
                Key = key,
                EntityId = entityId,
            };

            GameEntry.Entity.ShowTerrainBoundaryWallEntity(data);
        }

        private void EnsureBoundaryWallRecord(BoundaryWallKey key, int entityId)
        {
            if (m_BoundaryWalls.TryGetValue(key, out BoundaryWallRecord record))
            {
                record.EntityId = entityId;
                return;
            }

            m_BoundaryWalls[key] = new BoundaryWallRecord
            {
                Key = key,
                EntityId = entityId,
            };
        }

        private static void HideBoundaryWallEntity(BoundaryWallRecord record)
        {
            if (record == null || GameEntry.Entity == null)
            {
                return;
            }

            if (GameEntry.Entity.HasEntity(record.EntityId))
            {
                GameEntry.Entity.HideEntity(record.EntityId);
            }
        }

        private HashSet<TerrainChunkCoord> BuildWindow(TerrainChunkCoord center)
        {
            HashSet<TerrainChunkCoord> window = new HashSet<TerrainChunkCoord>();
            for (int dx = -Constant.Terrain.ActiveRadius; dx <= Constant.Terrain.ActiveRadius; dx++)
            {
                for (int dz = -Constant.Terrain.ActiveRadius; dz <= Constant.Terrain.ActiveRadius; dz++)
                {
                    window.Add(new TerrainChunkCoord(center.X + dx, center.Z + dz));
                }
            }

            return window;
        }

        private void RequestShowChunk(TerrainChunkCoord coord, bool countTowardInitialLoad)
        {
            if (!m_Manifest.TryGetEntry(coord, out TerrainChunkManifestEntry entry))
            {
                return;
            }

            string entityAssetPath = entry.EntityAssetPath;
            int entityId = TerrainChunkUtility.GetStableEntityId(coord);

            if (GameEntry.Entity != null &&
                (GameEntry.Entity.HasEntity(entityId) || GameEntry.Entity.HasEntity(entityAssetPath)))
            {
                EnsureRecord(coord, entityId, entityAssetPath, ChunkLoadState.Shown);
                return;
            }

            if (m_Chunks.TryGetValue(coord, out ChunkRecord existing) && existing.State == ChunkLoadState.Loading)
            {
                return;
            }

            ChunkRecord record = new ChunkRecord
            {
                Coord = coord,
                EntityId = entityId,
                EntityAssetPath = entityAssetPath,
                State = ChunkLoadState.Loading,
                HideAtTime = -1f,
            };
            m_Chunks[coord] = record;

            if (countTowardInitialLoad)
            {
                m_PendingInitialLoads++;
            }

            TerrainChunkEntityData data = new TerrainChunkEntityData(entityId)
            {
                ChunkCoord = coord,
                PrefabAssetName = entry.PrefabAssetName,
                Position = TerrainChunkUtility.ChunkToWorldOrigin(coord),
                Rotation = Quaternion.identity,
            };

            GameEntry.Entity.ShowTerrainChunkEntity(data, entityAssetPath);
        }

        private void EnsureRecord(TerrainChunkCoord coord, int entityId, string entityAssetPath, ChunkLoadState state)
        {
            if (m_Chunks.TryGetValue(coord, out ChunkRecord record))
            {
                record.EntityId = entityId;
                record.EntityAssetPath = entityAssetPath;
                record.State = state;
                record.HideAtTime = -1f;
                return;
            }

            m_Chunks[coord] = new ChunkRecord
            {
                Coord = coord,
                EntityId = entityId,
                EntityAssetPath = entityAssetPath,
                State = state,
                HideAtTime = -1f,
            };
        }

        private void ProcessScheduledHides()
        {
            if (m_Chunks.Count == 0)
            {
                return;
            }

            float now = Time.time;
            List<TerrainChunkCoord> toHide = null;
            foreach (KeyValuePair<TerrainChunkCoord, ChunkRecord> pair in m_Chunks)
            {
                ChunkRecord record = pair.Value;
                if (record.HideAtTime < 0f || record.HideAtTime > now)
                {
                    continue;
                }

                if (m_ActiveWindow.Contains(record.Coord))
                {
                    record.HideAtTime = -1f;
                    continue;
                }

                toHide ??= new List<TerrainChunkCoord>();
                toHide.Add(record.Coord);
            }

            if (toHide == null)
            {
                return;
            }

            for (int i = 0; i < toHide.Count; i++)
            {
                if (m_Chunks.TryGetValue(toHide[i], out ChunkRecord record))
                {
                    HideChunkEntity(record);
                    m_Chunks.Remove(toHide[i]);
                }
            }
        }

        private void ScheduleHide(TerrainChunkCoord coord)
        {
            if (!m_Chunks.TryGetValue(coord, out ChunkRecord record))
            {
                return;
            }

            record.HideAtTime = Time.time + Constant.Terrain.HideDelaySeconds;
        }

        private void CancelScheduledHide(TerrainChunkCoord coord)
        {
            if (m_Chunks.TryGetValue(coord, out ChunkRecord record))
            {
                record.HideAtTime = -1f;
            }
        }

        private static void HideChunkEntity(ChunkRecord record)
        {
            if (record == null || GameEntry.Entity == null)
            {
                return;
            }

            if (GameEntry.Entity.HasEntity(record.EntityId))
            {
                GameEntry.Entity.HideEntity(record.EntityId);
                return;
            }

            if (!string.IsNullOrEmpty(record.EntityAssetPath) && GameEntry.Entity.HasEntity(record.EntityAssetPath))
            {
                UnityGameFramework.Runtime.Entity entity = GameEntry.Entity.GetEntity(record.EntityAssetPath);
                if (entity != null)
                {
                    GameEntry.Entity.HideEntity(entity);
                }
            }
        }

        private void OnShowEntitySuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null)
            {
                return;
            }

            if (ne.EntityLogicType == typeof(TerrainBoundaryWallEntity))
            {
                OnBoundaryWallShowSuccess(ne.Entity.Id);
                return;
            }

            if (ne.EntityLogicType != typeof(TerrainChunkEntity))
            {
                return;
            }

            ChunkRecord record = FindRecordByEntityId(ne.Entity.Id);
            if (record == null)
            {
                return;
            }

            record.State = ChunkLoadState.Shown;

            if (!m_ActiveWindow.Contains(record.Coord))
            {
                ScheduleHide(record.Coord);
            }

            if (!m_InitialLoadComplete && m_PendingInitialLoads > 0)
            {
                m_PendingInitialLoads--;
                if (m_PendingInitialLoads <= 0)
                {
                    CompleteInitialLoad();
                }
            }
        }

        private void OnBoundaryWallShowSuccess(int entityId)
        {
            BoundaryWallKey? key = FindBoundaryWallKeyByEntityId(entityId);
            if (key == null)
            {
                if (GameEntry.Entity != null && GameEntry.Entity.HasEntity(entityId))
                {
                    GameEntry.Entity.HideEntity(entityId);
                }

                return;
            }

            if (!m_ActiveBoundaryWalls.Contains(key.Value))
            {
                if (m_BoundaryWalls.TryGetValue(key.Value, out BoundaryWallRecord record))
                {
                    HideBoundaryWallEntity(record);
                    m_BoundaryWalls.Remove(key.Value);
                }
            }
        }

        private BoundaryWallKey? FindBoundaryWallKeyByEntityId(int entityId)
        {
            foreach (KeyValuePair<BoundaryWallKey, BoundaryWallRecord> pair in m_BoundaryWalls)
            {
                if (pair.Value.EntityId == entityId)
                {
                    return pair.Key;
                }
            }

            return null;
        }

        private void OnShowEntityFailure(object sender, GameEventArgs e)
        {
            ShowEntityFailureEventArgs ne = e as ShowEntityFailureEventArgs;
            if (ne == null)
            {
                return;
            }

            if (ne.EntityLogicType == typeof(TerrainBoundaryWallEntity))
            {
                BoundaryWallKey? key = FindBoundaryWallKeyByEntityId(ne.EntityId);
                if (key != null)
                {
                    m_BoundaryWalls.Remove(key.Value);
                    m_ActiveBoundaryWalls.Remove(key.Value);
                }

                return;
            }

            if (ne.EntityLogicType != typeof(TerrainChunkEntity))
            {
                return;
            }

            ChunkRecord record = FindRecordByEntityId(ne.EntityId);
            if (record != null)
            {
                m_Chunks.Remove(record.Coord);
            }

            if (!m_InitialLoadComplete && m_PendingInitialLoads > 0)
            {
                m_PendingInitialLoads--;
                if (m_PendingInitialLoads <= 0)
                {
                    CompleteInitialLoad();
                }
            }
        }

        private ChunkRecord FindRecordByEntityId(int entityId)
        {
            foreach (KeyValuePair<TerrainChunkCoord, ChunkRecord> pair in m_Chunks)
            {
                if (pair.Value.EntityId == entityId)
                {
                    return pair.Value;
                }
            }

            return null;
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
