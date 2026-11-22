using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{


    #region 商店展示节点
    public class ShopDisplayModel : Entity
    {
        /// <summary>与 <c>ShopDisplayModel.prefab</c> 中展示用子物体名称一致。</summary>
        private const string ModelRootChildName = "ModleRoot";

        /// <summary>与 <c>ShopDisplayModel.prefab</c> 中 <c>ModleRoot</c> 下子节点名称一致。</summary>
        private const string CharacterRootChildName = "CharacterRoot";

        private const string BikeRootChildName = "BikeRoot";

        private const int MaxAccessoryReadyWaitFrames = 120;

        private Transform m_ModelRoot;

        private int m_DisplayCyclistEntityId;

        private int m_DisplayBikeEntityId;
        private readonly List<int> m_DisplayAccessoryEntityIds = new List<int>();
        private readonly List<int> m_RetiringAccessoryEntityIds = new List<int>();
        private Coroutine m_SpawnDisplayAccessoriesCoroutine;
        private int m_CurrentCyclistTableId;
        private int m_CurrentBikeTableId;

        /// <summary>新生成的展示角色需等饰品挂载完成后再显示。</summary>
        private bool m_AwaitingDisplayCyclistReveal;

        /// <summary>非 null 时右侧饰品展示使用该列表，否则读持久化已装备饰品。</summary>
        private List<int> m_AccessoryPreviewTableIdsOverride;

        /// <summary>在展示区域水平拖动时，绕世界 Y 轴旋转展示根节点。</summary>
        public void AddDisplayYawDegrees(float deltaDegrees)
        {
            if (m_ModelRoot == null)
            {
                return;
            }

            m_ModelRoot.Rotate(0f, deltaDegrees, 0f, Space.World);
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_ModelRoot = transform.Find(ModelRootChildName);
            if (m_ModelRoot == null)
            {
                Log.Warning("ShopDisplayModel: child '{0}' not found.", ModelRootChildName);
                return;
            }

            CachedTransform.SetPositionAndRotation(new Vector3(0,1000,0), Quaternion.identity);

            PlayerLoadoutExtension.EnsureDefaults();
            m_CurrentCyclistTableId = 0;
            m_CurrentBikeTableId = 0;
            SetPreviewCyclistAndBikeTableIds(PlayerLoadoutExtension.GetEquippedCyclistId(), PlayerLoadoutExtension.GetEquippedBikeId());
        }

        /// <summary>
        /// 按车手/车辆配置表 Id 刷新 <c>ModleRoot</c> 下车手与车辆展示；未指明的槽位由调用方传入当前装备 Id 以保持组合预览。
        /// </summary>
        public void SetPreviewCyclistAndBikeTableIds(int cyclistTableId, int bikeTableId, IList<int> accessoryPreviewTableIds = null)
        {
            if (m_ModelRoot == null)
            {
                m_ModelRoot = transform.Find(ModelRootChildName);
            }

            if (m_ModelRoot == null)
            {
                Log.Warning("ShopDisplayModel: child '{0}' not found, cannot refresh preview.", ModelRootChildName);
                return;
            }

            if (accessoryPreviewTableIds == null || accessoryPreviewTableIds.Count == 0)
            {
                m_AccessoryPreviewTableIdsOverride = null;
            }
            else
            {
                if (m_AccessoryPreviewTableIdsOverride == null)
                {
                    m_AccessoryPreviewTableIdsOverride = new List<int>(accessoryPreviewTableIds);
                }
                else
                {
                    m_AccessoryPreviewTableIdsOverride.Clear();
                    for (int i = 0; i < accessoryPreviewTableIds.Count; i++)
                    {
                        m_AccessoryPreviewTableIdsOverride.Add(accessoryPreviewTableIds[i]);
                    }
                }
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

        private DRCyclist ResolveCyclistRow(ref int cyclistTableId)
        {
            DRCyclist drCyclist = GameEntry.DataTable.GetDataRow<DRCyclist>(cyclistTableId);
            if (drCyclist == null)
            {
                drCyclist = GameEntry.DataTable.GetDataRow<DRCyclist>(1);
                cyclistTableId = 1;
            }

            return drCyclist;
        }

        private DRBike ResolveBikeRow(ref int bikeTableId)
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
                Log.Warning("ShopDisplayModel: '{0}/{1}' not found.", ModelRootChildName, CharacterRootChildName);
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
                Log.Warning("ShopDisplayModel: '{0}/{1}' not found.", ModelRootChildName, BikeRootChildName);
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

            // 先保留旧饰品可见，待新饰品创建并挂载后再隐藏，避免出现裸模空档。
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
                m_AccessoryPreviewTableIdsOverride,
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

        protected override void OnHide(bool isShutdown, object userData)
        {
            HideAttachedDisplayModels();
            m_ModelRoot = null;
            base.OnHide(isShutdown, userData);
        }
    }

    [Serializable]
    public class ShopDisplayModelData : EntityData
    {
        public ShopDisplayModelData(int entityId, int typeId) : base(entityId, typeId)
        {
        }
    }

    #endregion

    #region 展示模型节点
    /// <summary>
    /// 商店等 UI 场景下复用与关卡相同的角色/车辆资源，仅保留动画用于展示；创建时使用与车手/车辆相同的 Bicycle 实体组，附着到展示根节点后供旋转；关闭 UI 时随 <see cref="ShopDisplayModel"/> 隐藏并回收到组内供关卡复用。
    /// </summary>
    public class DisplayModel : Entity
    {
        private List<(Behaviour behaviour, bool wasEnabled)> m_DisplayBehaviourStates;

        private List<(Rigidbody rigidbody, bool wasKinematic, bool useGravity, bool detectCollisions)> m_DisplayRigidbodyStates;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            DisplayModelData data = userData as DisplayModelData;
            if (data == null)
            {
                Log.Error("DisplayModelData is invalid.");
                return;
            }

            ApplyDisplayOnlyMode();
            Entity owner = GameEntry.Entity.GetGameEntity(data.OwnerShopDisplayEntityId);
            if (owner == null)
            {
                Log.Error("DisplayModel: owner entity {0} not found.", data.OwnerShopDisplayEntityId.ToString());
                return;
            }

            GameEntry.Entity.AttachEntity(this, owner, data.AttachParentPath);

            if (data.StartInvisible)
            {
                Visible = false;
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            RestoreBehavioursForPoolReuse();
            base.OnHide(isShutdown, userData);
        }

        protected override void OnAttachTo(EntityLogic parentEntity, Transform parentTransform, object userData)
        {
            base.OnAttachTo(parentEntity, parentTransform, userData);
            CachedTransform.localPosition = Vector3.zero;
            CachedTransform.localRotation = Quaternion.identity;
            CachedTransform.localScale = Vector3.one;
        }

        private void ApplyDisplayOnlyMode()
        {
            m_DisplayBehaviourStates = new List<(Behaviour, bool)>();
            Behaviour[] behaviours = gameObject.GetComponentsInChildren<Behaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour b = behaviours[i];
                if (b == null)
                {
                    continue;
                }

                if (b is Animator || b is Animation)
                {
                    continue;
                }

                if (b is DisplayModel)
                {
                    continue;
                }

                // 展示模式仍需执行复制/合并（如轮辐特殊复制），合并完成后组件会自行销毁。
                if (b is RuntimeMeshCombine)
                {
                    continue;
                }

                if (b is UnityGameFramework.Runtime.Entity)
                {
                    continue;
                }

                m_DisplayBehaviourStates.Add((b, b.enabled));
                b.enabled = false;
            }

            // Rigidbody 继承自 Component 而非 Behaviour，不会被上面的循环处理；不关物理时展示挂点下会持续受重力下落。
            m_DisplayRigidbodyStates = new List<(Rigidbody, bool, bool, bool)>();
            Rigidbody[] rigidbodies = gameObject.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (rb == null)
                {
                    continue;
                }

                m_DisplayRigidbodyStates.Add((rb, rb.isKinematic, rb.useGravity, rb.detectCollisions));
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = false;
            }
        }

        private void RestoreBehavioursForPoolReuse()
        {
            if (m_DisplayBehaviourStates != null)
            {
                for (int i = 0; i < m_DisplayBehaviourStates.Count; i++)
                {
                    (Behaviour behaviour, bool wasEnabled) = m_DisplayBehaviourStates[i];
                    if (behaviour != null)
                    {
                        behaviour.enabled = wasEnabled;
                    }
                }

                m_DisplayBehaviourStates = null;
            }

            if (m_DisplayRigidbodyStates != null)
            {
                for (int i = 0; i < m_DisplayRigidbodyStates.Count; i++)
                {
                    (Rigidbody rigidbody, bool wasKinematic, bool useGravity, bool detectCollisions) = m_DisplayRigidbodyStates[i];
                    if (rigidbody != null)
                    {
                        rigidbody.isKinematic = wasKinematic;
                        rigidbody.useGravity = useGravity;
                        rigidbody.detectCollisions = detectCollisions;
                    }
                }

                m_DisplayRigidbodyStates = null;
            }
        }
    }

    [Serializable]
    public class DisplayModelData : EntityData
    {
        /// <summary>附着到的 <see cref="ShopDisplayModel"/> 实体 Id。</summary>
        public int OwnerShopDisplayEntityId;

        /// <summary>相对拥有者根节点的子路径（如 ModleRoot/CharacterRoot）。</summary>
        public string AttachParentPath;

        /// <summary>创建后先隐藏，待商店展示侧确认饰品挂载完成后再显示（用于角色）。</summary>
        public bool StartInvisible;

        public DisplayModelData(int entityId, int typeId) : base(entityId, typeId)
        {
        }
    }

    #endregion



}
