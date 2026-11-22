using System.Globalization;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 特技计分玩法：确认开始后限时累计完整特技分数，时间结束时判断是否达到过关分数。
    /// 对应 <see cref="MiniGameLogicIds.StuntScoring"/>。
    /// </summary>
    public sealed class StuntScoringMiniGameEntity : ConfirmStartMiniGameEntityBase, IMiniGameSessionAbortable
    {
        private MiniGameStartPromptTrigger m_StartTriggerRelay;
        private bool m_CountdownActive;
        private bool m_SubscribedStuntEvent;
        private float m_TimeLimitSeconds = MiniGameSpotStuntScoringConfigUtility.DefaultTimeLimitSeconds;
        private int m_RequiredScore = MiniGameSpotStuntScoringConfigUtility.DefaultRequiredScore;
        private int m_CurrentScore;
        private long m_ScoreInfoMessageId;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_CountdownActive = false;
            m_CurrentScore = 0;
            m_ScoreInfoMessageId = 0;
            m_TimeLimitSeconds = MiniGameSpotStuntScoringConfigUtility.DefaultTimeLimitSeconds;
            m_RequiredScore = MiniGameSpotStuntScoringConfigUtility.DefaultRequiredScore;

            if (MiniGameData != null)
            {
                m_TimeLimitSeconds = MiniGameSpotStuntScoringConfigUtility.ResolveTimeLimit(MiniGameData.TimeLimitSeconds);
                m_RequiredScore = MiniGameSpotStuntScoringConfigUtility.ResolveRequiredScore(MiniGameData.RequiredScore);
            }

            BindStartTriggerRelay();
            SetStartTriggerActive(true);
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            MiniGameCountdownUtility.CloseIfSession(this);
            UnsubscribeStuntEvent();
            CloseScoreInfoMessage();
            UnbindStartTriggerRelay();
            m_CountdownActive = false;
            m_CurrentScore = 0;
            base.OnHide(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (!m_CountdownActive)
            {
                return;
            }

            if (MiniGameCountdownUtility.GetRemainingSeconds() <= 0f)
            {
                HandleCountdownTimeout();
            }
        }

        protected override string GetPromptMessage()
        {
            return MiniGameStartPromptUtility.BuildPromptMessage(
                MiniGameData,
                UITranslationEnum.特技玩法提示);
        }

        protected override void OnMiniGameStarted()
        {
            SetStartTriggerActive(false);
            m_CurrentScore = 0;
            m_CountdownActive = true;
            SubscribeStuntEvent();
            MiniGameCountdownUtility.Open(m_TimeLimitSeconds, this, prefix: string.Empty);
            RefreshScoreInfoMessage();
        }

        public void AbortSession()
        {
            if (!IsGameSessionActive)
            {
                return;
            }

            EndActiveSession(reenableStartTrigger: true);
            ResetGameSession();
        }

        private void HandleCountdownTimeout()
        {
            if (!IsGameSessionActive || !m_CountdownActive)
            {
                return;
            }

            bool success = m_CurrentScore >= m_RequiredScore;
            EndActiveSession(reenableStartTrigger: !success);

            if (success)
            {
                MiniGameStartPromptUtility.TryOpenResult(
                    MiniGameStartPromptUtility.BuildSimpleChallengeSuccessMessage(MiniGameData));
                TryCompleteTrigger();
                return;
            }

            ResetGameSession();
            MiniGameStartPromptUtility.TryOpenResult(
                MiniGameStartPromptUtility.BuildChallengeFailureMessage(MiniGameData));
        }

        private void EndActiveSession(bool reenableStartTrigger)
        {
            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            UnsubscribeStuntEvent();
            CloseScoreInfoMessage();
            if (reenableStartTrigger)
            {
                SetStartTriggerActive(true);
            }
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
            if (!IsGameSessionActive || !m_CountdownActive)
            {
                return;
            }

            StuntExecutedCompletedEvent ne = e as StuntExecutedCompletedEvent;
            if (ne == null || !ne.IsFullCompletion || ne.StuntScore <= 0)
            {
                return;
            }

            if (!IsMainPlayerStuntSource(ne.Source))
            {
                return;
            }

            m_CurrentScore += ne.StuntScore;
            RefreshScoreInfoMessage();
        }

        private static bool IsMainPlayerStuntSource(Entity source)
        {
            if (source == null)
            {
                return false;
            }

            BikeController mainBike = MiniGamePlayerUtility.GetMainBike();
            if (mainBike != null && source == mainBike)
            {
                return true;
            }

            CyclistEntity mainCyclist = MiniGamePlayerUtility.GetMainCyclist();
            return mainCyclist != null && source == mainCyclist;
        }

        private void RefreshScoreInfoMessage()
        {
            if (GameEntry.UI == null)
            {
                return;
            }

            string message = BuildScoreInfoMessage();
            if (m_ScoreInfoMessageId != 0 && GameEntry.UI.TryUpdateInfoMessage(m_ScoreInfoMessageId, message))
            {
                return;
            }

            CloseScoreInfoMessage();
            m_ScoreInfoMessageId = GameEntry.UI.ShowInfoMessageList(message, -1f);
        }

        private string BuildScoreInfoMessage()
        {
            string label = UITranslationEnum.过关分数.ToString();
            if (GameEntry.Localization != null)
            {
                string translation = GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.过关分数);
                if (!string.IsNullOrEmpty(translation))
                {
                    label = translation;
                }
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}：{1}/{2}",
                label,
                m_CurrentScore,
                m_RequiredScore);
        }

        private void CloseScoreInfoMessage()
        {
            if (m_ScoreInfoMessageId == 0 || GameEntry.UI == null)
            {
                m_ScoreInfoMessageId = 0;
                return;
            }

            GameEntry.UI.CloseInfoMessage(m_ScoreInfoMessageId);
            m_ScoreInfoMessageId = 0;
        }

        private void SetStartTriggerActive(bool active)
        {
            Collider startTrigger = GetComponent<Collider>();
            if (startTrigger != null)
            {
                startTrigger.enabled = active;
            }
        }

        private void BindStartTriggerRelay()
        {
            Collider startTrigger = GetComponent<Collider>();
            if (startTrigger == null)
            {
                Log.Warning("{0}: missing root collider for start prompt.", nameof(StuntScoringMiniGameEntity));
                return;
            }

            m_StartTriggerRelay = startTrigger.GetComponent<MiniGameStartPromptTrigger>();
            if (m_StartTriggerRelay == null)
            {
                m_StartTriggerRelay = startTrigger.gameObject.AddComponent<MiniGameStartPromptTrigger>();
            }

            m_StartTriggerRelay.Bind(this);
        }

        private void UnbindStartTriggerRelay()
        {
            if (m_StartTriggerRelay != null)
            {
                m_StartTriggerRelay.Unbind();
                m_StartTriggerRelay = null;
            }
        }
    }
}
