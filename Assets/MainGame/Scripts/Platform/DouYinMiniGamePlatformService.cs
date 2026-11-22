using System;
using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;
// 抖音小游戏 WebGL 真机/开发者工具才链 TTSDK；Editor 下 ttsdk.dll 未启用，需与 stub 分支隔离。
#if UNITY_WEBGL && !UNITY_EDITOR
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#endif

namespace MainGame
{
    /// <summary>
    /// 抖音小游戏平台服务，接入 TTSDK。
    /// </summary>
    public class DouYinMiniGamePlatformService : PlatformServiceBase
    {
        /// <summary>跳转抖音侧边栏（添加侧边栏入口）。</summary>
        public const string CustomFeatureNavigateToSidebar = "NavigateToSidebar";

        private const string CustomFeatureCreateShortcut = "CreateShortcut";
        private const string CustomFeatureShowFavoriteGuide = "ShowFavoriteGuide";
        private const string CustomFeatureCheckShortcut = "CheckShortcut";
        private const string CustomFeatureVibrateShort = "VibrateShort";
        private const string CustomFeatureVibrateLong = "VibrateLong";
        private const string CustomFeatureVibrate = "Vibrate";
        private const string StaminaRefillAdUnitIdFallback = "stub_stamina_refill";
        private const string GoldRefillAdUnitIdFallback = "stub_gold_refill";
        /// <summary>侧边栏复访一次性奖励金币数。</summary>
        private const int SidebarRevisitRewardGold = 3000;
        /// <summary>抖音侧边栏复访奖励是否已领取（仅一次，持久化键）。</summary>
        private const string SidebarRewardClaimedSettingKey = "Setting.DouYin.SidebarRewardClaimed";

        [SerializeField]
        [Tooltip("体力不足时观看激励视频补满体力所用的广告位 Id。")]
        private string m_StaminaRefillRewardedAdUnitId = string.Empty;

        [SerializeField]
        [Tooltip("金币不足时观看激励视频获得金币所用的广告位 Id（与体力广告位独立）。")]
        private string m_GoldRefillRewardedAdUnitId = string.Empty;

        [SerializeField]
        [Min(1)]
        [Tooltip("观看金币补充广告成功后发放的金币数量。")]
        private int m_GoldRefillRewardAmount = 3000;

        private bool m_MenuFormSyncSubscribed;
        private bool m_SidebarLifecycleSubscribed;

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>当前激励视频实例；须持有引用，否则可能被回收且无法 Show。</summary>
        private TTRewardedVideoAd m_RewardedVideoAd;
        private Action<bool> m_RewardedAdPendingCallback;
#endif

        public override PlatformType PlatformType
        {
            get
            {
                return PlatformType.DouYinMiniGame;
            }
        }

        public override bool IsFeatureSupported(PlatformFeature feature)
        {
            return feature == PlatformFeature.RewardedAd
                || feature == PlatformFeature.InterstitialAd
                || feature == PlatformFeature.Share
                || feature == PlatformFeature.Shortcut
                || feature == PlatformFeature.Vibrate;
        }

        private void Start()
        {
            // GameEntry.Event 在 GameEntry.Start 才赋值；本 Start 中用 GetComponent 兜底订阅。
            SubscribeMenuFormSync();
            SubscribeSidebarRevisitLifecycle();
        }

        private void OnDestroy()
        {
            UnsubscribeMenuFormSync();
            UnsubscribeSidebarRevisitLifecycle();
#if UNITY_WEBGL && !UNITY_EDITOR
            DestroyRewardedVideoAd();
            m_RewardedAdPendingCallback = null;
#endif
        }

