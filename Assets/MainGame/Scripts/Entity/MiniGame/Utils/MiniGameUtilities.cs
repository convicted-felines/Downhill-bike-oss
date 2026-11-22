
using System;
using System.Globalization;
using System.Text;
using GameFramework.Localization;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 小游戏刷新状态：按放置点 id 持久化，刷新时间单位为配置表中的分钟。
    /// </summary>
    public static class MiniGameRefreshUtility
    {
        private const string SpotConsumedKeyFormat = "Setting.MiniGameSpot.{0}.Consumed";
        private const string SpotLastCollectedKeyFormat = "Setting.MiniGameSpot.{0}.LastCollectedUtcTicks";

        public static bool CanSpawn(int spotId, int refreshTimeMinutes)
        {
            if (spotId <= 0)
            {
                return false;
            }

            if (IsPermanentlyConsumed(spotId))
            {
                return false;
            }

            if (refreshTimeMinutes < 0)
            {
                return true;
            }

            if (refreshTimeMinutes == 0)
            {
                return true;
            }

            if (!TryGetLastCollectedUtcTicks(spotId, out long lastCollectedTicks))
            {
                return true;
            }

            double elapsedMinutes = (DateTime.UtcNow.Ticks - lastCollectedTicks) / (double)TimeSpan.TicksPerMinute;
            return elapsedMinutes >= refreshTimeMinutes;
        }

        public static void MarkCollected(int spotId, int refreshTimeMinutes)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return;
            }

            if (refreshTimeMinutes < 0)
            {
                SetPermanentlyConsumed(spotId);
                return;
            }

            if (refreshTimeMinutes > 0)
            {
                SetLastCollectedUtcTicks(spotId, DateTime.UtcNow.Ticks);
            }
        }

        /// <summary>是否曾收集过该放置点（永久消耗或有刷新收集记录）。</summary>
        public static bool HasEverCollected(int spotId)
        {
            if (spotId <= 0)
            {
                return false;
            }

            return IsPermanentlyConsumed(spotId) || TryGetLastCollectedUtcTicks(spotId, out _);
        }

        private static bool IsPermanentlyConsumed(int spotId)
        {
            return GameEntry.Setting != null
                && GameEntry.Setting.GetBool(string.Format(CultureInfo.InvariantCulture, SpotConsumedKeyFormat, spotId), false);
        }

        private static void SetPermanentlyConsumed(int spotId)
        {
            GameEntry.Setting.SetCloudSyncedBool(string.Format(CultureInfo.InvariantCulture, SpotConsumedKeyFormat, spotId), true);
            GameEntry.Setting.Save();
        }

        private static bool TryGetLastCollectedUtcTicks(int spotId, out long ticks)
        {
            ticks = 0L;
            if (GameEntry.Setting == null)
            {
                return false;
            }

            string raw = GameEntry.Setting.GetString(string.Format(CultureInfo.InvariantCulture, SpotLastCollectedKeyFormat, spotId), string.Empty);
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks);
        }

        private static void SetLastCollectedUtcTicks(int spotId, long ticks)
        {
            GameEntry.Setting.SetCloudSyncedString(
                string.Format(CultureInfo.InvariantCulture, SpotLastCollectedKeyFormat, spotId),
                ticks.ToString(CultureInfo.InvariantCulture));
            GameEntry.Setting.Save();
        }
    }

    public static class MiniGamePlayerUtility
    {
        public static bool IsMainPlayerCollider(Collider other)
        {
            if (other == null)
            {
                return false;
            }

            Entity entity = other.GetComponent<Entity>() ?? other.GetComponentInParent<Entity>();
            if (entity == null)
            {
                return false;
            }

            CyclistEntity mainCyclist = GetMainCyclist();
            if (mainCyclist == null)
            {
                return false;
            }

            if (entity is CyclistEntity cyclist)
            {
                return cyclist.Id == mainCyclist.Id;
            }

            if (entity is BikeController bike)
            {
                BikeController mainBike = GetMainBike();
                return mainBike != null
                    && bike.Id == mainBike.Id
                    && bike.IsRiding
                    && bike.CurrentRider != null
                    && bike.CurrentRider.Id == mainCyclist.Id;
            }

            return false;
        }

        /// <summary>
        /// 主玩家骑手本体碰撞体（不含自行车碰撞体）。
        /// </summary>
        public static bool IsMainPlayerCyclistBodyCollider(Collider other)
        {
            if (other == null)
            {
                return false;
            }

            Entity entity = other.GetComponent<Entity>() ?? other.GetComponentInParent<Entity>();
            if (entity is BikeController)
            {
                return false;
            }

            CyclistEntity mainCyclist = GetMainCyclist();
            if (mainCyclist == null)
            {
                return false;
            }

            return entity is CyclistEntity cyclist && cyclist.Id == mainCyclist.Id;
        }

        public static CyclistEntity ResolveMainCyclistFromCollider(Collider other)
        {
            if (other == null)
            {
                return null;
            }

            Entity entity = other.GetComponent<Entity>() ?? other.GetComponentInParent<Entity>();
            if (entity == null)
            {
                return null;
            }

            CyclistEntity mainCyclist = GetMainCyclist();
            if (mainCyclist == null)
            {
                return null;
            }

            if (entity is CyclistEntity cyclist)
            {
                return cyclist.Id == mainCyclist.Id ? cyclist : null;
            }

            if (entity is BikeController bike)
            {
                BikeController mainBike = GetMainBike();
                if (mainBike != null
                    && bike.Id == mainBike.Id
                    && bike.IsRiding
                    && bike.CurrentRider != null
                    && bike.CurrentRider.Id == mainCyclist.Id)
                {
                    return bike.CurrentRider;
                }
            }

            return null;
        }

        /// <summary>
        /// 主玩家跟踪位置：骑行中取自行车，否则取骑手。
        /// </summary>
        public static bool TryGetMainPlayerTrackPosition(out Vector3 position)
        {
            BikeController mainBike = GetMainBike();
            if (mainBike != null && mainBike.IsRiding && mainBike.CachedTransform != null)
            {
                position = mainBike.CachedTransform.position;
                return true;
            }

            CyclistEntity mainCyclist = GetMainCyclist();
            if (mainCyclist != null && mainCyclist.CachedTransform != null)
            {
                position = mainCyclist.CachedTransform.position;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>
        /// 主自行车根节点（用于世界 UI 跟随等）。
        /// </summary>
        public static bool TryGetMainBikeRootTransform(out Transform root)
        {
            BikeController mainBike = GetMainBike();
            if (mainBike != null && mainBike.CachedTransform != null)
            {
                root = mainBike.CachedTransform;
                return true;
            }

            root = null;
            return false;
        }

        public static CyclistEntity GetMainCyclist()
        {
            return GameEntry.BuiltinData != null
                ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity
                : null;
        }

        public static BikeController GetMainBike()
        {
            return GameEntry.BuiltinData != null
                ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController
                : null;
        }

        /// <summary>
        /// 水平朝向目标点：步行转角色；骑行转自行车（并同步刚体）。
        /// </summary>
        public static void FaceMainPlayerToward(Vector3 worldTarget)
        {
            CyclistEntity cyclist = GetMainCyclist();
            if (cyclist == null || cyclist.CachedTransform == null)
            {
                return;
            }

            if (cyclist.cyclistState == CyclistState.骑行)
            {
                BikeController bike = GetMainBike();
                if (bike == null || bike.CachedTransform == null)
                {
                    return;
                }

                Quaternion faceRotation = ResolveHorizontalFaceRotation(
                    bike.CachedTransform.position,
                    worldTarget,
                    bike.CachedTransform.rotation);
                ApplyBikeWorldYaw(bike, faceRotation);
                return;
            }

            Quaternion cyclistFace = ResolveHorizontalFaceRotation(
                cyclist.CachedTransform.position,
                worldTarget,
                cyclist.CachedTransform.rotation);
            cyclist.SetCyclistWorldPose(cyclist.CachedTransform.position, cyclistFace);
        }

        /// <summary>
        /// 未骑行时尝试上车；已骑行则跳过。摔落/起身中不强制上车。
        /// </summary>
        public static bool TryEnsureMainPlayerMounted()
        {
            CyclistEntity cyclist = GetMainCyclist();
            BikeController bike = GetMainBike();
            if (cyclist == null || bike == null)
            {
                return false;
            }

            if (cyclist.cyclistState == CyclistState.骑行)
            {
                return true;
            }

            if (cyclist.cyclistState != CyclistState.行走)
            {
                return false;
            }

            return cyclist.TryEnterCycling(bike);
        }

        /// <summary>
        /// 主玩家处于骑行时清零自行车线速度与角速度；非骑行则跳过。
        /// </summary>
        public static bool TryZeroMainPlayerBikeVelocityIfRiding()
        {
            CyclistEntity cyclist = GetMainCyclist();
            if (cyclist == null || cyclist.cyclistState != CyclistState.骑行)
            {
                return false;
            }

            BikeController bike = GetMainBike();
            if (bike == null
                || bike._BikeControllerPrefabData == null
                || bike._BikeControllerPrefabData.bikeRigigbody == null)
            {
                return false;
            }

            Rigidbody rigidbody = bike._BikeControllerPrefabData.bikeRigigbody;
            rigidbody.velocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;
            return true;
        }

        /// <summary>
        /// 设置主玩家是否禁止主动下车。
        /// </summary>
        public static void SetMainPlayerManualDismountBlocked(bool blocked)
        {
            CyclistEntity cyclist = GetMainCyclist();
            if (cyclist != null)
            {
                cyclist.ManualDismountBlocked = blocked;
            }
        }

        private static Quaternion ResolveHorizontalFaceRotation(
            Vector3 fromPosition,
            Vector3 targetPosition,
            Quaternion fallbackRotation)
        {
            Vector3 toTarget = targetPosition - fromPosition;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude <= 0.0001f)
            {
                Vector3 fallbackForward = fallbackRotation * Vector3.forward;
                fallbackForward.y = 0f;
                return fallbackForward.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(fallbackForward.normalized, Vector3.up)
                    : fallbackRotation;
            }

            return Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        }

        private static void ApplyBikeWorldYaw(BikeController bike, Quaternion worldRotation)
        {
            if (bike == null || bike.CachedTransform == null)
            {
                return;
            }

            Vector3 position = bike.CachedTransform.position;
            bike.CachedTransform.SetPositionAndRotation(position, worldRotation);

            Rigidbody rigidbody = bike._BikeControllerPrefabData != null
                ? bike._BikeControllerPrefabData.bikeRigigbody
                : null;
            if (rigidbody == null)
            {
                return;
            }

            rigidbody.position = position;
            rigidbody.rotation = worldRotation;
            rigidbody.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>
    /// 小游戏倒计时 UI 的打开、刷新与关闭；并跟踪当前可主动退出的限时会话。
    /// WebGL 等异步加载较慢时，逻辑倒计时与 UI 就绪解耦，避免「窗体未打开 = 剩余 0」误触发超时。
    /// </summary>
    public static class MiniGameCountdownUtility
    {
        private static IMiniGameSessionAbortable s_ActiveSession;
        private static bool s_LogicalCountdownActive;
        private static float s_PendingRemainingSeconds;
        private static int s_OpenSerialId;
        private static TimerForm.TimerParams s_PendingParams;

        /// <summary>是否存在可主动退出的倒计时小玩法会话。</summary>
        public static bool HasActiveAbortableSession => s_ActiveSession != null;

        public static void Open(float seconds, IMiniGameSessionAbortable session = null, string prefix = "剩余 ", string suffix = "")
        {
            if (session != null)
            {
                s_ActiveSession = session;
            }

            float safeSeconds = seconds > 0f ? seconds : 0f;
            s_LogicalCountdownActive = true;
            s_PendingRemainingSeconds = safeSeconds;
            s_PendingParams = CreateParams(safeSeconds, prefix, suffix);

            if (GameEntry.UI == null)
            {
                return;
            }

            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            if (timerForm != null)
            {
                CloseDuplicateTimerForms(timerForm);
                timerForm.Configure(s_PendingParams, true);
                s_OpenSerialId = timerForm.UIForm != null ? timerForm.UIForm.SerialId : 0;
                return;
            }

            if (IsTimerFormLoading())
            {
                // 已在加载：逻辑倒计时与待用参数已更新；沿用原序列号以便 Close 可取消。
                return;
            }

            int? serialId = GameEntry.UI.OpenUIForm(UIFormEnum.计时显示窗口, s_PendingParams);
            s_OpenSerialId = serialId ?? 0;
        }

        public static void UpdateDisplay(float seconds)
        {
            s_PendingRemainingSeconds = Mathf.Max(0f, seconds);

            if (GameEntry.UI == null)
            {
                return;
            }

            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            timerForm?.UpdateDisplay(seconds);
        }

        /// <summary>
        /// 更新倒计时后缀文本（不重置当前计时）。
        /// </summary>
        public static void SetSuffix(string suffix)
        {
            if (s_PendingParams != null)
            {
                s_PendingParams.Suffix = suffix ?? string.Empty;
            }

            if (GameEntry.UI == null)
            {
                return;
            }

            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            timerForm?.SetSuffix(suffix);
        }

        public static float GetRemainingSeconds()
        {
            if (!s_LogicalCountdownActive)
            {
                return 0f;
            }

            if (GameEntry.UI != null)
            {
                TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
                if (timerForm != null)
                {
                    s_PendingRemainingSeconds = timerForm.CurrentSeconds;
                    return s_PendingRemainingSeconds;
                }

                // 窗体仍在异步加载：返回待显示剩余时间，绝不能当成已归零。
                if (IsTimerFormLoading() || s_OpenSerialId != 0)
                {
                    return Mathf.Max(s_PendingRemainingSeconds, 0.01f);
                }
            }

            return Mathf.Max(s_PendingRemainingSeconds, 0.01f);
        }

        public static void Close()
        {
            s_ActiveSession = null;
            s_LogicalCountdownActive = false;
            s_PendingRemainingSeconds = 0f;
            s_PendingParams = null;

            if (GameEntry.UI == null)
            {
                s_OpenSerialId = 0;
                return;
            }

            // 优先按序列号关闭（含仍在加载中的实例），避免 WebGL 上 Close 后加载完成又弹出倒计时。
            if (s_OpenSerialId != 0
                && (GameEntry.UI.IsLoadingUIForm(s_OpenSerialId) || GameEntry.UI.HasUIForm(s_OpenSerialId)))
            {
                GameEntry.UI.CloseUIForm(s_OpenSerialId);
            }

            s_OpenSerialId = 0;

            UIForm[] forms = GetAllTimerForms();
            if (forms == null || forms.Length == 0)
            {
                return;
            }

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] != null)
                {
                    GameEntry.UI.CloseUIForm(forms[i]);
                }
            }
        }

        /// <summary>仅当当前会话属于指定宿主时关闭倒计时并清除会话。</summary>
        public static void CloseIfSession(IMiniGameSessionAbortable session)
        {
            if (session == null || s_ActiveSession != session)
            {
                return;
            }

            Close();
        }

        /// <summary>主动退出当前倒计时小玩法；无会话时返回 false。</summary>
        public static bool TryAbortActiveSession()
        {
            IMiniGameSessionAbortable session = s_ActiveSession;
            if (session == null)
            {
                return false;
            }

            session.AbortSession();
            return true;
        }

        private static bool IsTimerFormLoading()
        {
            string assetName = GetTimerFormAssetName();
            return !string.IsNullOrEmpty(assetName) && GameEntry.UI != null && GameEntry.UI.IsLoadingUIForm(assetName);
        }

        private static void CloseDuplicateTimerForms(TimerForm keepForm)
        {
            if (keepForm == null)
            {
                return;
            }

            UIForm[] forms = GetAllTimerForms();
            if (forms == null || forms.Length <= 1)
            {
                return;
            }

            for (int i = 0; i < forms.Length; i++)
            {
                UIForm form = forms[i];
                if (form == null || ReferenceEquals(form.Logic, keepForm))
                {
                    continue;
                }

                GameEntry.UI.CloseUIForm(form);
            }
        }

        private static UIForm[] GetAllTimerForms()
        {
            string assetName = GetTimerFormAssetName();
            if (string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            return GameEntry.UI.GetUIForms(assetName);
        }

        private static string GetTimerFormAssetName()
        {
            if (GameEntry.DataTable == null)
            {
                return null;
            }

            DRUIForm drUIForm = GameEntry.DataTable.GetDataRow<DRUIForm>((int)UIFormEnum.计时显示窗口);
            if (drUIForm == null)
            {
                return null;
            }

            return AssetUtility.GetUIFormAsset(drUIForm.AssetName);
        }

        private static TimerForm.TimerParams CreateParams(float seconds, string prefix, string suffix)
        {
            float safeSeconds = seconds > 0f ? seconds : 0f;
            return new TimerForm.TimerParams
            {
                Mode = TimerForm.TimerMode.CountDown,
                StartSeconds = safeSeconds,
                CountdownDuration = safeSeconds,
                AutoStart = true,
                Prefix = prefix ?? string.Empty,
                Suffix = suffix ?? string.Empty,
                ShowMilliseconds = false,
                ForceShowHours = safeSeconds >= 3600f,
                DisplayFormat = TimerForm.TimerDisplayFormat.MinutesSeconds,
            };
        }
    }

    /// <summary>
    /// 小游戏开始确认弹窗的打开与关闭。
    /// </summary>
    public static class MiniGameStartPromptUtility
    {
        private const string FallbackPromptMessage = "要开始挑战吗？";

        public static void TryOpen(IMiniGameStartPromptHost host, string message, int staminaCost = 0)
        {
            if (host == null || GameEntry.UI == null)
            {
                return;
            }

            MiniGameStartPromptForm existingForm = GameEntry.UI.GetUIForm(UIFormEnum.小游戏开始提示窗口) as MiniGameStartPromptForm;
            if (existingForm != null)
            {
                if (existingForm.IsBoundTo(host))
                {
                    return;
                }

                existingForm.Close(true);
            }

            var data = new MiniGameStartPromptFormData(host, message, staminaCost);
            GameEntry.UI.OpenUIForm(UIFormEnum.小游戏开始提示窗口, data);
        }

        /// <summary>
        /// 打开胜利/失败结果提示（无宿主；确认与关闭均只关窗）。
        /// </summary>
        public static void TryOpenResult(string message)
        {
            if (GameEntry.UI == null)
            {
                return;
            }

            MiniGameStartPromptForm existingForm = GameEntry.UI.GetUIForm(UIFormEnum.小游戏开始提示窗口) as MiniGameStartPromptForm;
            if (existingForm != null)
            {
                existingForm.Close(true);
            }

            var data = new MiniGameStartPromptFormData(null, message, 0, isResultPrompt: true);
            GameEntry.UI.OpenUIForm(UIFormEnum.小游戏开始提示窗口, data);
        }

        /// <summary>
        /// 打开仅提示弹窗（绑定宿主；确认与关闭均只关窗，离开触发区时可按宿主关闭）。
        /// </summary>
        public static void TryOpenInfo(IMiniGameStartPromptHost host, string message)
        {
            if (host == null || GameEntry.UI == null)
            {
                return;
            }

            MiniGameStartPromptForm existingForm = GameEntry.UI.GetUIForm(UIFormEnum.小游戏开始提示窗口) as MiniGameStartPromptForm;
            if (existingForm != null)
            {
                if (existingForm.IsBoundTo(host))
                {
                    return;
                }

                existingForm.Close(true);
            }

            var data = new MiniGameStartPromptFormData(host, message, 0, isResultPrompt: true);
            GameEntry.UI.OpenUIForm(UIFormEnum.小游戏开始提示窗口, data);
        }

        public static void TryCloseForHost(IMiniGameStartPromptHost host)
        {
            if (host == null || GameEntry.UI == null)
            {
                return;
            }

            if (!GameEntry.UI.HasUIForm(UIFormEnum.小游戏开始提示窗口))
            {
                return;
            }

            MiniGameStartPromptForm form = GameEntry.UI.GetUIForm(UIFormEnum.小游戏开始提示窗口) as MiniGameStartPromptForm;
            if (form != null && form.IsBoundTo(host))
            {
                form.Close(true);
            }
        }

        /// <summary>
        /// 组装开始确认弹窗 Message：描述 + 可选确认行 + 有配置数值的参数行（体力/金钱/时限）。
        /// </summary>
        /// <param name="confirmLine">描述之后、参数之前插入的确认文案；Unknown 表示不插入。</param>
        public static string BuildPromptMessage(
            MiniGameEntityData miniGameData,
            UITranslationEnum confirmLine = UITranslationEnum.Unknown)
        {
            var builder = new StringBuilder();

            AppendDescription(builder, miniGameData);
            if (confirmLine != UITranslationEnum.Unknown)
            {
                AppendTitleLine(builder, confirmLine);
            }

            int staminaCost = miniGameData != null ? Mathf.Max(0, miniGameData.StaminaCost) : 0;
            int reward = miniGameData != null ? Mathf.Max(0, miniGameData.Reward) : 0;
            float timeLimitSeconds = miniGameData != null ? miniGameData.TimeLimitSeconds : 0f;
            int requiredScore = miniGameData != null ? Mathf.Max(0, miniGameData.RequiredScore) : 0;

            AppendPromptParamLine(
                builder,
                UITranslationEnum.体力消耗,
                staminaCost > 0 ? staminaCost.ToString(CultureInfo.InvariantCulture) : null);
            AppendPromptParamLine(
                builder,
                UITranslationEnum.金钱奖励,
                reward > 0 ? reward.ToString(CultureInfo.InvariantCulture) : null);
            AppendPromptParamLine(
                builder,
                UITranslationEnum.时间限制,
                timeLimitSeconds > 0f ? FormatPromptTimeLimit(timeLimitSeconds) : null);
            AppendPromptParamLine(
                builder,
                UITranslationEnum.过关分数,
                requiredScore > 0 ? requiredScore.ToString(CultureInfo.InvariantCulture) : null);

            return builder.Length > 0 ? builder.ToString() : FallbackPromptMessage;
        }

        /// <summary>
        /// 组装仅提示弹窗 Message：描述 + 提示文案。
        /// </summary>
        public static string BuildInfoMessage(MiniGameEntityData miniGameData, UITranslationEnum infoLine)
        {
            var builder = new StringBuilder();
            AppendDescription(builder, miniGameData);
            AppendTitleLine(builder, infoLine);
            return builder.Length > 0 ? builder.ToString() : GetTranslationOrName(infoLine);
        }

        /// <summary>
        /// 组装挑战胜利 Message：挑战成功 + 描述 + 用时 + 行驶里程 + 平均时速。
        /// </summary>
        public static string BuildChallengeSuccessMessage(
            MiniGameEntityData miniGameData,
            float elapsedSeconds,
            float traveledDistanceMeters)
        {
            float safeElapsed = Mathf.Max(0f, elapsedSeconds);
            float safeDistance = Mathf.Max(0f, traveledDistanceMeters);

            var builder = new StringBuilder();
            AppendTitleLine(builder, UITranslationEnum.挑战成功);
            AppendDescription(builder, miniGameData);
            AppendPromptParamLine(
                builder,
                UITranslationEnum.用时,
                FormatChallengeElapsedTime(safeElapsed));
            AppendPromptParamLine(
                builder,
                UITranslationEnum.行驶里程,
                FormatTraveledDistance(safeDistance));
            AppendPromptParamLine(
                builder,
                UITranslationEnum.平均时速,
                FormatAverageSpeed(safeDistance, safeElapsed));
            return builder.ToString();
        }

        /// <summary>
        /// 组装简化挑战胜利 Message：挑战成功；有金钱奖励时换行「金钱奖励：数值」。
        /// </summary>
        public static string BuildSimpleChallengeSuccessMessage(MiniGameEntityData miniGameData)
        {
            var builder = new StringBuilder();
            AppendTitleLine(builder, UITranslationEnum.挑战成功);

            int reward = miniGameData != null ? Mathf.Max(0, miniGameData.Reward) : 0;
            AppendPromptParamLine(
                builder,
                UITranslationEnum.金钱奖励,
                reward > 0 ? reward.ToString(CultureInfo.InvariantCulture) : null);

            return builder.Length > 0
                ? builder.ToString()
                : GetTranslationOrName(UITranslationEnum.挑战成功);
        }

        /// <summary>
        /// 组装挑战失败 Message：挑战失败 + 描述。
        /// </summary>
        public static string BuildChallengeFailureMessage(MiniGameEntityData miniGameData)
        {
            var builder = new StringBuilder();
            AppendTitleLine(builder, UITranslationEnum.挑战失败);
            AppendDescription(builder, miniGameData);
            return builder.Length > 0 ? builder.ToString() : GetTranslationOrName(UITranslationEnum.挑战失败);
        }

        private static void AppendTitleLine(StringBuilder builder, UITranslationEnum titleEnum)
        {
            if (builder == null)
            {
                return;
            }

            string title = GetTranslationOrName(titleEnum);
            if (string.IsNullOrEmpty(title))
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(title);
        }

        private static void AppendDescription(StringBuilder builder, MiniGameEntityData miniGameData)
        {
            if (builder == null
                || miniGameData == null
                || miniGameData.DescriptionTranslation == UITranslationEnum.Unknown
                || GameEntry.Localization == null)
            {
                return;
            }

            string description = GameEntry.Localization.GetUITranslationStringByTableId(
                miniGameData.DescriptionTranslation);
            if (string.IsNullOrEmpty(description))
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(description);
        }

        private static void AppendPromptParamLine(StringBuilder builder, UITranslationEnum labelEnum, string value)
        {
            if (builder == null || string.IsNullOrEmpty(value))
            {
                return;
            }

            string label = GetTranslationOrName(labelEnum);
            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(label);
            builder.Append('：');
            builder.Append(value);
        }

        private static string GetTranslationOrName(UITranslationEnum labelEnum)
        {
            string label = null;
            if (GameEntry.Localization != null)
            {
                label = GameEntry.Localization.GetUITranslationStringByTableId(labelEnum);
            }

            return string.IsNullOrEmpty(label) ? labelEnum.ToString() : label;
        }

        private static string FormatPromptTimeLimit(float timeLimitSeconds)
        {
            if (Mathf.Approximately(timeLimitSeconds, Mathf.Round(timeLimitSeconds)))
            {
                return Mathf.RoundToInt(timeLimitSeconds).ToString(CultureInfo.InvariantCulture);
            }

            return timeLimitSeconds.ToString("0.#", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 挑战用时：不足 1 小时为 分:秒，否则为 时:分:秒；不带单位。
        /// </summary>
        private static string FormatChallengeElapsedTime(float seconds)
        {
            int totalSeconds = Mathf.FloorToInt(Mathf.Max(0f, seconds));
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            int wholeSeconds = totalSeconds % 60;

            if (hours > 0)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:00}:{1:00}:{2:00}",
                    hours,
                    minutes,
                    wholeSeconds);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}",
                minutes,
                wholeSeconds);
        }

        /// <summary>
        /// 行驶里程：&lt;1000 米用「米」，否则换算为「千米」。单位按当前语言写死在代码中。
        /// </summary>
        private static string FormatTraveledDistance(float meters)
        {
            GetChallengeUnitLabels(out string meterUnit, out string kilometerUnit, out _);
            if (meters >= 1000f)
            {
                return FormatUnitValue(meters / 1000f) + kilometerUnit;
            }

            return FormatUnitValue(meters) + meterUnit;
        }

        /// <summary>
        /// 平均时速：米/秒换算为千米每小时。
        /// </summary>
        private static string FormatAverageSpeed(float meters, float seconds)
        {
            GetChallengeUnitLabels(out _, out _, out string speedUnit);
            float kmh = seconds > 0f ? meters / seconds * 3.6f : 0f;
            return FormatUnitValue(kmh) + speedUnit;
        }

        private static void GetChallengeUnitLabels(
            out string meterUnit,
            out string kilometerUnit,
            out string speedUnit)
        {
            bool useChineseSimplified = GameEntry.Localization != null
                && GameEntry.Localization.AdaptLanguage == Language.ChineseSimplified;

            if (useChineseSimplified)
            {
                meterUnit = "米";
                kilometerUnit = "千米";
                speedUnit = "千米/小时";
                return;
            }

            meterUnit = "m";
            kilometerUnit = "km";
            speedUnit = "km/h";
        }

        private static string FormatUnitValue(float value)
        {
            if (Mathf.Approximately(value, Mathf.Round(value)))
            {
                return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
            }

            return value.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 流式加载放置点：查询已生成实体是否应阻止因距离过远被 Hide。
    /// </summary>
    public static class MiniGameStreamingUtility
    {
        public static bool BlocksStreamingHide(int entityId)
        {
            if (entityId == 0 || GameEntry.Entity == null || !GameEntry.Entity.HasEntity(entityId))
            {
                return false;
            }

            UnityGameFramework.Runtime.Entity entity = GameEntry.Entity.GetEntity(entityId);
            return entity?.Logic is IMiniGameStreamingPin pin && pin.BlocksStreamingHide;
        }
    }

    public static class MiniGameSpotBootstrap
    {
        public static void SpawnAllSpotsInScene()
        {
            MiniGameSpot[] spots = UnityEngine.Object.FindObjectsOfType<MiniGameSpot>(true);
            for (int i = 0; i < spots.Length; i++)
            {
                MiniGameSpot spot = spots[i];
                if (spot == null)
                {
                    continue;
                }

                spot.TrySpawn();
            }
        }

        public static void SpawnSpotsOnTransform(Transform root)
        {
            if (root == null)
            {
                return;
            }

            MiniGameSpot[] spots = root.GetComponentsInChildren<MiniGameSpot>(true);
            for (int i = 0; i < spots.Length; i++)
            {
                MiniGameSpot spot = spots[i];
                if (spot == null)
                {
                    continue;
                }

                spot.TrySpawn();
            }
        }

        public static void HideSpotsOnTransform(Transform root)
        {
            if (root == null)
            {
                return;
            }

            MiniGameSpot[] spots = root.GetComponentsInChildren<MiniGameSpot>(true);
            for (int i = 0; i < spots.Length; i++)
            {
                MiniGameSpot spot = spots[i];
                if (spot == null)
                {
                    continue;
                }

                spot.HideSpawned();
            }
        }
    }
}
