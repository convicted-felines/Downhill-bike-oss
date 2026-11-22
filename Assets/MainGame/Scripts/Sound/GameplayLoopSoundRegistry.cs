using System.Collections.Generic;
using GameFramework.Event;
using GameFramework.Sound;
using UnityEngine;
using UnityGameFramework.Runtime;
using PlaySoundFailureEventArgs = UnityGameFramework.Runtime.PlaySoundFailureEventArgs;
using PlaySoundSuccessEventArgs = UnityGameFramework.Runtime.PlaySoundSuccessEventArgs;

namespace MainGame
{
    /// <summary>
    /// 监听播放成功/失败，为循环玩法音绑定 <see cref="ISoundAgent"/>，
    /// 并在资源加载完成前登记 pending，避免同声道重复发起。
    /// </summary>
    public static class GameplayLoopSoundRegistry
    {
        private sealed class LoopEntry
        {
            public int SerialId;
            public int SoundId;
            public float BaseVolume;
            public ISoundAgent Agent;
        }

        private struct LoopKey
        {
            public int EntityId;
            public GameplayLoopSoundChannel Channel;

            public LoopKey(int entityId, GameplayLoopSoundChannel channel)
            {
                EntityId = entityId;
                Channel = channel;
            }
        }

        private static readonly Dictionary<LoopKey, LoopEntry> s_Entries = new Dictionary<LoopKey, LoopEntry>();
        private static bool s_Initialized;

        public static void EnsureInitialized()
        {
            if (s_Initialized || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(PlaySoundSuccessEventArgs.EventId, OnPlaySoundSuccess);
            GameEntry.Event.Subscribe(PlaySoundFailureEventArgs.EventId, OnPlaySoundFailure);
            s_Initialized = true;
        }

        /// <summary>PlaySound 已返回 serialId、资源尚未回调成功时登记，防止每帧重复 TryEnsureLoop。</summary>
        public static void RegisterPending(int entityId, GameplayLoopSoundChannel channel, int soundId, int serialId)
        {
            if (serialId == 0)
            {
                return;
            }

            s_Entries[new LoopKey(entityId, channel)] = new LoopEntry
            {
                SerialId = serialId,
                SoundId = soundId,
                BaseVolume = ResolveTableVolume(soundId),
                Agent = null,
            };
        }

        public static bool TryGetAgent(int entityId, GameplayLoopSoundChannel channel, out ISoundAgent agent, out float baseVolume)
        {
            agent = null;
            baseVolume = 1f;
            if (!s_Entries.TryGetValue(new LoopKey(entityId, channel), out LoopEntry entry))
            {
                return false;
            }

            agent = entry.Agent;
            baseVolume = entry.BaseVolume;
            return agent != null;
        }

        public static bool IsLoopPlaying(int entityId, GameplayLoopSoundChannel channel, int soundId)
        {
            if (!s_Entries.TryGetValue(new LoopKey(entityId, channel), out LoopEntry entry))
            {
                return false;
            }

            if (entry.SoundId != soundId)
            {
                return false;
            }

            // 加载中：仅有 serialId，视为已占用该声道。
            if (entry.Agent == null)
            {
                return entry.SerialId != 0;
            }

            if (!entry.Agent.IsPlaying)
            {
                s_Entries.Remove(new LoopKey(entityId, channel));
                return false;
            }

            return true;
        }

        public static bool TryGetSerialId(int entityId, GameplayLoopSoundChannel channel, out int serialId)
        {
            serialId = 0;
            if (!s_Entries.TryGetValue(new LoopKey(entityId, channel), out LoopEntry entry))
            {
                return false;
            }

            serialId = entry.SerialId;
            return serialId != 0;
        }

        public static void Unregister(int entityId, GameplayLoopSoundChannel channel)
        {
            s_Entries.Remove(new LoopKey(entityId, channel));
        }

        public static void StopAllForEntity(int entityId, float fadeOutSeconds = GameplaySoundTuning.LoopFadeOutSeconds)
        {
            if (GameEntry.Sound == null)
            {
                return;
            }

            var keysToRemove = new List<LoopKey>();
            foreach (KeyValuePair<LoopKey, LoopEntry> pair in s_Entries)
            {
                if (pair.Key.EntityId != entityId)
                {
                    continue;
                }

                if (pair.Value.SerialId != 0)
                {
                    GameEntry.Sound.StopSound(pair.Value.SerialId, fadeOutSeconds);
                }

                keysToRemove.Add(pair.Key);
            }

            for (int i = 0; i < keysToRemove.Count; i++)
            {
                s_Entries.Remove(keysToRemove[i]);
            }
        }

        public static void StopAll(float fadeOutSeconds = 0f)
        {
            if (s_Entries.Count == 0)
            {
                return;
            }

            if (GameEntry.Sound != null)
            {
                foreach (KeyValuePair<LoopKey, LoopEntry> pair in s_Entries)
                {
                    if (pair.Value.SerialId != 0)
                    {
                        GameEntry.Sound.StopSound(pair.Value.SerialId, fadeOutSeconds);
                    }
                }
            }

            s_Entries.Clear();
        }

        private static void OnPlaySoundSuccess(object sender, GameEventArgs e)
        {
            PlaySoundSuccessEventArgs args = e as PlaySoundSuccessEventArgs;
            GameplaySoundPlayInfo info = args.UserData as GameplaySoundPlayInfo;
            if (info == null)
            {
                return;
            }

            LoopKey key = new LoopKey(info.OwnerEntityId, info.Channel);
            // 若期间已 Stop/换源，忽略过期成功回调。
            if (s_Entries.TryGetValue(key, out LoopEntry existing) && existing.SerialId != 0 && existing.SerialId != args.SerialId)
            {
                return;
            }

            s_Entries[key] = new LoopEntry
            {
                SerialId = args.SerialId,
                SoundId = info.SoundId,
                BaseVolume = ResolveTableVolume(info.SoundId),
                Agent = args.SoundAgent,
            };
        }

        private static void OnPlaySoundFailure(object sender, GameEventArgs e)
        {
            PlaySoundFailureEventArgs args = e as PlaySoundFailureEventArgs;
            GameplaySoundPlayInfo info = args.UserData as GameplaySoundPlayInfo;
            if (info == null)
            {
                return;
            }

            LoopKey key = new LoopKey(info.OwnerEntityId, info.Channel);
            if (!s_Entries.TryGetValue(key, out LoopEntry entry))
            {
                return;
            }

            if (entry.SerialId == args.SerialId)
            {
                s_Entries.Remove(key);
            }
        }

        private static float ResolveTableVolume(int soundId)
        {
            if (GameEntry.DataTable == null)
            {
                return 1f;
            }

            DRSound drSound = GameEntry.DataTable.GetDataRow<DRSound>(soundId);
            if (drSound == null)
            {
                return 1f;
            }

            return Mathf.Clamp01(drSound.Volume);
        }
    }
}