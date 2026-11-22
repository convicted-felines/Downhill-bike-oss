using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;
using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{
    public class Procedure_FreeMode : ProcedureGame
    {
        private const float BikeRightOfCyclistOffset = 1f;

        private int m_RespawnCyclistId;
        private int m_RespawnBikeId;
        private Vector3 m_RespawnBikeVelocity;
        private Vector3 m_RespawnBikeAngularVelocity;
        private bool m_RespawnApplyBikePhysics;
        /// <summary>仅在主动 Spawn 车手/车后为 true，防止实体 ID 复用误匹配（如传送塔线缆 Effect）。</summary>
        private bool m_PendingPlayerRespawn;

        private bool m_ShopSessionHiddenPlayer;
        private bool m_HasCachedPoseBeforeShop;
        private Vector3 m_ShopCachedCyclistPosition;
        private Quaternion m_ShopCachedCyclistRotation;
        private Vector3 m_ShopCachedBikePosition;
        private Quaternion m_ShopCachedBikeRotation;
        private Vector3 m_ShopCachedBikeVelocity;
        private Vector3 m_ShopCachedBikeAngularVelocity;
        private bool m_ShopCachedApplyBikePhysics;
        private bool m_ShopCachedHadCyclist;
        private bool m_ShopCachedHadBike;
        private int m_PendingShopRestoreFrames;

        protected override bool UseStandardLevelResultForms => false;

        protected override void LoadFallbackLevelEntity()
        {
            TryLoadLevelEntity(
                LevelEntityLogicalTypeIds.FreeMode,
                LevelEntityPrefabNames.FreeModeLevel,
                otherData: null,
                levelId: 0);
        }

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            base.OnEnter(procedureOwner);
            ClearPendingPlayerRespawn();
            UIExtension.EnsureStaminaFormEventBridge();
            ShopFormGameplayBridge.ShopOpened += OnShopFormOpenedForSceneRecycle;
            ShopFormGameplayBridge.ShopClosed += OnShopFormClosedForLoadoutRefresh;
            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnFreeModeShowEntitySuccess);
        }

        protected override void OnLeave(ProcedureOwner procedureOwner, bool isShutdown)
        {
            m_PendingShopRestoreFrames = 0;
            m_ShopSessionHiddenPlayer = false;
            m_HasCachedPoseBeforeShop = false;
            ClearPendingPlayerRespawn();

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnFreeModeShowEntitySuccess);
            ShopFormGameplayBridge.ShopClosed -= OnShopFormClosedForLoadoutRefresh;
            ShopFormGameplayBridge.ShopOpened -= OnShopFormOpenedForSceneRecycle;
            base.OnLeave(procedureOwner, isShutdown);
        }

        protected override void OnUpdate(ProcedureOwner procedureOwner, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);
            if (m_PendingShopRestoreFrames <= 0)
            {
                return;
            }

            m_PendingShopRestoreFrames--;
            if (m_PendingShopRestoreFrames > 0)
            {
                return;
            }

            ExecutePendingShopRestore();
        }

        private void OnShopFormOpenedForSceneRecycle()
        {
            if (!ReferenceEquals(GameEntry.Procedure.CurrentProcedure, this))
            {
                return;
            }

            // 若展示过场标志未清干净，先强制结束，否则 ClearFollow 后重绑也不跟随。
            if (CableTransferTowerShowcaseUtility.IsPlaying)
            {
                CableTransferTowerShowcaseUtility.Stop(restoreControl: true);
            }
            else if (GameEntry.Control != null
                && GameEntry.Control.bicycleCamera != null
                && GameEntry.Control.bicycleCamera.IsCinematicActive)
            {
                GameEntry.Control.bicycleCamera.StopCinematicImmediate(restoreFollow: false);
            }

            ClearBicycleCameraFollow();
            TryHideMainPlayerForShop();
        }

        private void OnShopFormClosedForLoadoutRefresh(ShopFormGameplayBridge.ShopClosedArgs args)
        {
            if (!ReferenceEquals(GameEntry.Procedure.CurrentProcedure, this))
            {
                return;
            }

            if (m_ShopSessionHiddenPlayer)
            {
                m_PendingShopRestoreFrames = ShopFormGameplayBridge.EntityRecycleWaitFrames;
                return;
            }

            if (args.ChangeKind == ShopFormGameplayBridge.ShopLoadoutChangeKind.None)
            {
                return;
            }

            if (args.ChangeKind == ShopFormGameplayBridge.ShopLoadoutChangeKind.AccessoriesOnly)
            {
                TryRefreshAccessoriesOnly();
                return;
            }

            if (args.ChangeKind == ShopFormGameplayBridge.ShopLoadoutChangeKind.CyclistOrBike)
            {
                TryFullRespawnPlayerFromLoadout();
            }
        }

        private void ExecutePendingShopRestore()
        {
            TryRestoreMainPlayerAfterShop();
        }

        private void TryHideMainPlayerForShop()
        {
            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (cyclist == null && bike == null)
            {
                return;
            }

            if (cyclist != null && (cyclist.cyclistState == CyclistState.摔落 || cyclist.cyclistState == CyclistState.起身))
            {
                Log.Warning("Procedure_FreeMode: 车手处于摔落状态，跳过商店打开时的关内实体回收。");
                return;
            }

            TryCacheMainPlayerPoseBeforeShop(cyclist, bike);

            if (cyclist != null)
            {
                if (cyclist.cyclistState == CyclistState.骑行)
                {
                    if (!cyclist.TryExitCyclingToWalk())
                    {
                        cyclist.ChangeState(CyclistState.行走);
                    }
                }

                GameEntry.Entity.HideAttachedAccessoryEntitiesForOwner(cyclist);
                GameEntry.Entity.HideEntity(cyclist);
            }

            if (bike != null)
            {
                GameEntry.Entity.HideEntity(bike);
            }

            GameEntry.BuiltinData.SetGlobalTemporaryData("mainCyclist", null);
            GameEntry.BuiltinData.SetGlobalTemporaryData("mainBike", null);
            ClearPendingPlayerRespawn();
            m_ShopSessionHiddenPlayer = true;
        }

        private void TryCacheMainPlayerPoseBeforeShop(CyclistEntity cyclist, BikeController bike)
        {
            m_HasCachedPoseBeforeShop = false;
            m_ShopCachedHadCyclist = cyclist != null;
            m_ShopCachedHadBike = bike != null;
            if (!m_ShopCachedHadCyclist && !m_ShopCachedHadBike)
            {
                return;
            }

            m_ShopCachedApplyBikePhysics = false;
            if (m_ShopCachedHadBike && bike._BikeControllerPrefabData != null && bike._BikeControllerPrefabData.bikeRigigbody != null)
            {
                Rigidbody rb = bike._BikeControllerPrefabData.bikeRigigbody;
                m_ShopCachedBikeVelocity = rb.velocity;
                m_ShopCachedBikeAngularVelocity = rb.angularVelocity;
                m_ShopCachedApplyBikePhysics = true;
            }

            if (m_ShopCachedHadBike)
            {
                m_ShopCachedBikePosition = bike.CachedTransform.position;
                m_ShopCachedBikeRotation = bike.CachedTransform.rotation;
                m_ShopCachedCyclistPosition = m_ShopCachedBikePosition + m_ShopCachedBikeRotation * new Vector3(-Mathf.Abs(BikeRightOfCyclistOffset), 0f, 0f);
                m_ShopCachedCyclistRotation = m_ShopCachedBikeRotation;
            }
            else
            {
                m_ShopCachedCyclistPosition = cyclist.CachedTransform.position;
                m_ShopCachedCyclistRotation = cyclist.CachedTransform.rotation;
                m_ShopCachedBikePosition = EntityExtension.GetBikeSpawnPositionToRightOfCyclist(m_ShopCachedCyclistPosition, m_ShopCachedCyclistRotation, BikeRightOfCyclistOffset);
                m_ShopCachedBikeRotation = m_ShopCachedCyclistRotation;
            }

            m_HasCachedPoseBeforeShop = true;
        }

        private void TryRestoreMainPlayerAfterShop()
        {
            if (!m_ShopSessionHiddenPlayer || !m_HasCachedPoseBeforeShop)
            {
                m_ShopSessionHiddenPlayer = false;
                return;
            }

            m_ShopSessionHiddenPlayer = false;
            m_HasCachedPoseBeforeShop = false;
            GameEntry.Control.BlockAllInput = true;

            m_RespawnApplyBikePhysics = m_ShopCachedApplyBikePhysics;
            m_RespawnBikeVelocity = m_ShopCachedBikeVelocity;
            m_RespawnBikeAngularVelocity = m_ShopCachedBikeAngularVelocity;

            BeginPendingPlayerRespawn(
                GameEntry.Entity.SpawnCyclistFromLoadout(m_ShopCachedCyclistPosition, m_ShopCachedCyclistRotation),
                GameEntry.Entity.SpawnBikeFromLoadout(m_ShopCachedBikePosition, m_ShopCachedBikeRotation));
        }

        private void TryRefreshAccessoriesOnly()
        {
            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist == null)
            {
                Log.Warning("Procedure_FreeMode: mainCyclist 缺失，跳过饰品刷新。");
                return;
            }

            GameEntry.Entity.RefreshEquippedAccessoriesForCyclist(cyclist);
        }

        private void TryFullRespawnPlayerFromLoadout()
        {
            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (cyclist == null && bike == null)
            {
                return;
            }

            if (cyclist != null && (cyclist.cyclistState == CyclistState.摔落 || cyclist.cyclistState == CyclistState.起身))
            {
                Log.Warning("Procedure_FreeMode: 车手处于摔落状态，跳过关内车/角色全量重生。");
                return;
            }

            bool haveBike = bike != null;
            bool haveCyclist = cyclist != null;
            Vector3 bikeWorldPos;
            Quaternion bikeWorldRot;
            Vector3 cyclistWorldPos;
            Quaternion cyclistWorldRot;

            m_RespawnApplyBikePhysics = false;
            if (haveBike && bike._BikeControllerPrefabData != null && bike._BikeControllerPrefabData.bikeRigigbody != null)
            {
                Rigidbody rb = bike._BikeControllerPrefabData.bikeRigigbody;
                m_RespawnBikeVelocity = rb.velocity;
                m_RespawnBikeAngularVelocity = rb.angularVelocity;
                m_RespawnApplyBikePhysics = true;
            }

            if (haveBike)
            {
                bikeWorldPos = bike.CachedTransform.position;
                bikeWorldRot = bike.CachedTransform.rotation;
                cyclistWorldPos = bikeWorldPos + bikeWorldRot * new Vector3(-Mathf.Abs(BikeRightOfCyclistOffset), 0f, 0f);
                cyclistWorldRot = bikeWorldRot;
            }
            else
            {
                cyclistWorldPos = cyclist.CachedTransform.position;
                cyclistWorldRot = cyclist.CachedTransform.rotation;
                bikeWorldPos = EntityExtension.GetBikeSpawnPositionToRightOfCyclist(cyclistWorldPos, cyclistWorldRot, BikeRightOfCyclistOffset);
                bikeWorldRot = cyclistWorldRot;
            }

            GameEntry.Control.BlockAllInput = true;

            if (haveCyclist)
            {
                if (cyclist.cyclistState == CyclistState.骑行)
                {
                    if (!cyclist.TryExitCyclingToWalk())
                    {
                        cyclist.ChangeState(CyclistState.行走);
                    }
                }

                GameEntry.Entity.HideAttachedAccessoryEntitiesForOwner(cyclist);
                GameEntry.Entity.HideEntity(cyclist);
            }

            if (haveBike)
            {
                GameEntry.Entity.HideEntity(bike);
            }

            BeginPendingPlayerRespawn(
                GameEntry.Entity.SpawnCyclistFromLoadout(cyclistWorldPos, cyclistWorldRot),
                GameEntry.Entity.SpawnBikeFromLoadout(bikeWorldPos, bikeWorldRot));
        }

        private void BeginPendingPlayerRespawn(int cyclistEntityId, int bikeEntityId)
        {
            m_PendingPlayerRespawn = true;
            m_RespawnCyclistId = cyclistEntityId;
            m_RespawnBikeId = bikeEntityId;
        }

        private void ClearPendingPlayerRespawn()
        {
            m_PendingPlayerRespawn = false;
            m_RespawnCyclistId = 0;
            m_RespawnBikeId = 0;
            m_RespawnApplyBikePhysics = false;
        }

        private void OnFreeModeShowEntitySuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            ApplyPendingBicycleCameraFollowIfNeeded(ne);

            if (ne == null || !m_PendingPlayerRespawn)
            {
                return;
            }

            if (m_RespawnCyclistId > 0 && ne.Entity.Id == m_RespawnCyclistId)
            {
                CyclistEntity cyclistEntity = GameEntry.Entity.GetGameEntity(ne.Entity.Id) as CyclistEntity;
                if (cyclistEntity == null)
                {
                    Log.Warning(
                        "Procedure_FreeMode: pending cyclist id={0} showed as {1}, ignore (ID reuse).",
                        m_RespawnCyclistId,
                        ne.EntityLogicType != null ? ne.EntityLogicType.Name : "null");
                    m_RespawnCyclistId = 0;
                    TryCompletePendingPlayerRespawn();
                    return;
                }

                GameEntry.BuiltinData.SetGlobalTemporaryData("mainCyclist", cyclistEntity);
                m_RespawnCyclistId = 0;
                RetargetBicycleCameraToCyclist(cyclistEntity);
                TryCompletePendingPlayerRespawn();
            }

            if (m_RespawnBikeId > 0 && ne.Entity.Id == m_RespawnBikeId)
            {
                BikeController bikeEntity = GameEntry.Entity.GetGameEntity(ne.Entity.Id) as BikeController;
                if (bikeEntity == null)
                {
                    Log.Warning(
                        "Procedure_FreeMode: pending bike id={0} showed as {1}, ignore (ID reuse).",
                        m_RespawnBikeId,
                        ne.EntityLogicType != null ? ne.EntityLogicType.Name : "null");
                    m_RespawnBikeId = 0;
                    TryCompletePendingPlayerRespawn();
                    return;
                }

                GameEntry.BuiltinData.SetGlobalTemporaryData("mainBike", bikeEntity);
                if (m_RespawnApplyBikePhysics
                    && bikeEntity._BikeControllerPrefabData != null
                    && bikeEntity._BikeControllerPrefabData.bikeRigigbody != null)
                {
                    Rigidbody rb = bikeEntity._BikeControllerPrefabData.bikeRigigbody;
                    rb.velocity = m_RespawnBikeVelocity;
                    rb.angularVelocity = m_RespawnBikeAngularVelocity;
                    m_RespawnApplyBikePhysics = false;
                }

                m_RespawnBikeId = 0;
                GameEntry.Control.BlockAllInput = false;
                TryCompletePendingPlayerRespawn();
            }
        }

        private void TryCompletePendingPlayerRespawn()
        {
            if (!m_PendingPlayerRespawn)
            {
                return;
            }

            if (m_RespawnCyclistId == 0 && m_RespawnBikeId == 0)
            {
                m_PendingPlayerRespawn = false;
            }
        }
    }
}
