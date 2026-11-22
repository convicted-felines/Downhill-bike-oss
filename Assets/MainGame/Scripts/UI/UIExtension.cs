//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

using GameFramework;
using GameFramework.Event;
using GameFramework.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public static class UIExtension
    {

        /// <summary>玩家持有物列表项（类型字符串与配置表 Id），由 <see cref="BuildSortedOwnedGoodsEntries"/> 生成。</summary>
        public readonly struct UiOwnedGoodsEntry
        {
            public string GoodsType { get; }
            public int GoodsId { get; }

            public UiOwnedGoodsEntry(string goodsType, int goodsId)
            {
                GoodsType = goodsType;
                GoodsId = goodsId;
            }
        }

        private static readonly (string SettingKey, string DefaultCsv, string GoodsType)[] s_OwnedGoodsSettingSources =
        {
            (Constant.Setting.PlayerOwnedBikeIds, "1", PlayerLoadoutExtension.GoodsTypeBike),
            (Constant.Setting.PlayerOwnedCyclistIds, "1", PlayerLoadoutExtension.GoodsTypeCyclist),
            (Constant.Setting.PlayerOwnedAccessoryIds, string.Empty, PlayerLoadoutExtension.GoodsTypeAccessory),
        };

        private static long s_NextInfoMessageId = 1;

        private static readonly List<(long Id, string Message, float DurationSeconds)> s_PendingInfoMessages =
            new List<(long, string, float)>();

        internal static long AllocateInfoMessageId()
        {
            return s_NextInfoMessageId++;
        }

        /// <summary>由 <see cref="InfoMessageListForm"/> 在 OnOpen 时调用，将打开前入队的消息刷到窗体。</summary>
        internal static void FlushPendingInfoMessages(InfoMessageListForm form)
        {
            if (form == null || s_PendingInfoMessages.Count == 0)
            {
                return;
            }

            for (int i = 0; i < s_PendingInfoMessages.Count; i++)
            {
                (long id, string message, float duration) = s_PendingInfoMessages[i];
                form.AddInfoMessage(id, message, duration);
            }

            s_PendingInfoMessages.Clear();
        }

        public static IEnumerator FadeToAlpha(this CanvasGroup canvasGroup, float alpha, float duration)
        {
            float time = 0f;
            float originalAlpha = canvasGroup.alpha;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Lerp(originalAlpha, alpha, time / duration);
                yield return null;
            }

            canvasGroup.alpha = alpha;
        }

        public static IEnumerator SmoothValue(this Slider slider, float value, float duration)
        {
            float time = 0f;
            float originalValue = slider.value;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                slider.value = Mathf.Lerp(originalValue, value, time / duration);
                yield return null;
            }

            slider.value = value;
        }

        public static bool HasUIForm(this UIComponent uiComponent, UIFormEnum uiFormId, string uiGroupName = null)
        {
            return uiComponent.HasUIForm((int)uiFormId, uiGroupName);
        }

        public static bool HasUIForm(this UIComponent uiComponent, int uiFormId, string uiGroupName = null)
        {
            DRUIForm drUIForm = GameEntry.DataTable.GetDataRow<DRUIForm>(uiFormId);
            if (drUIForm == null)
            {
                return false;
            }

            string assetName = AssetUtility.GetUIFormAsset(drUIForm.AssetName);
            if (string.IsNullOrEmpty(uiGroupName))
            {
                return uiComponent.HasUIForm(assetName);
            }

            IUIGroup uiGroup = uiComponent.GetUIGroup(uiGroupName);
            if (uiGroup == null)
            {
                return false;
            }

            return uiGroup.HasUIForm(assetName);

        }

        public static UGuiForm GetUIForm(this UIComponent uiComponent, UIFormEnum uiFormId, string uiGroupName = null)
        {
            return uiComponent.GetUIFormByTypeId((int)uiFormId, uiGroupName);
        }

        public static UGuiForm GetUIFormByTypeId(this UIComponent uiComponent, int uiFormId, string uiGroupName = null)
        {
            DRUIForm drUIForm = GameEntry.DataTable.GetDataRow<DRUIForm>(uiFormId);
            if (drUIForm == null)
            {
                return null;
            }

            string assetName = AssetUtility.GetUIFormAsset(drUIForm.AssetName);
            UIForm uiForm = null;
            if (string.IsNullOrEmpty(uiGroupName))
            {
                uiForm = uiComponent.GetUIForm(assetName);
                if (uiForm == null)
                {
                    return null;
                }

                return (UGuiForm)uiForm.Logic;
            }

            IUIGroup uiGroup = uiComponent.GetUIGroup(uiGroupName);
            if (uiGroup == null)
            {
                return null;
            }

            uiForm = (UIForm)uiGroup.GetUIForm(assetName);
            if (uiForm == null)
            {
                return null;
            }

            return (UGuiForm)uiForm.Logic;
        }

        public static void CloseUIForm(this UIComponent uiComponent, UGuiForm uiForm)
        {
            uiComponent.CloseUIForm(uiForm.UIForm);
        }

        /// <summary>
        /// 按配置表枚举打开UIForm
        /// </summary>
        /// <param name="uiComponent"></param>
        /// <param name="uiFormId"></param>
        /// <param name="userData"></param>
        /// <returns></returns>
        public static int? OpenUIForm(this UIComponent uiComponent, UIFormEnum uiFormId, object userData = null)
        {
            return uiComponent.OpenUIForm((int)uiFormId, userData);
        }

        public static int? OpenUIForm(this UIComponent uiComponent, int uiFormId, object userData = null)
        {
            DRUIForm drUIForm = GameEntry.DataTable.GetDataRow<DRUIForm>(uiFormId);
            if (drUIForm == null)
            {
                Log.Warning("Can not load UI form '{0}' from data table.", uiFormId.ToString());
                return null;
            }

            string assetName = AssetUtility.GetUIFormAsset(drUIForm.AssetName);
            if (!drUIForm.AllowMultiInstance)
            {
                if (uiComponent.IsLoadingUIForm(assetName))
                {
                    return null;
                }

                if (uiComponent.HasUIForm(assetName))
                {
                    return null;
                }
            }

            return uiComponent.OpenUIForm(assetName, drUIForm.UIGroupName, Constant.AssetPriority.UIFormAsset, drUIForm.PauseCoveredUIForm, userData);
        }

        public static void OpenLogForm(this UIComponent uiComponent, string log, float time = 1f)
        {
            uiComponent.OpenUIForm(UIFormEnum.文字弹窗, new LogFormData(log, time));
        }

        /// <summary>
        /// 在信息列表窗体中追加一条提示，返回唯一消息 Id（可用于 <see cref="CloseInfoMessage"/> 关闭）。
        /// 已打开则直接追加；否则经 UI 系统 <c>OpenUIForm</c> 打开（单实例），加载期间消息入队。
        /// 全部消息关闭后窗体延迟一帧自动关闭。durationSeconds &lt; 0 时不自动消失。
        /// </summary>
        /// <returns>消息 Id；无效输入时返回 0。</returns>
        public static long ShowInfoMessageList(this UIComponent uiComponent, string message, float durationSeconds = -1f)
        {
            if (string.IsNullOrEmpty(message))
            {
                return 0;
            }

            long id = AllocateInfoMessageId();
            InfoMessageListForm form = uiComponent.GetUIForm(UIFormEnum.信息提示列表窗口) as InfoMessageListForm;
            if (form != null)
            {
                form.AddInfoMessage(id, message, durationSeconds);
                return id;
            }

            s_PendingInfoMessages.Add((id, message, durationSeconds));

            DRUIForm drUIForm = GameEntry.DataTable.GetDataRow<DRUIForm>((int)UIFormEnum.信息提示列表窗口);
            if (drUIForm == null)
            {
                Log.Warning("ShowInfoMessageList: UIForm data row missing for 信息提示列表窗口.");
                s_PendingInfoMessages.Clear();
                return 0;
            }

            string assetName = AssetUtility.GetUIFormAsset(drUIForm.AssetName);
            if (uiComponent.IsLoadingUIForm(assetName) || uiComponent.HasUIForm(assetName))
            {
                return id;
            }

            uiComponent.OpenUIForm(UIFormEnum.信息提示列表窗口, null);
            return id;
        }

        /// <summary>按 Id 更新已显示信息的文案；不存在时返回 false。</summary>
        public static bool TryUpdateInfoMessage(this UIComponent uiComponent, long messageId, string message)
        {
            if (messageId == 0 || string.IsNullOrEmpty(message))
            {
                return false;
            }

            for (int i = 0; i < s_PendingInfoMessages.Count; i++)
            {
                if (s_PendingInfoMessages[i].Id == messageId)
                {
                    var pending = s_PendingInfoMessages[i];
                    s_PendingInfoMessages[i] = (pending.Id, message, pending.DurationSeconds);
                    return true;
                }
            }

            InfoMessageListForm form = uiComponent.GetUIForm(UIFormEnum.信息提示列表窗口) as InfoMessageListForm;
            return form != null && form.TryUpdateInfoMessage(messageId, message);
        }

        /// <summary>按 Id 关闭一条信息；窗体在无消息时延迟一帧自动关闭。</summary>
        public static void CloseInfoMessage(this UIComponent uiComponent, long messageId)
        {
            if (messageId == 0)
            {
                return;
            }

            for (int i = s_PendingInfoMessages.Count - 1; i >= 0; i--)
            {
                if (s_PendingInfoMessages[i].Id == messageId)
                {
                    s_PendingInfoMessages.RemoveAt(i);
                    return;
                }
            }

            InfoMessageListForm form = uiComponent.GetUIForm(UIFormEnum.信息提示列表窗口) as InfoMessageListForm;
            form?.RemoveInfoMessage(messageId);
        }

        /// <summary>关闭全部信息（含尚未显示完的入队消息）；窗体延迟一帧自动关闭。</summary>
        public static void CloseAllInfoMessages(this UIComponent uiComponent)
        {
            s_PendingInfoMessages.Clear();
            InfoMessageListForm form = uiComponent.GetUIForm(UIFormEnum.信息提示列表窗口) as InfoMessageListForm;
            form?.ClearAllLines();
        }
        
        public static void OpenDialog(this UIComponent uiComponent, DialogParams dialogParams)
        {

            uiComponent.OpenUIForm(UIFormEnum.Unknown, dialogParams);// TODO: 临时用

        }

        #region 商店与持有物（配置表 / 存档字段解析）

        /// <summary>按商店 Id 读取 <see cref="DRShop"/>。</summary>
        public static bool TryGetShopDataRow(this UIComponent uiComponent, int shopId, out DRShop shop)
        {
            shop = null;
            if (uiComponent == null || GameEntry.DataTable == null)
            {
                return false;
            }

            shop = GameEntry.DataTable.GetDataRow<DRShop>(shopId);
            return shop != null;
        }

        /// <summary>取 <see cref="DRShop"/> 中指定商品类型的全部行，按 <see cref="DRShop.GoodsId"/> 升序（与车/角色/饰品配置表 Id 一致；同 GoodsId 再按商店行 Id）（表缺失时返回空数组并打日志）。</summary>
        public static DRShop[] GetSortedShopRowsByGoodsType(this UIComponent uiComponent, string goodsType)
        {
            if (uiComponent == null || string.IsNullOrEmpty(goodsType))
            {
                return Array.Empty<DRShop>();
            }

            if (GameEntry.DataTable == null)
            {
                return Array.Empty<DRShop>();
            }

            var table = GameEntry.DataTable.GetDataTable<DRShop>();
            if (table == null)
            {
                Log.Warning("UIExtension: DRShop table is missing.");
                return Array.Empty<DRShop>();
            }

            DRShop[] rows = table.GetAllDataRows();
            if (rows == null || rows.Length == 0)
            {
                return Array.Empty<DRShop>();
            }

            var list = new List<DRShop>();
            for (int i = 0; i < rows.Length; i++)
            {
                DRShop row = rows[i];
                if (row.GoodsType == goodsType)
                {
                    list.Add(row);
                }
            }

            list.Sort(
                (a, b) =>
                {
                    int byGoods = a.GoodsId.CompareTo(b.GoodsId);
                    return byGoods != 0 ? byGoods : a.Id.CompareTo(b.Id);
                });
            return list.ToArray();
        }

        /// <summary>按商品类型与配置表 Id 读取展示名与资源名（车 / 角色 / 饰品表）。</summary>
        public static bool TryGetGoodsDisplayDetail(this UIComponent uiComponent, string goodsType, int goodsId, out string displayName, out string assetName)
        {
            displayName = null;
            assetName = null;
            if (uiComponent == null || GameEntry.DataTable == null)
            {
                return false;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeBike)
            {
                DRBike row = GameEntry.DataTable.GetDataRow<DRBike>(goodsId);
                if (row == null)
                {
                    return false;
                }

                displayName = row.Name;
                assetName = row.AssetName;
                return true;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeCyclist)
            {
                DRCyclist row = GameEntry.DataTable.GetDataRow<DRCyclist>(goodsId);
                if (row == null)
                {
                    return false;
                }

                displayName = row.Name;
                assetName = row.AssetName;
                return true;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeAccessory)
            {
                DRAccessories row = GameEntry.DataTable.GetDataRow<DRAccessories>(goodsId);
                if (row == null)
                {
                    return false;
                }

                displayName = row.Name;
                assetName = row.AssetName;
                return true;
            }

            return false;
        }

        /// <summary>商店货币类型在 UI 上的简短标签（如「金币」「广告次数」）。</summary>
        public static string FormatShopCurrencyLabel(this UIComponent uiComponent, string currencyType)
        {
            if (currencyType == PlayerLoadoutExtension.CurrencyMoney)
            {
                return "金币";
            }

            if (currencyType == PlayerLoadoutExtension.CurrencyRewardedAd)
            {
                return "广告次数";
            }

            return currencyType ?? string.Empty;
        }

        /// <summary>商店列表名称文案：以 <see cref="DRShop.Name"/> 为键查 UITranslation，仅返回名称。</summary>
        public static string FormatShopGoodsRowNameText(this UIComponent uiComponent, DRShop shop)
        {
            if (shop == null)
            {
                return string.Empty;
            }

            return GameEntry.Localization.GetUITranslationString(shop.Name);
        }

        /// <summary>商店列表价格文案：仅返回价格数字，无前缀。</summary>
        public static string FormatShopGoodsRowPriceText(this UIComponent uiComponent, DRShop shop)
        {
            if (shop == null)
            {
                return string.Empty;
            }

            return shop.Price.ToString();
        }

        /// <summary>解析逗号分隔的 Id 列表，返回升序整数列表。</summary>
        public static List<int> ParseCsvIntIds(this UIComponent uiComponent, string csv)
        {
            var list = new List<int>();
            if (string.IsNullOrEmpty(csv))
            {
                return list;
            }

            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    list.Add(id);
                }
            }

            list.Sort();
            return list;
        }

        /// <summary>从存档构建玩家持有物列表（车 / 角色 / 饰品），按类型顺序与 Id 排序。</summary>
        public static List<UiOwnedGoodsEntry> BuildSortedOwnedGoodsEntries(this UIComponent uiComponent)
        {
            var list = new List<UiOwnedGoodsEntry>();
            if (uiComponent == null || GameEntry.Setting == null)
            {
                return list;
            }

            for (int s = 0; s < s_OwnedGoodsSettingSources.Length; s++)
            {
                (string settingKey, string defaultCsv, string goodsType) = s_OwnedGoodsSettingSources[s];
                foreach (int id in uiComponent.ParseCsvIntIds(GameEntry.Setting.GetString(settingKey, defaultCsv)))
                {
                    list.Add(new UiOwnedGoodsEntry(goodsType, id));
                }
            }

            list.Sort(CompareOwnedGoodsEntriesForInventory);
            return list;
        }

        /// <summary>库存行展示文案：配置表名称 + 类型（及资源名）。</summary>
        public static string FormatOwnedGoodsInventoryLine(this UIComponent uiComponent, in UiOwnedGoodsEntry entry)
        {
            string typeLabel = entry.GoodsType;
            if (uiComponent.TryGetGoodsDisplayDetail(entry.GoodsType, entry.GoodsId, out string displayName, out string assetName))
            {
                if (!string.IsNullOrEmpty(assetName))
                {
                    return string.Format("{0}\n{1} · {2}", displayName, typeLabel, assetName);
                }

                return string.Format("{0}\n{1}", displayName, typeLabel);
            }

            return string.Format("{0} #{1}", typeLabel, entry.GoodsId);
        }

        private static int CompareOwnedGoodsEntriesForInventory(UiOwnedGoodsEntry a, UiOwnedGoodsEntry b)
        {
            int orderA = GetInventoryCategorySortOrder(a.GoodsType);
            int orderB = GetInventoryCategorySortOrder(b.GoodsType);
            int c = orderA.CompareTo(orderB);
            if (c != 0)
            {
                return c;
            }

            c = a.GoodsId.CompareTo(b.GoodsId);
            return c != 0 ? c : string.CompareOrdinal(a.GoodsType, b.GoodsType);
        }

        private static int GetInventoryCategorySortOrder(string goodsType)
        {
            if (goodsType == PlayerLoadoutExtension.GoodsTypeBike)
            {
                return 0;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeCyclist)
            {
                return 1;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeAccessory)
            {
                return 2;
            }

            return 3;
        }

        #endregion

        #region GoldForm

        private const float DefaultGoldFormAutoCloseSeconds = 2.5f;

        private static int s_PersistentGoldFormRefCount;

        /// <summary>
        /// 商店等场景打开时调用；引用计数归零后才会关闭金币窗口。
        /// </summary>
        public static void OpenPersistentGoldForm(this UIComponent uiComponent)
        {
            if (uiComponent == null)
            {
                return;
            }

            s_PersistentGoldFormRefCount++;
            GoldForm form = uiComponent.GetUIForm(UIFormEnum.金币窗口) as GoldForm;
            if (form != null)
            {
                form.PromoteToPersistent();
                return;
            }

            uiComponent.OpenUIForm(UIFormEnum.金币窗口, new GoldFormOpenData
            {
                Mode = GoldFormDisplayMode.Persistent,
            });
        }

        /// <summary>
        /// 与 <see cref="OpenPersistentGoldForm"/> 配对；引用计数归零后关闭金币窗口。
        /// </summary>
        public static void ClosePersistentGoldForm(this UIComponent uiComponent)
        {
            if (uiComponent == null)
            {
                return;
            }

            s_PersistentGoldFormRefCount = Mathf.Max(0, s_PersistentGoldFormRefCount - 1);
            if (s_PersistentGoldFormRefCount > 0)
            {
                return;
            }

            GoldForm form = uiComponent.GetUIForm(UIFormEnum.金币窗口) as GoldForm;
            if (form != null)
            {
                form.Close(true);
            }
        }

        /// <summary>
        /// 关内拾取金币等：打开金币窗口、播放数字变化，并在延迟后自动关闭。
        /// </summary>
        public static void ShowGoldReward(this UIComponent uiComponent, int delta, float autoCloseSeconds = DefaultGoldFormAutoCloseSeconds)
        {
            if (uiComponent == null || GameEntry.Setting == null || delta <= 0)
            {
                return;
            }

            int previousGold = GameEntry.Setting.GetGameGold();
            GoldForm form = uiComponent.GetUIForm(UIFormEnum.金币窗口) as GoldForm;
            if (form == null)
            {
                uiComponent.OpenUIForm(UIFormEnum.金币窗口, new GoldFormOpenData
                {
                    Mode = GoldFormDisplayMode.Transient,
                    AutoCloseSeconds = autoCloseSeconds,
                    InitialDisplayGold = previousGold,
                });
            }
            else if (form.Mode == GoldFormDisplayMode.Transient)
            {
                form.ConfigureTransient(autoCloseSeconds);
            }

            GameEntry.Setting.AddGameGold(delta);
        }

        #endregion

        #region StaminaForm

        private const float DefaultStaminaFormAutoCloseSeconds = 2.5f;

        private static int s_PersistentStaminaFormRefCount;
        private static bool s_StaminaEventBridgeSubscribed;

        private static void EnsureStaminaEventBridge()
        {
            if (s_StaminaEventBridgeSubscribed || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(StaminaChangedEvent.EventId, OnGlobalStaminaChanged);
            s_StaminaEventBridgeSubscribed = true;
        }

        /// <summary>
        /// 确保体力变化时可在非长显场景自动弹出体力窗口。
        /// </summary>
        public static void EnsureStaminaFormEventBridge()
        {
            EnsureStaminaEventBridge();
        }

        private static void OnGlobalStaminaChanged(object sender, GameEventArgs e)
        {
            if (s_PersistentStaminaFormRefCount > 0 || GameEntry.UI == null)
            {
                return;
            }

            StaminaChangedEvent ne = e as StaminaChangedEvent;
            if (ne == null)
            {
                return;
            }

            StaminaForm form = GameEntry.UI.GetUIForm(UIFormEnum.体力窗口) as StaminaForm;
            if (form != null)
            {
                return;
            }

            GameEntry.UI.OpenUIForm(UIFormEnum.体力窗口, new StaminaFormOpenData
            {
                Mode = StaminaFormDisplayMode.Transient,
                AutoCloseSeconds = DefaultStaminaFormAutoCloseSeconds,
                InitialDisplayStamina = ne.PreviousStamina,
            });
        }

        /// <summary>
        /// 选关界面打开时调用；引用计数归零后才会关闭体力窗口。
        /// </summary>
        public static void OpenPersistentStaminaForm(this UIComponent uiComponent)
        {
            if (uiComponent == null)
            {
                return;
            }

            EnsureStaminaEventBridge();
            s_PersistentStaminaFormRefCount++;
            StaminaForm form = uiComponent.GetUIForm(UIFormEnum.体力窗口) as StaminaForm;
            if (form != null)
            {
                form.PromoteToPersistent();
                return;
            }

            uiComponent.OpenUIForm(UIFormEnum.体力窗口, new StaminaFormOpenData
            {
                Mode = StaminaFormDisplayMode.Persistent,
            });
        }

        /// <summary>
        /// 与 <see cref="OpenPersistentStaminaForm"/> 配对；引用计数归零后关闭体力窗口。
        /// </summary>
        public static void ClosePersistentStaminaForm(this UIComponent uiComponent)
        {
            if (uiComponent == null)
            {
                return;
            }

            s_PersistentStaminaFormRefCount = Mathf.Max(0, s_PersistentStaminaFormRefCount - 1);
            if (s_PersistentStaminaFormRefCount > 0)
            {
                return;
            }

            StaminaForm form = uiComponent.GetUIForm(UIFormEnum.体力窗口) as StaminaForm;
            if (form != null)
            {
                form.Close(true);
            }
        }

        #endregion

        public static void HideScreenController(this UIComponent uiComponent)
        {
            if (GameEntry.Control.gameControlForm != null)
            {
                GameEntry.Control.gameControlForm.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 加载屏幕控制器。有持久化偏好时直接使用，否则按平台自动判定。
        /// </summary>
        /// <exception cref="System.NotSupportedException"></exception>
        public static void LoadGameControl(this UIComponent uiComponent)
        {
            bool hasSetting = GameEntry.Setting != null
                && GameEntry.Setting.HasSetting(Constant.Setting.UseTouchControl);
            bool useTouchControl = ResolveUseTouchControl();
            EnsureDriveControlPreference(useTouchControl);
            Log.Info(
                "加载屏幕控制器。platform={0}, hasSetting={1}, useTouch={2}, joystickForward={3}",
                Application.platform,
                hasSetting,
                useTouchControl,
                ResolveUseJoystickForwardControl());
            uiComponent.OpenUIForm(
                useTouchControl ? UIFormEnum.游戏控制窗口 : UIFormEnum.游戏控制窗口电脑端,
                null);
        }

        /// <summary>
        /// 解析是否使用触屏控制：有持久数据则直接用，否则走平台自动逻辑。
        /// </summary>
        public static bool ResolveUseTouchControl()
        {
            if (GameEntry.Setting != null
                && GameEntry.Setting.HasSetting(Constant.Setting.UseTouchControl))
            {
                return GameEntry.Setting.GetBool(Constant.Setting.UseTouchControl);
            }

            return ResolveAutoUseTouchControl();
        }

        /// <summary>
        /// 首次进入游戏并打开屏幕控制 UI 时，按当前控制窗写入前进控制默认值：触屏摇杆窗用摇杆，电脑端窗用扳机。
        /// </summary>
        public static void EnsureDriveControlPreference(bool usingTouchControlUi)
        {
            if (GameEntry.Setting == null
                || GameEntry.Setting.HasSetting(Constant.Setting.UseJoystickForwardControl))
            {
                return;
            }

            GameEntry.Setting.SetBool(Constant.Setting.UseJoystickForwardControl, usingTouchControlUi);
            GameEntry.Setting.Save();
        }

        /// <summary>
        /// 骑行前进是否用左摇杆竖直轴。无持久数据时与当前触屏控制偏好一致。
        /// </summary>
        public static bool ResolveUseJoystickForwardControl()
        {
            if (GameEntry.Setting != null
                && GameEntry.Setting.HasSetting(Constant.Setting.UseJoystickForwardControl))
            {
                return GameEntry.Setting.GetBool(Constant.Setting.UseJoystickForwardControl);
            }

            return ResolveUseTouchControl();
        }

        public static void SetUseJoystickForwardControl(bool useJoystickForward)
        {
            if (GameEntry.Setting == null)
            {
                return;
            }

            GameEntry.Setting.SetBool(Constant.Setting.UseJoystickForwardControl, useJoystickForward);
            GameEntry.Setting.Save();
        }

        /// <summary>
        /// 按玩家偏好切换游戏控制窗口（触屏 / 电脑端）。
        /// </summary>
        public static void SwitchGameControl(this UIComponent uiComponent, bool useTouchControl)
        {
            UIFormEnum target = useTouchControl
                ? UIFormEnum.游戏控制窗口
                : UIFormEnum.游戏控制窗口电脑端;
            UIFormEnum other = useTouchControl
                ? UIFormEnum.游戏控制窗口电脑端
                : UIFormEnum.游戏控制窗口;

            if (uiComponent.HasUIForm(target))
            {
                return;
            }

            UGuiForm otherForm = uiComponent.GetUIForm(other);
            if (otherForm != null)
            {
                uiComponent.CloseUIForm(otherForm);
            }

            Log.Info("切换屏幕控制器。useTouch={0}", useTouchControl);
            uiComponent.OpenUIForm(target, null);
        }

        /// <summary>
        /// 无持久化偏好时，按平台自动判定是否使用触屏控制。
        /// </summary>
        /// <exception cref="System.NotSupportedException"></exception>
        public static bool ResolveAutoUseTouchControl()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                case RuntimePlatform.Android:
                    return true;
                case RuntimePlatform.WebGLPlayer:
                    // WebGL 下 Application.isMobilePlatform 常因浏览器隐私策略误报；
                    // 小游戏平台默认触控；其余走 jslib UA / 触控检测。
                    return ShouldUseWebGLTouchControl();
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.OSXPlayer:
                    return false;
                default:
                    throw new System.NotSupportedException(Utility.Text.Format("Platform '{0}' is not supported.", Application.platform));
            }
        }

        /// <summary>
        /// WebGL 是否应使用触控控制窗口。
        /// </summary>
        private static bool ShouldUseWebGLTouchControl()
        {
            if (GameEntry.Platform != null && GameEntry.Platform.IsMiniGamePlatform)
            {
                return true;
            }

            if (WebGLPlatformUtility.IsMobileBrowser())
            {
                return true;
            }

            return Application.isMobilePlatform;
        }
    }
}
