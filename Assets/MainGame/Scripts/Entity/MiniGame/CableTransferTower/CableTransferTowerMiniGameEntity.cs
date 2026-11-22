using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 传送线缆塔：初始为空，根据持久化数据在对应槽位创建并组装部件实体。
    /// 本塔组装完成且配置了 LinkedSpotId 后显示连接线，并可确认传送到目标塔位置（单向指向，目标无需回指或组装）。
    /// 对应 <see cref="MiniGameLogicIds.CableTransferTower"/>。
    /// </summary>
    public sealed class CableTransferTowerMiniGameEntity : MiniGameEntityBase, IMiniGameStartPromptHost
    {
        private CableTransferTowerMiniGamePrefabConfig m_PrefabConfig;
        private CableTransferTowerTriggerRelay m_TriggerRelay;
        private readonly Dictionary<CableTransferTowerPartSlot, int> m_MountedPartEntityIds = new Dictionary<CableTransferTowerPartSlot, int>();
        private readonly Dictionary<int, CableTransferTowerPartSlot> m_PendingMountedParts = new Dictionary<int, CableTransferTowerPartSlot>();
        private CyclistEntity m_PendingTeleportCyclist;
        private bool m_TeleportInProgress;
        private bool m_SuppressTeleportPromptUntilExit;
        private bool m_MainPlayerInTrigger;

        /// <summary>离开传送提示相对角色实体根节点的局部偏移（自行微调）。</summary>
        private static readonly Vector3 LeaveTransferTipLocalOffset = new Vector3(0.5f, 1.5f, 0f);

        private int m_LeaveTransferTipEntityId;
        private bool m_HasLeaveTransferTip;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            m_PrefabConfig = GetComponent<CableTransferTowerMiniGamePrefabConfig>();
            if (m_PrefabConfig == null)
            {
                Log.Error("{0}: missing {1}.", nameof(CableTransferTowerMiniGameEntity), nameof(CableTransferTowerMiniGamePrefabConfig));
                return;
            }

            if (!m_PrefabConfig.TryResolveMissingReferences())
            {
                Log.Error("{0}: failed to resolve trigger or part slot roots.", nameof(CableTransferTowerMiniGameEntity));
            }
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            if (m_PrefabConfig == null || MiniGameData == null)
            {
                return;
            }

            m_TeleportInProgress = false;
            m_PendingTeleportCyclist = null;
            m_SuppressTeleportPromptUntilExit = false;
            m_MainPlayerInTrigger = false;
            TryHideLeaveTransferTip();
            BindTriggerRelay();
            CableTransferTowerLinkUtility.Register(this);
            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            RestoreAssembledPartsFromPersistence();
            CableTransferTowerLinkUtility.TryRefreshCableLinkForTower(this);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (!m_TeleportInProgress || !CableTransferTowerTeleportUtility.IsTeleporting)
            {
                return;
            }

            if (IsTeleportInterruptPressed())
            {
                CableTransferTowerTeleportUtility.StopMotion();
                FinishTeleportSession();
            }
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            CableTransferTowerShowcaseUtility.StopIfTower(this);
            MiniGameStartPromptUtility.TryCloseForHost(this);
            if (m_TeleportInProgress)
            {
                CableTransferTowerTeleportUtility.StopMotion();
                FinishTeleportSession();
            }

            TryHideLeaveTransferTip();
            HideMountedParts();
            CableTransferTowerLinkUtility.Unregister(this);
            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnShowEntitySuccess);
            UnbindTriggerRelay();
            m_MountedPartEntityIds.Clear();
            m_PendingMountedParts.Clear();
            m_PendingTeleportCyclist = null;
            m_TeleportInProgress = false;
            m_SuppressTeleportPromptUntilExit = false;
            m_MainPlayerInTrigger = false;
            base.OnHide(isShutdown, userData);
        }

        public void GetTeleportWorldPose(out Vector3 position, out Quaternion rotation)
        {
            Transform teleportRoot = m_PrefabConfig != null ? m_PrefabConfig.TeleportRoot : CachedTransform;
            position = teleportRoot.position;
            rotation = teleportRoot.rotation;
        }

        public Vector3 CyclistRootOffsetFromTeleport =>
            m_PrefabConfig != null ? m_PrefabConfig.CyclistRootOffsetFromTeleport : Vector3.zero;

        public int LinkedSpotId => MiniGameData != null ? MiniGameData.LinkedSpotId : 0;

        /// <summary>
        /// 解析组装完成展示配置；未配置机位点或目标时返回 false。
        /// </summary>
        public bool TryGetAssemblyShowcaseConfig(out CableTransferTowerShowcaseUtility.AssemblyShowcaseConfig config)
        {
            config = default;
            if (MiniGameData == null
                || !MiniGameData.HasShowcaseCameraPoint
                || MiniGameData.SpotId <= 0
                || MiniGameData.LinkedSpotId <= 0)
            {
                return false;
            }

            float cameraMoveDuration = MiniGameData.ShowcaseCameraMoveDuration > 0f
                ? MiniGameData.ShowcaseCameraMoveDuration
                : MiniGameSpotCableTransferConfigUtility.DefaultShowcaseCameraMoveDuration;
            float revealDuration = MiniGameData.CableRevealDuration > 0f
                ? MiniGameData.CableRevealDuration
                : MiniGameSpotCableTransferConfigUtility.DefaultCableRevealDuration;

            config = new CableTransferTowerShowcaseUtility.AssemblyShowcaseConfig(
                MiniGameData.SpotId,
                MiniGameData.LinkedSpotId,
                MiniGameData.ShowcaseCameraPosition,
                MiniGameData.ShowcaseCameraRotation,
                cameraMoveDuration,
                revealDuration);
            return true;
        }

        public bool HasMountedPart(CableTransferTowerPartSlot slot)
        {
            return m_MountedPartEntityIds.TryGetValue(slot, out int entityId)
                && entityId != 0
                && GameEntry.Entity != null
                && GameEntry.Entity.HasEntity(entityId);
        }

        /// <summary>
        /// 将已拾取的掉落物安装到塔上，并写入持久化。
        /// </summary>
        public bool TryMountDropItem(DropItemMiniGameEntity dropItem)
        {
            if (dropItem == null || dropItem.MiniGameType == MiniGameEnum.Unknown || m_PrefabConfig == null)
            {
                return false;
            }

            if (dropItem.IsMountedOnTower || dropItem.IsTowerMountInProgress)
            {
                return false;
            }

            if (!CableTransferTowerPartUtility.TryGetSlot(dropItem.MiniGameType, out CableTransferTowerPartSlot slot))
            {
                return false;
            }

            if (HasMountedPart(slot))
            {
                return false;
            }

            Transform slotRoot = m_PrefabConfig.GetSlotRoot(slot);
            if (slotRoot == null)
            {
                return false;
            }

            return dropItem.TryBeginTowerMount(slotRoot, () => CompleteMountDropItem(dropItem, slot));
        }

        void IMiniGameStartPromptHost.OnStartPromptConfirmed()
        {
            if (m_TeleportInProgress || m_PendingTeleportCyclist == null || CableTransferTowerTeleportUtility.IsTeleporting)
            {
                return;
            }

            if (!TryResolveTeleportDestination(out Vector3 targetPosition, out Quaternion targetRotation))
            {
                Log.Warning("{0}: teleport destination for linked spot {1} is unavailable.", nameof(CableTransferTowerMiniGameEntity), LinkedSpotId);
                return;
            }

            GetTeleportWorldPose(out Vector3 sourcePosition, out Quaternion sourceRotation);

            CyclistEntity cyclist = m_PendingTeleportCyclist;
            m_TeleportInProgress = true;

            if (GameEntry.Control != null)
            {
                GameEntry.Control.BlockLocomotionInput = true;
            }

            CableTransferTowerTeleportUtility.BeginTeleport(
                cyclist,
                this,
                sourcePosition,
                sourceRotation,
                targetPosition,
                targetRotation,
                MiniGameData != null ? MiniGameData.CableTransferDuration : MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration,
                FinishTeleportSession);
            TryShowLeaveTransferTip(cyclist);
        }

        private void FinishTeleportSession()
        {
            if (!m_TeleportInProgress)
            {
                return;
            }

            TryHideLeaveTransferTip();
            CyclistEntity cyclist = m_PendingTeleportCyclist;
            m_TeleportInProgress = false;
            ResetTeleportTriggerState();
            RestoreCyclistAfterTeleport(cyclist);
        }

        private void RestoreCyclistAfterTeleport(CyclistEntity cyclist)
        {
            if (cyclist != null)
            {
                cyclist.SetCyclistWorldPose(
                    cyclist.CachedTransform.position,
                    cyclist.CachedTransform.rotation);
                cyclist.BeginCableTransferAirborneFall();
            }

            BikeController bike = GameEntry.BuiltinData != null
                ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController
                : null;

            if (bike != null && !CableTransferTowerTeleportUtility.IsBikeTransferInProgress)
            {
                CableTransferTowerTeleportUtility.SyncBikeToCurrentPose(bike);
            }

            if (GameEntry.Control != null)
            {
                GameEntry.Control.BlockLocomotionInput = false;

                if (cyclist != null && GameEntry.Control.bicycleCamera != null)
                {
                    GameEntry.Control.bicycleCamera.SetFollowCyclist(cyclist.CachedTransform, snapCameraState: false);
                }
            }
        }

        private static bool IsTeleportInterruptPressed()
        {
            return GameEntry.Control != null && GameEntry.Control.GetKeyDown(KeyCode.B);
        }

        private void TryShowLeaveTransferTip(CyclistEntity cyclist)
        {
            if (m_HasLeaveTransferTip || cyclist == null || GameEntry.Entity == null)
            {
                return;
            }

            if (GameEntry.UI == null || GameEntry.UI.WorldUIRoot == null)
            {
                Log.Warning("Cannot show leave-transfer tip: WorldUIRoot is not assigned.");
                return;
            }

            m_LeaveTransferTipEntityId = CommonUtility.TemporaryId;
            var data = new PickupTipEntityData(m_LeaveTransferTipEntityId)
            {
                Target = cyclist.CachedTransform,
                LocalOffset = LeaveTransferTipLocalOffset,
                TipTranslation = UITranslationEnum.离开传送提示,
            };

            GameEntry.Entity.ShowPickupTip(data);
            m_HasLeaveTransferTip = true;
        }

        private void TryHideLeaveTransferTip()
        {
            if (!m_HasLeaveTransferTip || GameEntry.Entity == null)
            {
                m_HasLeaveTransferTip = false;
                m_LeaveTransferTipEntityId = 0;
                return;
            }

            if (GameEntry.Entity.HasEntity(m_LeaveTransferTipEntityId))
            {
                GameEntry.Entity.HideEntity(m_LeaveTransferTipEntityId);
            }

            m_HasLeaveTransferTip = false;
            m_LeaveTransferTipEntityId = 0;
        }

        void IMiniGameStartPromptHost.OnStartPromptDismissed()
        {
            if (!m_TeleportInProgress)
            {
                m_SuppressTeleportPromptUntilExit = true;
            }
        }

        private void CompleteMountDropItem(DropItemMiniGameEntity dropItem, CableTransferTowerPartSlot slot)
        {
            if (dropItem == null || !Available || MiniGameData == null || HasMountedPart(slot))
            {
                return;
            }

            // Attach/TransferOwnershipToTower 会清零 SpotId，必须先记下零件来源放置点。
            int sourceSpotId = dropItem.SpotId;
            if (!TryAttachDropItemToSlot(dropItem, slot, skipPrepare: true))
            {
                return;
            }

            CableTransferTowerPersistenceUtility.SetPartInstalled(MiniGameData.SpotId, slot, true);

            if (sourceSpotId > 0)
            {
                CableTransferTowerPersistenceUtility.MarkDropItemSpotMountedOnTower(sourceSpotId, MiniGameData.SpotId, slot);
            }

            bool justFullyAssembled = CableTransferTowerPersistenceUtility.IsFullyAssembled(MiniGameData.SpotId);
            if (justFullyAssembled)
            {
                ProgressObserverBridge.NotifyCableTransferTowerFullyAssembled(MiniGameData.SpotId);
            }

            if (justFullyAssembled
                && CableTransferTowerShowcaseUtility.TryBegin(this, TryRefreshPromptAfterPartMounted))
            {
                return;
            }

            CableTransferTowerLinkUtility.TryRefreshCableLinkForTower(this);
            TryRefreshPromptAfterPartMounted();
        }

        /// <summary>
        /// 零件挂载完成后：若塔已可传送，关闭维修提示并弹出传送确认。
        /// </summary>
        private void TryRefreshPromptAfterPartMounted()
        {
            if (m_TeleportInProgress
                || CableTransferTowerTeleportUtility.IsTeleporting
                || CableTransferTowerShowcaseUtility.IsPlaying
                || !CanOfferTeleport())
            {
                return;
            }

            CyclistEntity cyclist = m_PendingTeleportCyclist ?? MiniGamePlayerUtility.GetMainCyclist();
            if (cyclist == null
                || cyclist.cyclistState == CyclistState.摔落
                || cyclist.cyclistState == CyclistState.起身)
            {
                return;
            }

            m_SuppressTeleportPromptUntilExit = false;
            MiniGameStartPromptUtility.TryCloseForHost(this);
            m_PendingTeleportCyclist = cyclist;
            MiniGameStartPromptUtility.TryOpen(
                this,
                MiniGameStartPromptUtility.BuildPromptMessage(MiniGameData, UITranslationEnum.传送确认),
                MiniGameData != null ? MiniGameData.StaminaCost : 0);
        }

        private bool TryAttachDropItemToSlot(DropItemMiniGameEntity dropItem, CableTransferTowerPartSlot slot, bool skipPrepare = false)
        {
            if (dropItem == null || m_PrefabConfig == null || GameEntry.Entity == null)
            {
                return false;
            }

            Transform slotRoot = m_PrefabConfig.GetSlotRoot(slot);
            if (slotRoot == null)
            {
                return false;
            }

            if (!skipPrepare && !dropItem.PrepareForTowerMount())
            {
                return false;
            }

            GameEntry.Entity.AttachEntity(dropItem.Id, Id, slotRoot.name);
            m_MountedPartEntityIds[slot] = dropItem.Id;
            dropItem.TransferOwnershipToTower();
            return true;
        }

        private void HideMountedParts()
        {
            if (GameEntry.Entity == null)
            {
                return;
            }

            foreach (KeyValuePair<CableTransferTowerPartSlot, int> pair in m_MountedPartEntityIds)
            {
                HidePartEntityIfExists(pair.Value);
            }

            foreach (KeyValuePair<int, CableTransferTowerPartSlot> pair in m_PendingMountedParts)
            {
                HidePartEntityIfExists(pair.Key);
            }
        }

        private static void HidePartEntityIfExists(int entityId)
        {
            if (entityId != 0 && GameEntry.Entity.HasEntity(entityId))
            {
                GameEntry.Entity.HideEntity(entityId);
            }
        }

        internal void HandleTowerTriggerEnter(Collider other)
        {
            TryMountCarriedDropItemFromCollider(other);

            if (!IsWalkCapsuleTriggerCollider(other))
            {
                return;
            }

            if (m_MainPlayerInTrigger)
            {
                return;
            }

            m_MainPlayerInTrigger = true;
            TryHandleTeleportTriggerEnter(other);
        }

        internal void HandleTowerTriggerStay(Collider other)
        {
            TryMountCarriedDropItemFromCollider(other);

            if (!IsWalkCapsuleTriggerCollider(other))
            {
                return;
            }

            if (!m_MainPlayerInTrigger)
            {
                m_MainPlayerInTrigger = true;
            }

            TryHandleTeleportTriggerEnter(other);
        }

        internal void HandleTowerTriggerExit(Collider other)
        {
            if (!IsWalkCapsuleTriggerCollider(other))
            {
                return;
            }

            if (!m_MainPlayerInTrigger)
            {
                return;
            }

            m_MainPlayerInTrigger = false;
            m_PendingTeleportCyclist = null;
            m_SuppressTeleportPromptUntilExit = false;
            if (!m_TeleportInProgress)
            {
                MiniGameStartPromptUtility.TryCloseForHost(this);
            }
        }

        private void BindTriggerRelay()
        {
            if (m_PrefabConfig == null)
            {
                return;
            }

            Collider trigger = m_PrefabConfig.Trigger;
            if (trigger == null)
            {
                Log.Warning("{0}: missing trigger collider, cannot bind relay.", nameof(CableTransferTowerMiniGameEntity));
                return;
            }

            m_TriggerRelay = trigger.GetComponent<CableTransferTowerTriggerRelay>();
            if (m_TriggerRelay == null)
            {
                m_TriggerRelay = trigger.gameObject.AddComponent<CableTransferTowerTriggerRelay>();
            }

            m_TriggerRelay.Bind(this);
        }

        private void UnbindTriggerRelay()
        {
            if (m_TriggerRelay != null)
            {
                m_TriggerRelay.Unbind();
                m_TriggerRelay = null;
            }
        }

        private static bool IsWalkCapsuleTriggerCollider(Collider other)
        {
            CyclistEntity cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);
            return cyclist != null
                && cyclist.WalkCapsuleCollider != null
                && other == cyclist.WalkCapsuleCollider;
        }

        private void ResetTeleportTriggerState()
        {
            m_MainPlayerInTrigger = false;
            m_PendingTeleportCyclist = null;
            m_SuppressTeleportPromptUntilExit = false;
            MiniGameStartPromptUtility.TryCloseForHost(this);
        }

        private void TryMountCarriedDropItemFromCollider(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            CyclistEntity cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);
            if (cyclist == null || cyclist.cyclistState == CyclistState.摔落 || cyclist.cyclistState == CyclistState.起身)
            {
                return;
            }

            DropItemMiniGameEntity carriedDropItem = cyclist.CarriedDropItem;
            if (carriedDropItem == null
                || carriedDropItem.IsPickupInProgress
                || carriedDropItem.IsTowerMountInProgress
                || carriedDropItem.IsMountedOnTower)
            {
                return;
            }

            TryMountDropItem(carriedDropItem);
        }

        private void TryHandleTeleportTriggerEnter(Collider other)
        {
            if (m_TeleportInProgress
                || m_SuppressTeleportPromptUntilExit
                || CableTransferTowerTeleportUtility.IsTeleporting
                || CableTransferTowerShowcaseUtility.IsPlaying)
            {
                return;
            }

            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            CyclistEntity cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);
            if (cyclist == null
                || cyclist.cyclistState == CyclistState.摔落
                || cyclist.cyclistState == CyclistState.起身
                || m_PendingTeleportCyclist != null)
            {
                return;
            }

            if (MiniGameData != null
                && MiniGameData.SpotId > 0
                && !CableTransferTowerPersistenceUtility.IsFullyAssembled(MiniGameData.SpotId))
            {
                m_PendingTeleportCyclist = cyclist;
                MiniGameStartPromptUtility.TryOpenInfo(
                    this,
                    MiniGameStartPromptUtility.BuildInfoMessage(MiniGameData, UITranslationEnum.传送塔维修提示));
                return;
            }

            if (!CanOfferTeleport())
            {
                return;
            }

            m_PendingTeleportCyclist = cyclist;
            MiniGameStartPromptUtility.TryOpen(
                this,
                MiniGameStartPromptUtility.BuildPromptMessage(MiniGameData, UITranslationEnum.传送确认),
                MiniGameData != null ? MiniGameData.StaminaCost : 0);
        }

        private bool CanOfferTeleport()
        {
            int linkedSpotId = LinkedSpotId;
            if (linkedSpotId <= 0 || MiniGameData == null)
            {
                return false;
            }

            return CableTransferTowerLinkUtility.IsTeleportLinkReady(MiniGameData.SpotId, linkedSpotId);
        }

        private bool TryResolveTeleportDestination(out Vector3 position, out Quaternion rotation)
        {
            return CableTransferTowerLinkUtility.TryResolveTeleportWorldPose(LinkedSpotId, out position, out rotation);
        }

        private void RestoreAssembledPartsFromPersistence()
        {
            if (MiniGameData == null || MiniGameData.SpotId <= 0)
            {
                return;
            }

            CableTransferTowerPartFlags installedParts = CableTransferTowerPersistenceUtility.GetInstalledParts(MiniGameData.SpotId);
            CableTransferTowerPersistenceUtility.ApplyMountedDropItemSpotConsumedState(MiniGameData.SpotId, installedParts);
            TryCreateMountedPartFromPersistence(CableTransferTowerPartSlot.Post, installedParts);
            TryCreateMountedPartFromPersistence(CableTransferTowerPartSlot.Cable, installedParts);
            TryCreateMountedPartFromPersistence(CableTransferTowerPartSlot.Pulley, installedParts);
        }

        private void TryCreateMountedPartFromPersistence(CableTransferTowerPartSlot slot, CableTransferTowerPartFlags installedParts)
        {
            if ((installedParts & CableTransferTowerPartUtility.ToFlag(slot)) == 0 || HasMountedPart(slot))
            {
                return;
            }

            MiniGameEnum partType = CableTransferTowerPartUtility.GetMiniGameType(slot);
            DRMiniGame config = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)partType);
            if (config == null)
            {
                Log.Warning("{0}: missing config for mounted part {1}.", nameof(CableTransferTowerMiniGameEntity), partType);
                return;
            }

            Transform slotRoot = m_PrefabConfig.GetSlotRoot(slot);
            if (slotRoot == null)
            {
                Log.Warning("{0}: missing slot root for {1}.", nameof(CableTransferTowerMiniGameEntity), slot);
                return;
            }

            int entityId = GameEntry.Entity.ShowTowerMountedDropItem(this, slot, config, slotRoot.position, slotRoot.rotation);
            if (entityId == 0)
            {
                return;
            }

            m_PendingMountedParts[entityId] = slot;
        }

        private void OnShowEntitySuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null || !m_PendingMountedParts.TryGetValue(ne.Entity.Id, out CableTransferTowerPartSlot slot))
            {
                return;
            }

            m_PendingMountedParts.Remove(ne.Entity.Id);

            if (!Available || GameEntry.Entity == null || !GameEntry.Entity.HasEntity(Id))
            {
                if (GameEntry.Entity.HasEntity(ne.Entity.Id))
                {
                    GameEntry.Entity.HideEntity(ne.Entity.Id);
                }

                return;
            }

            DropItemMiniGameEntity dropItem = GameEntry.Entity.GetGameEntity(ne.Entity.Id) as DropItemMiniGameEntity;
            if (dropItem == null || !TryAttachDropItemToSlot(dropItem, slot))
            {
                Log.Warning("{0}: failed to mount restored part entity {1}.", nameof(CableTransferTowerMiniGameEntity), ne.Entity.Id);
                if (GameEntry.Entity.HasEntity(ne.Entity.Id))
                {
                    GameEntry.Entity.HideEntity(ne.Entity.Id);
                }

                return;
            }

            CableTransferTowerLinkUtility.TryRefreshCableLinkForTower(this);
        }
    }
}

