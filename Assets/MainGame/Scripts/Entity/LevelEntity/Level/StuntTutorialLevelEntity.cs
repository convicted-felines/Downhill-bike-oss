using System.Collections.Generic;
using DG.Tweening;
using GameFramework;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 特技指引关卡：自动上车并禁下车，显示序章提示；触发跳跃点后开放滑板公园与下车，再进入特技练习阶段。
    /// </summary>
    public sealed class StuntTutorialLevelEntity : LevelEntityBase
    {
        private const float DefaultBikeRightOffset = 1f;
        private const float PostJumpTipDurationSeconds = 5f;

        /// <summary>通关序章3后永久解锁的特技显示名（须与 StuntActionData.stuntDisplayName 一致）。</summary>
        private static readonly string[] CompletionRewardStuntNames =
        {
            "左转身",
            "右转身",
            "后转身",
        };

        private StuntTutorialLevelConfig m_Config;
        private LevelEntityTriggerRelay m_JumpPointRelay;
        private bool m_RidingIntroStarted;
        private bool m_JumpPointReached;
        private bool m_StuntPhaseStarted;
        private bool m_SubscribedStuntEvent;
        private bool m_ManualDismountBlocked;
        private Tween m_PostJumpTipTween;
        private readonly List<long> m_ActiveInfoMessageIds = new List<long>();
        private readonly Dictionary<string, int> m_RequiredCountByStunt = new Dictionary<string, int>(System.StringComparer.Ordinal);
        private readonly Dictionary<string, int> m_CompletedCountByStunt = new Dictionary<string, int>(System.StringComparer.Ordinal);

        private long ShowInfoTip(string message, float durationSeconds = -1f)
        {
            long id = GameEntry.UI.ShowInfoMessageList(message, durationSeconds);
            if (id != 0)
            {
                m_ActiveInfoMessageIds.Add(id);
            }

            return id;
        }

        private void CloseAllInfoTips()
        {
            for (int i = 0; i < m_ActiveInfoMessageIds.Count; i++)
            {
                GameEntry.UI.CloseInfoMessage(m_ActiveInfoMessageIds[i]);
            }

            m_ActiveInfoMessageIds.Clear();
        }

        protected override void OnLevelShow()
        {
            m_Config = PrefabLevelConfig as StuntTutorialLevelConfig;
            if (m_Config == null)
            {
                Log.Error("{0}: missing {1}.", GetType().Name, nameof(StuntTutorialLevelConfig));
                LevelHost?.NotifyLevelEntityLoadFailed("missing stunt tutorial config");
                if (GameEntry.Entity != null)
                {
                    GameEntry.Entity.HideEntity(this);
                }

                return;
            }

            if (!BuildRequirementMaps())
            {
                Log.Error("{0}: no valid stunt requirements configured.", GetType().Name);
                LevelHost?.NotifyLevelEntityLoadFailed("missing stunt tutorial requirements");
                if (GameEntry.Entity != null)
                {
                    GameEntry.Entity.HideEntity(this);
                }

                return;
            }

            base.OnLevelShow();
        }

        protected override void OnLevelBegin()
        {
            base.OnLevelBegin();
            m_RidingIntroStarted = false;
            m_JumpPointReached = false;
            m_StuntPhaseStarted = false;
            m_ManualDismountBlocked = false;
            SetSkateParkVisible(false);
            SetupJumpPointTrigger();
            SpawnPlayerAndBike();
        }

        protected override void OnPlayerEntityShowSuccess(ShowEntitySuccessEventArgs ne)
        {
            base.OnPlayerEntityShowSuccess(ne);
            if (ne.Entity.Id != m_CyclistId && ne.Entity.Id != m_BikeId)
            {
                return;
            }

            if (!m_RidingIntroStarted)
            {
                // 基类在自行车就绪时会放行输入；开场需等上车完成后再放行。
                LevelHost?.SetBlockAllInput(true);
            }

            TryStartRidingIntro();
        }

        public override void OnLevelTriggerRelay(LevelEntityTriggerRelay relay, Collider other)
        {
            if (m_JumpPointReached || relay != m_JumpPointRelay || LevelHost == null || LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            if (!TryGetColliderEntity(other, out Entity entity))
            {
                return;
            }

            if (!IsMainBikeEntity(entity) && !IsMainCyclistEntity(entity))
            {
                return;
            }

            OnJumpPointReached();
        }

        protected override void OnLevelHide(bool isShutdown)
        {
            ClearManualDismountBlock();
            m_ActiveInfoMessageIds.Clear();
            GameEntry.UI.CloseAllInfoMessages();
            UnsubscribeStuntEvent();
            KillPostJumpTipTween();
            UnbindJumpPointRelay();
            m_Config = null;
            m_RequiredCountByStunt.Clear();
            m_CompletedCountByStunt.Clear();
            base.OnLevelHide(isShutdown);
        }

        private bool BuildRequirementMaps()
        {
            m_RequiredCountByStunt.Clear();
            m_CompletedCountByStunt.Clear();
            IReadOnlyList<StuntTutorialRequirement> requirements = m_Config?.StuntRequirements;
            if (requirements == null || requirements.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < requirements.Count; i++)
            {
                StuntTutorialRequirement requirement = requirements[i];
                string displayName = requirement?.ResolveDisplayName();
                if (string.IsNullOrEmpty(displayName))
                {
                    Log.Warning("{0}: stunt requirement[{1}] is missing StuntActionData.", GetType().Name, i);
                    continue;
                }

                m_RequiredCountByStunt[displayName] = requirement.RequiredCount;
                m_CompletedCountByStunt[displayName] = 0;
            }

            return m_RequiredCountByStunt.Count > 0;
        }

        private void SpawnPlayerAndBike()
        {
            Transform spawnPoint = m_Config.PlayerSpawn;
            if (spawnPoint == null)
            {
                Log.Error("{0}: PlayerSpawn is missing.", GetType().Name);
                return;
            }

            if (LevelHost == null)
            {
                return;
            }

            Vector3 spawnPosition = spawnPoint.position;
            Quaternion spawnRotation = spawnPoint.rotation;
            Vector3 bikeSpawnPos = spawnPosition + spawnPoint.right * DefaultBikeRightOffset;

            LevelHost.RequestEarlyBicycleCamera();
            LevelHost.SetInputMode(InputMode.Stunt);
            LevelHost.SetBlockAllInput(true);
            BeginPlayerSpawnTracking();

            m_CyclistId = LevelHost.SpawnCyclistFromLoadout(spawnPosition, spawnRotation);
            m_BikeId = GameEntry.Entity.SpawnBikeByTableId((int)BikeEnum.车3, bikeSpawnPos, spawnRotation);
        }

        private void TryStartRidingIntro()
        {
            if (m_RidingIntroStarted)
            {
                return;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData?.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            BikeController bike = GameEntry.BuiltinData?.GetGlobalTemporaryData("mainBike") as BikeController;
            if (cyclist == null || bike == null)
            {
                return;
            }

            m_RidingIntroStarted = true;
            if (cyclist.cyclistState != CyclistState.骑行
                && !cyclist.TryEnterCycling(bike, ignoreWalkMountGroundCheck: true))
            {
                Log.Warning("{0}: failed to auto-mount bike at intro.", GetType().Name);
            }

            SetManualDismountBlocked(true);
            LevelHost?.SetBlockAllInput(false);
            ShowIntroTips();
        }

        private void ShowIntroTips()
        {
            ShowInfoTip(GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章3提示语句1), -1f);
            ShowInfoTip(GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章3提示语句2), -1f);
            ShowInfoTip(GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章3提示语句3), -1f);
        }

        private void OnJumpPointReached()
        {
            m_JumpPointReached = true;
            UnbindJumpPointRelay();
            CloseAllInfoTips();
            SetSkateParkVisible(true);
            SetManualDismountBlocked(false);

            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章3提示语句4),
                PostJumpTipDurationSeconds);
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章3提示语句5),
                PostJumpTipDurationSeconds);

            KillPostJumpTipTween();
            m_PostJumpTipTween = DOVirtual.DelayedCall(PostJumpTipDurationSeconds, () =>
            {
                m_PostJumpTipTween = null;
                BeginStuntTutorialPhase();
            });
        }

        private void BeginStuntTutorialPhase()
        {
            if (m_StuntPhaseStarted)
            {
                return;
            }

            m_StuntPhaseStarted = true;
            CloseAllInfoTips();
            UnlockConfiguredStunts();
            ShowReleaseMethodTips();
            SubscribeStuntEvent();
        }

        private void UnlockConfiguredStunts()
        {
            if (GameEntry.BuiltinData == null)
            {
                return;
            }

            foreach (string displayName in m_RequiredCountByStunt.Keys)
            {
                GameEntry.BuiltinData.TryUnlockStunt(displayName);
            }
        }

        private void ShowReleaseMethodTips()
        {
            IReadOnlyList<StuntTutorialRequirement> requirements = m_Config.StuntRequirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                StuntTutorialRequirement requirement = requirements[i];
                StuntActionData stunt = requirement?.Stunt;
                if (stunt == null)
                {
                    continue;
                }

                string releaseText = stunt.GetReleaseInputDisplayText();
                if (string.IsNullOrEmpty(releaseText))
                {
                    continue;
                }

                string stuntNameText = GameEntry.Localization.GetStuntTranslationString(
                    stunt.stuntDisplayName ?? string.Empty);
                if (string.IsNullOrEmpty(stuntNameText))
                {
                    stuntNameText = stunt.stuntDisplayName;
                }

                ShowInfoTip(Utility.Text.Format("{0} - {1}", releaseText, stuntNameText), -1f);
            }
        }

        private void SetupJumpPointTrigger()
        {
            UnbindJumpPointRelay();
            Transform jumpPoint = m_Config.JumpPoint;
            if (jumpPoint == null)
            {
                Log.Warning("{0}: JumpPoint is missing.", GetType().Name);
                return;
            }

            Collider collider = jumpPoint.GetComponent<Collider>();
            if (collider != null)
            {
                collider.isTrigger = true;
            }

            m_JumpPointRelay = jumpPoint.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
            BindTriggerRelay(m_JumpPointRelay);
        }

        private void UnbindJumpPointRelay()
        {
            if (m_JumpPointRelay != null)
            {
                m_JumpPointRelay.BindLevelEntity(null);
                m_JumpPointRelay = null;
            }
        }

        private void SetSkateParkVisible(bool visible)
        {
            GameObject skatePark = m_Config != null ? m_Config.SkatePark : null;
            if (skatePark != null)
            {
                skatePark.SetActive(visible);
            }
        }

        private void SetManualDismountBlocked(bool blocked)
        {
            MiniGamePlayerUtility.SetMainPlayerManualDismountBlocked(blocked);
            m_ManualDismountBlocked = blocked;
        }

        private void ClearManualDismountBlock()
        {
            if (!m_ManualDismountBlocked)
            {
                return;
            }

            MiniGamePlayerUtility.SetMainPlayerManualDismountBlocked(false);
            m_ManualDismountBlocked = false;
        }

        private void SubscribeStuntEvent()
        {
            if (m_SubscribedStuntEvent || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompleted);
            m_SubscribedStuntEvent = true;
        }

        private void UnsubscribeStuntEvent()
        {
            if (!m_SubscribedStuntEvent || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompleted);
            m_SubscribedStuntEvent = false;
        }

        private void OnStuntExecutedCompleted(object sender, GameEventArgs e)
        {
            if (!m_StuntPhaseStarted || LevelHost == null || LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            StuntExecutedCompletedEvent ne = e as StuntExecutedCompletedEvent;
            if (ne == null || string.IsNullOrEmpty(ne.StuntName))
            {
                return;
            }

            if (!string.Equals(ne.SourceType, "Bike", System.StringComparison.Ordinal))
            {
                return;
            }

            if (ne.Source == null || !IsMainBikeEntity(ne.Source))
            {
                return;
            }

            string stuntName = ne.StuntName.Trim();
            if (!m_RequiredCountByStunt.ContainsKey(stuntName))
            {
                return;
            }

            m_CompletedCountByStunt.TryGetValue(stuntName, out int completed);
            m_CompletedCountByStunt[stuntName] = completed + 1;

            if (AreAllRequirementsMet())
            {
                CloseAllInfoTips();
                UnlockCompletionRewardStunts();
                RequestLevelComplete("StuntTutorialComplete");
            }
        }

        private void UnlockCompletionRewardStunts()
        {
            if (GameEntry.BuiltinData == null)
            {
                return;
            }

            for (int i = 0; i < CompletionRewardStuntNames.Length; i++)
            {
                GameEntry.BuiltinData.TryUnlockStunt(CompletionRewardStuntNames[i]);
            }
        }

        private bool AreAllRequirementsMet()
        {
            foreach (KeyValuePair<string, int> pair in m_RequiredCountByStunt)
            {
                m_CompletedCountByStunt.TryGetValue(pair.Key, out int completed);
                if (completed < pair.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private void KillPostJumpTipTween()
        {
            if (m_PostJumpTipTween != null && m_PostJumpTipTween.IsActive())
            {
                m_PostJumpTipTween.Kill();
            }

            m_PostJumpTipTween = null;
        }
    }
}