        public override bool TryShowRewardedAd(string adUnitId, Action<bool> callback)
        {
            if (string.IsNullOrEmpty(adUnitId))
            {
                Log.Warning("[DouYinMiniGame] Rewarded ad unit id is empty.");
                callback?.Invoke(false);
                return false;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            // TTSDK 6.0+：Create 只创建实例，必须再 Show 才会弹出；见官方激励视频文档。
            try
            {
                DestroyRewardedVideoAd();
                m_RewardedAdPendingCallback = callback;

                var param = new CreateRewardedVideoAdParam
                {
                    AdUnitId = adUnitId
                };
                m_RewardedVideoAd = TT.CreateRewardedVideoAd(param);
                if (m_RewardedVideoAd == null)
                {
                    Log.Warning("[DouYinMiniGame] CreateRewardedVideoAd returned null. AdUnitId='{0}'.", adUnitId);
                    InvokeRewardedAdCallback(false);
                    return false;
                }

                m_RewardedVideoAd.OnClose += OnRewardedVideoAdClosed;
                m_RewardedVideoAd.OnError += OnRewardedVideoAdError;
                m_RewardedVideoAd.OnLoad += OnRewardedVideoAdLoaded;

                Log.Info("[DouYinMiniGame] Rewarded ad created, loading. AdUnitId='{0}'.", adUnitId);
                m_RewardedVideoAd.Load();
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Rewarded ad invoke failed. {0}", exception.Message);
                InvokeRewardedAdCallback(false);
                DestroyRewardedVideoAd();
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Rewarded ad stub. AdUnitId='{0}'.", adUnitId);
            callback?.Invoke(true);
            return true;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void OnRewardedVideoAdLoaded()
        {
            Log.Info("[DouYinMiniGame] Rewarded ad loaded, showing.");
            try
            {
                m_RewardedVideoAd?.Show();
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Rewarded ad Show failed. {0}", exception.Message);
                InvokeRewardedAdCallback(false);
                DestroyRewardedVideoAd();
            }
        }

        private void OnRewardedVideoAdClosed(bool isEnded, int count)
        {
            Log.Info("[DouYinMiniGame] Rewarded ad closed. IsEnded='{0}', Count='{1}'.", isEnded, count);
            InvokeRewardedAdCallback(isEnded);
            DestroyRewardedVideoAd();
        }

        private void OnRewardedVideoAdError(int errCode, string errMsg)
        {
            Log.Warning("[DouYinMiniGame] Rewarded ad error. Code='{0}', Msg='{1}'.", errCode, errMsg);
            InvokeRewardedAdCallback(false);
            DestroyRewardedVideoAd();
        }

        private void InvokeRewardedAdCallback(bool success)
        {
            Action<bool> pending = m_RewardedAdPendingCallback;
            m_RewardedAdPendingCallback = null;
            pending?.Invoke(success);
        }

        private void DestroyRewardedVideoAd()
        {
            if (m_RewardedVideoAd == null)
            {
                return;
            }

            try
            {
                m_RewardedVideoAd.OnClose -= OnRewardedVideoAdClosed;
                m_RewardedVideoAd.OnError -= OnRewardedVideoAdError;
                m_RewardedVideoAd.OnLoad -= OnRewardedVideoAdLoaded;
                m_RewardedVideoAd.Destroy();
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Destroy rewarded ad failed. {0}", exception.Message);
            }

            m_RewardedVideoAd = null;
        }
#endif

        public override bool TryShowInterstitialAd(string adUnitId)
        {
            if (string.IsNullOrEmpty(adUnitId))
            {
                Log.Warning("[DouYinMiniGame] Interstitial ad unit id is empty.");
                return false;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                TT.CreateInterstitialAd(
                    adUnitId,
                    (errCode, errMsg) =>
                    {
                        Log.Warning("[DouYinMiniGame] Interstitial ad error. Code='{0}', Msg='{1}'.", errCode, errMsg);
                    },
                    () =>
                    {
                        Log.Info("[DouYinMiniGame] Interstitial ad closed.");
                    },
                    () =>
                    {
                        Log.Info("[DouYinMiniGame] Interstitial ad loaded.");
                    });
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Interstitial ad invoke failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Interstitial ad stub. AdUnitId='{0}'.", adUnitId);
            return true;
#endif
        }

        public override bool TryShare(string title, string imageUrl, string query)
        {
            if (string.IsNullOrEmpty(title))
            {
                Log.Warning("[DouYinMiniGame] Share title is empty.");
                return false;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                JsonData shareJson = new JsonData();
                shareJson["title"] = title;

                if (!string.IsNullOrEmpty(imageUrl))
                {
                    shareJson["imageUrl"] = imageUrl;
                }

                if (!string.IsNullOrEmpty(query))
                {
                    shareJson["query"] = query;
                }

                TT.ShareAppMessage(
                    shareJson,
                    (data) => { Log.Info("[DouYinMiniGame] Share succeeded."); },
                    (errMsg) => { Log.Warning("[DouYinMiniGame] Share failed. Msg='{0}'.", errMsg); },
                    () => { Log.Info("[DouYinMiniGame] Share cancelled."); });
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Share invoke failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Share stub. Title='{0}', ImageUrl='{1}', Query='{2}'.", title, imageUrl, query);
            return true;
#endif
        }

        public override bool TryInvokeCustomFeature(string featureName, object userData)
        {
            if (IsShortcutFeature(featureName))
            {
                return TryCreateShortcut(userData);
            }

            if (string.Equals(featureName, CustomFeatureNavigateToSidebar, StringComparison.Ordinal))
            {
                return TryNavigateToSidebar();
            }

            if (string.Equals(featureName, CustomFeatureCheckShortcut, StringComparison.Ordinal))
            {
                return TryCheckShortcut(userData);
            }

            if (string.Equals(featureName, CustomFeatureVibrateShort, StringComparison.Ordinal))
            {
                return TryVibrateShort();
            }

            if (string.Equals(featureName, CustomFeatureVibrateLong, StringComparison.Ordinal))
            {
                return TryVibrateLong();
            }

            if (string.Equals(featureName, CustomFeatureVibrate, StringComparison.Ordinal)
                || string.Equals(featureName, PlatformFeature.Vibrate.ToString(), StringComparison.Ordinal))
            {
                return TryVibrate(userData);
            }

            return base.TryInvokeCustomFeature(featureName, userData);
        }

        private void SubscribeMenuFormSync()
        {
            if (m_MenuFormSyncSubscribed)
            {
                return;
            }

            EventComponent eventComponent = ResolveEventComponent();
            if (eventComponent == null)
            {
                Log.Warning("[DouYinMiniGame] Event component unavailable, menu DouYin UI sync skipped.");
                return;
            }

            eventComponent.Subscribe(OpenUIFormSuccessEventArgs.EventId, OnOpenUIFormSuccess);
            eventComponent.Subscribe(CloseUIFormCompleteEventArgs.EventId, OnCloseUIFormComplete);
            m_MenuFormSyncSubscribed = true;
            Log.Info("[DouYinMiniGame] Subscribed menu form open/close sync for DouYin additional UI.");
        }

        private void UnsubscribeMenuFormSync()
        {
            if (!m_MenuFormSyncSubscribed)
            {
                return;
            }

            EventComponent eventComponent = ResolveEventComponent();
            if (eventComponent != null)
            {
                eventComponent.Unsubscribe(OpenUIFormSuccessEventArgs.EventId, OnOpenUIFormSuccess);
                eventComponent.Unsubscribe(CloseUIFormCompleteEventArgs.EventId, OnCloseUIFormComplete);
            }

            m_MenuFormSyncSubscribed = false;
        }

        private static EventComponent ResolveEventComponent()
        {
            if (GameEntry.Event != null)
            {
                return GameEntry.Event;
            }

            return UnityGameFramework.Runtime.GameEntry.GetComponent<EventComponent>();
        }

        private void OnOpenUIFormSuccess(object sender, GameEventArgs e)
        {
            OpenUIFormSuccessEventArgs ne = e as OpenUIFormSuccessEventArgs;
            if (ne == null || ne.UIForm == null || !(ne.UIForm.Logic is MenuForm))
            {
                return;
            }

            OpenDouYinAdditionalForm();
        }

        private void OnCloseUIFormComplete(object sender, GameEventArgs e)
        {
            CloseUIFormCompleteEventArgs ne = e as CloseUIFormCompleteEventArgs;
            if (ne == null || string.IsNullOrEmpty(ne.UIFormAssetName))
            {
                return;
            }

            string menuAssetName = AssetUtility.GetUIFormAsset("MenuForm");
            if (!string.Equals(ne.UIFormAssetName, menuAssetName, StringComparison.Ordinal))
            {
                return;
            }

            CloseDouYinAdditionalForm();
        }

        private static void OpenDouYinAdditionalForm()
        {
            if (GameEntry.UI == null)
            {
                return;
            }

            if (GameEntry.UI.HasUIForm(UIFormEnum.主界面抖音扩展))
            {
                return;
            }

            GameEntry.UI.OpenUIForm(UIFormEnum.主界面抖音扩展);
            Log.Info("[DouYinMiniGame] Opened 主界面抖音扩展 with MenuForm.");
        }

        private static void CloseDouYinAdditionalForm()
        {
            if (GameEntry.UI == null)
            {
                return;
            }

            UGuiForm form = GameEntry.UI.GetUIForm(UIFormEnum.主界面抖音扩展);
            if (form == null)
            {
                return;
            }

            GameEntry.UI.CloseUIForm(form);
            Log.Info("[DouYinMiniGame] Closed 主界面抖音扩展 with MenuForm.");
        }

        private void SubscribeSidebarRevisitLifecycle()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_SidebarLifecycleSubscribed)
            {
                return;
            }

            try
            {
                TT.InitSDK((code, env) =>
                {
                    Log.Info("[DouYinMiniGame] InitSDK code={0}, host={1}", code, env != null ? env.m_HostEnum.ToString() : "null");
                    if (m_SidebarLifecycleSubscribed)
                    {
                        TryGrantSidebarRevisitRewardFromLaunchOptions();
                        return;
                    }

                    TT.GetAppLifeCycle().OnShow += OnAppShowFromSidebar;
                    m_SidebarLifecycleSubscribed = true;
                    Log.Info("[DouYinMiniGame] Subscribed AppLifeCycle.OnShow for sidebar revisit reward.");
                    TryGrantSidebarRevisitRewardFromLaunchOptions();
                });
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Subscribe sidebar lifecycle failed. {0}", exception.Message);
            }
#endif
        }

        private void UnsubscribeSidebarRevisitLifecycle()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_SidebarLifecycleSubscribed)
            {
                return;
            }

            try
            {
                TT.GetAppLifeCycle().OnShow -= OnAppShowFromSidebar;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Unsubscribe sidebar lifecycle failed. {0}", exception.Message);
            }

            m_SidebarLifecycleSubscribed = false;
#endif
        }

        private void OnAppShowFromSidebar(Dictionary<string, object> param)
        {
            Log.Info("[DouYinMiniGame] App OnShow.");
            if (!IsSidebarLaunch(param))
            {
                return;
            }

            TryGrantSidebarRevisitReward();
        }

        private void TryGrantSidebarRevisitRewardFromLaunchOptions()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                LaunchOption launchOption = TT.GetLaunchOptionsSync();
                if (launchOption == null || !IsSidebarScene(launchOption.Scene))
                {
                    return;
                }

                Log.Info("[DouYinMiniGame] Cold start from sidebar. Scene='{0}'.", launchOption.Scene);
                TryGrantSidebarRevisitReward();
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Read launch options failed. {0}", exception.Message);
            }
#endif
        }

