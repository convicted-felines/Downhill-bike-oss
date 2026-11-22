using System;
using System.Collections;
using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 主菜单展示节点：按预制体默认姿态放置，加载配置地形，并将当前装备角色/车辆附着到 CharacterRoot / BikeRoot。
    /// </summary>
    public class MenuDisplayModel : Entity
    {
        private const string ModelRootChildName = "ModleRoot";
        private const string CharacterRootChildName = "CharacterRoot";
        private const string BikeRootChildName = "BikeRoot";
        private const int MaxAccessoryReadyWaitFrames = 120;

        private Transform m_ModelRoot;
        private MenuDisplayModelConfig m_Config;

        private Vector3 m_PrefabWorldPosition;
        private Quaternion m_PrefabWorldRotation;
        private bool m_HasPrefabPose;

        private int m_DisplayCyclistEntityId;
        private int m_DisplayBikeEntityId;
        private readonly List<int> m_DisplayAccessoryEntityIds = new List<int>();
        private readonly List<int> m_RetiringAccessoryEntityIds = new List<int>();
        private Coroutine m_SpawnDisplayAccessoriesCoroutine;
        private int m_CurrentCyclistTableId;
        private int m_CurrentBikeTableId;
        private bool m_AwaitingDisplayCyclistReveal;

        private int m_TerrainEntityId;
        private bool m_WaitingTerrain;
        private bool m_SubscribedTerrainEvents;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            if (!m_HasPrefabPose)
            {
                m_PrefabWorldPosition = CachedTransform.position;
                m_PrefabWorldRotation = CachedTransform.rotation;
                m_HasPrefabPose = true;
            }
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            // Entity.OnShow 会按 EntityData 归零；菜单展示使用预制体默认世界坐标。
            CachedTransform.SetPositionAndRotation(m_PrefabWorldPosition, m_PrefabWorldRotation);

            m_Config = GetComponent<MenuDisplayModelConfig>();
            m_ModelRoot = transform.Find(ModelRootChildName);
            if (m_ModelRoot == null)
            {
                Log.Warning("MenuDisplayModel: child '{0}' not found.", ModelRootChildName);
                return;
            }

            PlayerLoadoutExtension.EnsureDefaults();
            PlayerLoadoutExtension.LoadoutChanged += OnPlayerLoadoutChanged;
            m_CurrentCyclistTableId = 0;
            m_CurrentBikeTableId = 0;

            TryBeginTerrainLoad();
            SetPreviewCyclistAndBikeTableIds(
                PlayerLoadoutExtension.GetEquippedCyclistId(),
                PlayerLoadoutExtension.GetEquippedBikeId());
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            PlayerLoadoutExtension.LoadoutChanged -= OnPlayerLoadoutChanged;
            HideAttachedDisplayModels();
            HideTerrainEntity(isShutdown);
            m_ModelRoot = null;
            m_Config = null;
            base.OnHide(isShutdown, userData);
        }

        private void OnPlayerLoadoutChanged()
        {
            SetPreviewCyclistAndBikeTableIds(
                PlayerLoadoutExtension.GetEquippedCyclistId(),
                PlayerLoadoutExtension.GetEquippedBikeId());
        }

        /// <summary>
        /// 按车手/车辆配置表 Id 刷新展示；菜单默认使用当前装备。
        /// </summary>
        public void SetPreviewCyclistAndBikeTableIds(int cyclistTableId, int bikeTableId)
        {
            if (m_ModelRoot == null)
            {
                m_ModelRoot = transform.Find(ModelRootChildName);
            }

            if (m_ModelRoot == null)
            {
                Log.Warning("MenuDisplayModel: child '{0}' not found, cannot refresh preview.", ModelRootChildName);
                return;
            }

            DRCyclist drCyclist = ResolveCyclistRow(ref cyclistTableId);
            DRBike drBike = ResolveBikeRow(ref bikeTableId);
            if (drCyclist == null || drBike == null)
            {
                return;
            }

            bool cyclistChanged = cyclistTableId != m_CurrentCyclistTableId;
            bool bikeChanged = bikeTableId != m_CurrentBikeTableId;

            if (m_DisplayCyclistEntityId != 0 && (GameEntry.Entity == null || !GameEntry.Entity.HasEntity(m_DisplayCyclistEntityId)))
            {
                cyclistChanged = true;
            }

            if (m_DisplayBikeEntityId != 0 && (GameEntry.Entity == null || !GameEntry.Entity.HasEntity(m_DisplayBikeEntityId)))
            {
                bikeChanged = true;
            }

            if (m_DisplayCyclistEntityId == 0)
            {
                cyclistChanged = true;
            }

            if (m_DisplayBikeEntityId == 0)
            {
                bikeChanged = true;
            }

            if (cyclistChanged)
            {
                HideDisplayCyclist();
                SpawnDisplayCyclist(cyclistTableId, drCyclist);
            }

            if (bikeChanged)
            {
                HideDisplayBike();
                SpawnDisplayBike(bikeTableId, drBike);
            }

            if (cyclistChanged || (!cyclistChanged && !bikeChanged))
            {
                ScheduleRefreshDisplayAccessories();
            }
        }

        private void TryBeginTerrainLoad()
        {
            if (m_Config == null)
            {
                Log.Warning("MenuDisplayModel: 预制体上未找到 {0}，跳过地形创建。", nameof(MenuDisplayModelConfig));
                return;
            }

            int terrainId = m_Config.TerrainId;
            if (terrainId < 0)
            {
                return;
            }

            TerrainChunkManifest manifest = m_Config.TerrainManifest;
            if (manifest == null)
            {
                Log.Error("MenuDisplayModel: TerrainId={0} 但未指定 TerrainManifest。", terrainId);
                return;
            }

            if (!manifest.TryGetEntryAt(terrainId, out TerrainChunkManifestEntry entry))
            {
                Log.Error(
                    "MenuDisplayModel: TerrainId={0} 在 TerrainChunkManifest 中无效（Entries.Count={1}）。",
                    terrainId,
                    manifest.Entries.Count);
                return;
            }

            string entityAssetPath = entry.EntityAssetPath;
            int entityId = TerrainChunkUtility.GetStableEntityId(entry.Coord);
            if (GameEntry.Entity != null &&
                (GameEntry.Entity.HasEntity(entityId) || GameEntry.Entity.HasEntity(entityAssetPath)))
            {
                m_TerrainEntityId = entityId;
                return;
            }

            m_TerrainEntityId = entityId;
            m_WaitingTerrain = true;
            BeginTerrainTracking();

            TerrainChunkEntityData data = new TerrainChunkEntityData(entityId)
            {
                ChunkCoord = entry.Coord,
                PrefabAssetName = entry.PrefabAssetName,
                Position = TerrainChunkUtility.ChunkToWorldOrigin(entry.Coord),
                Rotation = Quaternion.identity,
            };

            GameEntry.Entity.ShowTerrainChunkEntity(data, entityAssetPath);
        }

        private void BeginTerrainTracking()
        {
            if (m_SubscribedTerrainEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnTerrainShowSuccess);
            GameEntry.Event.Subscribe(ShowEntityFailureEventArgs.EventId, OnTerrainShowFailure);
            m_SubscribedTerrainEvents = true;
        }

        private void EndTerrainTracking()
        {
            if (!m_SubscribedTerrainEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnTerrainShowSuccess);
            GameEntry.Event.Unsubscribe(ShowEntityFailureEventArgs.EventId, OnTerrainShowFailure);
            m_SubscribedTerrainEvents = false;
        }

        private void OnTerrainShowSuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null || !m_WaitingTerrain || ne.Entity.Id != m_TerrainEntityId)
            {
                return;
            }

            m_WaitingTerrain = false;
            EndTerrainTracking();
        }

        private void OnTerrainShowFailure(object sender, GameEventArgs e)
        {
            ShowEntityFailureEventArgs ne = e as ShowEntityFailureEventArgs;
            if (ne == null || !m_WaitingTerrain || ne.EntityId != m_TerrainEntityId)
            {
                return;
            }

            m_WaitingTerrain = false;
            EndTerrainTracking();
            m_TerrainEntityId = 0;
            Log.Error("MenuDisplayModel: 地形实体加载失败：{0}", ne.ErrorMessage);
        }

        private void HideTerrainEntity(bool isShutdown)
        {
            EndTerrainTracking();
            m_WaitingTerrain = false;
            if (m_TerrainEntityId == 0 || GameEntry.Entity == null)
            {
                m_TerrainEntityId = 0;
                return;
            }

            if (!isShutdown && GameEntry.Entity.HasEntity(m_TerrainEntityId))
            {
                GameEntry.Entity.HideEntity(m_TerrainEntityId);
            }

            m_TerrainEntityId = 0;
        }

        private void HideAttachedDisplayModels()
        {
            StopSpawnDisplayAccessoriesCoroutine();
            HideAccessoryEntityIds(m_RetiringAccessoryEntityIds);
            m_RetiringAccessoryEntityIds.Clear();
            HideDisplayAccessories();
            HideDisplayCyclist();
            HideDisplayBike();
            m_AwaitingDisplayCyclistReveal = false;
            m_CurrentCyclistTableId = 0;
            m_CurrentBikeTableId = 0;
        }

        private void HideDisplayCyclist()
        {
            if (m_DisplayCyclistEntityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(m_DisplayCyclistEntityId))
            {
                GameEntry.Entity.HideEntity(m_DisplayCyclistEntityId);
            }

            m_DisplayCyclistEntityId = 0;
            m_AwaitingDisplayCyclistReveal = false;
        }

        private void HideDisplayBike()
        {
            if (m_DisplayBikeEntityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(m_DisplayBikeEntityId))
            {
                GameEntry.Entity.HideEntity(m_DisplayBikeEntityId);
            }

            m_DisplayBikeEntityId = 0;
        }

        private void HideDisplayAccessories()
        {
            HideAccessoryEntityIds(m_DisplayAccessoryEntityIds);
            m_DisplayAccessoryEntityIds.Clear();
        }

        private static void HideAccessoryEntityIds(List<int> entityIds)
        {
            if (entityIds == null || GameEntry.Entity == null)
            {
                return;
            }

            for (int i = 0; i < entityIds.Count; i++)
            {
                int accessoryEntityId = entityIds[i];
                if (accessoryEntityId == 0)
                {
                    continue;
                }

                if (GameEntry.Entity.HasEntity(accessoryEntityId))
                {
                    GameEntry.Entity.HideEntity(accessoryEntityId);
                }
            }
        }

        private void StopSpawnDisplayAccessoriesCoroutine()
        {
            if (m_SpawnDisplayAccessoriesCoroutine != null)
            {
                StopCoroutine(m_SpawnDisplayAccessoriesCoroutine);
                m_SpawnDisplayAccessoriesCoroutine = null;
            }
        }

        private static DRCyclist ResolveCyclistRow(ref int cyclistTableId)
        {
            DRCyclist drCyclist = GameEntry.DataTable.GetDataRow<DRCyclist>(cyclistTableId);
            if (drCyclist == null)
            {
                drCyclist = GameEntry.DataTable.GetDataRow<DRCyclist>(1);
                cyclistTableId = 1;
            }

            return drCyclist;
        }

        private static DRBike ResolveBikeRow(ref int bikeTableId)
        {
            DRBike drBike = GameEntry.DataTable.GetDataRow<DRBike>(bikeTableId);
            if (drBike == null)
            {
                drBike = GameEntry.DataTable.GetDataRow<DRBike>(1);
                bikeTableId = 1;
            }

            return drBike;
        }

        private void SpawnDisplayCyclist(int cyclistTableId, DRCyclist drCyclist)
        {
            if (drCyclist == null)
            {
                return;
            }

            if (m_ModelRoot.Find(CharacterRootChildName) == null)
            {
                Log.Warning("MenuDisplayModel: '{0}/{1}' not found.", ModelRootChildName, CharacterRootChildName);
            }

            string characterAttachPath = string.Concat(ModelRootChildName, "/", CharacterRootChildName);
            m_DisplayCyclistEntityId = CommonUtility.PermanentId;
            m_AwaitingDisplayCyclistReveal = true;
            DisplayModelData cyclistDisplayData = new DisplayModelData(m_DisplayCyclistEntityId, cyclistTableId)
            {
                AssetName = drCyclist.AssetName,
                OwnerShopDisplayEntityId = Id,
                AttachParentPath = characterAttachPath,
                StartInvisible = true,
                Position = Vector3.zero,
                Rotation = Quaternion.identity,
            };
            GameEntry.Entity.ShowDisplayModelCyclist(cyclistDisplayData);
            m_CurrentCyclistTableId = cyclistTableId;
        }

        private void SpawnDisplayBike(int bikeTableId, DRBike drBike)
        {
            if (drBike == null)
            {
                return;
            }

            if (m_ModelRoot.Find(BikeRootChildName) == null)
            {
                Log.Warning("MenuDisplayModel: '{0}/{1}' not found.", ModelRootChildName, BikeRootChildName);
            }

            string bikeAttachPath = string.Concat(ModelRootChildName, "/", BikeRootChildName);
            m_DisplayBikeEntityId = CommonUtility.PermanentId;
            DisplayModelData bikeDisplayData = new DisplayModelData(m_DisplayBikeEntityId, bikeTableId)
            {
                AssetName = drBike.AssetName,
                OwnerShopDisplayEntityId = Id,
                AttachParentPath = bikeAttachPath,
                Position = Vector3.zero,
                Rotation = Quaternion.identity,
            };
            GameEntry.Entity.ShowDisplayModelBike(bikeDisplayData);
            m_CurrentBikeTableId = bikeTableId;
        }

        private void ScheduleRefreshDisplayAccessories()
        {
            StopSpawnDisplayAccessoriesCoroutine();
            m_SpawnDisplayAccessoriesCoroutine = StartCoroutine(CoSpawnDisplayAccessoriesWhenReady());
        }

        private IEnumerator CoSpawnDisplayAccessoriesWhenReady()
        {
            Entity displayCyclist = null;
            for (int i = 0; i < MaxAccessoryReadyWaitFrames; i++)
            {
                if (GameEntry.Entity == null || m_DisplayCyclistEntityId == 0)
                {
                    m_SpawnDisplayAccessoriesCoroutine = null;
                    yield break;
                }

                if (GameEntry.Entity.HasEntity(m_DisplayCyclistEntityId))
                {
                    displayCyclist = GameEntry.Entity.GetGameEntity(m_DisplayCyclistEntityId);
                    break;
                }

                yield return null;
            }

            if (displayCyclist == null)
            {
                m_SpawnDisplayAccessoriesCoroutine = null;
                yield break;
            }

            if (m_AwaitingDisplayCyclistReveal)
            {
                displayCyclist.Visible = false;
            }

            for (int i = 0; i < m_DisplayAccessoryEntityIds.Count; i++)
            {
                int oldId = m_DisplayAccessoryEntityIds[i];
                if (oldId != 0)
                {
                    m_RetiringAccessoryEntityIds.Add(oldId);
                }
            }

            m_DisplayAccessoryEntityIds.Clear();
            GameEntry.Entity.ShowEquippedAccessoriesForOwnerEntity(
                m_DisplayCyclistEntityId,
                m_DisplayAccessoryEntityIds,
                null,
                m_CurrentCyclistTableId);

            for (int i = 0; i < MaxAccessoryReadyWaitFrames; i++)
            {
                if (AreDisplayAccessoriesReady(m_DisplayAccessoryEntityIds))
                {
                    break;
                }

                yield return null;
            }

            HideAccessoryEntityIds(m_RetiringAccessoryEntityIds);
            m_RetiringAccessoryEntityIds.Clear();

            if (m_AwaitingDisplayCyclistReveal
                && GameEntry.Entity != null
                && GameEntry.Entity.HasEntity(m_DisplayCyclistEntityId))
            {
                Entity revealCyclist = GameEntry.Entity.GetGameEntity(m_DisplayCyclistEntityId);
                if (revealCyclist != null)
                {
                    revealCyclist.Visible = true;
                }

                m_AwaitingDisplayCyclistReveal = false;
            }

            m_SpawnDisplayAccessoriesCoroutine = null;
        }

        private static bool AreDisplayAccessoriesReady(List<int> accessoryEntityIds)
        {
            if (accessoryEntityIds == null || accessoryEntityIds.Count == 0)
            {
                return true;
            }

            if (GameEntry.Entity == null)
            {
                return false;
            }

            for (int i = 0; i < accessoryEntityIds.Count; i++)
            {
                int accessoryEntityId = accessoryEntityIds[i];
                if (accessoryEntityId == 0)
                {
                    continue;
                }

                if (!GameEntry.Entity.HasEntity(accessoryEntityId))
                {
                    return false;
                }
            }

            return true;
        }
    }

    [Serializable]
    public class MenuDisplayModelData : EntityData
    {
        public MenuDisplayModelData(int entityId, int typeId) : base(entityId, typeId)
        {
        }
    }
}
