namespace MainGame
{
    /// <summary>
    /// 自由模式中任意一个总计时触发玩法成功完成时，永久解锁「右旋」。
    /// </summary>
    [ProgressObserver(
        ProgressObserverIds.UnlockRightSpinOnTotalTimeTrigger,
        ProgressObserverSpawnMode.OnSignal,
        ProgressObserverSignal.TotalTimeLimitedTriggerCompleted,
        typeof(Procedure_FreeMode))]
    public sealed class UnlockRightSpinOnTotalTimeTriggerObserver : ProgressObserverEntity
    {
        private const string TargetStuntName = "右旋";

        protected override void OnObserverStart()
        {
            CompleteObserver(() => GameEntry.BuiltinData?.TryUnlockStunt(TargetStuntName));
        }
    }
}
