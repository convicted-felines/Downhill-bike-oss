namespace MainGame
{
    /// <summary>
    /// 外部信号：由 Bridge 或流程回调转发至 <see cref="ProgressObserverComponent"/>。
    /// </summary>
    public enum ProgressObserverSignal
    {
        None = 0,
        ShopOpened = 1,
        ShopPurchaseCompleted = 2,
        LevelReady = 3,
        /// <summary>自由模式：某座线缆传送塔三种零件全部组装完成。</summary>
        CableTransferTowerFullyAssembled = 4,
        /// <summary>自由模式：任意一个总计时触发玩法成功完成。</summary>
        TotalTimeLimitedTriggerCompleted = 5,
    }
}
