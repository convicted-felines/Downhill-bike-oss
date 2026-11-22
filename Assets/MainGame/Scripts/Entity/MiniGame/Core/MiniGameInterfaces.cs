namespace MainGame
{
    /// <summary>
    /// 小游戏放置点宿主：场景 MonoBehaviour 或运行时流式 Spot 均可实现。
    /// </summary>
    public interface IMiniGameSpotHost
    {
        int SpotId { get; }

        /// <summary>
        /// 目标放置点 Id（如传送塔单向指向的目标 SpotId）；无目标时为 0。
        /// </summary>
        int LinkedSpotId { get; }

        /// <summary>
        /// 交互奖励金币。
        /// </summary>
        int Reward { get; }

        /// <summary>
        /// 弹出确认窗玩法点击开始时扣除的体力；0 表示不扣。
        /// </summary>
        int StaminaCost { get; }

        /// <summary>
        /// 刷新时间（分钟；0 为下一帧刷新，负数为只交互一次）。
        /// </summary>
        int RefreshTime { get; }

        void NotifyEntityTriggered(int refreshTime);

        /// <summary>
        /// 放弃对已生成实体的流式所有权且不 Hide（实体已转移给其他宿主，如传送塔挂载零件）。
        /// </summary>
        void ReleaseSpawnedEntityOwnership(int entityId);

        /// <summary>
        /// 完成交互：标记收集并处理刷新，但不 Hide 已生成实体（由实体自行延迟回收）。
        /// </summary>
        /// <param name="refreshDelaySeconds">RefreshTime==0 时刷新启动的额外延迟，避免与延迟隐藏重叠。</param>
        void NotifyEntityTriggeredDeferredHide(int refreshTime, float refreshDelaySeconds);
    }

    /// <summary>
    /// 玩法会话进行中时阻止流式加载系统回收实体（如路径点挑战离开出发点后仍须保持存活）。
    /// </summary>
    public interface IMiniGameStreamingPin
    {
        bool BlocksStreamingHide { get; }
    }

    /// <summary>
    /// 小游戏开始确认弹窗的宿主：由需要「先确认再开始」的小游戏实体实现。
    /// </summary>
    public interface IMiniGameStartPromptHost
    {
        void OnStartPromptConfirmed();

        /// <summary>
        /// 玩家点击关闭按钮主动取消确认弹窗。
        /// </summary>
        void OnStartPromptDismissed();
    }

    /// <summary>
    /// 可被设置界面等主动中止的限时小玩法会话（倒计时进行中）。
    /// </summary>
    public interface IMiniGameSessionAbortable
    {
        void AbortSession();
    }
}
