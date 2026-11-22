using System;
using DG.Tweening;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 可拾取掉落物：动态刚体，由小游戏放置点创建。
    /// 物理与角色的交互由预制体 Layer 与 Physics 碰撞矩阵配置。
    /// 挂载到传送塔后脱离原放置点流式回收，由塔统一管理生命周期。
    /// 对应 <see cref="MiniGameLogicIds.DropItem"/>。
    /// </summary>
    public sealed class DropItemMiniGameEntity : MiniGameEntityBase, IMiniGameStreamingPin
    {
        private const float PickupTipLocalOffsetY = 0.5f;
        private const float PickupTweenDuration = 0.35f;
        private const float TowerMountTweenDuration = 0.35f;

        private static readonly Vector3 PickupTipLocalOffset = new Vector3(0f, PickupTipLocalOffsetY, 0f);

        private Rigidbody m_Rigidbody;
        private Collider[] m_Colliders;

        private int m_PickupTipEntityId;
        private bool m_HasPickupTip;
        private int m_MainPlayerTriggerCount;

        private Tween m_PickupTween;
        private bool m_IsPickupInProgress;
        private bool m_IsCarried;
        private bool m_IsMountedOnTower;
        private bool m_IsTowerMountInProgress;
        private CyclistEntity m_CarryingCyclist;

        public bool IsCarried => m_IsCarried;
        public bool IsPickupInProgress => m_IsPickupInProgress;
        public bool IsMountedOnTower => m_IsMountedOnTower;
        public bool IsTowerMountInProgress => m_IsTowerMountInProgress;

        bool IMiniGameStreamingPin.BlocksStreamingHide =>
            m_IsMountedOnTower || m_IsTowerMountInProgress || m_IsCarried || m_IsPickupInProgress;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            m_Rigidbody = GetComponent<Rigidbody>();
            m_Colliders = GetComponentsInChildren<Collider>(true);

            if (m_Rigidbody == null)
            {
                Log.Warning("{0}: missing Rigidbody on prefab root.", nameof(DropItemMiniGameEntity));
            }
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_MainPlayerTriggerCount = 0;
            m_IsPickupInProgress = false;
            m_IsCarried = false;
            m_IsMountedOnTower = false;
            m_IsTowerMountInProgress = false;
            m_CarryingCyclist = null;
            RestorePhysicsState();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            KillPickupTween();
            ReleaseFromCyclistIfNeeded();
            TryHidePickupTip();
            m_MainPlayerTriggerCount = 0;
            base.OnHide(isShutdown, userData);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_IsMountedOnTower || m_IsTowerMountInProgress || m_IsCarried || m_IsPickupInProgress)
            {
                return;
            }

            if (!TryResolveNearbyCyclist(other, out CyclistEntity cyclist))
            {
                return;
            }

            m_MainPlayerTriggerCount++;
            if (m_MainPlayerTriggerCount == 1)
            {
                cyclist.RegisterNearbyDropItem(this);
                TryShowPickupTip();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (m_IsMountedOnTower || m_IsTowerMountInProgress || m_IsCarried || m_IsPickupInProgress)
            {
                return;
            }

            if (!MiniGamePlayerUtility.IsMainPlayerCyclistBodyCollider(other))
            {
                return;
            }

            CyclistEntity cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);

            m_MainPlayerTriggerCount = Mathf.Max(0, m_MainPlayerTriggerCount - 1);
            if (m_MainPlayerTriggerCount == 0)
            {
                cyclist?.UnregisterNearbyDropItem(this);
                TryHidePickupTip();
            }
        }

        public bool TryBeginPickup(CyclistEntity cyclist, Transform attachPoint)
        {
            if (cyclist == null
                || attachPoint == null
                || m_IsMountedOnTower
                || m_IsCarried
                || m_IsPickupInProgress
                || cyclist.CarriedDropItem != null)
            {
                return false;
            }

            KillPickupTween();
            TryHidePickupTip();
            cyclist.UnregisterNearbyDropItem(this);
            m_MainPlayerTriggerCount = 0;

            m_IsPickupInProgress = true;
            m_CarryingCyclist = cyclist;
            DisablePhysicsForCarry();

            m_PickupTween = CachedTransform
                .DOMove(attachPoint.position, PickupTweenDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(() => CompletePickup(attachPoint));
            return true;
        }

        public bool PrepareForTowerMount()
        {
            if (m_IsMountedOnTower || m_IsTowerMountInProgress)
            {
                return false;
            }

            KillPickupTween();
            ReleaseFromCyclistIfNeeded();
            TryHidePickupTip();
            m_MainPlayerTriggerCount = 0;

            m_IsCarried = false;
            m_IsPickupInProgress = false;
            m_CarryingCyclist = null;
            DisablePhysicsForCarry();
            return true;
        }

        public bool TryBeginTowerMount(Transform slotRoot, Action onComplete)
        {
            return TryBeginTowerMount(slotRoot, TowerMountTweenDuration, onComplete);
        }

        public bool TryBeginTowerMount(Transform slotRoot, float duration, Action onComplete)
        {
            if (slotRoot == null || m_IsMountedOnTower || m_IsTowerMountInProgress)
            {
                return false;
            }

            if (!PrepareForTowerMount())
            {
                return false;
            }

            Vector3 worldPosition = CachedTransform.position;
            Quaternion worldRotation = CachedTransform.rotation;
            CachedTransform.SetParent(null, true);
            CachedTransform.SetPositionAndRotation(worldPosition, worldRotation);

            m_IsTowerMountInProgress = true;
            m_PickupTween = DOTween.Sequence()
                .Append(CachedTransform.DOMove(slotRoot.position, duration).SetEase(Ease.OutQuad))
                .Join(CachedTransform.DORotateQuaternion(slotRoot.rotation, duration).SetEase(Ease.OutQuad))
                .OnComplete(() =>
                {
                    m_PickupTween = null;
                    m_IsTowerMountInProgress = false;
                    onComplete?.Invoke();
                });
            return true;
        }

        protected override void OnAttachTo(EntityLogic parentEntity, Transform parentTransform, object userData)
        {
            base.OnAttachTo(parentEntity, parentTransform, userData);

            if (parentEntity is CableTransferTowerMiniGameEntity)
            {
                CachedTransform.localPosition = Vector3.zero;
                CachedTransform.localRotation = Quaternion.identity;
                CachedTransform.localScale = Vector3.one;
                m_IsMountedOnTower = true;
                TransferOwnershipToTower();
            }
        }

        /// <summary>
        /// 挂载到传送塔后：从原放置点流式所有权中脱离，后续仅随塔回收。
        /// </summary>
        public void TransferOwnershipToTower()
        {
            if (MiniGameData == null)
            {
                return;
            }

            IMiniGameSpotHost spot = MiniGameData.Spot;
            if (spot != null)
            {
                spot.ReleaseSpawnedEntityOwnership(Id);
            }

            MiniGameData.Spot = null;
            MiniGameData.SpotId = 0;
        }

        protected override void OnDetachFrom(EntityLogic parentEntity, object userData)
        {
            base.OnDetachFrom(parentEntity, userData);

            if (parentEntity is CableTransferTowerMiniGameEntity)
            {
                m_IsMountedOnTower = false;
            }
        }

        public void DropInPlace(CyclistEntity droppedBy)
        {
            if (m_IsMountedOnTower || m_IsTowerMountInProgress || (!m_IsCarried && !m_IsPickupInProgress))
            {
                return;
            }

            KillPickupTween();

            Vector3 worldPosition = CachedTransform.position;
            Quaternion worldRotation = CachedTransform.rotation;
            Vector3 worldScale = CachedTransform.lossyScale;

            CachedTransform.SetParent(null, true);
            CachedTransform.SetPositionAndRotation(worldPosition, worldRotation);
            CachedTransform.localScale = worldScale;

            m_IsCarried = false;
            m_IsPickupInProgress = false;
            m_CarryingCyclist = null;
            m_MainPlayerTriggerCount = 0;
            droppedBy?.UnregisterNearbyDropItem(this);
            TryHidePickupTip();
            RestorePhysicsState();
        }

        private void CompletePickup(Transform attachPoint)
        {
            m_PickupTween = null;
            if (attachPoint == null)
            {
                m_IsPickupInProgress = false;
                m_CarryingCyclist = null;
                RestorePhysicsState();
                return;
            }

            CachedTransform.SetParent(attachPoint, true);
            CachedTransform.localPosition = Vector3.zero;
            CachedTransform.localRotation = Quaternion.identity;

            m_IsPickupInProgress = false;
            m_IsCarried = true;
        }

        private void DisablePhysicsForCarry()
        {
            if (m_Rigidbody != null)
            {
                m_Rigidbody.velocity = Vector3.zero;
                m_Rigidbody.angularVelocity = Vector3.zero;
                m_Rigidbody.useGravity = false;
                m_Rigidbody.isKinematic = true;
            }

            SetCollidersEnabled(false);
        }

        private void RestorePhysicsState()
        {
            if (m_Rigidbody != null)
            {
                m_Rigidbody.isKinematic = false;
                m_Rigidbody.useGravity = true;
                m_Rigidbody.velocity = Vector3.zero;
                m_Rigidbody.angularVelocity = Vector3.zero;
                m_Rigidbody.WakeUp();
            }

            SetCollidersEnabled(true);
        }

        private void SetCollidersEnabled(bool enabled)
        {
            if (m_Colliders == null)
            {
                return;
            }

            for (int i = 0; i < m_Colliders.Length; i++)
            {
                Collider collider = m_Colliders[i];
                if (collider != null)
                {
                    collider.enabled = enabled;
                }
            }
        }

        private void TryShowPickupTip()
        {
            if (m_HasPickupTip || m_IsCarried || m_IsPickupInProgress || GameEntry.Entity == null)
            {
                return;
            }

            if (GameEntry.UI == null || GameEntry.UI.WorldUIRoot == null)
            {
                Log.Warning("Cannot show pickup tip: WorldUIRoot is not assigned.");
                return;
            }

            m_PickupTipEntityId = CommonUtility.TemporaryId;
            var data = new PickupTipEntityData(m_PickupTipEntityId)
            {
                Target = CachedTransform,
                LocalOffset = PickupTipLocalOffset,
                TipTranslation = UITranslationEnum.拾取提示,
            };

            GameEntry.Entity.ShowPickupTip(data);
            m_HasPickupTip = true;
        }

        private void TryHidePickupTip()
        {
            if (!m_HasPickupTip || GameEntry.Entity == null)
            {
                return;
            }

            GameEntry.Entity.HideEntity(m_PickupTipEntityId);
            m_HasPickupTip = false;
            m_PickupTipEntityId = 0;
        }

        private void KillPickupTween()
        {
            if (m_PickupTween != null && m_PickupTween.IsActive())
            {
                m_PickupTween.Kill();
            }

            m_PickupTween = null;
        }

        private void ReleaseFromCyclistIfNeeded()
        {
            if (m_CarryingCyclist != null)
            {
                m_CarryingCyclist.NotifyDropItemPickupReleased(this);
                m_CarryingCyclist = null;
            }
        }

        private static bool TryResolveNearbyCyclist(Collider other, out CyclistEntity cyclist)
        {
            cyclist = null;
            if (!MiniGamePlayerUtility.IsMainPlayerCyclistBodyCollider(other))
            {
                return false;
            }

            cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);
            return cyclist != null && cyclist.CanRegisterDropItemProximity;
        }
    }
}