        private static bool IsSidebarLaunch(Dictionary<string, object> param)
        {
            if (param == null)
            {
                return false;
            }

            string scene = TryGetString(param, "scene");
            if (IsSidebarScene(scene))
            {
                return true;
            }

            string launchFrom = TryGetString(param, "launch_from");
            if (string.IsNullOrEmpty(launchFrom))
            {
                launchFrom = TryGetString(param, "launchFrom");
            }

            string location = TryGetString(param, "location");
            if (string.Equals(launchFrom, "homepage", StringComparison.OrdinalIgnoreCase)
                && string.Equals(location, "sidebar_card", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static bool IsSidebarScene(string scene)
        {
            if (string.IsNullOrEmpty(scene))
            {
                return false;
            }

            // 抖音首页侧边栏 / 抖极侧边栏 / 开发者工具模拟
            return scene == "021036"
                || scene == "021012"
                || scene == "101036"
                || scene == "990001";
        }

        private static string TryGetString(Dictionary<string, object> param, string key)
        {
            if (param == null || string.IsNullOrEmpty(key) || !param.TryGetValue(key, out object value) || value == null)
            {
                return null;
            }

            return value.ToString();
        }

        /// <summary>
        /// 从侧边栏进入时发放一次性 3000 金币，领取标记写入持久化（可云同步）。
        /// </summary>
        private void TryGrantSidebarRevisitReward()
        {
            if (GameEntry.Setting == null)
            {
                Log.Warning("[DouYinMiniGame] Setting unavailable, cannot grant sidebar reward.");
                return;
            }

            if (GameEntry.Setting.GetBool(SidebarRewardClaimedSettingKey, false))
            {
                Log.Info("[DouYinMiniGame] Sidebar revisit reward already claimed.");
                return;
            }

            // 先落盘领取标记，避免 OnShow 连触发导致重复发放。
            GameEntry.Setting.SetCloudSyncedBool(SidebarRewardClaimedSettingKey, true);
            GameEntry.Setting.Save();

            if (GameEntry.UI != null)
            {
                GameEntry.UI.ShowGoldReward(SidebarRevisitRewardGold);
                GameEntry.UI.OpenLogForm("侧边栏奖励 +3000 金币", 2f);
            }
            else
            {
                GameEntry.Setting.AddGameGold(SidebarRevisitRewardGold);
            }

            Log.Info("[DouYinMiniGame] Granted sidebar revisit reward gold={0}.", SidebarRevisitRewardGold);
        }

        private bool TryNavigateToSidebar()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                // 与官方 NavigateToSideBarForm 一致：tt.navigateToScene({ scene: "sidebar" })
                var data = new JsonData
                {
                    ["scene"] = "sidebar",
                };

                TT.NavigateToScene(
                    data,
                    () => { Log.Info("[DouYinMiniGame] NavigateToSidebar succeeded."); },
                    () => { Log.Info("[DouYinMiniGame] NavigateToSidebar complete."); },
                    (errCode, errMsg) =>
                    {
                        Log.Warning("[DouYinMiniGame] NavigateToSidebar failed. Code='{0}', Msg='{1}'.", errCode, errMsg);
                    });
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] NavigateToSidebar invoke failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] NavigateToSidebar stub (Editor).");
            return true;
#endif
        }

