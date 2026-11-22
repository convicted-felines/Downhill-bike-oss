using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 限时触发：实体创建即显示首个路径点（根节点不弹确认窗）；
    /// 依次触发路径点并重置倒计时，超时则重置；全部完成后弹窗发奖。
    /// 对应 <see cref="MiniGameLogicIds.TimeLimitedTrigger"/>。
    /// </summary>
    public sealed class TimeLimitedTriggerMiniGameEntity : WaypointChallengeMiniGameEntityBase
    {
        private bool m_CountdownActive;
        private int m_CurrentWaypointIndex = -1;

        protected override bool UseStartPromptTrigger => false;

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

        protected override void OnMiniGameStarted()
        {
            if (WaypointCount == 0)
            {
                return;
            }

            SetStartTriggerActive(false);
            m_CurrentWaypointIndex = 0;
            ApplyActiveWaypointVisibility();

            m_CountdownActive = true;
            MiniGameCountdownUtility.Open(TimeLimitSeconds, this, prefix: string.Empty);
        }

        protected override void OnChallengeReset()
        {
            m_CountdownActive = false;
            m_CurrentWaypointIndex = -1;
        }

        protected override void OnChallengeStopped()
        {
            StopCountdown();
            HideGuideArrow();
        }

        protected override void HandleWaypointTriggerEnter(int waypointIndex, Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            if (!IsGameSessionActive)
            {
                if (waypointIndex != 0)
                {
                    return;
                }

                BeginChallengeWithoutPrompt();
            }

            if (!IsGameSessionActive || !m_CountdownActive)
            {
                return;
            }

            if (waypointIndex != m_CurrentWaypointIndex)
            {
                return;
            }

            PlayWaypointPassedSound();

            if (m_CurrentWaypointIndex >= WaypointCount - 1)
            {
                m_CountdownActive = false;
                MiniGameCountdownUtility.Close();
                TryCompleteChallenge();
                return;
            }

            m_CurrentWaypointIndex++;
            ApplyActiveWaypointVisibility();
            ResetCountdown();
        }

        protected override void ApplyIdleTriggerState()
        {
            m_CurrentWaypointIndex = -1;
            SetStartTriggerActive(false);
            ShowFirstWaypointOnly();
        }

        protected override string BuildChallengeSuccessResultMessage(float elapsedSeconds, float traveledDistanceMeters)
        {
            return MiniGameStartPromptUtility.BuildSimpleChallengeSuccessMessage(MiniGameData);
        }

        private void HandleCountdownTimeout()
        {
            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            HandleChallengeTimeout();
        }

        private void ShowFirstWaypointOnly()
        {
            HideGuideArrow();

            if (WaypointCount <= 0)
            {
                SetAllWaypointEntitiesActive(false);
                return;
            }

            for (int i = 0; i < WaypointCount; i++)
            {
                SetWaypointEntityActive(i, i == 0);
            }
        }

        private void ApplyActiveWaypointVisibility()
        {
            HideGuideArrow();

            for (int i = 0; i < WaypointCount; i++)
            {
                SetWaypointEntityActive(i, i == m_CurrentWaypointIndex);
            }
        }

        private void ResetCountdown()
        {
            MiniGameCountdownUtility.Open(TimeLimitSeconds, this, prefix: string.Empty);
        }

        private void StopCountdown()
        {
            m_CountdownActive = false;
            m_CurrentWaypointIndex = -1;
        }
    }
}
