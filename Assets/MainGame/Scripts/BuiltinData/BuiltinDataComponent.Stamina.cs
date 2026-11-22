//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

using GameFramework;
using System;
using System.Globalization;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BuiltinDataComponent : GameFrameworkComponent
    {
        #region 体力与关卡流程字段

        private const string CurrentLevelIdKey = "CurrentLevelId";
        private const string StaminaSettingKey = "MainGame.Stamina.Current";
        private const string StaminaAnchorUtcTicksKey = "MainGame.Stamina.AnchorUtcTicks";

        [SerializeField]
        private int m_StaminaMax = 30;
        [SerializeField]
        private int m_StaminaCostPerChooseLevel = 1;
        [SerializeField]
        private float m_StaminaRecoverSecondsPerPoint = 300f;

        private int m_StaminaCached;
        private DateTime m_StaminaRegenAnchorUtc;

        #endregion

        #region 体力系统公共接口

        /// <summary>
        /// 按现实时间结算体力恢复（含离线）。通过 GameEntry.Setting（框架 Setting 组件）读写并合并。
        /// </summary>
        public void RefreshStaminaByRealTime()
        {
            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                Log.Error("Setting is invalid, stamina refresh skipped.");
                m_StaminaCached = Mathf.Clamp(m_StaminaCached, 0, Mathf.Max(1, m_StaminaMax));
                m_StaminaRegenAnchorUtc = DateTime.UtcNow;
                return;
            }

            int max = Mathf.Max(1, m_StaminaMax);
            int current = setting.GetInt(StaminaSettingKey, max);
            current = Mathf.Clamp(current, 0, max);

            DateTime now = DateTime.UtcNow;
            DateTime anchor;
            if (!setting.HasSetting(StaminaAnchorUtcTicksKey))
            {
                anchor = now;
                setting.SetString(StaminaAnchorUtcTicksKey, anchor.Ticks.ToString(CultureInfo.InvariantCulture));
                setting.Save();
            }
            else
            {
                long ticks = GetSettingLongTicks(setting, StaminaAnchorUtcTicksKey, now.Ticks);
                anchor = new DateTime(ticks, DateTimeKind.Utc);
            }

            if (current >= max)
            {
                current = max;
                double driftSeconds = (now - anchor).TotalSeconds;
                if (driftSeconds > 1.0 || driftSeconds < 0)
                {
                    anchor = now;
                    setting.SetInt(StaminaSettingKey, max);
                    setting.SetString(StaminaAnchorUtcTicksKey, anchor.Ticks.ToString(CultureInfo.InvariantCulture));
                    setting.Save();
                }

                m_StaminaCached = max;
                m_StaminaRegenAnchorUtc = now;
                return;
            }

            if (m_StaminaRecoverSecondsPerPoint <= 0f)
            {
                m_StaminaCached = current;
                m_StaminaRegenAnchorUtc = anchor;
                return;
            }

            double elapsed = (now - anchor).TotalSeconds;
            if (elapsed < 0)
            {
                anchor = now;
                elapsed = 0;
            }

            int recover = (int)(elapsed / m_StaminaRecoverSecondsPerPoint);
            if (recover > 0)
            {
                int previous = current;
                int newStamina = Mathf.Min(max, current + recover);
                int applied = newStamina - current;
                anchor = anchor.AddSeconds(applied * m_StaminaRecoverSecondsPerPoint);
                current = newStamina;
                setting.SetInt(StaminaSettingKey, current);
                setting.SetString(StaminaAnchorUtcTicksKey, anchor.Ticks.ToString(CultureInfo.InvariantCulture));
                setting.Save();
                NotifyStaminaChanged(previous, current);
            }

            m_StaminaCached = current;
            m_StaminaRegenAnchorUtc = anchor;
        }

        public int GetStaminaMax()
        {
            return Mathf.Max(1, m_StaminaMax);
        }

        public int GetCurrentStamina()
        {
            RefreshStaminaByRealTime();
            return m_StaminaCached;
        }

        /// <summary>
        /// 距离下 1 点体力恢复的剩余秒数；已满则为 0。
        /// </summary>
        public float GetSecondsUntilNextStaminaPoint()
        {
            RefreshStaminaByRealTime();
            if (m_StaminaCached >= GetStaminaMax())
            {
                return 0f;
            }

            if (m_StaminaRecoverSecondsPerPoint <= 0f)
            {
                return 0f;
            }

            DateTime now = DateTime.UtcNow;
            double elapsed = (now - m_StaminaRegenAnchorUtc).TotalSeconds;
            if (elapsed < 0)
            {
                elapsed = 0;
            }

            double mod = elapsed % m_StaminaRecoverSecondsPerPoint;
            if (mod < 1e-6)
            {
                return (float)m_StaminaRecoverSecondsPerPoint;
            }

            return (float)(m_StaminaRecoverSecondsPerPoint - mod);
        }

        /// <summary>
        /// 扣除指定体力；不足或 cost&lt;=0 时分别返回 false / true。
        /// </summary>
        public bool TryConsumeStamina(int cost)
        {
            return TryConsumeStaminaAmount(Mathf.Max(0, cost));
        }

        /// <summary>
        /// 从选关界面进入关卡时扣除体力；不足则返回 false。
        /// </summary>
        public bool TryConsumeStaminaForChooseLevel()
        {
            return TryConsumeStaminaAmount(Mathf.Max(0, m_StaminaCostPerChooseLevel));
        }

        /// <summary>
        /// 根据关卡配置表判断当前体力是否足够进入（不扣除）。
        /// </summary>
        public bool HasEnoughStaminaForLevel(int levelId)
        {
            if (levelId <= 0)
            {
                return true;
            }

            RefreshStaminaByRealTime();
            int cost = GetLevelStaminaCost(levelId);
            if (cost <= 0)
            {
                return true;
            }

            return m_StaminaCached >= cost;
        }

        /// <summary>
        /// 关卡开始时按配置表扣除体力；不足或表无数据时返回 false。
        /// </summary>
        public bool TryConsumeStaminaForLevelStart(int levelId)
        {
            if (levelId <= 0)
            {
                return true;
            }

            int cost = GetLevelStaminaCost(levelId);
            return TryConsumeStaminaAmount(cost);
        }

        /// <summary>
        /// 将体力补至上限并持久化；恢复计时锚点重置为当前 UTC 时间（与已满时逻辑一致）。
        /// </summary>
        public void RefillStaminaToMax()
        {
            int previous = GetCurrentStamina();
            int max = GetStaminaMax();
            DateTime now = DateTime.UtcNow;
            m_StaminaCached = max;
            m_StaminaRegenAnchorUtc = now;

            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                Log.Error("Setting is invalid, RefillStaminaToMax only updated memory cache.");
                NotifyStaminaChanged(previous, max);
                return;
            }

            setting.SetInt(StaminaSettingKey, max);
            setting.SetString(StaminaAnchorUtcTicksKey, now.Ticks.ToString(CultureInfo.InvariantCulture));
            setting.Save();
            NotifyStaminaChanged(previous, max);
        }

        private int GetLevelStaminaCost(int levelId)
        {
            DRGameLevel row = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            if (row == null)
            {
                Log.Warning("GameLevel data row '{0}' not found, or data table is missing. Stamina cost treated as 0.", levelId);
                return 0;
            }

            return Mathf.Max(0, row.Stamina);
        }

        private bool TryConsumeStaminaAmount(int cost)
        {
            RefreshStaminaByRealTime();
            if (cost <= 0)
            {
                return true;
            }

            if (m_StaminaCached < cost)
            {
                return false;
            }

            int previous = m_StaminaCached;
            m_StaminaCached -= cost;
            SettingComponent setting = GameEntry.Setting;
            if (setting != null)
            {
                setting.SetInt(StaminaSettingKey, m_StaminaCached);
                setting.Save();
            }
            else
            {
                Log.Error("Setting is invalid, stamina consume not persisted.");
            }

            NotifyStaminaChanged(previous, m_StaminaCached);
            return true;
        }

        private void NotifyStaminaChanged(int previous, int current)
        {
            if (previous == current || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Fire(this, StaminaChangedEvent.Create(previous, current, GetStaminaMax()));
        }

        private static long GetSettingLongTicks(SettingComponent setting, string key, long defaultValue)
        {
            string s = setting.GetString(key, string.Empty);
            if (string.IsNullOrEmpty(s))
            {
                return defaultValue;
            }

            return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : defaultValue;
        }

        #endregion

        #region 关卡流程辅助

        /// <summary>
        /// 设置当前关卡 Id（选关进入时写入，通关弹窗从此读取并写入持久化后由业务决定是否清空）。仅本次游戏会话有效。
        /// </summary>
        public void SetCurrentLevelId(int levelId)
        {
            m_GlobalTemporatyData[CurrentLevelIdKey] = levelId;
        }

        /// <summary>
        /// 获取当前关卡 Id，未设置或非选关进入时返回 0。
        /// </summary>
        public int GetCurrentLevelId()
        {
            if (m_GlobalTemporatyData.TryGetValue(CurrentLevelIdKey, out object o) && o is int id)
            {
                return id;
            }
            return 0;
        }

        /// <summary>关卡结算金币：通关按配置表奖励，失败为 0。</summary>
        public int ResolveLevelSettlementGold(bool levelSuccess, int tableGoldReward)
        {
            return levelSuccess ? Mathf.Max(0, tableGoldReward) : 0;
        }

        #endregion
    }
}
