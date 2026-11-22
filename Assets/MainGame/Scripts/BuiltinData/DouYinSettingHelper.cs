//------------------------------------------------------------
// 抖音小游戏 SettingHelper：通过 TTSDK.TTStorage 写入平台本地存储。
// WebGL 真机走 SetStorageSync；Editor / 非 WebGL 由 TTStorage 回退到 PlayerPrefs。
//------------------------------------------------------------

using GameFramework;
using System;
using System.Collections.Generic;
using TTSDK;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 抖音小游戏游戏配置辅助器，接入 <see cref="TTStorage"/>。
    /// </summary>
    public class DouYinSettingHelper : SettingHelperBase
    {
        /// <summary>
        /// 获取游戏配置项数量。
        /// </summary>
        public override int Count
        {
            get
            {
                return -1;
            }
        }

        /// <summary>
        /// 加载游戏配置。
        /// </summary>
        public override bool Load()
        {
            return true;
        }

        /// <summary>
        /// 保存游戏配置。同步存储接口已即时落盘；Editor 回退路径需显式 Save PlayerPrefs。
        /// </summary>
        public override bool Save()
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            PlayerPrefs.Save();
#endif
            return true;
        }

        /// <summary>
        /// 获取所有游戏配置项的名称。
        /// </summary>
        public override string[] GetAllSettingNames()
        {
            Log.Warning("GetAllSettingNames is not supported.");
            return null;
        }

        /// <summary>
        /// 获取所有游戏配置项的名称。
        /// </summary>
        public override void GetAllSettingNames(List<string> results)
        {
            if (results == null)
            {
                throw new GameFrameworkException("Results is invalid.");
            }

            results.Clear();
            Log.Warning("GetAllSettingNames is not supported.");
        }

        /// <summary>
        /// 检查是否存在指定游戏配置项。
        /// </summary>
        public override bool HasSetting(string settingName)
        {
            return TTStorage.HasKeySync(settingName);
        }

        /// <summary>
        /// 移除指定游戏配置项。
        /// </summary>
        public override bool RemoveSetting(string settingName)
        {
            if (!TTStorage.HasKeySync(settingName))
            {
                return false;
            }

            TTStorage.DeleteKeySync(settingName);
            return true;
        }

        /// <summary>
        /// 清空所有游戏配置项。
        /// </summary>
        public override void RemoveAllSettings()
        {
            TTStorage.DeleteAllSync();
        }

        /// <summary>
        /// 从指定游戏配置项中读取布尔值。
        /// </summary>
        public override bool GetBool(string settingName)
        {
            return TTStorage.GetIntSync(settingName, 0) != 0;
        }

        /// <summary>
        /// 从指定游戏配置项中读取布尔值。
        /// </summary>
        public override bool GetBool(string settingName, bool defaultValue)
        {
            return TTStorage.GetIntSync(settingName, defaultValue ? 1 : 0) != 0;
        }

        /// <summary>
        /// 向指定游戏配置项写入布尔值。
        /// </summary>
        public override void SetBool(string settingName, bool value)
        {
            TTStorage.SetIntSync(settingName, value ? 1 : 0);
        }

        /// <summary>
        /// 从指定游戏配置项中读取整数值。
        /// </summary>
        public override int GetInt(string settingName)
        {
            return TTStorage.GetIntSync(settingName, 0);
        }

        /// <summary>
        /// 从指定游戏配置项中读取整数值。
        /// </summary>
        public override int GetInt(string settingName, int defaultValue)
        {
            return TTStorage.GetIntSync(settingName, defaultValue);
        }

        /// <summary>
        /// 向指定游戏配置项写入整数值。
        /// </summary>
        public override void SetInt(string settingName, int value)
        {
            TTStorage.SetIntSync(settingName, value);
        }

        /// <summary>
        /// 从指定游戏配置项中读取浮点数值。
        /// </summary>
        public override float GetFloat(string settingName)
        {
            return TTStorage.GetFloatSync(settingName, 0f);
        }

        /// <summary>
        /// 从指定游戏配置项中读取浮点数值。
        /// </summary>
        public override float GetFloat(string settingName, float defaultValue)
        {
            return TTStorage.GetFloatSync(settingName, defaultValue);
        }

        /// <summary>
        /// 向指定游戏配置项写入浮点数值。
        /// </summary>
        public override void SetFloat(string settingName, float value)
        {
            TTStorage.SetFloatSync(settingName, value);
        }

        /// <summary>
        /// 从指定游戏配置项中读取字符串值。
        /// </summary>
        public override string GetString(string settingName)
        {
            return TTStorage.GetStringSync(settingName, string.Empty);
        }

        /// <summary>
        /// 从指定游戏配置项中读取字符串值。
        /// </summary>
        public override string GetString(string settingName, string defaultValue)
        {
            // jslib 对 null default 不安全；缺省为 null 时用 HasKey 区分「不存在」与空串。
            if (defaultValue == null)
            {
                if (!TTStorage.HasKeySync(settingName))
                {
                    return null;
                }

                return TTStorage.GetStringSync(settingName, string.Empty);
            }

            return TTStorage.GetStringSync(settingName, defaultValue);
        }

        /// <summary>
        /// 向指定游戏配置项写入字符串值。
        /// </summary>
        public override void SetString(string settingName, string value)
        {
            TTStorage.SetStringSync(settingName, value ?? string.Empty);
        }

        /// <summary>
        /// 从指定游戏配置项中读取对象。
        /// </summary>
        public override T GetObject<T>(string settingName)
        {
            return Utility.Json.ToObject<T>(GetString(settingName));
        }

        /// <summary>
        /// 从指定游戏配置项中读取对象。
        /// </summary>
        public override object GetObject(Type objectType, string settingName)
        {
            return Utility.Json.ToObject(objectType, GetString(settingName));
        }

        /// <summary>
        /// 从指定游戏配置项中读取对象。
        /// </summary>
        public override T GetObject<T>(string settingName, T defaultObj)
        {
            string json = GetString(settingName, null);
            if (json == null)
            {
                return defaultObj;
            }

            return Utility.Json.ToObject<T>(json);
        }

        /// <summary>
        /// 从指定游戏配置项中读取对象。
        /// </summary>
        public override object GetObject(Type objectType, string settingName, object defaultObj)
        {
            string json = GetString(settingName, null);
            if (json == null)
            {
                return defaultObj;
            }

            return Utility.Json.ToObject(objectType, json);
        }

        /// <summary>
        /// 向指定游戏配置项写入对象。
        /// </summary>
        public override void SetObject<T>(string settingName, T obj)
        {
            SetString(settingName, Utility.Json.ToJson(obj));
        }

        /// <summary>
        /// 向指定游戏配置项写入对象。
        /// </summary>
        public override void SetObject(string settingName, object obj)
        {
            SetString(settingName, Utility.Json.ToJson(obj));
        }
    }
}
