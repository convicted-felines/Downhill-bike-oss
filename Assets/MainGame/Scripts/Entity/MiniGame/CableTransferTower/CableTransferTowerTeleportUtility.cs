using System;
using DG.Tweening;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 传送塔线缆滑行：角色与自行车分轨补间；角色到达后立即结束，自行车可继续滑行或被打断上车。
    /// </summary>
    public static class CableTransferTowerTeleportUtility
    {
        private const float MoveToStartDuration = 0.45f;
        private const float DefaultCableSlideDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;
        private const float BikeFollowDelay = 0.35f;
        private const float BikeBehindCyclistOffset = 0.75f;

        private static Sequence s_CyclistSequence;
        private static Sequence s_BikeSequence;
        private static bool s_IsCyclistTeleporting;
        private static bool s_IsBikeTransferInProgress;
        private static CyclistEntity s_ActiveCyclist;
        private static BikeController s_ActiveBike;
        private static Action s_OnCyclistMotionComplete;
        private static Transform s_GripPoint;
        private static Vector3 s_CyclistRootOffsetFromGrip;
        private static Vector3 s_TargetTeleportPosition;
        private static bool s_IsSlidingAlongCable;

        /// <summary>角色是否仍在线缆传送流程中（含就位与滑行）。</summary>
        public static bool IsTeleporting => s_IsCyclistTeleporting;

        /// <summary>自行车是否仍在线缆传送补间中。</summary>
        public static bool IsBikeTransferInProgress => s_IsBikeTransferInProgress;

        public static void BeginTeleport(
            CyclistEntity cyclist,
            CableTransferTowerMiniGameEntity sourceTower,
            Vector3 startPosition,
            Quaternion startRotation,
            Vector3 targetPosition,
            Quaternion targetRotation,
            float cableSlideDuration,
            Action onCyclistMotionComplete)
        {
            if (cyclist == null)
            {
                onCyclistMotionComplete?.Invoke();
                return;
            }

            if (s_IsCyclistTeleporting || s_IsBikeTransferInProgress)
            {
                return;
            }

            float slideDuration = cableSlideDuration > 0f ? cableSlideDuration : DefaultCableSlideDuration;

            StopMotion();

            s_ActiveCyclist = cyclist;
            s_OnCyclistMotionComplete = onCyclistMotionComplete;
            s_IsCyclistTeleporting = true;
            s_IsSlidingAlongCable = false;
            s_TargetTeleportPosition = targetPosition;
            s_CyclistRootOffsetFromGrip = sourceTower != null
                ? sourceTower.CyclistRootOffsetFromTeleport
                : Vector3.zero;

            if (cyclist.cyclistState == CyclistState.骑行)
            {
                cyclist.ForceExitCyclingForCableTransfer();
            }

            cyclist.BeginCableTransferTeleportMotion();

            BikeController bike = GameEntry.BuiltinData != null
                ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController
                : null;
            s_ActiveBike = bike;

            Vector3 bikeStart = EntityExtension.GetBikeSpawnPositionSeparatedFromCyclist(
                startPosition,
                startRotation,
                BikeBehindCyclistOffset);
            Vector3 bikeTarget = EntityExtension.GetBikeSpawnPositionSeparatedFromCyclist(
                targetPosition,
                targetRotation,
                BikeBehindCyclistOffset);

            Quaternion faceTargetRotation = ResolveFaceTargetRotation(cyclist.CachedTransform.position, targetPosition, startRotation);
            EnsureGripPoint(startPosition, faceTargetRotation);

            cyclist.SetCyclistWorldPose(cyclist.CachedTransform.position, cyclist.CachedTransform.rotation);

            s_CyclistSequence = DOTween.Sequence();
            s_CyclistSequence.SetUpdate(UpdateType.Fixed);
            s_CyclistSequence.OnUpdate(() => UpdateActiveCyclistDuringTeleport(cyclist));

            Tween cyclistToStart = cyclist.CachedTransform
                .DOMove(startPosition, MoveToStartDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(UpdateType.Fixed);
            Tween cyclistRotToStart = cyclist.CachedTransform
                .DORotateQuaternion(faceTargetRotation, MoveToStartDuration)
                .SetUpdate(UpdateType.Fixed);
            s_CyclistSequence.Append(cyclistToStart);
            s_CyclistSequence.Join(cyclistRotToStart);

            s_CyclistSequence.AppendCallback(() =>
            {
                s_IsSlidingAlongCable = true;
                cyclist.BeginCableTransferHandIk(s_GripPoint);
                SyncCyclistToGripPoint(cyclist);
            });

            Tween gripSlide = s_GripPoint
                .DOMove(targetPosition, slideDuration)
                .SetEase(Ease.Linear)
                .SetUpdate(UpdateType.Fixed);
            s_CyclistSequence.Append(gripSlide);
            s_CyclistSequence.OnComplete(OnCyclistTeleportComplete);

            if (bike != null)
            {
                s_IsBikeTransferInProgress = true;
                bike.BeginMountSequencePhysicsLock();

                s_BikeSequence = DOTween.Sequence();
                s_BikeSequence.SetUpdate(UpdateType.Fixed);
                s_BikeSequence.Append(
                    bike.CachedTransform.DOMove(bikeStart, MoveToStartDuration).SetUpdate(UpdateType.Fixed));
                s_BikeSequence.Join(
                    bike.CachedTransform.DORotateQuaternion(faceTargetRotation, MoveToStartDuration).SetUpdate(UpdateType.Fixed));

                float bikeSlideStart = MoveToStartDuration + BikeFollowDelay;
                s_BikeSequence.Insert(
                    bikeSlideStart,
                    bike.CachedTransform.DOMove(bikeTarget, slideDuration).SetEase(Ease.Linear).SetUpdate(UpdateType.Fixed));
                s_BikeSequence.Insert(
                    bikeSlideStart,
                    bike.CachedTransform.DORotateQuaternion(targetRotation, slideDuration).SetUpdate(UpdateType.Fixed));
                s_BikeSequence.OnComplete(OnBikeTransferComplete);
            }
        }

        /// <summary>
        /// 立即停止角色与自行车补间，并将当前 Transform 位姿写回刚体。
        /// </summary>
        public static void StopMotion()
        {
            KillCyclistSequence();
            KillBikeSequence();
            EndCableSlidePhase();

            if (s_IsCyclistTeleporting)
            {
                SyncCyclistToCurrentPose();
                s_IsCyclistTeleporting = false;
            }

            if (s_IsBikeTransferInProgress)
            {
                SyncBikeToCurrentPose(s_ActiveBike);
                s_IsBikeTransferInProgress = false;
            }

            s_OnCyclistMotionComplete = null;
            s_ActiveCyclist = null;
            s_ActiveBike = null;
        }

        /// <summary>
        /// 自行车仍在传送时按下上车键：打断补间并将车移到角色身旁。
        /// </summary>
        public static bool TryInterruptBikeTransferForMount(CyclistEntity cyclist, BikeController bike)
        {
            if (!s_IsBikeTransferInProgress || cyclist == null || bike == null || bike != s_ActiveBike)
            {
                return false;
            }

            KillBikeSequence();
            s_IsBikeTransferInProgress = false;

            Vector3 bikePosition = EntityExtension.GetBikeSpawnPositionSeparatedFromCyclist(
                cyclist.CachedTransform.position,
                cyclist.CachedTransform.rotation,
                BikeBehindCyclistOffset);
            Quaternion bikeRotation = cyclist.CachedTransform.rotation;
            bike.EndMountSequencePhysicsLock();
            SyncBikeRigidbody(bike, bikePosition, bikeRotation);
            s_ActiveBike = null;
            return true;
        }

        public static void SyncBikeToCurrentPose(BikeController bike)
        {
            if (bike == null)
            {
                return;
            }

            Vector3 bikePosition = bike.CachedTransform.position;
            Quaternion bikeRotation = bike.CachedTransform.rotation;
            bike.EndMountSequencePhysicsLock();
            SyncBikeRigidbody(bike, bikePosition, bikeRotation);
        }

        private static void OnCyclistTeleportComplete()
        {
            s_CyclistSequence = null;

            if (!s_IsCyclistTeleporting)
            {
                return;
            }

            s_IsCyclistTeleporting = false;

            if (s_IsSlidingAlongCable && s_GripPoint != null && s_ActiveCyclist != null)
            {
                SyncCyclistToGripPoint(s_ActiveCyclist);
            }
            else
            {
                SyncCyclistToCurrentPose();
            }

            EndCableSlidePhase();

            Action onComplete = s_OnCyclistMotionComplete;
            s_OnCyclistMotionComplete = null;
            s_ActiveCyclist = null;
            onComplete?.Invoke();
        }

        private static void OnBikeTransferComplete()
        {
            s_BikeSequence = null;
            s_IsBikeTransferInProgress = false;
            SyncBikeToCurrentPose(s_ActiveBike);
            s_ActiveBike = null;
        }

        private static void KillCyclistSequence()
        {
            if (s_CyclistSequence != null && s_CyclistSequence.IsActive())
            {
                s_CyclistSequence.Kill();
            }

            s_CyclistSequence = null;
        }

        private static void KillBikeSequence()
        {
            if (s_BikeSequence != null && s_BikeSequence.IsActive())
            {
                s_BikeSequence.Kill();
            }

            s_BikeSequence = null;
        }

        private static void UpdateActiveCyclistDuringTeleport(CyclistEntity cyclist)
        {
            if (cyclist == null || !s_IsCyclistTeleporting)
            {
                return;
            }

            if (s_IsSlidingAlongCable)
            {
                SyncCyclistToGripPoint(cyclist);
                return;
            }

            Transform cyclistTransform = cyclist.CachedTransform;
            cyclist.SetCyclistWorldPose(cyclistTransform.position, cyclistTransform.rotation);
        }

        private static void SyncCyclistToCurrentPose()
        {
            if (s_ActiveCyclist == null)
            {
                return;
            }

            if (s_IsSlidingAlongCable && s_GripPoint != null)
            {
                SyncCyclistToGripPoint(s_ActiveCyclist);
                return;
            }

            Transform cyclistTransform = s_ActiveCyclist.CachedTransform;
            s_ActiveCyclist.SetCyclistWorldPose(cyclistTransform.position, cyclistTransform.rotation);
        }

        private static void EndCableSlidePhase()
        {
            s_IsSlidingAlongCable = false;

            CyclistEntity cyclist = s_ActiveCyclist;
            if (cyclist != null)
            {
                cyclist.EndCableTransferHandIk();
            }

            if (s_GripPoint != null)
            {
                UnityEngine.Object.Destroy(s_GripPoint.gameObject);
                s_GripPoint = null;
            }
        }

        private static void EnsureGripPoint(Vector3 position, Quaternion rotation)
        {
            if (s_GripPoint != null)
            {
                s_GripPoint.SetPositionAndRotation(position, rotation);
                return;
            }

            var gripObject = new GameObject("CableTransferGripPoint");
            s_GripPoint = gripObject.transform;
            s_GripPoint.SetPositionAndRotation(position, rotation);
        }

        private static void SyncCyclistToGripPoint(CyclistEntity cyclist)
        {
            if (cyclist == null || s_GripPoint == null)
            {
                return;
            }

            Quaternion rootRotation = ResolveFaceTargetRotation(
                s_GripPoint.position,
                s_TargetTeleportPosition,
                s_GripPoint.rotation);
            Vector3 rootPosition = s_GripPoint.position + rootRotation * s_CyclistRootOffsetFromGrip;
            rootRotation = ResolveFaceTargetRotation(rootPosition, s_TargetTeleportPosition, rootRotation);
            cyclist.SetCyclistWorldPose(rootPosition, rootRotation);
            cyclist.RebuildCableTransferRig();
        }

        private static Quaternion ResolveFaceTargetRotation(Vector3 fromPosition, Vector3 targetPosition, Quaternion fallbackRotation)
        {
            Vector3 toTarget = targetPosition - fromPosition;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude <= 0.0001f)
            {
                Vector3 fallbackForward = fallbackRotation * Vector3.forward;
                fallbackForward.y = 0f;
                return fallbackForward.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(fallbackForward.normalized, Vector3.up)
                    : fallbackRotation;
            }

            return Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        }

        private static void SyncBikeRigidbody(BikeController bike, Vector3 position, Quaternion rotation)
        {
            if (bike == null || bike._BikeControllerPrefabData == null || bike._BikeControllerPrefabData.bikeRigigbody == null)
            {
                return;
            }

            Rigidbody rigidbody = bike._BikeControllerPrefabData.bikeRigigbody;
            bike.CachedTransform.SetPositionAndRotation(position, rotation);
            rigidbody.position = position;
            rigidbody.rotation = rotation;
            rigidbody.velocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;
        }
    }
}