        /// <summary>
        /// 体力不足：弹出「小游戏开始提示窗口」，文案为 <see cref="UITranslationEnum.体力补充提示"/>；
        /// 玩家确认后播放激励视频，看完后补满体力并回调 <paramref name="onResolved"/>。
        /// </summary>
        public override PlatformResourceResolveResult HandleInsufficientStamina(int requiredAmount, Action onResolved = null)
        {
            if (GameEntry.UI == null)
            {
                Log.Warning("[DouYinMiniGame] UI is null, cannot open stamina refill prompt.");
                return base.HandleInsufficientStamina(requiredAmount, onResolved);
            }

            string message = ResolveStaminaRefillPromptMessage();
            var host = new StaminaAdRefillPromptHost(this, onResolved);
            MiniGameStartPromptUtility.TryOpen(host, message, staminaCost: 0);
            Log.Info("[DouYinMiniGame] Opened stamina refill prompt. Required={0}.", requiredAmount);
            return NotifyStaminaResolvePendingAsync();
        }

        private void RequestStaminaRefillRewardedAd(Action onResolved)
        {
            string adUnitId = m_StaminaRefillRewardedAdUnitId;
            if (string.IsNullOrEmpty(adUnitId))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                Log.Warning("[DouYinMiniGame] Stamina refill rewarded ad unit id is not configured.");
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("广告未配置");
                }

