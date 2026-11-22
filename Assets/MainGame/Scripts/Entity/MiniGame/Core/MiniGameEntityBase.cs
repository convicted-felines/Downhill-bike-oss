using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式小游戏实体基类：负责发奖、隐藏自身，并通知场景放置点处理刷新。
    /// </summary>
    public abstract class MiniGameEntityBase : Entity
    {
        protected MiniGameEntityData MiniGameData { get; private set; }

        public MiniGameEnum MiniGameType => MiniGameData != null ? MiniGameData.MiniGameType : MiniGameEnum.Unknown;

        public int SpotId => MiniGameData != null ? MiniGameData.SpotId : 0;

        private bool m_Triggered;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            MiniGameData = userData as MiniGameEntityData;
            m_Triggered = false;

            if (MiniGameData == null)
            {
                Log.Error("{0}: userData is not MiniGameEntityData.", GetType().Name);
                return;
            }

            CachedTransform.localScale = MiniGameData.Scale;
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            MiniGameData = null;
            m_Triggered = false;
            base.OnHide(isShutdown, userData);
        }

        protected virtual void TryGrantConfiguredReward()
        {
            if (GameEntry.Setting != null && MiniGameData != null && MiniGameData.Reward > 0)
            {
                GameEntry.UI.ShowGoldReward(MiniGameData.Reward);
            }
        }

        protected void TryCompleteTrigger()
        {
            if (m_Triggered || MiniGameData == null)
            {
                return;
            }

            m_Triggered = true;
            TryGrantConfiguredReward();
            TryMarkFreeModeChallengeCompleted();

            IMiniGameSpotHost spot = MiniGameData.Spot;
            if (spot != null)
            {
                spot.NotifyEntityTriggered(MiniGameData.RefreshTime);
            }
            else
            {
                MiniGameRefreshUtility.MarkCollected(MiniGameData.SpotId, MiniGameData.RefreshTime);
                HideSelf();
            }
        }

        /// <summary>
        /// 发奖并处理刷新，但延迟 Hide 自身。RefreshTime==0 时不延迟（下一帧刷新）。
        /// </summary>
        protected void TryCompleteTriggerDeferredHide(float hideDelaySeconds)
        {
            if (m_Triggered || MiniGameData == null)
            {
                return;
            }

            if (MiniGameData.RefreshTime == 0 || hideDelaySeconds <= 0f)
            {
                TryCompleteTrigger();
                return;
            }

            m_Triggered = true;
            TryGrantConfiguredReward();
            TryMarkFreeModeChallengeCompleted();

            IMiniGameSpotHost spot = MiniGameData.Spot;
            if (spot != null)
            {
                spot.NotifyEntityTriggeredDeferredHide(MiniGameData.RefreshTime, hideDelaySeconds);
            }
            else
            {
                MiniGameRefreshUtility.MarkCollected(MiniGameData.SpotId, MiniGameData.RefreshTime);
            }

            DelayHide(hideDelaySeconds);
        }

        private void TryMarkFreeModeChallengeCompleted()
        {
            if (MiniGameData == null
                || !FreeModeChallengeProgressUtility.IsFreeModeChallengeType(MiniGameData.MiniGameType))
            {
                return;
            }

            FreeModeChallengeProgressUtility.MarkCompleted(MiniGameData.SpotId);
        }

        protected void HideSelf()
        {
            if (GameEntry.Entity != null)
            {
                GameEntry.Entity.HideEntity(this);
            }
        }
    }
}
