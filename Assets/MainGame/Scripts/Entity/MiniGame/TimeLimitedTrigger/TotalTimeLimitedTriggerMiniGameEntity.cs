using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 总计时触发：确认开始后启动单次总倒计时，按顺序依次触发路径点即成功；超时未完成则失败并重置。
    /// 确认开始时面向首个路径点并确保上车，游玩期间禁止主动下车；结束或暂停「离开游戏」后恢复。
    /// 同一时刻只允许一个总计时玩法会话；进行中进入其他总计时起点不会弹确认窗。
    /// 对应 <see cref="MiniGameLogicIds.TotalTimeLimitedTrigger"/>。
    /// </summary>
    public sealed class TotalTimeLimitedTriggerMiniGameEntity : WaypointChallengeMiniGameEntityBase
    {
        private static TotalTimeLimitedTriggerMiniGameEntity s_ActiveInstance;

        private bool m_CountdownActive;
        private int m_CurrentWaypointIndex = -1;
        private bool m_RideConstraintsActive;

        protected override bool CanOpenStartPrompt()
        {
            return s_ActiveInstance == null;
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

        protected override void OnMiniGameStarted()
        {
            if (WaypointCount == 0)
            {
                return;
            }

            s_ActiveInstance = this;
            ApplyRideConstraintsOnStart();

            SetStartTriggerActive(false);
            m_CurrentWaypointIndex = 0;
            ApplyActiveWaypointVisibility();

            m_CountdownActive = true;
            MiniGameCountdownUtility.Open(TimeLimitSeconds, this, prefix: string.Empty, suffix: FormatProgressSuffix());
        }

        protected override void OnChallengeReset()
        {
            m_CountdownActive = false;
            m_CurrentWaypointIndex = -1;
        }

        protected override void OnChallengeStopped()
        {
            ClearActiveInstanceIfMine();
            StopCountdown();
            HideGuideArrow();
            ClearRideConstraints();
        }

        protected override void HandleWaypointTriggerEnter(int waypointIndex, Collider other)
        {
            if (!IsGameSessionActive || !m_CountdownActive)
            {
                return;
            }

            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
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
                ClearRideConstraints();
                ClearActiveInstanceIfMine();
                ProgressObserverBridge.NotifyTotalTimeLimitedTriggerCompleted(
                    MiniGameData != null ? MiniGameData.SpotId : 0);
                TryCompleteChallenge();
                return;
            }

            m_CurrentWaypointIndex++;
            ApplyActiveWaypointVisibility();
            MiniGameCountdownUtility.SetSuffix(FormatProgressSuffix());
        }

        protected override void ApplyIdleTriggerState()
        {
            m_CurrentWaypointIndex = -1;
            SetStartTriggerActive(true);
            SetAllWaypointEntitiesActive(false);
            HideGuideArrow();
        }

        private void HandleCountdownTimeout()
        {
            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            ClearRideConstraints();
            ClearActiveInstanceIfMine();
            HandleChallengeTimeout();
        }

        private void ClearActiveInstanceIfMine()
        {
            if (s_ActiveInstance == this)
            {
                s_ActiveInstance = null;
            }
        }

        private void ApplyActiveWaypointVisibility()
        {
            for (int i = 0; i < WaypointCount; i++)
            {
                SetWaypointEntityActive(i, i == m_CurrentWaypointIndex);
            }

            RefreshGuideArrow(m_CurrentWaypointIndex);
        }

        private void StopCountdown()
        {
            m_CountdownActive = false;
            m_CurrentWaypointIndex = -1;
        }

        /// <summary>
        /// 已触发路径点数 / 总路径点数，显示为整数百分比后缀。
        /// </summary>
        private string FormatProgressSuffix()
        {
            int triggeredCount = Mathf.Clamp(m_CurrentWaypointIndex, 0, WaypointCount);
            int percent = WaypointCount > 0
                ? Mathf.FloorToInt(triggeredCount * 100f / WaypointCount)
                : 0;
            return string.Format(" {0}%", percent);
        }

        private void ApplyRideConstraintsOnStart()
        {
            CyclistEntity cyclist = MiniGamePlayerUtility.GetMainCyclist();
            bool wasRiding = cyclist != null && cyclist.cyclistState == CyclistState.骑行;

            // 先上车，再水平转向首个路径点，保证步行开局时车身也对准目标。
            MiniGamePlayerUtility.TryEnsureMainPlayerMounted();

            if (TryGetWaypointWorldPosition(0, out Vector3 firstWaypointPosition))
            {
                MiniGamePlayerUtility.FaceMainPlayerToward(firstWaypointPosition);
            }

            // 开局已在骑行时清零车速，避免带着惯性冲出起点。
            if (wasRiding)
            {
                MiniGamePlayerUtility.TryZeroMainPlayerBikeVelocityIfRiding();
            }

            MiniGamePlayerUtility.SetMainPlayerManualDismountBlocked(true);
            m_RideConstraintsActive = true;
        }

        private void ClearRideConstraints()
        {
            if (!m_RideConstraintsActive)
            {
                return;
            }

            m_RideConstraintsActive = false;
            MiniGamePlayerUtility.SetMainPlayerManualDismountBlocked(false);
        }
    }
}