                return;
#else
                adUnitId = StaminaRefillAdUnitIdFallback;
                Log.Warning("[DouYinMiniGame] Stamina refill ad unit id empty, using stub id '{0}'.", adUnitId);
#endif
            }

            if (!TryShowRewardedAd(adUnitId, success => OnStaminaRefillAdClosed(success, onResolved)))
            {
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("广告播放失败");
                }
            }
        }

        private static void OnStaminaRefillAdClosed(bool success, Action onResolved)
        {
            if (!success)
            {
                Log.Warning("[DouYinMiniGame] Stamina refill ad not completed.");
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("需完整观看广告才能补满体力");
                }

                return;
            }

            if (GameEntry.BuiltinData == null)
            {
                Log.Warning("[DouYinMiniGame] BuiltinData is null, cannot refill stamina after ad.");
                return;
            }

            GameEntry.BuiltinData.RefillStaminaToMax();
            Log.Info("[DouYinMiniGame] Stamina refilled after rewarded ad.");
            onResolved?.Invoke();
        }

        private static string ResolveStaminaRefillPromptMessage()
        {
            const string fallback = "是否观看一个广告补满体力";
            if (GameEntry.Localization == null)
            {
                return fallback;
            }

            string message = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.体力补充提示);
            return string.IsNullOrEmpty(message) ? fallback : message;
        }

        /// <summary>
        /// 金币不足：弹出确认窗，文案为 <see cref="UITranslationEnum.金钱补充提示"/>（含奖励数量）；
        /// 确认后播放独立激励视频，看完后仅发放配置金币（不代扣、不自动购买商品）。
        /// </summary>
        public override PlatformResourceResolveResult HandleInsufficientGold(int requiredAmount, Action onResolved = null)
        {
            if (GameEntry.UI == null)
            {
                Log.Warning("[DouYinMiniGame] UI is null, cannot open gold refill prompt.");
                return base.HandleInsufficientGold(requiredAmount, onResolved);
            }

            int rewardAmount = Mathf.Max(1, m_GoldRefillRewardAmount);
            string message = ResolveGoldRefillPromptMessage(rewardAmount);
            var host = new GoldAdRefillPromptHost(this, onResolved);
            MiniGameStartPromptUtility.TryOpen(host, message, staminaCost: 0);
            Log.Info("[DouYinMiniGame] Opened gold refill prompt. Required={0}, Reward={1}.", requiredAmount, rewardAmount);
            return NotifyGoldResolvePendingAsync();
        }

        private void RequestGoldRefillRewardedAd(Action onResolved)
        {
            string adUnitId = m_GoldRefillRewardedAdUnitId;
            if (string.IsNullOrEmpty(adUnitId))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                Log.Warning("[DouYinMiniGame] Gold refill rewarded ad unit id is not configured.");
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("广告未配置");
                }

                return;
