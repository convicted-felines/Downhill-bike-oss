using GameFramework.Event;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 一次腾空内完成两次后空翻时，永久解锁「超级后空翻」。
    /// </summary>
    [ProgressObserver(
        ProgressObserverIds.DoubleBackFlipInAir,
        ProgressObserverSpawnMode.ProcedureEnter,
        ProgressObserverSignal.None,
        typeof(ProcedureGame))]
    public sealed class DoubleBackFlipInAirObserver : ProgressObserverEntity
    {
        private const string RequiredStuntName = "后空翻";
        private const string TargetStuntName = "超级后空翻";
        private const int RequiredConsecutiveCount = 2;

        private int m_ConsecutiveCount;

        protected override void OnObserverStart()
        {
            GameEntry.Event.Subscribe(StuntExecutedCompletedEvent.EventId, OnStuntCompleted);
        }

        private void OnStuntCompleted(object sender, GameEventArgs e)
        {
            if (e is not StuntExecutedCompletedEvent ne)
            {
                return;
            }

            if (!string.Equals(ne.SourceType, "Bike", System.StringComparison.Ordinal))
            {
                return;
            }

            if (ne.StuntName != RequiredStuntName)
            {
                m_ConsecutiveCount = 0;
                return;
            }

            if (GameEntry.Control == null || !GameEntry.Control.IsAirborne)
            {
                m_ConsecutiveCount = 0;
                return;
            }

            m_ConsecutiveCount++;
            if (m_ConsecutiveCount >= RequiredConsecutiveCount)
            {
                CompleteObserver(() => GameEntry.BuiltinData?.TryUnlockStunt(TargetStuntName));
            }
        }

        protected override void OnObserverStop(bool isShutdown)
        {
            if (GameEntry.Event != null &&
                GameEntry.Event.Check(StuntExecutedCompletedEvent.EventId, OnStuntCompleted))
            {
                GameEntry.Event.Unsubscribe(StuntExecutedCompletedEvent.EventId, OnStuntCompleted);
            }
        }
    }
}
