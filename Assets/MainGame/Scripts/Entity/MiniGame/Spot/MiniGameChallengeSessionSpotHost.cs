namespace MainGame
{
    /// <summary>
    /// 限时/总计时玩法会话内子实体的放置点宿主：不参与刷新与流式加载，由挑战实体统一回收。
    /// </summary>
    public sealed class MiniGameChallengeSessionSpotHost : IMiniGameSpotHost
    {
        private readonly int m_Reward;

        public MiniGameChallengeSessionSpotHost(int reward)
        {
            m_Reward = reward;
        }

        public int SpotId => 0;

        public int LinkedSpotId => 0;

        public int Reward => m_Reward;

        public int StaminaCost => 0;

        public int RefreshTime => -1;

        public void NotifyEntityTriggered(int refreshTime)
        {
        }

        public void NotifyEntityTriggeredDeferredHide(int refreshTime, float refreshDelaySeconds)
        {
        }

        public void ReleaseSpawnedEntityOwnership(int entityId)
        {
        }
    }
}
