namespace MainGame
{
    /// <summary>
    /// 自由模式中任意一座线缆传送塔组装完成时，永久解锁「后空翻」。
    /// </summary>
    [ProgressObserver(
        ProgressObserverIds.UnlockBackFlipOnTowerAssembled,
        ProgressObserverSpawnMode.OnSignal,
        ProgressObserverSignal.CableTransferTowerFullyAssembled,
        typeof(Procedure_FreeMode))]
    public sealed class UnlockBackFlipOnTowerAssembledObserver : ProgressObserverEntity
    {
        private const string TargetStuntName = "后空翻";

        protected override void OnObserverStart()
        {
            CompleteObserver(() => GameEntry.BuiltinData?.TryUnlockStunt(TargetStuntName));
        }
    }
}
