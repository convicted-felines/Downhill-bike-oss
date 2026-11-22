using System.Collections.Generic;
using System.Globalization;
using GameFramework;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式挑战进度：统计 SpotManifest 中指定玩法数量，完成过一次即记为已完成，并生成剩余挑战提示文案。
    /// </summary>
    public static class FreeModeChallengeProgressUtility
    {
        private const string SpotChallengeCompletedKeyFormat = "Setting.MiniGameSpot.{0}.ChallengeCompleted";
        private const float ChallengeTipDurationSeconds = 5f;

        public static bool IsFreeModeChallengeType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.踢球玩法
                || miniGameType == MiniGameEnum.限时触发
                || miniGameType == MiniGameEnum.总计时触发
                || miniGameType == MiniGameEnum.特技计分
                || miniGameType == MiniGameEnum.限时踢球玩法;
        }

        public static void MarkCompleted(int spotId)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return;
            }

            string key = string.Format(CultureInfo.InvariantCulture, SpotChallengeCompletedKeyFormat, spotId);
            if (GameEntry.Setting.GetBool(key, false))
            {
                return;
            }

            GameEntry.Setting.SetCloudSyncedBool(key, true);
            GameEntry.Setting.Save();
        }

        public static bool IsCompleted(int spotId)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return false;
            }

            if (GameEntry.Setting.GetBool(
                    string.Format(CultureInfo.InvariantCulture, SpotChallengeCompletedKeyFormat, spotId),
                    false))
            {
                return true;
            }

            // 兼容旧存档：永久消耗或曾刷新收集过，也视为完成过一次。
            return MiniGameRefreshUtility.HasEverCollected(spotId);
        }

        public static int CountTotal(MiniGameSpotManifest manifest)
        {
            if (manifest?.Entries == null)
            {
                return 0;
            }

            int total = 0;
            IReadOnlyList<MiniGameSpotManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = entries[i];
                if (entry != null && entry.SpotId > 0 && IsFreeModeChallengeType(entry.MiniGameType))
                {
                    total++;
                }
            }

            return total;
        }

        public static int CountRemaining(MiniGameSpotManifest manifest)
        {
            if (manifest?.Entries == null)
            {
                return 0;
            }

            int remaining = 0;
            IReadOnlyList<MiniGameSpotManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = entries[i];
                if (entry == null || entry.SpotId <= 0 || !IsFreeModeChallengeType(entry.MiniGameType))
                {
                    continue;
                }

                if (!IsCompleted(entry.SpotId))
                {
                    remaining++;
                }
            }

            return remaining;
        }

        /// <summary>进入自由模式时显示剩余挑战数量提示；返回消息 Id，无效时为 0。</summary>
        public static long ShowRemainingChallengeTip(MiniGameSpotManifest manifest)
        {
            if (GameEntry.UI == null || GameEntry.Localization == null)
            {
                return 0;
            }

            int remaining = CountRemaining(manifest);
            string template = GameEntry.Localization.GetUITranslationStringByTableId(
                UITranslationEnum.自由模式挑战提示);
            if (string.IsNullOrEmpty(template))
            {
                return 0;
            }

            string message = Utility.Text.Format(template, remaining);
            return GameEntry.UI.ShowInfoMessageList(message, ChallengeTipDurationSeconds);
        }
    }
}
