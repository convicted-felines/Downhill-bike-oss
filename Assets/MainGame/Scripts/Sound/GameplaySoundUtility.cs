using GameFramework.Sound;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 玩法音效入口：走 <see cref="GameEntry.Sound"/> 与 Sound 配置表。
    /// 循环音量 = 配置表 Volume × Clamp01(速度 / 30)；
    /// 冲击音量 = 配置表 Volume × InverseLerp(ImpactMin, ImpactFull)。
    /// </summary>
    public static class GameplaySoundUtility
    {
        public static float SpeedToVolumeRatio(float speed)
        {
            float fullSpeed = GameplaySoundTuning.LoopSpeedForFullVolume;
            return fullSpeed > 1e-5f ? Mathf.Clamp01(speed / fullSpeed) : 0f;
        }

        /// <summary>冲击速度 → 音量倍率；低于 <see cref="GameplaySoundTuning.ImpactMinSpeed"/> 为 0。</summary>
        public static float ImpactSpeedToVolumeRatio(float impactSpeed)
        {
            float min = GameplaySoundTuning.ImpactMinSpeed;
            float full = GameplaySoundTuning.ImpactSpeedForFullVolume;
            if (impactSpeed < min || full <= min)
            {
                return 0f;
            }

            return Mathf.Clamp01(Mathf.InverseLerp(min, full, impactSpeed));
        }

        /// <summary>一次性冲击音效；最终音量 = 表 Volume × volumeScale。</summary>
        public static int? PlayOneShot(SoundEnum soundId, Entity bindingEntity, float volumeScale)
        {
            if ((int)soundId < 1000 || bindingEntity == null || GameEntry.Sound == null)
            {
                return null;
            }

            if (volumeScale <= 0f)
            {
                return null;
            }

            return GameEntry.Sound.PlaySound(soundId, bindingEntity, volumeScale);
        }

        /// <summary>确保指定声道正在循环播放；已播放相同 Id 时不重复发起。</summary>
        public static bool TryEnsureLoop(SoundEnum soundId, Entity owner, GameplayLoopSoundChannel channel)
        {
            return TryEnsureLoop((int)soundId, owner, owner != null ? owner.Id : 0, channel, owner, initialVolumeScale: 1f);
        }

        public static bool TryEnsureLoop(SoundEnum soundId, Entity owner, GameplayLoopSoundChannel channel, float initialVolumeScale)
        {
            return TryEnsureLoop((int)soundId, owner, owner != null ? owner.Id : 0, channel, owner, initialVolumeScale);
        }

        /// <summary>
        /// 耳边循环音：注册键用 <paramref name="ownerEntityId"/>，实际绑定 <paramref name="bindingEntity"/>（如摄像机）。
        /// </summary>
        public static bool TryEnsureListenerLoop(SoundEnum soundId, int ownerEntityId, Entity bindingEntity, GameplayLoopSoundChannel channel)
        {
            return TryEnsureLoop((int)soundId, bindingEntity, ownerEntityId, channel, bindingEntity, initialVolumeScale: 1f);
        }

        public static bool TryEnsureListenerLoop(SoundEnum soundId, int ownerEntityId, Entity bindingEntity, GameplayLoopSoundChannel channel, float initialVolumeScale)
        {
            return TryEnsureLoop((int)soundId, bindingEntity, ownerEntityId, channel, bindingEntity, initialVolumeScale);
        }

        private static bool TryEnsureLoop(int soundId, Entity playOwner, int registryEntityId, GameplayLoopSoundChannel channel, Entity bindingEntity, float initialVolumeScale)
        {
            if (soundId < 1000 || playOwner == null || bindingEntity == null || GameEntry.Sound == null)
            {
                return false;
            }

            GameplayLoopSoundRegistry.EnsureInitialized();

            if (GameplayLoopSoundRegistry.IsLoopPlaying(registryEntityId, channel, soundId))
            {
                return true;
            }

            StopLoop(registryEntityId, channel);

            GameplaySoundPlayInfo info = new GameplaySoundPlayInfo
            {
                OwnerEntityId = registryEntityId,
                Channel = channel,
                SoundId = soundId,
            };

            // 按当前速度起播 + 淡入：避免异步加载完成后以表满音量硬切，以及 clip 挂上瞬间的滋声。
            int? serialId = GameEntry.Sound.PlaySound(
                (SoundEnum)soundId,
                bindingEntity,
                Mathf.Clamp01(initialVolumeScale),
                GameplaySoundTuning.LoopFadeInSeconds,
                info);
            if (!serialId.HasValue)
            {
                return false;
            }

            // 资源异步加载完成前先占住声道，避免每帧重复 PlaySound。
            GameplayLoopSoundRegistry.RegisterPending(registryEntityId, channel, soundId, serialId.Value);
            return true;
        }

        public static void StopLoop(int entityId, GameplayLoopSoundChannel channel, float fadeOutSeconds = GameplaySoundTuning.LoopFadeOutSeconds)
        {
            if (GameEntry.Sound == null)
            {
                return;
            }

            if (GameplayLoopSoundRegistry.TryGetSerialId(entityId, channel, out int serialId))
            {
                GameEntry.Sound.StopSound(serialId, fadeOutSeconds);
            }

            GameplayLoopSoundRegistry.Unregister(entityId, channel);
        }

        /// <summary>按速度比例设置循环音量；最终音量 = 配置表 Volume × speedRatio。</summary>
        public static void SetLoopVolumeBySpeed(int entityId, GameplayLoopSoundChannel channel, float speed)
        {
            SetLoopVolumeScale(entityId, channel, SpeedToVolumeRatio(speed));
        }

        /// <summary>按固定比例设置循环音量；最终音量 = 配置表 Volume × volumeScale。</summary>
        public static void SetLoopVolumeScale(int entityId, GameplayLoopSoundChannel channel, float volumeScale)
        {
            if (!GameplayLoopSoundRegistry.TryGetAgent(entityId, channel, out ISoundAgent agent, out float baseVolume)
                || agent == null)
            {
                return;
            }

            if (!agent.IsPlaying)
            {
                GameplayLoopSoundRegistry.Unregister(entityId, channel);
                return;
            }

            agent.VolumeInSoundGroup = Mathf.Clamp01(baseVolume * Mathf.Clamp01(volumeScale));
        }

        public static void StopAllEntityLoops(int entityId)
        {
            GameplayLoopSoundRegistry.StopAllForEntity(entityId);
        }

        public static void StopAllLoops(float fadeOutSeconds = 0f)
        {
            GameplayLoopSoundRegistry.StopAll(fadeOutSeconds);
        }
    }
}
