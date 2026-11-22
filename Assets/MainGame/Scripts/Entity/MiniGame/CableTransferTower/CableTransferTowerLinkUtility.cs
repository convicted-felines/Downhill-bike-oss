using System;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 传送塔单向目标关系、运行时注册、目标位姿解析与线缆实体管理。
    /// 只需出发塔配置 LinkedSpotId 指向目标；目标塔无需回指，也无需组装完成。
    /// </summary>
    public static class CableTransferTowerLinkUtility
    {
        private readonly struct CableLinkKey
        {
            public CableLinkKey(int spotIdA, int spotIdB)
            {
                SpotIdA = spotIdA;
                SpotIdB = spotIdB;
            }

            public int SpotIdA { get; }

            public int SpotIdB { get; }

            /// <summary>
            /// 无向键：同一对 Spot 只保留一条视觉线缆（若双方各自单向指向对方）。
            /// </summary>
            public static CableLinkKey Create(int spotId, int linkedSpotId)
            {
                return spotId <= linkedSpotId
                    ? new CableLinkKey(spotId, linkedSpotId)
                    : new CableLinkKey(linkedSpotId, spotId);
            }
        }

        private static readonly Dictionary<int, CableTransferTowerMiniGameEntity> s_TowersBySpotId = new Dictionary<int, CableTransferTowerMiniGameEntity>();
        private static readonly Dictionary<CableLinkKey, int> s_CableEffectEntityIds = new Dictionary<CableLinkKey, int>();
        private static MiniGameSpotManifest s_SpotManifest;

        public static void SetSpotManifest(MiniGameSpotManifest manifest)
        {
            s_SpotManifest = manifest;
        }

        public static void Clear()
        {
            CableTransferTowerShowcaseUtility.Stop(restoreControl: true);
            HideAllCableEffects();
            s_SpotManifest = null;
            s_TowersBySpotId.Clear();
        }

        public static void Register(CableTransferTowerMiniGameEntity tower)
        {
            if (tower == null || tower.SpotId <= 0)
            {
                return;
            }

            s_TowersBySpotId[tower.SpotId] = tower;
            TryRefreshCableLinkForTower(tower);
        }

        public static void Unregister(CableTransferTowerMiniGameEntity tower)
        {
            if (tower == null || tower.SpotId <= 0)
            {
                return;
            }

            int spotId = tower.SpotId;
            int linkedSpotId = tower.LinkedSpotId;
            if (s_TowersBySpotId.TryGetValue(spotId, out CableTransferTowerMiniGameEntity existing)
                && existing == tower)
            {
                s_TowersBySpotId.Remove(spotId);
            }

            if (linkedSpotId > 0)
            {
                TryHideCableLink(CableLinkKey.Create(spotId, linkedSpotId));
            }
        }

        public static void TryRefreshCableLinkForTower(CableTransferTowerMiniGameEntity tower)
        {
            if (tower == null || tower.SpotId <= 0)
            {
                return;
            }

            TryRefreshCableLink(tower.SpotId, tower.LinkedSpotId, revealSourceSpotId: 0, revealDuration: 0f, onRevealComplete: null);
        }

        /// <summary>
        /// 创建或复用连接线，并从 <paramref name="revealSourceSpotId"/> 向目标延长。
        /// </summary>
        public static bool TryShowCableLinkWithReveal(
            int sourceSpotId,
            int linkedSpotId,
            float revealDuration,
            Action onRevealComplete)
        {
            return TryRefreshCableLink(sourceSpotId, linkedSpotId, sourceSpotId, revealDuration, onRevealComplete);
        }

        public static bool TryGetRegisteredTower(int spotId, out CableTransferTowerMiniGameEntity tower)
        {
            if (spotId > 0 && s_TowersBySpotId.TryGetValue(spotId, out tower) && tower != null && tower.Available)
            {
                return true;
            }

            tower = null;
            return false;
        }

        public static bool TryGetCableLinkEndpoints(int spotIdA, int spotIdB, out Vector3 start, out Vector3 end)
        {
            start = default;
            end = default;

            if (spotIdA <= 0 || spotIdB <= 0)
            {
                return false;
            }

            return TryResolveTeleportWorldPose(spotIdA, out start, out _)
                && TryResolveTeleportWorldPose(spotIdB, out end, out _);
        }

        /// <summary>
        /// 出发塔已组装且已配置有效目标 SpotId 时，可显示连接线并传送。
        /// 不要求目标塔组装、回指或实体已加载（目标位姿可从 Manifest 解析）。
        /// </summary>
        public static bool IsTeleportLinkReady(int sourceSpotId, int linkedSpotId)
        {
            if (sourceSpotId <= 0 || linkedSpotId <= 0 || sourceSpotId == linkedSpotId)
            {
                return false;
            }

            return CableTransferTowerPersistenceUtility.IsFullyAssembled(sourceSpotId);
        }

        public static bool TryResolveTeleportWorldPose(int linkedSpotId, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;

            if (linkedSpotId <= 0)
            {
                return false;
            }

            if (s_TowersBySpotId.TryGetValue(linkedSpotId, out CableTransferTowerMiniGameEntity tower)
                && tower != null
                && tower.Available)
            {
                tower.GetTeleportWorldPose(out position, out rotation);
                return true;
            }

            if (s_SpotManifest != null && s_SpotManifest.TryGetEntry(linkedSpotId, out MiniGameSpotManifestEntry entry))
            {
                position = entry.Position;
                rotation = entry.Rotation;
                return true;
            }

            return false;
        }

        private static bool TryRefreshCableLink(
            int spotId,
            int linkedSpotId,
            int revealSourceSpotId,
            float revealDuration,
            Action onRevealComplete)
        {
            CableLinkKey key = CableLinkKey.Create(spotId, linkedSpotId);
            if (!IsTeleportLinkReady(spotId, linkedSpotId))
            {
                TryHideCableLink(key);
                onRevealComplete?.Invoke();
                return false;
            }

            if (s_CableEffectEntityIds.TryGetValue(key, out int existingEntityId)
                && existingEntityId != 0
                && GameEntry.Entity != null
                && GameEntry.Entity.HasEntity(existingEntityId))
            {
                if (revealDuration > 0f
                    && GameEntry.Entity.GetGameEntity(existingEntityId) is CableTransferTowerCableEffectEntity existingEffect)
                {
                    existingEffect.SetRevealCompleteCallback(onRevealComplete);
                    return true;
                }

                onRevealComplete?.Invoke();
                return true;
            }

            if (!TryGetCableLinkEndpoints(spotId, linkedSpotId, out _, out _))
            {
                onRevealComplete?.Invoke();
                return false;
            }

            if (GameEntry.Entity == null)
            {
                onRevealComplete?.Invoke();
                return false;
            }

            int entityId = GameEntry.Entity.ShowCableTransferLinkEffect(
                key.SpotIdA,
                key.SpotIdB,
                revealSourceSpotId,
                revealDuration);
            if (entityId == 0)
            {
                onRevealComplete?.Invoke();
                return false;
            }

            s_CableEffectEntityIds[key] = entityId;
            if (revealDuration > 0f)
            {
                // 实体异步 Show，下一帧再挂回调；若已同步可用则立即挂上。
                if (GameEntry.Entity.HasEntity(entityId)
                    && GameEntry.Entity.GetGameEntity(entityId) is CableTransferTowerCableEffectEntity effect)
                {
                    effect.SetRevealCompleteCallback(onRevealComplete);
                }
                else
                {
                    BindRevealCallbackWhenReady(entityId, onRevealComplete);
                }
            }
            else
            {
                onRevealComplete?.Invoke();
            }

            return true;
        }

        private static void BindRevealCallbackWhenReady(int entityId, Action onRevealComplete)
        {
            if (onRevealComplete == null)
            {
                return;
            }

            if (GameEntry.Event == null)
            {
                onRevealComplete.Invoke();
                return;
            }

            void Unsubscribe()
            {
                GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
                GameEntry.Event.Unsubscribe(ShowEntityFailureEventArgs.EventId, OnShowEntityFailure);
            }

            void OnShowEntitySuccess(object sender, GameFramework.Event.GameEventArgs e)
            {
                var ne = e as ShowEntitySuccessEventArgs;
                if (ne == null || ne.Entity == null || ne.Entity.Id != entityId)
                {
                    return;
                }

                Unsubscribe();
                if (GameEntry.Entity.GetGameEntity(entityId) is CableTransferTowerCableEffectEntity effect)
                {
                    effect.SetRevealCompleteCallback(onRevealComplete);
                }
                else
                {
                    onRevealComplete.Invoke();
                }
            }

            void OnShowEntityFailure(object sender, GameFramework.Event.GameEventArgs e)
            {
                var ne = e as ShowEntityFailureEventArgs;
                if (ne == null || ne.EntityId != entityId)
                {
                    return;
                }

                Unsubscribe();
                onRevealComplete.Invoke();
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            GameEntry.Event.Subscribe(ShowEntityFailureEventArgs.EventId, OnShowEntityFailure);
        }

        private static void TryHideCableLink(CableLinkKey key)
        {
            if (!s_CableEffectEntityIds.TryGetValue(key, out int entityId))
            {
                return;
            }

            s_CableEffectEntityIds.Remove(key);
            if (entityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(entityId))
            {
                GameEntry.Entity.HideEntity(entityId);
            }
        }

        private static void HideAllCableEffects()
        {
            if (s_CableEffectEntityIds.Count == 0)
            {
                return;
            }

            foreach (int entityId in s_CableEffectEntityIds.Values)
            {
                if (entityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(entityId))
                {
                    GameEntry.Entity.HideEntity(entityId);
                }
            }

            s_CableEffectEntityIds.Clear();
        }
    }
}
