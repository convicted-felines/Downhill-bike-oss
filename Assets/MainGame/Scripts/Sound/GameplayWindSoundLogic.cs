using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 耳边风声：按角色世界速度驱动音量（含竖直分量，高处下落可触发），音源绑定骑行摄像机。
    /// 启停使用迟滞 + 起播/停止宽限，避免原地跳瞬时尖峰反复 Play/Stop 产生滋声。
    /// </summary>
    public static class GameplayWindSoundLogic
    {
        private static readonly Dictionary<int, float> s_AboveStartSeconds = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> s_BelowStopSeconds = new Dictionary<int, float>();

        public static void Tick(CyclistEntity cyclist)
        {
            if (cyclist == null)
            {
                return;
            }

            if (GameEntry.Base != null && GameEntry.Base.IsGamePaused)
            {
                ClearHoldState(cyclist.Id);
                Stop(cyclist.Id, fadeOutSeconds: 0f);
                return;
            }

            if (!ShouldPlayForState(cyclist.cyclistState))
            {
                ClearHoldState(cyclist.Id);
                Stop(cyclist.Id);
                return;
            }

            // 线缆传送用 DOTween 位姿，刚体速度为 0；直接按配置表一半音量强制播风声。
            if (cyclist.IsCableTransferTeleportInProgress)
            {
                TickCableTransferWind(cyclist);
                return;
            }

            Entity listener = ResolveListenerEntity();
            if (listener == null)
            {
                return;
            }

            float speed = ResolveCharacterSpeed(cyclist);
            int entityId = cyclist.Id;
            bool playing = GameplayLoopSoundRegistry.IsLoopPlaying(entityId, GameplayLoopSoundChannel.Wind, (int)SoundEnum.风声);

            if (playing)
            {
                ClearAboveStart(entityId);

                if (speed < GameplaySoundTuning.WindStopSpeed)
                {
                    float below = 0f;
                    s_BelowStopSeconds.TryGetValue(entityId, out below);
                    below += Time.deltaTime;
                    s_BelowStopSeconds[entityId] = below;

                    if (below >= GameplaySoundTuning.WindStopGraceSeconds)
                    {
                        ClearHoldState(entityId);
                        Stop(entityId);
                        return;
                    }
                }
                else
                {
                    ClearBelowStop(entityId);
                }

                GameplaySoundUtility.SetLoopVolumeBySpeed(entityId, GameplayLoopSoundChannel.Wind, speed);
                return;
            }

            ClearBelowStop(entityId);

            if (speed < GameplaySoundTuning.WindStartSpeed)
            {
                ClearAboveStart(entityId);
                return;
            }

            float above = 0f;
            s_AboveStartSeconds.TryGetValue(entityId, out above);
            above += Time.deltaTime;
            s_AboveStartSeconds[entityId] = above;
            if (above < GameplaySoundTuning.WindStartHoldSeconds)
            {
                return;
            }

            float volumeScale = GameplaySoundUtility.SpeedToVolumeRatio(speed);
            if (!GameplaySoundUtility.TryEnsureListenerLoop(
                    SoundEnum.风声,
                    entityId,
                    listener,
                    GameplayLoopSoundChannel.Wind,
                    volumeScale))
            {
                return;
            }

            ClearAboveStart(entityId);
            GameplaySoundUtility.SetLoopVolumeBySpeed(entityId, GameplayLoopSoundChannel.Wind, speed);
        }

        private static void TickCableTransferWind(CyclistEntity cyclist)
        {
            ClearHoldState(cyclist.Id);

            Entity listener = ResolveListenerEntity();
            if (listener == null)
            {
                return;
            }

            float volumeScale = GameplaySoundTuning.WindCableTransferVolumeScale;
            int entityId = cyclist.Id;
            if (!GameplaySoundUtility.TryEnsureListenerLoop(
                    SoundEnum.风声,
                    entityId,
                    listener,
                    GameplayLoopSoundChannel.Wind,
                    volumeScale))
            {
                return;
            }

            GameplaySoundUtility.SetLoopVolumeScale(entityId, GameplayLoopSoundChannel.Wind, volumeScale);
        }

        public static void Stop(int cyclistEntityId, float fadeOutSeconds = GameplaySoundTuning.LoopFadeOutSeconds)
        {
            ClearHoldState(cyclistEntityId);
            GameplaySoundUtility.StopLoop(cyclistEntityId, GameplayLoopSoundChannel.Wind, fadeOutSeconds);
        }

        private static void ClearHoldState(int entityId)
        {
            ClearAboveStart(entityId);
            ClearBelowStop(entityId);
        }

        private static void ClearAboveStart(int entityId)
        {
            s_AboveStartSeconds.Remove(entityId);
        }

        private static void ClearBelowStop(int entityId)
        {
            s_BelowStopSeconds.Remove(entityId);
        }

        private static bool ShouldPlayForState(CyclistState state)
        {
            return state == CyclistState.行走 || state == CyclistState.骑行;
        }

        private static Entity ResolveListenerEntity()
        {
            if (GameEntry.Control != null && GameEntry.Control.bicycleCamera != null)
            {
                return GameEntry.Control.bicycleCamera;
            }

            return null;
        }

        private static float ResolveCharacterSpeed(CyclistEntity cyclist)
        {
            if (cyclist.IsDriving
                && cyclist._BikeController != null
                && cyclist._BikeController._BikeControllerPrefabData != null)
            {
                return cyclist._BikeController._BikeControllerPrefabData.speed;
            }

            Rigidbody walkRb = cyclist.WalkRigidbody;
            if (walkRb != null && !walkRb.isKinematic)
            {
                return walkRb.velocity.magnitude;
            }

            return 0f;
        }
    }
}
