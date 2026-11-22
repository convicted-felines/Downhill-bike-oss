using System;
using System.Collections.Generic;
using System.Text;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 全局特技目录 + 存档解锁；可选运行时「判定过滤」——启用后仅名单内的特技可判定，且<strong>不要求存档已解锁</strong>。
    /// </summary>
    public partial class BuiltinDataComponent
    {
        #region 特技目录与解锁存档字段

        private const string StuntUnlockNamesSettingKey = "MainGame.StuntUnlock.Names";
        private const string StuntCompleteReleaseCountsSettingKey = "MainGame.StuntRelease.CompleteCounts";
        private const char StuntCompleteReleaseCountEntrySeparator = '|';
        private const char StuntCompleteReleaseCountPairSeparator = ':';
        private const string LockedStuntTableText = "?";
        private const float StuntUnlockInfoTipDurationSeconds = 3f;

        [Header("特技")]
        [Tooltip("游戏中全部可能出现的特技定义（StuntActionData 列表）。解锁与否见存档，不由车手指定。")]
        [SerializeField]
        private StuntDatabase m_GlobalStuntDatabase;

        private readonly HashSet<string> m_StuntUnlockNameScratch = new HashSet<string>();
        private readonly Dictionary<string, int> m_StuntCompleteReleaseCountScratch = new Dictionary<string, int>(StringComparer.Ordinal);
        private bool m_StuntUnlockInitialized;
        private bool m_StuntCompleteReleaseStoreInitialized;
        private bool m_StuntCompleteReleaseEventSubscribed;

        #endregion

        /// <summary>是否已指定全局特技目录（未指定时控制系统特技列表为空）。</summary>
        public bool UsesGlobalStuntSystem => m_GlobalStuntDatabase != null;

        public StuntDatabase GlobalStuntDatabase => m_GlobalStuntDatabase;

        public sealed class StuntUnlockTableRow
        {
            public StuntActionData Stunt;
            public bool IsUnlocked;
            public string StuntNameText;
            public string ReleaseInputText;
            /// <summary>该特技完整释放的累计次数（持久存档）。</summary>
            public int CompleteReleaseCount;
        }

        /// <summary>
        /// 非 null 时启用判定过滤：仅名称在本集合内且在全局目录中的特技参与输入检测，<strong>不检查存档是否解锁</strong>。
        /// 为 null 时：凡已在存档解锁且在目录内的特技都可判定。
        /// </summary>
        private HashSet<string> m_StuntDetectionDisplayNameFilter;

        /// <summary>当前是否设置了特技判定过滤（手动指定本段可判定名单）。</summary>
        public bool HasActiveStuntDetectionFilter => m_StuntDetectionDisplayNameFilter != null;

        /// <summary>读取某特技完整释放的累计次数。</summary>
        public int GetStuntCompleteReleaseCount(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return 0;
            }

            EnsureStuntCompleteReleaseStoreInitialized();
            LoadCompleteReleaseCountsInto(m_StuntCompleteReleaseCountScratch);
            return m_StuntCompleteReleaseCountScratch.TryGetValue(stuntDisplayName, out int count) ? count : 0;
        }

        private void Start()
        {
            SubscribeStuntCompleteReleaseTracking();
        }

        private void OnDestroy()
        {
            UnsubscribeStuntCompleteReleaseTracking();
        }

        private void SubscribeStuntCompleteReleaseTracking()
        {
            if (m_StuntCompleteReleaseEventSubscribed || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompletedForPersistence);
            m_StuntCompleteReleaseEventSubscribed = true;
        }

        private void UnsubscribeStuntCompleteReleaseTracking()
        {
            if (!m_StuntCompleteReleaseEventSubscribed || GameEntry.Event == null)
            {
                return;
            }

            // 停止 Play 时 Game Framework 可能已先 Shutdown 并清空事件池，需先检查 handler 是否仍存在。
            if (GameEntry.Event.Check(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompletedForPersistence))
            {
                GameEntry.Event.Unsubscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompletedForPersistence);
            }

            m_StuntCompleteReleaseEventSubscribed = false;
        }

        private void OnStuntExecutedCompletedForPersistence(object sender, GameEventArgs e)
        {
            StuntExecutedCompletedEvent stuntEvent = e as StuntExecutedCompletedEvent;
            if (stuntEvent == null || string.IsNullOrEmpty(stuntEvent.StuntName))
            {
                return;
            }

            // 与输入 UI 一致：仅以自行车侧完成事件计数，避免骑手 IK 收势再次触发时重复累计。
            if (!string.Equals(stuntEvent.SourceType, "Bike", StringComparison.Ordinal))
            {
                return;
            }

            if (ResolveStuntActionData(stuntEvent.StuntName) == null)
            {
                return;
            }

            RecordStuntCompleteRelease(stuntEvent.StuntName);
        }

        private void RecordStuntCompleteRelease(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return;
            }

            EnsureStuntCompleteReleaseStoreInitialized();
            LoadCompleteReleaseCountsInto(m_StuntCompleteReleaseCountScratch);
            m_StuntCompleteReleaseCountScratch.TryGetValue(stuntDisplayName, out int count);
            m_StuntCompleteReleaseCountScratch[stuntDisplayName] = count + 1;
            SaveCompleteReleaseCountsFrom(m_StuntCompleteReleaseCountScratch);
        }

        #region 特技解析与配置应用

        /// <summary>
        /// 从全局目录按显示名解析特技数据（动画、音效等）。
        /// </summary>
        public StuntActionData ResolveStuntActionData(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || m_GlobalStuntDatabase == null || m_GlobalStuntDatabase.stuntActions == null)
            {
                return null;
            }

            for (int i = 0; i < m_GlobalStuntDatabase.stuntActions.Count; i++)
            {
                StuntActionData s = m_GlobalStuntDatabase.stuntActions[i];
                if (s != null && s.stuntDisplayName == stuntDisplayName)
                {
                    return s;
                }
            }

            return null;
        }

        /// <summary>
        /// 按存档解锁与可选判定过滤，重建输入侧特技列表并写入 <see cref="ControlComponent"/>。
        /// </summary>
        public void ApplyEffectiveStuntConfigToControl()
        {
            if (GameEntry.Control == null)
            {
                return;
            }

            if (m_GlobalStuntDatabase == null)
            {
                GameEntry.Control.SetStuntActionConfigs(null);
                GameEntry.Control.RefreshStuntInputConfigs();
                return;
            }

            EnsureStuntUnlockStoreInitialized();
            GameEntry.Control.SetStuntActionConfigs(BuildEffectiveOwnedStuntsList());
            GameEntry.Control.RefreshStuntInputConfigs();
        }

        /// <summary>
        /// 设置运行时特技判定过滤：仅允许列表内的特技参与输入检测；名单内的特技<strong>无需存档解锁</strong>即可施展。
        /// 传入 null 等同于 <see cref="ClearStuntDetectionFilter"/>。
        /// </summary>
        public void SetStuntDetectionFilter(IEnumerable<string> allowedDisplayNames)
        {
            if (allowedDisplayNames == null)
            {
                ClearStuntDetectionFilter();
                return;
            }

            m_StuntDetectionDisplayNameFilter = new HashSet<string>(StringComparer.Ordinal);
            foreach (string n in allowedDisplayNames)
            {
                if (!string.IsNullOrEmpty(n))
                {
                    m_StuntDetectionDisplayNameFilter.Add(n.Trim());
                }
            }

            ApplyEffectiveStuntConfigToControl();
        }

        /// <summary>清除判定过滤，恢复为仅「存档已解锁」的特技可检测。</summary>
        public void ClearStuntDetectionFilter()
        {
            m_StuntDetectionDisplayNameFilter = null;
            ApplyEffectiveStuntConfigToControl();
        }

        /// <summary>
        /// 快捷：在当前判定集合上<strong>增加</strong>一个特技显示名。
        /// 若尚未启用过滤，则先用「当前存档已解锁且在全局目录内」的全部特技名初始化名单，再并入此项（故未解锁也可手动加入）。
        /// </summary>
        /// <returns>是否已刷新控制侧特技列表</returns>
        public bool AddStuntToDetectionFilter(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return false;
            }

            EnsureStuntUnlockStoreInitialized();
            string name = stuntDisplayName.Trim();
            if (m_StuntDetectionDisplayNameFilter == null)
            {
                m_StuntDetectionDisplayNameFilter = BuildHashSetFromCurrentUnlockedInCatalog();
            }

            m_StuntDetectionDisplayNameFilter.Add(name);
            ApplyEffectiveStuntConfigToControl();
            return true;
        }

        /// <summary>快捷：<see cref="AddStuntToDetectionFilter(string)"/>，参数为资产。</summary>
        public bool AddStuntToDetectionFilter(StuntActionData stunt)
        {
            return stunt != null && AddStuntToDetectionFilter(stunt.stuntDisplayName);
        }

        /// <summary>
        /// 快捷：在当前判定集合上<strong>移除</strong>一个特技显示名。
        /// 若尚未启用过滤，则先用「当前存档已解锁且在全局目录内」的全部特技名初始化名单，再从中移除（进入过滤模式）。
        /// </summary>
        /// <returns>是否已刷新控制侧特技列表</returns>
        public bool RemoveStuntFromDetectionFilter(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return false;
            }

            EnsureStuntUnlockStoreInitialized();
            string name = stuntDisplayName.Trim();
            if (m_StuntDetectionDisplayNameFilter == null)
            {
                m_StuntDetectionDisplayNameFilter = BuildHashSetFromCurrentUnlockedInCatalog();
            }

            m_StuntDetectionDisplayNameFilter.Remove(name);
            ApplyEffectiveStuntConfigToControl();
            return true;
        }

        /// <summary>快捷：<see cref="RemoveStuntFromDetectionFilter(string)"/>，参数为资产。</summary>
        public bool RemoveStuntFromDetectionFilter(StuntActionData stunt)
        {
            return stunt != null && RemoveStuntFromDetectionFilter(stunt.stuntDisplayName);
        }

        #endregion

        #region 判定过滤管理

        /// <summary>
        /// 当前存档已解锁、且出现在全局目录中的特技显示名（用于从未启用过滤时初始化判定名单）。
        /// </summary>
        private HashSet<string> BuildHashSetFromCurrentUnlockedInCatalog()
        {
            var hs = new HashSet<string>(StringComparer.Ordinal);
            if (m_GlobalStuntDatabase == null || m_GlobalStuntDatabase.stuntActions == null)
            {
                return hs;
            }

            LoadUnlockedNamesInto(m_StuntUnlockNameScratch);
            for (int i = 0; i < m_GlobalStuntDatabase.stuntActions.Count; i++)
            {
                StuntActionData stunt = m_GlobalStuntDatabase.stuntActions[i];
                if (stunt == null || string.IsNullOrEmpty(stunt.stuntDisplayName))
                {
                    continue;
                }

                if (m_StuntUnlockNameScratch.Contains(stunt.stuntDisplayName))
                {
                    hs.Add(stunt.stuntDisplayName);
                }
            }

            return hs;
        }

        public bool IsStuntUnlockedInSave(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return false;
            }

            EnsureStuntUnlockStoreInitialized();
            if (!LoadUnlockedNamesInto(m_StuntUnlockNameScratch))
            {
                return false;
            }

            return m_StuntUnlockNameScratch.Contains(stuntDisplayName);
        }

        public List<StuntUnlockTableRow> BuildStuntUnlockTableRows()
        {
            var rows = new List<StuntUnlockTableRow>();
            if (!UsesGlobalStuntSystem || m_GlobalStuntDatabase.stuntActions == null)
            {
                return rows;
            }

            EnsureStuntUnlockStoreInitialized();
            EnsureStuntCompleteReleaseStoreInitialized();
            LoadUnlockedNamesInto(m_StuntUnlockNameScratch);
            LoadCompleteReleaseCountsInto(m_StuntCompleteReleaseCountScratch);

            for (int i = 0; i < m_GlobalStuntDatabase.stuntActions.Count; i++)
            {
                StuntActionData stunt = m_GlobalStuntDatabase.stuntActions[i];
                if (stunt == null)
                {
                    continue;
                }

                bool isUnlocked = !string.IsNullOrEmpty(stunt.stuntDisplayName) &&
                                  m_StuntUnlockNameScratch.Contains(stunt.stuntDisplayName);
                int completeCount = !string.IsNullOrEmpty(stunt.stuntDisplayName) &&
                                    m_StuntCompleteReleaseCountScratch.TryGetValue(stunt.stuntDisplayName, out int storedCount)
                    ? storedCount
                    : 0;
                rows.Add(new StuntUnlockTableRow
                {
                    Stunt = stunt,
                    IsUnlocked = isUnlocked,
                    StuntNameText = isUnlocked ? stunt.stuntDisplayName : LockedStuntTableText,
                    ReleaseInputText = isUnlocked ? stunt.GetReleaseInputDisplayText() : LockedStuntTableText,
                    CompleteReleaseCount = completeCount,
                });
            }

            return rows;
        }

        public bool TryUnlockStunt(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return false;
            }

            EnsureStuntUnlockStoreInitialized();
            LoadUnlockedNamesInto(m_StuntUnlockNameScratch);
            if (!m_StuntUnlockNameScratch.Add(stuntDisplayName))
            {
                return false;
            }

            SaveUnlockedNamesFrom(m_StuntUnlockNameScratch);
            ApplyEffectiveStuntConfigToControl();
            ShowStuntUnlockedInfoTip(stuntDisplayName);
            return true;
        }

        private void ShowStuntUnlockedInfoTip(string stuntDisplayName)
        {
            if (GameEntry.UI == null || string.IsNullOrEmpty(stuntDisplayName))
            {
                return;
            }

            string unlockPrefix = UITranslationEnum.解锁了.ToString();
            string category = UITranslationEnum.特技.ToString();
            string stuntName = stuntDisplayName;
            if (GameEntry.Localization != null)
            {
                string translatedPrefix = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.解锁了);
                if (!string.IsNullOrEmpty(translatedPrefix))
                {
                    unlockPrefix = translatedPrefix;
                }

                string translatedCategory = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.特技);
                if (!string.IsNullOrEmpty(translatedCategory))
                {
                    category = translatedCategory;
                }

                string translatedStuntName = GameEntry.Localization.GetStuntTranslationString(stuntDisplayName);
                if (!string.IsNullOrEmpty(translatedStuntName))
                {
                    stuntName = translatedStuntName;
                }
            }

            GameEntry.UI.ShowInfoMessageList(
                unlockPrefix + category + " " + stuntName,
                StuntUnlockInfoTipDurationSeconds);
        }

        public bool TryRemoveStuntUnlock(string stuntDisplayName)
        {
            if (string.IsNullOrEmpty(stuntDisplayName) || !UsesGlobalStuntSystem)
            {
                return false;
            }

            EnsureStuntUnlockStoreInitialized();
            LoadUnlockedNamesInto(m_StuntUnlockNameScratch);
            if (!m_StuntUnlockNameScratch.Remove(stuntDisplayName))
            {
                return false;
            }

            SaveUnlockedNamesFrom(m_StuntUnlockNameScratch);
            ApplyEffectiveStuntConfigToControl();
            return true;
        }

        private void EnsureStuntUnlockStoreInitialized()
        {
            if (m_StuntUnlockInitialized || !UsesGlobalStuntSystem)
            {
                return;
            }

            m_StuntUnlockInitialized = true;
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                Log.Warning("Setting invalid, stunt unlock init skipped.");
                return;
            }

            if (!setting.HasSetting(StuntUnlockNamesSettingKey))
            {
                SaveUnlockedNamesFrom(new HashSet<string>(StringComparer.Ordinal));
            }
        }

        private bool LoadUnlockedNamesInto(HashSet<string> target)
        {
            target.Clear();
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return false;
            }

            string raw = setting.GetString(StuntUnlockNamesSettingKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
            {
                return true;
            }

            string[] parts = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i]?.Trim();
                if (!string.IsNullOrEmpty(p))
                {
                    target.Add(p);
                }
            }

            return true;
        }

        private void SaveUnlockedNamesFrom(HashSet<string> names)
        {
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return;
            }

            if (names == null || names.Count == 0)
            {
                setting.SetString(StuntUnlockNamesSettingKey, string.Empty);
                setting.Save();
                return;
            }

            var list = new List<string>(names);
            list.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('|');
                }

                sb.Append(list[i]);
            }

            setting.SetString(StuntUnlockNamesSettingKey, sb.ToString());
            setting.Save();
        }

        private void EnsureStuntCompleteReleaseStoreInitialized()
        {
            if (m_StuntCompleteReleaseStoreInitialized || !UsesGlobalStuntSystem)
            {
                return;
            }

            m_StuntCompleteReleaseStoreInitialized = true;
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                Log.Warning("Setting invalid, stunt complete release count init skipped.");
                return;
            }

            if (!setting.HasSetting(StuntCompleteReleaseCountsSettingKey))
            {
                SaveCompleteReleaseCountsFrom(m_StuntCompleteReleaseCountScratch);
            }
        }

        private bool LoadCompleteReleaseCountsInto(Dictionary<string, int> target)
        {
            target.Clear();
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return false;
            }

            string raw = setting.GetString(StuntCompleteReleaseCountsSettingKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
            {
                return true;
            }

            string[] entries = raw.Split(StuntCompleteReleaseCountEntrySeparator);
            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i];
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }

                int pairSep = entry.LastIndexOf(StuntCompleteReleaseCountPairSeparator);
                if (pairSep <= 0 || pairSep >= entry.Length - 1)
                {
                    continue;
                }

                string name = entry.Substring(0, pairSep).Trim();
                string countText = entry.Substring(pairSep + 1).Trim();
                if (string.IsNullOrEmpty(name) || !int.TryParse(countText, out int count) || count <= 0)
                {
                    continue;
                }

                target[name] = count;
            }

            return true;
        }

        private void SaveCompleteReleaseCountsFrom(Dictionary<string, int> counts)
        {
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return;
            }

            if (counts == null || counts.Count == 0)
            {
                setting.SetString(StuntCompleteReleaseCountsSettingKey, string.Empty);
                setting.Save();
                return;
            }

            var names = new List<string>(counts.Keys);
            names.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (!counts.TryGetValue(name, out int count) || count <= 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(StuntCompleteReleaseCountEntrySeparator);
                }

                sb.Append(name);
                sb.Append(StuntCompleteReleaseCountPairSeparator);
                sb.Append(count);
            }

            setting.SetString(StuntCompleteReleaseCountsSettingKey, sb.ToString());
            setting.Save();
        }

        private List<StuntActionData> BuildEffectiveOwnedStuntsList()
        {
            var result = new List<StuntActionData>();
            if (m_GlobalStuntDatabase.stuntActions == null)
            {
                return result;
            }

            LoadUnlockedNamesInto(m_StuntUnlockNameScratch);
            HashSet<string> filter = m_StuntDetectionDisplayNameFilter;

            for (int i = 0; i < m_GlobalStuntDatabase.stuntActions.Count; i++)
            {
                StuntActionData stunt = m_GlobalStuntDatabase.stuntActions[i];
                if (stunt == null)
                {
                    continue;
                }

                string name = stunt.stuntDisplayName;
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                if (filter == null)
                {
                    if (m_StuntUnlockNameScratch.Contains(name))
                    {
                        result.Add(stunt);
                    }
                }
                else
                {
                    if (filter.Contains(name))
                    {
                        result.Add(stunt);
                    }
                }
            }

            return result;
        }

        #endregion
    }
}

