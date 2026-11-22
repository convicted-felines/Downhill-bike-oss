namespace MainGame
{
    /// <summary>
    /// 限时踢球玩法会话内踢球实体的宿主：踢球完成时回调限时宿主，不参与 Spot 刷新。
    /// </summary>
    public sealed class TimedKickBallSessionHost : IMiniGameSpotHost
    {
        private readonly TimedKickBallMiniGameEntity m_Owner;

        public TimedKickBallSessionHost(TimedKickBallMiniGameEntity owner)
        {
            m_Owner = owner;
        }

        public int SpotId => 0;

        public int LinkedSpotId => 0;

        public int Reward => 0;

        public int StaminaCost => 0;

        public int RefreshTime => -1;

        public void NotifyEntityTriggered(int refreshTime)
        {
            m_Owner?.HandleKickBallCompleted();
        }

        public void NotifyEntityTriggeredDeferredHide(int refreshTime, float refreshDelaySeconds)
        {
            m_Owner?.HandleKickBallCompleted();
        }

        public void ReleaseSpawnedEntityOwnership(int entityId)
        {
        }
    }
}
