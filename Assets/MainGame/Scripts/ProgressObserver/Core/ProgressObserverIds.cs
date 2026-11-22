namespace MainGame
{
    /// <summary>
    /// 进度观察任务 Id（持久化完成态与特性声明共用，避免字符串拼写错误）。
    /// </summary>
    public static class ProgressObserverIds
    {
        public const string DoubleFrontFlipInAir = "DoubleFrontFlipInAir";
        public const string DoubleBackFlipInAir = "DoubleBackFlipInAir";
        public const string UnlockBackFlipOnTowerAssembled = "UnlockBackFlipOnTowerAssembled";
        public const string UnlockRightSpinOnTotalTimeTrigger = "UnlockRightSpinOnTotalTimeTrigger";
        public const string ShopCollector = "ShopCollector";
        public const string OverspeedAchievement = "OverspeedAchievement";
        public const string FlyUpAchievement = "FlyUpAchievement";
    }
}