#else
                adUnitId = GoldRefillAdUnitIdFallback;
                Log.Warning("[DouYinMiniGame] Gold refill ad unit id empty, using stub id '{0}'.", adUnitId);
#endif
            }

            if (!TryShowRewardedAd(adUnitId, success => OnGoldRefillAdClosed(success, onResolved)))
            {
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("广告播放失败");
                }
            }
        }

        private void OnGoldRefillAdClosed(bool success, Action onResolved)
        {
            if (!success)
            {
                Log.Warning("[DouYinMiniGame] Gold refill ad not completed.");
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("需完整观看广告才能获得金币");
                }

                return;
            }

            int rewardAmount = Mathf.Max(1, m_GoldRefillRewardAmount);
            if (GameEntry.UI != null)
            {
                GameEntry.UI.ShowGoldReward(rewardAmount);
            }
            else if (GameEntry.Setting != null)
            {
                GameEntry.Setting.AddGameGold(rewardAmount);
            }
            else
            {
                Log.Warning("[DouYinMiniGame] Setting/UI unavailable, cannot grant gold after ad.");
                return;
            }

            Log.Info("[DouYinMiniGame] Gold granted after rewarded ad. Amount={0}.", rewardAmount);
            onResolved?.Invoke();
        }

        private static string ResolveGoldRefillPromptMessage(int rewardAmount)
        {
            string fallback = string.Format("是否观看一个广告获得{0}金钱", rewardAmount);
            if (GameEntry.Localization == null)
            {
                return fallback;
            }

            string template = GameEntry.Localization.GetUITranslationStringByTableId(
                UITranslationEnum.金钱补充提示,
                fallback);
            if (string.IsNullOrEmpty(template))
            {
                return fallback;
            }

            try
            {
                return string.Format(template, rewardAmount);
            }
            catch (FormatException)
            {
                Log.Warning("[DouYinMiniGame] Gold refill prompt template format invalid: '{0}'.", template);
                return fallback;
            }
        }

        private static bool IsShortcutFeature(string featureName)
        {
            return string.Equals(featureName, CustomFeatureCreateShortcut, StringComparison.Ordinal)
                || string.Equals(featureName, CustomFeatureShowFavoriteGuide, StringComparison.Ordinal)
                || string.Equals(featureName, PlatformFeature.Shortcut.ToString(), StringComparison.Ordinal);
        }

        private bool TryCreateShortcut(object userData)
        {
            bool showToastTipsIfFailed = true;
            if (userData is bool showToast)
            {
                showToastTipsIfFailed = showToast;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                TT.AddShortcut(
                    success =>
                    {
                        Log.Info("[DouYinMiniGame] Create shortcut result='{0}'.", success);
                    },
                    showToastTipsIfFailed);
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Create shortcut failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Create shortcut stub. ShowToast='{0}'.", showToastTipsIfFailed);
            return true;
#endif
        }

        private bool TryCheckShortcut(object userData)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                TT.CheckShortcut(exists =>
                {
                    Log.Info("[DouYinMiniGame] Shortcut exists='{0}'.", exists);
                    if (userData is Action<bool> callback)
                    {
                        callback.Invoke(exists);
                    }
                });
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Check shortcut failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Check shortcut stub.");
            if (userData is Action<bool> callback)
            {
                callback.Invoke(false);
            }

            return true;
#endif
        }

        private bool TryVibrateShort()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                TT.VibrateShort(new VibrateShortParam());
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] VibrateShort failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] VibrateShort stub.");
            return true;
