using GameFramework.Event;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 骑行滞空超过 4 秒时获得「飞起来」成就，并解锁特技「浮空」。
    /// </summary>
    [ProgressObserver(
        ProgressObserverIds.FlyUpAchievement,
        ProgressObserverSpawnMode.ProcedureEnter,
        ProgressObserverSignal.None,
        typeof(ProcedureGame))]
    public sealed class FlyUpAchievementObserver : ProgressObserverEntity
    {
        private const string RewardStuntName = "浮空";
        private const float RequiredAirborneSeconds = 4f;

        private BikeController m_Bike;
        private float m_AirborneElapsed;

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
            if (m_Bike == null || !m_Bike.IsRiding || GameEntry.Control == null || !GameEntry.Control.IsAirborne)
            {
                m_AirborneElapsed = 0f;
                return;
            }

            m_AirborneElapsed += elapseSeconds;
            if (m_AirborneElapsed < RequiredAirborneSeconds)
            {
                return;
            }

            CompleteObserver(() =>
            {
                GameEntry.BuiltinData?.TryObtainAchievement(AchievementEnum.飞起来);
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
