using GameFramework.Event;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 骑行时速超过 140km/h 时获得「超速了」成就，并解锁特技「破风钻」。
    /// </summary>
    [ProgressObserver(
        ProgressObserverIds.OverspeedAchievement,
        ProgressObserverSpawnMode.ProcedureEnter,
        ProgressObserverSignal.None,
        typeof(ProcedureGame))]
    public sealed class OverspeedAchievementObserver : ProgressObserverEntity
    {
        private const string RewardStuntName = "破风钻";
        private const float MinSpeedKmh = 140f;

        private BikeController m_Bike;

        protected override void OnObserverStart()
        {
            TryBindBike(GameEntry.Control?.MainBikeEntity as BikeController);
            GameEntry.Event.Subscribe(BicycleEntityCreatedEvent.EventId, OnBicycleCreated);
        }

        private void OnBicycleCreated(object sender, GameEventArgs e)
        {
            if (e is not BicycleEntityCreatedEvent ne)
            {
                return;
            }

            TryBindBike(GameEntry.Entity.GetGameEntity(ne.EntityId) as BikeController);
            if (m_Bike != null)
            {
                GameEntry.Event.Unsubscribe(BicycleEntityCreatedEvent.EventId, OnBicycleCreated);
            }
        }

        private void TryBindBike(BikeController bike)
        {
            if (bike != null)
            {
                m_Bike = bike;
            }
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            if (m_Bike == null || !m_Bike.IsRiding || m_Bike._BikeControllerPrefabData == null)
            {
                return;
            }

            float speedKmh = m_Bike._BikeControllerPrefabData.speed * 3.6f;
            if (speedKmh <= MinSpeedKmh)
            {
                return;
            }

            CompleteObserver(() =>
            {
                GameEntry.BuiltinData?.TryObtainAchievement(AchievementEnum.超速了);
                GameEntry.BuiltinData?.TryUnlockStunt(RewardStuntName);
            });
        }

        protected override void OnObserverStop(bool isShutdown)
        {
            if (GameEntry.Event != null &&
                GameEntry.Event.Check(BicycleEntityCreatedEvent.EventId, OnBicycleCreated))
            {
                GameEntry.Event.Unsubscribe(BicycleEntityCreatedEvent.EventId, OnBicycleCreated);
            }
        }
    }
}
