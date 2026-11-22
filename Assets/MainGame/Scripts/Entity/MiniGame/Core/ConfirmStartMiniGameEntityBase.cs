using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 需先确认再开始的小游戏基类：玩家进入触发器弹出确认窗，点击开始后进入具体玩法流程。
    /// 子类在 <see cref="OnMiniGameStarted"/> 中实现倒计时、到达目标点等逻辑，完成后调用 <see cref="TryCompleteTrigger"/>。
    /// </summary>
    public abstract class ConfirmStartMiniGameEntityBase : MiniGameEntityBase, IMiniGameStartPromptHost, IMiniGameStreamingPin
    {
        private bool m_GameSessionActive;
        private bool m_SuppressPromptUntilExit;

        protected bool IsGameSessionActive => m_GameSessionActive;

        bool IMiniGameStreamingPin.BlocksStreamingHide => m_GameSessionActive;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_GameSessionActive = false;
            m_SuppressPromptUntilExit = false;
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            MiniGameStartPromptUtility.TryCloseForHost(this);
            m_GameSessionActive = false;
            m_SuppressPromptUntilExit = false;
            base.OnHide(isShutdown, userData);
        }

        protected virtual string GetPromptMessage()
        {
            return MiniGameStartPromptUtility.BuildPromptMessage(MiniGameData);
        }

        void IMiniGameStartPromptHost.OnStartPromptConfirmed()
        {
            HandleStartPromptConfirmed();
        }

        protected virtual void HandleStartPromptConfirmed()
        {
            if (m_GameSessionActive || !CanOpenStartPrompt())
            {
                return;
            }

            m_GameSessionActive = true;
            if (GameEntry.Sound != null)
            {
                GameEntry.Sound.PlaySound(SoundEnum.游戏开始);
            }

            OnMiniGameStarted();
        }

        void IMiniGameStartPromptHost.OnStartPromptDismissed()
        {
            if (!m_GameSessionActive)
            {
                m_SuppressPromptUntilExit = true;
            }
        }

        /// <summary>
        /// 超时或失败后重置会话，允许玩家再次进入起点触发确认流程。
        /// </summary>
        protected void ResetGameSession()
        {
            m_GameSessionActive = false;
        }

        /// <summary>
        /// 是否允许弹出开始确认窗 / 确认开始。子类可在互斥会话进行中返回 false。
        /// </summary>
        protected virtual bool CanOpenStartPrompt()
        {
            return true;
        }

        /// <summary>
        /// 玩家点击「开始游戏」后调用，子类在此启动具体玩法（如倒计时、目标点检测等）。
        /// </summary>
        protected abstract void OnMiniGameStarted();

        internal void HandleStartTriggerEnter(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            if (m_GameSessionActive || m_SuppressPromptUntilExit || !CanOpenStartPrompt())
            {
                return;
            }

            MiniGameStartPromptUtility.TryOpen(
                this,
                GetPromptMessage(),
                MiniGameData != null ? MiniGameData.StaminaCost : 0);
        }

        internal void HandleStartTriggerExit(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            m_SuppressPromptUntilExit = false;
            MiniGameStartPromptUtility.TryCloseForHost(this);
        }
    }
}
