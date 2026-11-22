using System;
using System.Collections.Generic;
using System.Text;
using GameFramework.DataTable;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 成就获得状态存档与成就列表 UI 行数据。
    /// </summary>
    public partial class BuiltinDataComponent
    {
        private const string AchievementObtainedIdsSettingKey = "MainGame.Achievement.ObtainedIds";
        private const char AchievementObtainedIdSeparator = '|';

        private readonly HashSet<int> m_AchievementObtainedIdScratch = new HashSet<int>();
        private bool m_AchievementObtainStoreInitialized;

        public sealed class AchievementUnlockTableRow
        {
            public DRAchievement Achievement;
            public bool IsObtained;
            /// <summary>已获得时为翻译后名称；未获得时为问号。</summary>
            public string AchievementNameText;
            /// <summary>已获得时为翻译后描述；未获得时为问号。</summary>
            public string AchievementDescriptionText;
        }

        /// <summary>成就是否已在存档中获得。</summary>
        public bool IsAchievementObtained(int achievementId)
        {
            if (achievementId <= 0)
            {
                return false;
            }

            EnsureAchievementObtainStoreInitialized();
            LoadObtainedAchievementIdsInto(m_AchievementObtainedIdScratch);
            return m_AchievementObtainedIdScratch.Contains(achievementId);
        }

        /// <summary>快捷：<see cref="IsAchievementObtained(int)"/>，参数为枚举。</summary>
        public bool IsAchievementObtained(AchievementEnum achievement)
        {
            return achievement != AchievementEnum.Unknown && IsAchievementObtained((int)achievement);
        }

        /// <summary>
        /// 写入成就获得持久信息。若该成就此前未获得则写入存档、弹出信息提示并返回 true。
        /// </summary>
        public bool TryObtainAchievement(int achievementId)
        {
            if (achievementId <= 0)
            {
                return false;
            }

            EnsureAchievementObtainStoreInitialized();
            LoadObtainedAchievementIdsInto(m_AchievementObtainedIdScratch);
            if (!m_AchievementObtainedIdScratch.Add(achievementId))
            {
                return false;
            }

            SaveObtainedAchievementIdsFrom(m_AchievementObtainedIdScratch);
            ShowAchievementUnlockedInfoTip(achievementId);
            return true;
        }

        private void ShowAchievementUnlockedInfoTip(int achievementId)
        {
            if (GameEntry.UI == null)
            {
                return;
            }

            string unlockPrefix = UITranslationEnum.解锁了.ToString();
            string category = UITranslationEnum.成就.ToString();
            string achievementName = string.Empty;

            if (GameEntry.DataTable != null)
            {
                IDataTable<DRAchievement> table = GameEntry.DataTable.GetDataTable<DRAchievement>();
                DRAchievement row = table?.GetDataRow(achievementId);
                if (row != null)
                {
                    achievementName = row.AchievementName ?? string.Empty;
                }
            }

            if (GameEntry.Localization != null)
            {
                string translatedPrefix = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.解锁了);
                if (!string.IsNullOrEmpty(translatedPrefix))
                {
                    unlockPrefix = translatedPrefix;
                }

                string translatedCategory = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.成就);
                if (!string.IsNullOrEmpty(translatedCategory))
                {
                    category = translatedCategory;
                }

                if (!string.IsNullOrEmpty(achievementName))
                {
                    string translatedName = GameEntry.Localization.GetUITranslationString(achievementName);
                    if (!string.IsNullOrEmpty(translatedName))
                    {
                        achievementName = translatedName;
                    }
                }
            }

            if (string.IsNullOrEmpty(achievementName))
            {
                achievementName = ((AchievementEnum)achievementId).ToString();
            }

            GameEntry.UI.ShowInfoMessageList(
                unlockPrefix + category + " " + achievementName,
                StuntUnlockInfoTipDurationSeconds);
        }

        /// <summary>快捷：<see cref="TryObtainAchievement(int)"/>，参数为枚举。</summary>
        public bool TryObtainAchievement(AchievementEnum achievement)
        {
            return achievement != AchievementEnum.Unknown && TryObtainAchievement((int)achievement);
        }

        /// <summary>移除成就获得记录（调试用）。</summary>
        public bool TryRemoveAchievementObtain(int achievementId)
        {
            if (achievementId <= 0)
            {
                return false;
            }

            EnsureAchievementObtainStoreInitialized();
            LoadObtainedAchievementIdsInto(m_AchievementObtainedIdScratch);
            if (!m_AchievementObtainedIdScratch.Remove(achievementId))
            {
                return false;
            }

            SaveObtainedAchievementIdsFrom(m_AchievementObtainedIdScratch);
            return true;
        }

        /// <summary>构建成就解锁表 UI 行（未获得时名称等字段为问号）。</summary>
        public List<AchievementUnlockTableRow> BuildAchievementUnlockTableRows()
        {
            var rows = new List<AchievementUnlockTableRow>();
            if (GameEntry.DataTable == null)
            {
                return rows;
            }

            IDataTable<DRAchievement> table = GameEntry.DataTable.GetDataTable<DRAchievement>();
            if (table == null)
            {
                return rows;
            }

            EnsureAchievementObtainStoreInitialized();
            LoadObtainedAchievementIdsInto(m_AchievementObtainedIdScratch);

            DRAchievement[] achievements = table.GetAllDataRows();
            if (achievements == null || achievements.Length == 0)
            {
                return rows;
            }

            for (int i = 0; i < achievements.Length; i++)
            {
                DRAchievement achievement = achievements[i];
                if (achievement == null || achievement.Id <= 0)
                {
                    continue;
                }

                bool isObtained = m_AchievementObtainedIdScratch.Contains(achievement.Id);
                string nameText = LockedStuntTableText;
                string descriptionText = LockedStuntTableText;
                if (isObtained)
                {
                    nameText = GameEntry.Localization != null
                        ? GameEntry.Localization.GetUITranslationString(achievement.AchievementName ?? string.Empty)
                        : (achievement.AchievementName ?? string.Empty);
                    descriptionText = GameEntry.Localization != null
                        ? GameEntry.Localization.GetUITranslationString(achievement.AchievementDescription ?? string.Empty)
                        : (achievement.AchievementDescription ?? string.Empty);
                }

                rows.Add(new AchievementUnlockTableRow
                {
                    Achievement = achievement,
                    IsObtained = isObtained,
                    AchievementNameText = nameText,
                    AchievementDescriptionText = descriptionText,
                });
            }

            return rows;
        }

        private void EnsureAchievementObtainStoreInitialized()
        {
            if (m_AchievementObtainStoreInitialized)
            {
                return;
            }

            m_AchievementObtainStoreInitialized = true;
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                Log.Warning("Setting invalid, achievement obtain init skipped.");
                return;
            }

            if (!setting.HasSetting(AchievementObtainedIdsSettingKey))
            {
                SaveObtainedAchievementIdsFrom(m_AchievementObtainedIdScratch);
            }
        }

        private bool LoadObtainedAchievementIdsInto(HashSet<int> target)
        {
            target.Clear();
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return false;
            }

            string raw = setting.GetString(AchievementObtainedIdsSettingKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
            {
                return true;
            }

            string[] parts = raw.Split(AchievementObtainedIdSeparator);
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i]?.Trim();
                if (string.IsNullOrEmpty(part) || !int.TryParse(part, out int id) || id <= 0)
                {
                    continue;
                }

                target.Add(id);
            }

            return true;
        }

        private void SaveObtainedAchievementIdsFrom(HashSet<int> ids)
        {
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return;
            }

            if (ids == null || ids.Count == 0)
            {
                setting.SetString(AchievementObtainedIdsSettingKey, string.Empty);
                setting.Save();
                return;
            }

            var list = new List<int>(ids);
            list.Sort();
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(AchievementObtainedIdSeparator);
                }

                sb.Append(list[i]);
            }

            setting.SetString(AchievementObtainedIdsSettingKey, sb.ToString());
            setting.Save();
        }
    }
}
