using System;
using DG.Tweening;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 传送塔首次组装完成时的展示：锁输入 → 相机到机位点 → 线缆延长 → 相机回位 → 恢复控制。
    /// </summary>
    public static class CableTransferTowerShowcaseUtility
    {
        private const float ShowcaseWatchdogSeconds = 20f;
        private const float PhysicsNudgeMeters = 0.05f;

        private static bool s_IsPlaying;
        private static CableTransferTowerMiniGameEntity s_ActiveTower;
        private static Action s_OnComplete;
        private static bool s_BlockedAllInput;
        private static int s_ShowcaseSessionId;
        private static Tween s_WatchdogTween;
        private static Tween s_PhysicsNudgeTween;

        public static bool IsPlaying => s_IsPlaying;

        /// <summary>
        /// 若配置了展示机位且目标链路可用，则开始展示并返回 true；否则返回 false（调用方应走即时接线逻辑）。
        /// </summary>
        public static bool TryBegin(CableTransferTowerMiniGameEntity tower, Action onComplete)
        {
            if (s_IsPlaying || tower == null || !tower.TryGetAssemblyShowcaseConfig(out AssemblyShowcaseConfig config))
            {
                return false;
            }

            if (!CableTransferTowerLinkUtility.IsTeleportLinkReady(config.SourceSpotId, config.LinkedSpotId))
            {
                return false;
            }

            if (!CableTransferTowerLinkUtility.TryGetCableLinkEndpoints(config.SourceSpotId, config.LinkedSpotId, out _, out _))
            {
                return false;
            }

            BicycleCamera camera = GameEntry.Control != null ? GameEntry.Control.bicycleCamera : null;
            if (camera == null)
            {
                return false;
            }

            s_ShowcaseSessionId++;
            int sessionId = s_ShowcaseSessionId;
            s_IsPlaying = true;
            s_ActiveTower = tower;
            s_OnComplete = onComplete;
            BlockInput();
            // 步行：BlockAllInput 即可停住，勿关胶囊体。
            // 骑行：仅清零车速，避免惯性滑出；不做运动学锁定。
            TryStopBikeIfCycling();

            MiniGameStartPromptUtility.TryCloseForHost(tower);

            ArmWatchdog(sessionId, config);
            camera.BeginCinematicMoveTo(
                config.CameraPosition,
                config.CameraRotation,
                config.CameraMoveDuration,
                () => OnCameraArrived(sessionId, config));
            return true;
        }

        /// <summary>
        /// 中断展示（塔隐藏、流程切换等）；会尽量恢复输入与相机。
        /// </summary>
        public static void Stop(bool restoreControl = true)
        {
            if (!s_IsPlaying)
            {
                return;
            }

            Finish(restoreControl);
        }

        public static void StopIfTower(CableTransferTowerMiniGameEntity tower)
        {
            if (s_IsPlaying && s_ActiveTower == tower)
            {
                Stop(restoreControl: true);
            }
        }

        private static void OnCameraArrived(int sessionId, AssemblyShowcaseConfig config)
        {
            if (!IsCurrentSession(sessionId))
            {
                return;
            }

            // 线缆工具在失败路径也会调用 callback；成功路径同样只依赖 callback，避免双重完成。
            CableTransferTowerLinkUtility.TryShowCableLinkWithReveal(
                config.SourceSpotId,
                config.LinkedSpotId,
                config.CableRevealDuration,
                () => OnCableRevealComplete(sessionId, config.CameraMoveDuration));
        }

        private static void OnCableRevealComplete(int sessionId, float cameraMoveDuration)
        {
            if (!IsCurrentSession(sessionId))
            {
                return;
            }

            BicycleCamera camera = GameEntry.Control != null ? GameEntry.Control.bicycleCamera : null;
            if (camera == null || !camera.IsCinematicActive)
            {
                Finish(restoreControl: true);
                return;
            }

            camera.BeginCinematicReturn(cameraMoveDuration, () => Finish(restoreControl: true));
        }

        private static void Finish(bool restoreControl)
        {
            if (!s_IsPlaying)
            {
                ForceRestoreCamera(restoreControl);
                if (restoreControl)
                {
                    ForceRestoreInput();
                }

                return;
            }

            Action callback = s_OnComplete;
            s_OnComplete = null;
            s_ActiveTower = null;
            s_IsPlaying = false;
            KillWatchdog();

            ForceRestoreCamera(restoreControl);

            if (restoreControl)
            {
                ForceRestoreInput();
                RefreshPlayerPhysicsInteraction();
            }
            else
            {
                s_BlockedAllInput = false;
            }

            if (callback != null)
            {
                // 延后一帧再弹传送确认，避免与物理 nudge / 相机收尾同帧抢状态。
                DOVirtual.DelayedCall(0.1f, () => callback.Invoke(), ignoreTimeScale: true)
                    .SetUpdate(true);
            }
        }

        private static void ForceRestoreCamera(bool restoreFollow)
        {
            BicycleCamera camera = GameEntry.Control != null ? GameEntry.Control.bicycleCamera : null;
            if (camera == null)
            {
                return;
            }

            if (camera.IsCinematicActive)
            {
                camera.StopCinematicImmediate(restoreFollow: restoreFollow);
            }
            else if (restoreFollow && camera.followTarget == null)
            {
                CyclistEntity cyclist = MiniGamePlayerUtility.GetMainCyclist();
                if (cyclist != null && cyclist.CachedTransform != null)
                {
                    camera.SetFollowCyclist(cyclist.CachedTransform, snapCameraState: false);
                }
            }
        }

        private static void BlockInput()
        {
            if (GameEntry.Control == null)
            {
                return;
            }

            GameEntry.Control.BlockAllGameConrol();
            s_BlockedAllInput = true;
        }

        private static void ForceRestoreInput()
        {
            if (GameEntry.Control != null)
            {
                GameEntry.Control.EnableAllGameControl();
                GameEntry.Control.BlockAllInput = false;
                GameEntry.Control.BlockLocomotionInput = false;
            }

            s_BlockedAllInput = false;
        }

        /// <summary>
        /// 展示结束后强制唤醒步行刚体并做微小位移，刷新物理宽相位（不开关胶囊体）。
        /// </summary>
        private static void RefreshPlayerPhysicsInteraction()
        {
            CyclistEntity cyclist = MiniGamePlayerUtility.GetMainCyclist();
            if (cyclist == null)
            {
                return;
            }

            if (cyclist.cyclistState == CyclistState.行走
                || cyclist.cyclistState == CyclistState.起身)
            {
                cyclist.EnableWalkPhysics();
            }

            Rigidbody walkRb = cyclist.WalkRigidbody;
            CapsuleCollider capsule = cyclist.WalkCapsuleCollider;
            if (capsule != null && !capsule.enabled && cyclist.cyclistState != CyclistState.骑行)
            {
                capsule.enabled = true;
            }

            Physics.SyncTransforms();

            if (walkRb == null)
            {
                return;
            }

            walkRb.detectCollisions = true;
            if (!walkRb.isKinematic)
            {
                walkRb.WakeUp();
            }

            Vector3 original = walkRb.position;
            KillPhysicsNudgeTween();
            walkRb.MovePosition(original + Vector3.up * PhysicsNudgeMeters);
            Physics.SyncTransforms();
            s_PhysicsNudgeTween = DOVirtual.DelayedCall(
                    0.05f,
                    () =>
                    {
                        if (walkRb == null)
                        {
                            return;
                        }

                        walkRb.MovePosition(original);
                        if (!walkRb.isKinematic)
                        {
                            walkRb.WakeUp();
                        }

                        Physics.SyncTransforms();
                    },
                    ignoreTimeScale: true)
                .SetUpdate(true)
                .SetLink(walkRb.gameObject, LinkBehaviour.KillOnDestroy);

            BikeController bike = MiniGamePlayerUtility.GetMainBike();
            if (bike != null && bike.IsMountSequencePhysicsLocked)
            {
                CableTransferTowerTeleportUtility.SyncBikeToCurrentPose(bike);
            }
        }

        /// <summary>
        /// 骑行组装完成展示时清零车速，避免惯性滑出触发区；不改刚体/碰撞体开关。
        /// </summary>
        private static void TryStopBikeIfCycling()
        {
            CyclistEntity cyclist = MiniGamePlayerUtility.GetMainCyclist();
            if (cyclist == null || cyclist.cyclistState != CyclistState.骑行)
            {
                return;
            }

            BikeController bike = MiniGamePlayerUtility.GetMainBike();
            Rigidbody rb = bike != null ? bike._BikeControllerPrefabData?.bikeRigigbody : null;
            if (rb == null)
            {
                return;
            }

            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        private static void ArmWatchdog(int sessionId, AssemblyShowcaseConfig config)
        {
            KillWatchdog();
            float timeout = ShowcaseWatchdogSeconds
                + Mathf.Max(0f, config.CameraMoveDuration) * 2f
                + Mathf.Max(0f, config.CableRevealDuration);
            s_WatchdogTween = DOVirtual.DelayedCall(
                    timeout,
                    () =>
                    {
                        if (!IsCurrentSession(sessionId) || !s_IsPlaying)
                        {
                            return;
                        }

                        Finish(restoreControl: true);
                    },
                    ignoreTimeScale: true)
                .SetUpdate(true);
        }

        private static bool IsCurrentSession(int sessionId)
        {
            return s_IsPlaying && sessionId == s_ShowcaseSessionId;
        }

        private static void KillWatchdog()
        {
            if (s_WatchdogTween != null && s_WatchdogTween.IsActive())
            {
                s_WatchdogTween.Kill();
            }

            s_WatchdogTween = null;
        }

        private static void KillPhysicsNudgeTween()
        {
            if (s_PhysicsNudgeTween != null && s_PhysicsNudgeTween.IsActive())
            {
                s_PhysicsNudgeTween.Kill();
            }

            s_PhysicsNudgeTween = null;
        }

        public readonly struct AssemblyShowcaseConfig
        {
            public AssemblyShowcaseConfig(
                int sourceSpotId,
                int linkedSpotId,
                Vector3 cameraPosition,
                Quaternion cameraRotation,
                float cameraMoveDuration,
                float cableRevealDuration)
            {
                SourceSpotId = sourceSpotId;
                LinkedSpotId = linkedSpotId;
                CameraPosition = cameraPosition;
                CameraRotation = cameraRotation;
                CameraMoveDuration = cameraMoveDuration;
                CableRevealDuration = cableRevealDuration;
            }

            public int SourceSpotId { get; }

            public int LinkedSpotId { get; }

            public Vector3 CameraPosition { get; }

            public Quaternion CameraRotation { get; }

            public float CameraMoveDuration { get; }

            public float CableRevealDuration { get; }
        }
    }
}
