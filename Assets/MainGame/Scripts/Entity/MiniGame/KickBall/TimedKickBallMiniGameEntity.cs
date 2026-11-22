using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 限时踢球玩法：一般任务点确认后生成踢球实体并倒计时；限时内踢完成功，超时失败并回收踢球实体。
    /// 对应 <see cref="MiniGameLogicIds.TimedKickBall"/>。
    /// </summary>
    public sealed class TimedKickBallMiniGameEntity : ConfirmStartMiniGameEntityBase, IMiniGameSessionAbortable
    {
        private MiniGameStartPromptTrigger m_StartTriggerRelay;
        private bool m_CountdownActive;
        private int m_KickBallEntityId;
        private float m_TimeLimitSeconds = MiniGameSpotKickBallConfigUtility.DefaultTimeLimitSeconds;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_CountdownActive = false;
            m_KickBallEntityId = 0;
            m_TimeLimitSeconds = MiniGameData != null
                ? MiniGameSpotKickBallConfigUtility.ResolveTimeLimit(MiniGameData.TimeLimitSeconds)
                : MiniGameSpotKickBallConfigUtility.DefaultTimeLimitSeconds;

            BindStartTriggerRelay();
            SetStartTriggerActive(true);
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            MiniGameCountdownUtility.CloseIfSession(this);
            HideKickBallEntity();
            UnbindStartTriggerRelay();
            m_CountdownActive = false;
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
                UITranslationEnum.开始踢球玩法);
        }

        protected override void OnMiniGameStarted()
        {
            SetStartTriggerActive(false);
            if (!TrySpawnKickBallEntity())
            {
                ResetGameSession();
                SetStartTriggerActive(true);
                return;
            }

            m_CountdownActive = true;
            MiniGameCountdownUtility.Open(m_TimeLimitSeconds, this, prefix: string.Empty);
        }

        public void AbortSession()
        {
            if (!IsGameSessionActive)
            {
                return;
            }

            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            HideKickBallEntity();
            SetStartTriggerActive(true);
            ResetGameSession();
        }

        /// <summary>踢球实体全部进门后由 <see cref="TimedKickBallSessionHost"/> 回调。</summary>
        internal void HandleKickBallCompleted()
        {
            if (!IsGameSessionActive || !m_CountdownActive)
            {
                return;
            }

            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            MiniGameStartPromptUtility.TryOpenResult(
                MiniGameStartPromptUtility.BuildSimpleChallengeSuccessMessage(MiniGameData));

            // RefreshTime==0 下一帧整体刷新，踢球实体立即回收；否则延迟隐藏球门实体。
            if (MiniGameData != null && MiniGameData.RefreshTime != 0)
            {
                DelayHideKickBallEntity(SuccessHideDelaySeconds);
            }
            else
            {
                HideKickBallEntity();
            }

            TryCompleteTrigger();
        }

        private const float SuccessHideDelaySeconds = 2f;

        private void DelayHideKickBallEntity(float delaySeconds)
        {
            if (m_KickBallEntityId == 0 || GameEntry.Entity == null)
            {
                m_KickBallEntityId = 0;
                return;
            }

            int entityId = m_KickBallEntityId;
            m_KickBallEntityId = 0;

            Entity kickBallEntity = GameEntry.Entity.GetGameEntity(entityId);
            if (kickBallEntity != null)
            {
                kickBallEntity.DelayHide(delaySeconds);
                return;
            }

            GameEntry.Entity.HideEntity(entityId);
        }

        private void HandleCountdownTimeout()
        {
            if (!IsGameSessionActive)
            {
                return;
            }

            m_CountdownActive = false;
            MiniGameCountdownUtility.Close();
            HideKickBallEntity();
            SetStartTriggerActive(true);
            ResetGameSession();
            MiniGameStartPromptUtility.TryOpenResult(
                MiniGameStartPromptUtility.BuildChallengeFailureMessage(MiniGameData));
        }

        private bool TrySpawnKickBallEntity()
        {
            if (GameEntry.Entity == null || GameEntry.DataTable == null || MiniGameData == null)
            {
                Log.Warning("{0}: cannot spawn kick ball, missing runtime services.", nameof(TimedKickBallMiniGameEntity));
                return false;
            }

            DRMiniGame kickBallConfig = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)MiniGameEnum.踢球玩法);
            if (kickBallConfig == null || string.IsNullOrEmpty(kickBallConfig.AssetName))
            {
                Log.Warning("{0}: missing config for {1}.", nameof(TimedKickBallMiniGameEntity), MiniGameEnum.踢球玩法);
                return false;
            }

            if (!MiniGameRegistry.TryGetLogicType(kickBallConfig, out System.Type logicType))
            {
                Log.Warning(
                    "{0}: no logic registered for {1} (LogicId={2}).",
                    nameof(TimedKickBallMiniGameEntity),
                    kickBallConfig.Id,
                    MiniGameRegistry.ResolveLogicId(kickBallConfig));
                return false;
            }

            var sessionEntry = new MiniGameSpotChallengeSessionEntry();
            sessionEntry.SetData(
                MiniGameEnum.踢球玩法,
                CachedTransform.position,
                CachedTransform.rotation,
                CachedTransform.localScale,
                reward: 0,
                kickBallBalls: MiniGameData.KickBallBalls,
                kickBallGoal: MiniGameData.KickBallGoal);

            var host = new TimedKickBallSessionHost(this);
            m_KickBallEntityId = GameEntry.Entity.ShowMiniGameEntity(
                logicType,
                host,
                kickBallConfig,
                CachedTransform.position,
                CachedTransform.rotation,
                CachedTransform.localScale,
                sessionEntry);

            return m_KickBallEntityId != 0;
        }

        private void HideKickBallEntity()
        {
            if (m_KickBallEntityId == 0 || GameEntry.Entity == null)
            {
                m_KickBallEntityId = 0;
                return;
            }

            if (GameEntry.Entity.HasEntity(m_KickBallEntityId))
            {
                GameEntry.Entity.HideEntity(m_KickBallEntityId);
            }

            m_KickBallEntityId = 0;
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
                Log.Warning("{0}: missing root collider for start prompt.", nameof(TimedKickBallMiniGameEntity));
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
