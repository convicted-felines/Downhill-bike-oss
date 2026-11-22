using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GameFramework;
using GameFramework.Localization;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{

    public static class SettingExtension
    {


    }

    #region 持久化数据辅助功能

    /// <summary>
    /// 持久化数据导出导入辅助功能
    /// </summary>
    public static class SettingPersistenceExtension
    {
        private const int SettingSnapshotVersion = 1;

        /// <summary>
        /// 将键值集合导出为设置快照 JSON。
        /// </summary>
        public static string ExportSettingsSnapshotJson(IDictionary<string, string> settings)
        {
            StringBuilder jsonBuilder = new StringBuilder(256);
            jsonBuilder.Append("{\n");
            jsonBuilder.Append("    \"version\": ").Append(SettingSnapshotVersion).Append(",\n");
            jsonBuilder.Append("    \"entries\": [\n");

            bool isFirstEntry = true;
            if (settings != null)
            {
                foreach (KeyValuePair<string, string> pair in settings)
                {
                    if (string.IsNullOrEmpty(pair.Key))
                    {
                        continue;
                    }

                    if (!isFirstEntry)
                    {
                        jsonBuilder.Append(",\n");
                    }

                    isFirstEntry = false;
                    jsonBuilder.Append("        {\n");
                    jsonBuilder.Append("            \"key\": ");
                    AppendJsonString(jsonBuilder, pair.Key);
                    jsonBuilder.Append(",\n");
                    jsonBuilder.Append("            \"value\": ");
                    AppendJsonString(jsonBuilder, pair.Value ?? string.Empty);
                    jsonBuilder.Append("\n        }");
                }
            }

            jsonBuilder.Append("\n    ]\n}");
            return jsonBuilder.ToString();
        }

        private static void AppendJsonString(StringBuilder jsonBuilder, string value)
        {
            jsonBuilder.Append('"');
            if (string.IsNullOrEmpty(value))
            {
                jsonBuilder.Append('"');
                return;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                switch (character)
                {
                    case '\\':
                        jsonBuilder.Append("\\\\");
                        break;
                    case '"':
                        jsonBuilder.Append("\\\"");
                        break;
                    case '\b':
                        jsonBuilder.Append("\\b");
                        break;
                    case '\f':
                        jsonBuilder.Append("\\f");
                        break;
                    case '\n':
                        jsonBuilder.Append("\\n");
                        break;
                    case '\r':
                        jsonBuilder.Append("\\r");
                        break;
                    case '\t':
                        jsonBuilder.Append("\\t");
                        break;
                    default:
                        if (character < 32)
                        {
                            jsonBuilder.Append("\\u");
                            jsonBuilder.Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            jsonBuilder.Append(character);
                        }

                        break;
                }
            }

            jsonBuilder.Append('"');
        }

        /// <summary>
        /// 解析设置快照 JSON 到目标键值集合。
        /// </summary>
        public static bool TryParseSettingsSnapshotJson(string json, IDictionary<string, string> settings)
        {
            if (settings == null || string.IsNullOrEmpty(json))
            {
                return false;
            }

            GameFrameworkJsonHelperBootstrap.EnsureJsonHelper();

            SettingSnapshotPayload payload = null;
            try
            {
                payload = Utility.Json.ToObject<SettingSnapshotPayload>(json);
            }
            catch (Exception exception)
            {
                Log.Warning("Parse settings snapshot json failed, exception '{0}'.", exception);
                return false;
            }

            if (payload == null)
            {
                return false;
            }

            settings.Clear();
            List<SettingSnapshotEntry> entries = payload.entries ?? new List<SettingSnapshotEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                SettingSnapshotEntry entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.key))
                {
                    continue;
                }

                settings[entry.key] = entry.value ?? string.Empty;
            }

            return true;
        }

        /// <summary>
        /// 导出当前全部本地持久化数据为 JSON 字符串。
        /// </summary>
        public static string ExportAllSettingsJson(this SettingComponent settingComponent)
        {
            if (settingComponent == null || settingComponent.Count < 0)
            {
                return ExportSettingsSnapshotJson(null);
            }

            string[] settingNames = settingComponent.GetAllSettingNames();
            if (settingNames == null || settingNames.Length == 0)
            {
                return ExportSettingsSnapshotJson(null);
            }

            Dictionary<string, string> settings = new Dictionary<string, string>(settingNames.Length, StringComparer.Ordinal);
            for (int i = 0; i < settingNames.Length; i++)
            {
                string settingName = settingNames[i];
                if (string.IsNullOrEmpty(settingName))
                {
                    continue;
                }

                settings[settingName] = settingComponent.GetString(settingName, string.Empty) ?? string.Empty;
            }

            return ExportSettingsSnapshotJson(settings);
        }

        /// <summary>
        /// 将 JSON 中的全部数据强制覆盖到当前本地持久化数据。
        /// </summary>
        public static SettingSnapshotImportResult ImportAllSettingsJson(this SettingComponent settingComponent, string json, bool clearExistingSettings = true)
        {
            SettingSnapshotImportResult result = new SettingSnapshotImportResult();
            if (settingComponent == null || settingComponent.Count < 0 || string.IsNullOrEmpty(json))
            {
                return result;
            }

            Dictionary<string, string> importedSettings = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!TryParseSettingsSnapshotJson(json, importedSettings))
            {
                return result;
            }

            if (clearExistingSettings)
            {
                result.RemovedCount = settingComponent.Count > 0 ? settingComponent.Count : 0;
                settingComponent.RemoveAllSettings();
            }

            foreach (KeyValuePair<string, string> pair in importedSettings)
            {
                if (string.IsNullOrEmpty(pair.Key))
                {
                    continue;
                }

                settingComponent.SetString(pair.Key, pair.Value ?? string.Empty);
                result.ImportedCount++;
            }

            result.Succeeded = true;
            return result;
        }

        [Serializable]
        public sealed class SettingSnapshotPayload
        {
            public int version = SettingSnapshotVersion;
            public List<SettingSnapshotEntry> entries = new List<SettingSnapshotEntry>();
        }

        [Serializable]
        public sealed class SettingSnapshotEntry
        {
            public string key;
            public string value;
        }
    }

    public struct SettingSnapshotImportResult
    {
        public int ImportedCount;
        public int RemovedCount;
        public bool Succeeded;
    }

    #endregion

    #region 车手数据

    /// <summary>
    /// 商店与车手/车辆装备（持久化键见 <see cref="Constant.Setting"/>）。
    /// </summary>
    public static class PlayerLoadoutExtension
    {
        public const string GoodsTypeBike = "车辆";
        public const string GoodsTypeCyclist = "角色";
        public const string GoodsTypeAccessory = "饰品";
        public const string CurrencyMoney = "货币";
        public const string CurrencyRewardedAd = "广告次数";

        /// <summary>
        /// 激励视频展示：由广告 SDK 接入时赋值；参数为商店行 Id 与完成回调（true 表示应发放奖励）。
        /// </summary>
        public static Action<int, Action<bool>> CustomShowRewardedAdForShop;

        /// <summary>
        /// 拥有状态或装备发生变化时触发（购买、广告发奖、装备成功）。
        /// </summary>
        public static event Action LoadoutChanged;

        private static void NotifyLoadoutChanged()
        {
            LoadoutChanged?.Invoke();
        }

        public static void EnsureDefaults()
        {
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                return;
            }

            bool changed = false;
            if (string.IsNullOrEmpty(s.GetString(Constant.Setting.PlayerOwnedBikeIds, string.Empty)))
            {
                s.SetCloudSyncedString(Constant.Setting.PlayerOwnedBikeIds, "1");
                changed = true;
            }

            if (string.IsNullOrEmpty(s.GetString(Constant.Setting.PlayerOwnedCyclistIds, string.Empty)))
            {
                s.SetCloudSyncedString(Constant.Setting.PlayerOwnedCyclistIds, "1");
                changed = true;
            }

            if (!s.HasSetting(Constant.Setting.PlayerOwnedAccessoryIds))
            {
                s.SetCloudSyncedString(Constant.Setting.PlayerOwnedAccessoryIds, string.Empty);
                changed = true;
            }

            // 角色默认装备（Cyclist.InitialEquipment）视为已获得，商店无需再购买。
            if (EnsureInitialEquipmentAccessoriesOwned(s))
            {
                changed = true;
            }

            if (changed)
            {
                s.Save();
            }
        }

        /// <summary>
        /// 将所有角色 <see cref="DRCyclist.InitialEquipment"/> 中的饰品写入已拥有列表（幂等）。
        /// </summary>
        private static bool EnsureInitialEquipmentAccessoriesOwned(SettingComponent s)
        {
            if (s == null || GameEntry.DataTable == null)
            {
                return false;
            }

            var cyclistTable = GameEntry.DataTable.GetDataTable<DRCyclist>();
            if (cyclistTable == null)
            {
                return false;
            }

            HashSet<int> owned = ParseIdSet(s.GetString(Constant.Setting.PlayerOwnedAccessoryIds, string.Empty));
            bool changed = false;
            DRCyclist[] rows = cyclistTable.GetAllDataRows();
            for (int i = 0; i < rows.Length; i++)
            {
                DRCyclist row = rows[i];
                if (row == null)
                {
                    continue;
                }

                foreach (int accessoryId in ParseInitialEquipmentIdSet(row.Id))
                {
                    if (owned.Add(accessoryId))
                    {
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                s.SetCloudSyncedString(Constant.Setting.PlayerOwnedAccessoryIds, JoinIdSet(owned));
            }

            return changed;
        }

        public static string GetEquippedAccessoryIdsSettingKey(int cyclistTableId)
        {
            return string.Format(CultureInfo.InvariantCulture, Constant.Setting.PlayerEquippedAccessoryIdsKeyFormat, cyclistTableId);
        }

        private static int ResolveAccessoryCyclistTableId(int cyclistTableId)
        {
            return cyclistTableId > 0 ? cyclistTableId : GetEquippedCyclistId();
        }

        public static int GetEquippedBikeId()
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetInt(Constant.Setting.PlayerEquippedBikeId, 1)
                : 1;
        }

        public static int GetEquippedCyclistId()
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetInt(Constant.Setting.PlayerEquippedCyclistId, 1)
                : 1;
        }

        public static bool IsBikeOwned(int bikeId)
        {
            return ParseIdSet(GetOwnedBikeIdsRaw()).Contains(bikeId);
        }

        public static bool IsCyclistOwned(int cyclistId)
        {
            return ParseIdSet(GetOwnedCyclistIdsRaw()).Contains(cyclistId);
        }

        public static bool IsAccessoryOwned(int accessoryId)
        {
            return ParseIdSet(GetOwnedAccessoryIdsRaw()).Contains(accessoryId);
        }

        public static bool IsAccessoryEquipped(int accessoryId)
        {
            return IsAccessoryEquipped(accessoryId, GetEquippedCyclistId());
        }

        public static bool IsAccessoryEquipped(int accessoryId, int cyclistTableId)
        {
            return ParseIdSet(GetEquippedAccessoryIdsRaw(ResolveAccessoryCyclistTableId(cyclistTableId))).Contains(accessoryId);
        }

        public static List<int> GetEquippedAccessoryIds()
        {
            return GetEquippedAccessoryIds(GetEquippedCyclistId());
        }

        public static List<int> GetEquippedAccessoryIds(int cyclistTableId)
        {
            List<int> list = new List<int>(ParseIdSet(GetEquippedAccessoryIdsRaw(ResolveAccessoryCyclistTableId(cyclistTableId))));
            list.Sort();
            return list;
        }

        /// <summary>
        /// 不写入存档：基于当前已装备饰品，模拟装备指定饰品后的 Id 列表（同槽位类型互斥），用于商店未拥有商品的预览。
        /// </summary>
        /// <param name="cyclistTableId">当前预览或装备中的角色（Cyclist 表 Id）；与角色限制列一致。</param>
        public static bool TryBuildAccessoryEquipPreviewList(int accessoryTableId, int cyclistTableId, out List<int> previewIds, out string errorMessage)
        {
            previewIds = null;
            errorMessage = null;
            DRAccessories drAccessory = GameEntry.DataTable != null ? GameEntry.DataTable.GetDataRow<DRAccessories>(accessoryTableId) : null;
            if (drAccessory == null)
            {
                errorMessage = "饰品配置不存在";
                return false;
            }

            if (!AccessoryConfigUtility.IsAccessoryAllowedForCyclist(drAccessory, cyclistTableId))
            {
                errorMessage = "该饰品无法装备到当前角色";
                return false;
            }

            HashSet<int> equipped = ParseIdSet(GetEquippedAccessoryIdsRaw(cyclistTableId));
            List<int> incompatibleEquipped = new List<int>();
            foreach (int equippedId in equipped)
            {
                DRAccessories equippedRow = GameEntry.DataTable != null ? GameEntry.DataTable.GetDataRow<DRAccessories>(equippedId) : null;
                if (equippedRow != null && !AccessoryConfigUtility.IsAccessoryAllowedForCyclist(equippedRow, cyclistTableId))
                {
                    incompatibleEquipped.Add(equippedId);
                }
            }

            for (int i = 0; i < incompatibleEquipped.Count; i++)
            {
                equipped.Remove(incompatibleEquipped[i]);
            }
            AccessoryType targetType = AccessoryConfigUtility.ParseAccessoryType(drAccessory.Type);
            if (targetType != AccessoryType.Unknown)
            {
                List<int> removeList = new List<int>();
                foreach (int equippedId in equipped)
                {
                    DRAccessories equippedRow = GameEntry.DataTable != null ? GameEntry.DataTable.GetDataRow<DRAccessories>(equippedId) : null;
                    if (equippedRow == null)
                    {
                        continue;
                    }

                    if (AccessoryConfigUtility.ParseAccessoryType(equippedRow.Type) == targetType)
                    {
                        removeList.Add(equippedId);
                    }
                }

                for (int i = 0; i < removeList.Count; i++)
                {
                    equipped.Remove(removeList[i]);
                }
            }

            equipped.Add(accessoryTableId);
            previewIds = new List<int>(equipped);
            previewIds.Sort();
            return true;
        }

        public static bool IsShopContentOwned(DRShop shop)
        {
            if (shop == null)
            {
                return false;
            }

            switch (shop.GoodsType)
            {
                case GoodsTypeBike:
                    return IsBikeOwned(shop.GoodsId);
                case GoodsTypeCyclist:
                    return IsCyclistOwned(shop.GoodsId);
                case GoodsTypeAccessory:
                    return IsAccessoryOwned(shop.GoodsId);
                default:
                    return false;
            }
        }

        private static string GetShopRewardedAdWatchedKey(int shopRowId)
        {
            return string.Format(CultureInfo.InvariantCulture, Constant.Setting.ShopRewardedAdWatchedKeyFormat, shopRowId);
        }

        /// <summary>
        /// 商店行（激励广告货币）已累计成功观看次数，持久化；达到 <see cref="DRShop.Price"/> 次后发放商品并清零。
        /// </summary>
        public static int GetRewardedAdWatchedCount(int shopRowId)
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetInt(GetShopRewardedAdWatchedKey(shopRowId), 0)
                : 0;
        }

        /// <summary>
        /// 激励广告商品所需观看次数；<c>DRShop.Price</c> 表示次数，至少为 1。
        /// </summary>
        public static int GetRewardedAdRequiredCount(DRShop shop)
        {
            if (shop == null || shop.CurrencyType != CurrencyRewardedAd)
            {
                return 0;
            }

            return Mathf.Max(1, shop.Price);
        }

        private static void SetRewardedAdWatchedCount(int shopRowId, int count)
        {
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                return;
            }

            s.SetCloudSyncedInt(GetShopRewardedAdWatchedKey(shopRowId), Mathf.Max(0, count));
            s.Save();
        }

        private static void ClearRewardedAdWatchedCount(int shopRowId)
        {
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                return;
            }

            string key = GetShopRewardedAdWatchedKey(shopRowId);
            if (s.HasSetting(key))
            {
                s.RemoveSetting(key);
            }

            s.Save();
        }

        /// <summary>
        /// 按商品类型与配置表 Id 写入当前装备并 <see cref="SettingComponent.Save"/>（需已拥有对应内容）。
        /// </summary>
        public static bool TryEquipOwnedGoods(string goodsType, int goodsId, out string errorMessage, int accessoryTargetCyclistTableId = 0)
        {
            errorMessage = null;
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                errorMessage = "设置无效";
                return false;
            }

            switch (goodsType)
            {
                case GoodsTypeBike:
                    if (!IsBikeOwned(goodsId))
                    {
                        errorMessage = "未拥有该车辆";
                        return false;
                    }

                    s.SetCloudSyncedInt(Constant.Setting.PlayerEquippedBikeId, goodsId);
                    s.Save();
                    NotifyLoadoutChanged();
                    return true;
                case GoodsTypeCyclist:
                    if (!IsCyclistOwned(goodsId))
                    {
                        errorMessage = "未拥有该车手";
                        return false;
                    }

                    s.SetCloudSyncedInt(Constant.Setting.PlayerEquippedCyclistId, goodsId);
                    s.Save();
                    NotifyLoadoutChanged();
                    return true;
                case GoodsTypeAccessory:
                    if (!IsAccessoryOwned(goodsId))
                    {
                        errorMessage = "未拥有该饰品";
                        return false;
                    }

                    DRAccessories drAccessory = GameEntry.DataTable != null ? GameEntry.DataTable.GetDataRow<DRAccessories>(goodsId) : null;
                    if (drAccessory == null)
                    {
                        errorMessage = "饰品配置不存在";
                        return false;
                    }

                    int targetCyclistTableId = ResolveAccessoryCyclistTableId(accessoryTargetCyclistTableId);
                    if (!AccessoryConfigUtility.IsAccessoryAllowedForCyclist(drAccessory, targetCyclistTableId))
                    {
                        errorMessage = "该饰品无法装备到当前角色";
                        return false;
                    }

                    HashSet<int> equipped = ParseIdSet(GetEquippedAccessoryIdsRaw(targetCyclistTableId));
                    AccessoryType targetType = AccessoryConfigUtility.ParseAccessoryType(drAccessory.Type);
                    if (targetType != AccessoryType.Unknown)
                    {
                        List<int> removeList = new List<int>();
                        foreach (int equippedId in equipped)
                        {
                            DRAccessories equippedRow = GameEntry.DataTable != null ? GameEntry.DataTable.GetDataRow<DRAccessories>(equippedId) : null;
                            if (equippedRow == null)
                            {
                                continue;
                            }

                            if (AccessoryConfigUtility.ParseAccessoryType(equippedRow.Type) == targetType)
                            {
                                removeList.Add(equippedId);
                            }
                        }

                        for (int i = 0; i < removeList.Count; i++)
                        {
                            equipped.Remove(removeList[i]);
                        }
                    }

                    equipped.Add(goodsId);
                    s.SetCloudSyncedString(GetEquippedAccessoryIdsSettingKey(targetCyclistTableId), JoinIdSet(equipped));
                    s.Save();
                    NotifyLoadoutChanged();
                    return true;
                default:
                    errorMessage = "未知商品类型";
                    return false;
            }
        }

        public static bool TryEquipShopContent(DRShop shop, out string errorMessage, int accessoryTargetCyclistTableId = 0)
        {
            errorMessage = null;
            if (shop == null)
            {
                errorMessage = "无效商品";
                return false;
            }

            return TryEquipOwnedGoods(shop.GoodsType, shop.GoodsId, out errorMessage, accessoryTargetCyclistTableId);
        }

        /// <summary>
        /// 从当前装备的饰品 Id 列表中移除指定配置表 Id 并持久化。
        /// 衣服 / 裤子为必穿槽位，不允许卸下（只能同类型替换）。
        /// </summary>
        public static bool TryUnequipOwnedAccessory(int accessoryTableId, out string errorMessage, int cyclistTableId = 0)
        {
            errorMessage = null;
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                errorMessage = "设置无效";
                return false;
            }

            if (AccessoryConfigUtility.IsRequiredWearSlot(accessoryTableId))
            {
                errorMessage = "衣服和裤子只能替换，不能卸下";
                return false;
            }

            int targetCyclistTableId = ResolveAccessoryCyclistTableId(cyclistTableId);
            HashSet<int> equipped = ParseIdSet(GetEquippedAccessoryIdsRaw(targetCyclistTableId));
            if (!equipped.Remove(accessoryTableId))
            {
                errorMessage = "未装备该饰品";
                return false;
            }

            s.SetCloudSyncedString(GetEquippedAccessoryIdsSettingKey(targetCyclistTableId), JoinIdSet(equipped));
            s.Save();
            NotifyLoadoutChanged();
            return true;
        }

        public static bool TryPurchaseWithMoney(int shopId, out string errorMessage)
        {
            errorMessage = null;
            DRShop shop = GameEntry.DataTable.GetDataRow<DRShop>(shopId);
            if (shop == null)
            {
                errorMessage = "无效商品";
                return false;
            }

            if (shop.CurrencyType != CurrencyMoney)
            {
                errorMessage = "该商品不支持金币购买";
                return false;
            }

            if (IsShopContentOwned(shop))
            {
                errorMessage = "已拥有";
                return false;
            }

            if (!GameEntry.Setting.TrySpendGameGold(shop.Price))
            {
                errorMessage = "金币不足";
                return false;
            }

            GrantShopContent(shop);
            NotifyLoadoutChanged();
            ProgressObserverBridge.NotifyShopPurchaseCompleted(shopId);
            return true;
        }

        /// <summary>
        /// 激励视频一次完整播放后的回调：对广告货币商品累加观看次数，达到 <see cref="DRShop.Price"/> 次后发放并清除进度。
        /// </summary>
        public static void CompleteRewardedPurchase(int shopId)
        {
            DRShop shop = GameEntry.DataTable.GetDataRow<DRShop>(shopId);
            if (shop == null)
            {
                Log.Warning("CompleteRewardedPurchase: invalid shop id {0}.", shopId);
                return;
            }

            if (shop.CurrencyType != CurrencyRewardedAd)
            {
                Log.Warning("CompleteRewardedPurchase: shop {0} is not rewarded-ad currency.", shopId);
                return;
            }

            if (IsShopContentOwned(shop))
            {
                ClearRewardedAdWatchedCount(shopId);
                return;
            }

            int required = GetRewardedAdRequiredCount(shop);
            int watched = GetRewardedAdWatchedCount(shopId) + 1;
            SetRewardedAdWatchedCount(shopId, watched);

            if (watched >= required)
            {
                GrantShopContent(shop);
                ClearRewardedAdWatchedCount(shopId);
                ProgressObserverBridge.NotifyShopPurchaseCompleted(shopId);
            }

            NotifyLoadoutChanged();
        }

        /// <summary>
        /// 请求播放激励视频；接入 SDK 后由 <see cref="CustomShowRewardedAdForShop"/> 展示，成功时须调用 <see cref="CompleteRewardedPurchase"/>。
        /// </summary>
        public static void RequestRewardedAdForShop(int shopId)
        {
            if (CustomShowRewardedAdForShop != null)
            {
                CustomShowRewardedAdForShop(shopId, success =>
                {
                    if (success)
                    {
                        CompleteRewardedPurchase(shopId);
                    }
                });
                return;
            }

            Log.Warning("激励视频未接入：请设置 PlayerLoadoutExtension.CustomShowRewardedAdForShop，或在回调中调用 CompleteRewardedPurchase({0})。", shopId);
        }

        private static void GrantShopContent(DRShop shop)
        {
            SettingComponent s = GameEntry.Setting;
            if (s == null)
            {
                return;
            }

            switch (shop.GoodsType)
            {
                case GoodsTypeBike:
                    AddToOwnedSet(s, Constant.Setting.PlayerOwnedBikeIds, shop.GoodsId);
                    break;
                case GoodsTypeCyclist:
                    AddToOwnedSet(s, Constant.Setting.PlayerOwnedCyclistIds, shop.GoodsId);
                    break;
                case GoodsTypeAccessory:
                    AddToOwnedSet(s, Constant.Setting.PlayerOwnedAccessoryIds, shop.GoodsId);
                    break;
            }

            s.Save();
        }

        private static void AddToOwnedSet(SettingComponent s, string key, int id)
        {
            HashSet<int> set = ParseIdSet(s.GetString(key, string.Empty));
            set.Add(id);
            s.SetCloudSyncedString(key, JoinIdSet(set));
        }

        private static string GetOwnedBikeIdsRaw()
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedBikeIds, "1")
                : "1";
        }

        private static string GetOwnedCyclistIdsRaw()
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedCyclistIds, "1")
                : "1";
        }

        private static string GetOwnedAccessoryIdsRaw()
        {
            return GameEntry.Setting != null
                ? GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedAccessoryIds, string.Empty)
                : string.Empty;
        }

        private static string GetEquippedAccessoryIdsRaw(int cyclistTableId)
        {
            if (GameEntry.Setting == null)
            {
                return JoinIdSet(ParseInitialEquipmentIdSet(cyclistTableId));
            }

            string key = GetEquippedAccessoryIdsSettingKey(cyclistTableId);
            if (GameEntry.Setting.HasSetting(key))
            {
                return GameEntry.Setting.GetString(key, string.Empty);
            }

            // 尚无该角色饰品装配存档时，回退到 Cyclist.InitialEquipment（/ 分隔）。
            return JoinIdSet(ParseInitialEquipmentIdSet(cyclistTableId));
        }

        private static Dictionary<int, HashSet<int>> s_InitialEquipmentCache;

        /// <summary>
        /// 解析 <see cref="DRCyclist.InitialEquipment"/>：以 / 分隔饰品 Id；同饰品类型（槽位）冲突时只保留先出现的，并打 Error 提示改表。结果按角色 Id 缓存（DataTable 未就绪时不缓存）。
        /// </summary>
        private static HashSet<int> ParseInitialEquipmentIdSet(int cyclistTableId)
        {
            if (s_InitialEquipmentCache != null
                && s_InitialEquipmentCache.TryGetValue(cyclistTableId, out HashSet<int> cached))
            {
                return cached;
            }

            HashSet<int> result = new HashSet<int>();
            if (cyclistTableId <= 0)
            {
                CacheInitialEquipment(cyclistTableId, result);
                return result;
            }

            if (GameEntry.DataTable == null)
            {
                return result;
            }

            var cyclistTable = GameEntry.DataTable.GetDataTable<DRCyclist>();
            if (cyclistTable == null)
            {
                return result;
            }

            DRCyclist cyclistRow = GameEntry.DataTable.GetDataRow<DRCyclist>(cyclistTableId);
            if (cyclistRow == null || string.IsNullOrWhiteSpace(cyclistRow.InitialEquipment))
            {
                CacheInitialEquipment(cyclistTableId, result);
                return result;
            }

            Dictionary<AccessoryType, int> occupiedSlots = new Dictionary<AccessoryType, int>();
            string[] parts = cyclistRow.InitialEquipment.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (string.IsNullOrEmpty(part))
                {
                    continue;
                }

                if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int accessoryId) || accessoryId <= 0)
                {
                    Log.Error(
                        "Cyclist Id={0} 的 InitialEquipment 含无效饰品 Id「{1}」，请修改 Cyclist 表配置。",
                        cyclistTableId.ToString(CultureInfo.InvariantCulture),
                        part);
                    continue;
                }

                DRAccessories accessoryRow = GameEntry.DataTable.GetDataRow<DRAccessories>(accessoryId);
                if (accessoryRow == null)
                {
                    Log.Error(
                        "Cyclist Id={0} 的 InitialEquipment 引用了不存在的饰品 Id={1}，请修改 Cyclist 表配置。",
                        cyclistTableId.ToString(CultureInfo.InvariantCulture),
                        accessoryId.ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                AccessoryType accessoryType = AccessoryConfigUtility.ParseAccessoryType(accessoryRow.Type);
                if (accessoryType != AccessoryType.Unknown
                    && occupiedSlots.TryGetValue(accessoryType, out int firstAccessoryId))
                {
                    Log.Error(
                        "Cyclist Id={0} 的 InitialEquipment 槽位冲突：饰品类型「{1}」已由 Id={2} 占用，跳过 Id={3}。请修改 Cyclist 表 InitialEquipment（同槽位只保留一个）。",
                        cyclistTableId.ToString(CultureInfo.InvariantCulture),
                        accessoryRow.Type,
                        firstAccessoryId.ToString(CultureInfo.InvariantCulture),
                        accessoryId.ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                if (accessoryType != AccessoryType.Unknown)
                {
                    occupiedSlots[accessoryType] = accessoryId;
                }

                result.Add(accessoryId);
            }

            CacheInitialEquipment(cyclistTableId, result);
            return result;
        }

        private static void CacheInitialEquipment(int cyclistTableId, HashSet<int> ids)
        {
            if (s_InitialEquipmentCache == null)
            {
                s_InitialEquipmentCache = new Dictionary<int, HashSet<int>>();
            }

            s_InitialEquipmentCache[cyclistTableId] = ids;
        }

        private static HashSet<int> ParseIdSet(string csv)
        {
            HashSet<int> set = new HashSet<int>();
            if (string.IsNullOrEmpty(csv))
            {
                return set;
            }

            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    set.Add(id);
                }
            }

            return set;
        }

        private static string JoinIdSet(HashSet<int> set)
        {
            List<int> list = new List<int>(set);
            list.Sort();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(list[i].ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }


        /// <summary>
        /// 当前持有游戏金币（持久化）。
        /// </summary>
        public static int GetGameGold(this SettingComponent settingComponent)
        {
            return Mathf.Max(0, settingComponent.GetInt(Constant.Setting.GameGold, 0));
        }

        /// <summary>
        /// 增加游戏金币并持久化。
        /// </summary>
        public static void AddGameGold(this SettingComponent settingComponent,int delta)
        {
            if (delta <= 0)
            {
                return;
            }

            int previous = GetGameGold(settingComponent);
            int next = previous + delta;
            if (next > int.MaxValue)
            {
                next = int.MaxValue;
            }

            if (next == previous)
            {
                return;
            }

            settingComponent.SetCloudSyncedInt(Constant.Setting.GameGold, next);
            settingComponent.Save();
            NotifyGameGoldChanged(settingComponent, previous, next);
        }

        /// <summary>
        /// 尝试扣除游戏金币并持久化；余额不足时返回 false。
        /// </summary>
        public static bool TrySpendGameGold(this SettingComponent settingComponent,int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            int previous = GetGameGold(settingComponent);
            if (previous < amount)
            {
                return false;
            }

            int next = previous - amount;
            settingComponent.SetCloudSyncedInt(Constant.Setting.GameGold, next);
            settingComponent.Save();
            NotifyGameGoldChanged(settingComponent, previous, next);
            return true;
        }

        private static void NotifyGameGoldChanged(SettingComponent settingComponent, int previous, int current)
        {
            if (previous == current || settingComponent == null || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Fire(settingComponent, GameGoldChangedEvent.Create(previous, current));
        }

    }

    #endregion

    #region 关卡进度

    /// <summary>
    /// 关卡通关进度（持久化键见 <see cref="Constant.Setting.LevelCompletedIds"/>）。
    /// </summary>
    public static class LevelProgressExtension
    {
        /// <summary>
        /// 指定关卡是否已通关。
        /// </summary>
        public static bool IsLevelCompleted(this SettingComponent settingComponent, int levelId)
        {
            if (settingComponent == null || levelId <= 0)
            {
                return false;
            }

            return ParseIdSet(settingComponent.GetString(Constant.Setting.LevelCompletedIds, string.Empty)).Contains(levelId);
        }

        /// <summary>
        /// 标记指定关卡已通关并持久化。
        /// </summary>
        public static void MarkLevelCompleted(this SettingComponent settingComponent, int levelId)
        {
            if (settingComponent == null || levelId <= 0)
            {
                return;
            }

            HashSet<int> completedIds = ParseIdSet(settingComponent.GetString(Constant.Setting.LevelCompletedIds, string.Empty));
            if (!completedIds.Add(levelId))
            {
                return;
            }

            settingComponent.SetCloudSyncedString(Constant.Setting.LevelCompletedIds, JoinIdSet(completedIds));
            settingComponent.Save();
        }

        private static HashSet<int> ParseIdSet(string csv)
        {
            HashSet<int> set = new HashSet<int>();
            if (string.IsNullOrEmpty(csv))
            {
                return set;
            }

            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    set.Add(id);
                }
            }

            return set;
        }

        private static string JoinIdSet(HashSet<int> set)
        {
            List<int> list = new List<int>(set);
            list.Sort();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(list[i].ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }
    }

    #endregion

    #region 云同步
    /// <summary>
    /// 云同步扩展功能
    /// </summary>
    public static class SettingCloudSyncExtension
    {
        private const int CloudSyncVersion = 1;
        private static CloudSyncRuntimeOptions s_RuntimeOptions = CloudSyncRuntimeOptions.Default;

        public static CloudSyncRuntimeOptions RuntimeOptions => s_RuntimeOptions;

        /// <summary>
        /// 设置云同步运行时选项。
        /// </summary>
        public static void ConfigureCloudSyncRuntime(CloudSyncRuntimeOptions options)
        {
            s_RuntimeOptions = options.Normalize();
        }

        /// <summary>
        /// 将指定键登记到云同步注册表。
        /// </summary>
        public static void TrackCloudSyncedKey(this SettingComponent settingComponent, string settingKey, string valueType)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return;
            }

            CloudSyncRegistry registry = LoadRegistry(settingComponent);
            registry.Upsert(settingKey, CommonUtility.NormalizeSettingValueType(valueType));
            SaveRegistry(settingComponent, registry);
        }

        /// <summary>
        /// 仅在键已存在时登记到云同步注册表。
        /// </summary>
        public static void TrackCloudSyncedKeyIfExists(this SettingComponent settingComponent, string settingKey, string valueType)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey) || !settingComponent.HasSetting(settingKey))
            {
                return;
            }

            TrackCloudSyncedKey(settingComponent, settingKey, valueType);
        }

        /// <summary>
        /// 写入布尔值并尝试登记云同步。
        /// </summary>
        public static void SetCloudSyncedBool(this SettingComponent settingComponent, string settingKey, bool value)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return;
            }

            TrySetCloudSyncedValue(settingComponent, settingKey, "bool");
            settingComponent.SetBool(settingKey, value);
            MarkCloudSyncPendingUpload(settingComponent);
        }

        /// <summary>
        /// 写入整型值并尝试登记云同步。
        /// </summary>
        public static void SetCloudSyncedInt(this SettingComponent settingComponent, string settingKey, int value)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return;
            }

            TrySetCloudSyncedValue(settingComponent, settingKey, "int");
            settingComponent.SetInt(settingKey, value);
            MarkCloudSyncPendingUpload(settingComponent);
        }

        /// <summary>
        /// 写入浮点值并尝试登记云同步。
        /// </summary>
        public static void SetCloudSyncedFloat(this SettingComponent settingComponent, string settingKey, float value)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return;
            }

            TrySetCloudSyncedValue(settingComponent, settingKey, "float");
            settingComponent.SetFloat(settingKey, value);
            MarkCloudSyncPendingUpload(settingComponent);
        }

        /// <summary>
        /// 写入字符串并尝试登记云同步。
        /// </summary>
        public static void SetCloudSyncedString(this SettingComponent settingComponent, string settingKey, string value)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return;
            }

            TrySetCloudSyncedValue(settingComponent, settingKey, "string");
            settingComponent.SetString(settingKey, value ?? string.Empty);
            MarkCloudSyncPendingUpload(settingComponent);
        }

        /// <summary>
        /// 删除本地键并从云同步注册表中移除。
        /// </summary>
        public static bool RemoveCloudSyncedKey(this SettingComponent settingComponent, string settingKey)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return false;
            }

            bool removed = false;
            if (settingComponent.HasSetting(settingKey))
            {
                settingComponent.RemoveSetting(settingKey);
                removed = true;
            }

            CloudSyncRegistry registry = LoadRegistry(settingComponent);
            if (registry.Remove(settingKey))
            {
                SaveRegistry(settingComponent, registry);
                removed = true;
            }

            if (removed)
            {
                MarkCloudSyncPendingUpload(settingComponent);
            }

            return removed;
        }

        /// <summary>
        /// 导出当前可同步键为云端 JSON。
        /// </summary>
        public static string ExportCloudSyncJson(this SettingComponent settingComponent)
        {
            if (!s_RuntimeOptions.EnableCloudSync)
            {
                return "{\"version\":1,\"entries\":[]}";
            }

            if (settingComponent == null)
            {
                return "{\"version\":1,\"entries\":[]}";
            }

            CloudSyncRegistry registry = LoadRegistry(settingComponent);
            CloudSyncPayload payload = new CloudSyncPayload { version = CloudSyncVersion };
            bool registryChanged = false;

            for (int i = registry.entries.Count - 1; i >= 0; i--)
            {
                CloudSyncRegistryEntry item = registry.entries[i];
                if (string.IsNullOrEmpty(item.key))
                {
                    registry.entries.RemoveAt(i);
                    registryChanged = true;
                    continue;
                }

                if (!settingComponent.HasSetting(item.key))
                {
                    registry.entries.RemoveAt(i);
                    registryChanged = true;
                    continue;
                }

                if (!PassesCloudKeyFilter(item.key))
                {
                    continue;
                }

                string rawValue = ReadSettingAsRaw(settingComponent, item.key, item.type);
                payload.entries.Add(new CloudSyncPayloadEntry
                {
                    key = item.key,
                    type = item.type,
                    value = rawValue
                });
            }

            if (registryChanged)
            {
                SaveRegistry(settingComponent, registry);
            }

            return Utility.Json.ToJson(payload);
        }

        /// <summary>
        /// 本地是否存在尚未成功上传到云端的改动。
        /// </summary>
        public static bool HasPendingCloudSyncChanges(this SettingComponent settingComponent)
        {
            return settingComponent != null && settingComponent.GetBool(Constant.Setting.CloudSyncDirty, false);
        }

        /// <summary>
        /// 当本地可云同步数据发生变化时标记为待上传。
        /// </summary>
        public static void MarkCloudSyncPendingUpload(this SettingComponent settingComponent)
        {
            SetCloudSyncDirtyFlag(settingComponent, true);
        }

        /// <summary>
        /// 当云端上传成功后清理本地待上传标记。
        /// 服务器接入后可在上传成功回调中调用。
        /// </summary>
        public static void MarkCloudSyncUploadSucceeded(this SettingComponent settingComponent)
        {
            SetCloudSyncDirtyFlag(settingComponent, false);
        }

        /// <summary>
        /// 当前是否应优先保留本地数据而不是导入云端数据。
        /// </summary>
        public static bool ShouldPreferLocalCloudSyncData(this SettingComponent settingComponent)
        {
            return HasPendingCloudSyncChanges(settingComponent);
        }

        /// <summary>
        /// 导入云端 JSON 并按策略合并到本地设置。
        /// </summary>
        public static CloudSyncImportResult ImportCloudSyncJson(this SettingComponent settingComponent, string cloudJson, bool removeLocalKeysNotInCloud = true, bool forceImportWhenLocalDirty = false)
        {
            if (!s_RuntimeOptions.EnableCloudSync)
            {
                return new CloudSyncImportResult();
            }

            CloudSyncImportResult result = new CloudSyncImportResult();
            if (settingComponent == null || string.IsNullOrEmpty(cloudJson))
            {
                return result;
            }

            if (!forceImportWhenLocalDirty && ShouldPreferLocalCloudSyncData(settingComponent))
            {
                result.SkippedDueToPendingLocalChanges = true;
                return result;
            }

            CloudSyncPayload payload = null;
            try
            {
                payload = Utility.Json.ToObject<CloudSyncPayload>(cloudJson);
            }
            catch (Exception exception)
            {
                Log.Warning("Import cloud json failed, exception '{0}'.", exception);
                return result;
            }

            if (payload == null)
            {
                return result;
            }

            CloudSyncRegistry registry = LoadRegistry(settingComponent);
            HashSet<string> incomingKeys = new HashSet<string>(StringComparer.Ordinal);
            List<CloudSyncPayloadEntry> entries = payload.entries ?? new List<CloudSyncPayloadEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                CloudSyncPayloadEntry entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.key))
                {
                    continue;
                }

                if (!PassesCloudKeyFilter(entry.key))
                {
                    continue;
                }

                string normalizedType = CommonUtility.NormalizeSettingValueType(entry.type);
                string normalizedValue = entry.value ?? string.Empty;
                ApplyRawSetting(settingComponent, entry.key, normalizedType, normalizedValue);
                registry.Upsert(entry.key, normalizedType);

                incomingKeys.Add(entry.key);
                result.UpsertedCount++;
            }

            bool shouldRemoveLocalKeys = removeLocalKeysNotInCloud;
            if (!s_RuntimeOptions.ForceMethodImportBehavior)
            {
                shouldRemoveLocalKeys = s_RuntimeOptions.RemoveLocalKeysNotInCloudOnImport;
            }

            if (shouldRemoveLocalKeys)
            {
                for (int i = registry.entries.Count - 1; i >= 0; i--)
                {
                    CloudSyncRegistryEntry item = registry.entries[i];
                    if (string.IsNullOrEmpty(item.key) || incomingKeys.Contains(item.key))
                    {
                        continue;
                    }

                    if (settingComponent.HasSetting(item.key))
                    {
                        settingComponent.RemoveSetting(item.key);
                    }

                    registry.entries.RemoveAt(i);
                    result.RemovedCount++;
                }
            }

            SaveRegistry(settingComponent, registry);
            if (s_RuntimeOptions.SaveAfterImport)
            {
                settingComponent.Save();
            }

            MarkCloudSyncUploadSucceeded(settingComponent);
            return result;
        }

        /// <summary>
        /// 根据运行时配置登记一个可同步键。
        /// </summary>
        private static bool TrySetCloudSyncedValue(SettingComponent settingComponent, string settingKey, string valueType)
        {
            if (settingComponent == null || string.IsNullOrEmpty(settingKey))
            {
                return false;
            }

            if (!s_RuntimeOptions.EnableCloudSync || !s_RuntimeOptions.TrackOnLocalWrite)
            {
                return false;
            }

            if (!PassesCloudKeyFilter(settingKey))
            {
                return false;
            }

            CloudSyncRegistry registry = LoadRegistry(settingComponent);
            registry.Upsert(settingKey, CommonUtility.NormalizeSettingValueType(valueType));
            SaveRegistry(settingComponent, registry);
            return true;
        }

        /// <summary>
        /// 判断键是否通过前缀过滤规则。
        /// </summary>
        private static bool PassesCloudKeyFilter(string settingKey)
        {
            if (string.IsNullOrEmpty(settingKey))
            {
                return false;
            }

            if (s_RuntimeOptions.CloudKeyPrefixes == null || s_RuntimeOptions.CloudKeyPrefixes.Length == 0)
            {
                return true;
            }

            for (int i = 0; i < s_RuntimeOptions.CloudKeyPrefixes.Length; i++)
            {
                string prefix = s_RuntimeOptions.CloudKeyPrefixes[i];
                if (string.IsNullOrEmpty(prefix))
                {
                    continue;
                }

                if (settingKey.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 按类型读取本地值并转换为字符串。
        /// </summary>
        private static string ReadSettingAsRaw(SettingComponent settingComponent, string settingKey, string valueType)
        {
            switch (CommonUtility.NormalizeSettingValueType(valueType))
            {
                case "bool":
                    return settingComponent.GetBool(settingKey, false) ? "1" : "0";
                case "int":
                    return settingComponent.GetInt(settingKey, 0).ToString(CultureInfo.InvariantCulture);
                case "float":
                    return settingComponent.GetFloat(settingKey, 0f).ToString("R", CultureInfo.InvariantCulture);
                default:
                    return settingComponent.GetString(settingKey, string.Empty) ?? string.Empty;
            }
        }

        /// <summary>
        /// 按类型将字符串值写回本地设置。
        /// </summary>
        private static void ApplyRawSetting(SettingComponent settingComponent, string settingKey, string valueType, string rawValue)
        {
            string normalizedType = CommonUtility.NormalizeSettingValueType(valueType);
            switch (normalizedType)
            {
                case "bool":
                    settingComponent.SetBool(settingKey, CommonUtility.ParseBoolString(rawValue));
                    break;
                case "int":
                    if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
                    {
                        settingComponent.SetInt(settingKey, intValue);
                    }
                    else
                    {
                        settingComponent.SetInt(settingKey, 0);
                    }
                    break;
                case "float":
                    if (float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue))
                    {
                        settingComponent.SetFloat(settingKey, floatValue);
                    }
                    else
                    {
                        settingComponent.SetFloat(settingKey, 0f);
                    }
                    break;
                default:
                    settingComponent.SetString(settingKey, rawValue ?? string.Empty);
                    break;
            }
        }

        /// <summary>
        /// 读取云同步注册表，失败时返回空表。
        /// </summary>
        private static CloudSyncRegistry LoadRegistry(SettingComponent settingComponent)
        {
            CloudSyncRegistry registry = new CloudSyncRegistry();
            string registryJson = settingComponent.GetString(Constant.Setting.CloudSyncRegistry, string.Empty);
            if (string.IsNullOrEmpty(registryJson))
            {
                return registry;
            }

            try
            {
                CloudSyncRegistry loaded = Utility.Json.ToObject<CloudSyncRegistry>(registryJson);
                return loaded ?? registry;
            }
            catch (Exception exception)
            {
                Log.Warning("Load cloud sync registry failed, exception '{0}'.", exception);
                return registry;
            }
        }

        /// <summary>
        /// 保存云同步注册表与版本号。
        /// </summary>
        private static void SaveRegistry(SettingComponent settingComponent, CloudSyncRegistry registry)
        {
            registry.version = CloudSyncVersion;
            settingComponent.SetString(Constant.Setting.CloudSyncRegistry, Utility.Json.ToJson(registry));
            settingComponent.SetInt(Constant.Setting.CloudSyncSchemaVersion, CloudSyncVersion);
        }

        /// <summary>
        /// 写入本地待上传状态，不参与云同步注册表。
        /// </summary>
        private static void SetCloudSyncDirtyFlag(SettingComponent settingComponent, bool isDirty)
        {
            if (settingComponent == null)
            {
                return;
            }

            settingComponent.SetBool(Constant.Setting.CloudSyncDirty, isDirty);
        }

        [Serializable]
        private sealed class CloudSyncPayload
        {
            public int version = CloudSyncVersion;
            public List<CloudSyncPayloadEntry> entries = new List<CloudSyncPayloadEntry>();
        }

        [Serializable]
        private sealed class CloudSyncPayloadEntry
        {
            public string key;
            public string type;
            public string value;
        }

        [Serializable]
        private sealed class CloudSyncRegistry
        {
            public int version = CloudSyncVersion;
            public List<CloudSyncRegistryEntry> entries = new List<CloudSyncRegistryEntry>();

            /// <summary>
            /// 新增或更新一个注册项。
            /// </summary>
            public void Upsert(string key, string valueType)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i].key, key, StringComparison.Ordinal))
                    {
                        entries[i].type = valueType;
                        return;
                    }
                }

                entries.Add(new CloudSyncRegistryEntry { key = key, type = valueType });
            }

            /// <summary>
            /// 按键删除注册项。
            /// </summary>
            public bool Remove(string key)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(entries[i].key, key, StringComparison.Ordinal))
                    {
                        entries.RemoveAt(i);
                        return true;
                    }
                }

                return false;
            }
        }

        [Serializable]
        private sealed class CloudSyncRegistryEntry
        {
            public string key;
            public string type = "string";
        }
    }

    public struct CloudSyncImportResult
    {
        public int UpsertedCount;
        public int RemovedCount;
        public bool SkippedDueToPendingLocalChanges;
    }

    [Serializable]
    public struct CloudSyncRuntimeOptions
    {
        public bool EnableCloudSync;
        public bool TrackOnLocalWrite;
        public bool RemoveLocalKeysNotInCloudOnImport;
        public bool SaveAfterImport;
        public bool ForceMethodImportBehavior;
        public string[] CloudKeyPrefixes;

        public static CloudSyncRuntimeOptions Default => new CloudSyncRuntimeOptions
        {
            EnableCloudSync = true,
            TrackOnLocalWrite = true,
            RemoveLocalKeysNotInCloudOnImport = true,
            SaveAfterImport = true,
            ForceMethodImportBehavior = true,
            CloudKeyPrefixes = Array.Empty<string>()
        };

        /// <summary>
        /// 规范化配置内容，补齐空数组默认值。
        /// </summary>
        public CloudSyncRuntimeOptions Normalize()
        {
            CloudSyncRuntimeOptions normalized = this;
            if (normalized.CloudKeyPrefixes == null)
            {
                normalized.CloudKeyPrefixes = Array.Empty<string>();
            }

            return normalized;
        }
    }

    #endregion


}