#endif
        }

        private bool TryVibrateLong()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                TT.VibrateLong(new VibrateLongParam());
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] VibrateLong failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] VibrateLong stub.");
            return true;
#endif
        }

        private bool TryVibrate(object userData)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (userData is long[] pattern)
                {
                    TT.Vibrate(pattern, -1);
                    return true;
                }

                if (userData is int[] intPattern && intPattern.Length > 0)
                {
                    long[] convertedPattern = new long[intPattern.Length];
                    for (int i = 0; i < intPattern.Length; i++)
                    {
                        convertedPattern[i] = intPattern[i];
                    }

                    TT.Vibrate(convertedPattern, -1);
                    return true;
                }

                if (userData is int durationMs)
                {
                    TT.Vibrate(new long[] { durationMs }, -1);
                    return true;
                }

                TT.VibrateShort(new VibrateShortParam());
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[DouYinMiniGame] Vibrate failed. {0}", exception.Message);
                return false;
            }
#else
            Log.Info("[DouYinMiniGame] Vibrate stub.");
            return true;
#endif
        }

        /// <summary>
        /// 体力补充提示弹窗宿主：确认后播激励广告，关闭则取消。
        /// </summary>
        private sealed class StaminaAdRefillPromptHost : IMiniGameStartPromptHost
        {
            private readonly DouYinMiniGamePlatformService m_Service;
            private readonly Action m_OnResolved;
            private bool m_AdRequested;

            public StaminaAdRefillPromptHost(DouYinMiniGamePlatformService service, Action onResolved)
            {
                m_Service = service;
                m_OnResolved = onResolved;
            }

            public void OnStartPromptConfirmed()
            {
                if (m_AdRequested || m_Service == null)
                {
                    return;
                }

                m_AdRequested = true;
                m_Service.RequestStaminaRefillRewardedAd(m_OnResolved);
            }

            public void OnStartPromptDismissed()
            {
                Log.Info("[DouYinMiniGame] Stamina refill prompt dismissed.");
            }
        }

        /// <summary>
        /// 金币补充提示弹窗宿主：确认后播激励广告，关闭则取消。
        /// </summary>
        private sealed class GoldAdRefillPromptHost : IMiniGameStartPromptHost
        {
            private readonly DouYinMiniGamePlatformService m_Service;
            private readonly Action m_OnResolved;
            private bool m_AdRequested;

            public GoldAdRefillPromptHost(DouYinMiniGamePlatformService service, Action onResolved)
            {
                m_Service = service;
                m_OnResolved = onResolved;
            }

            public void OnStartPromptConfirmed()
            {
                if (m_AdRequested || m_Service == null)
                {
                    return;
                }

                m_AdRequested = true;
                m_Service.RequestGoldRefillRewardedAd(m_OnResolved);
            }

            public void OnStartPromptDismissed()
            {
                Log.Info("[DouYinMiniGame] Gold refill prompt dismissed.");
            }
        }
    }
}
