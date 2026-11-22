using System.Collections.Generic;
using DG.Tweening;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public sealed class TutorialLevelEntity : LevelEntityBase
    {
        private const float RidingTipPhaseDuration = 3f;

        private enum TutorialPhase
        {
            Walking,
            Riding,
        }

        private TutorialLevelConfig m_Config;
        private TutorialPhase m_Phase = TutorialPhase.Walking;
        private LevelEntityTriggerRelay m_WalkEndRelay;
        private LevelEntityTriggerRelay m_RideEndRelay;
        private bool m_SubscribedMountEvent;
        private Tween m_RidingTipsDelayTween;
        private readonly List<long> m_ActiveInfoMessageIds = new List<long>();

        private long ShowInfoTip(string message, float durationSeconds = -1f)
        {
            long id = GameEntry.UI.ShowInfoMessageList(message, durationSeconds);
            if (id != 0)
            {
                m_ActiveInfoMessageIds.Add(id);
            }

            return id;
        }

        private void CloseAllInfoTips()
        {
            for (int i = 0; i < m_ActiveInfoMessageIds.Count; i++)
            {
                GameEntry.UI.CloseInfoMessage(m_ActiveInfoMessageIds[i]);
            }

            m_ActiveInfoMessageIds.Clear();
        }

        protected override void OnLevelShow()
        {
            m_Config = PrefabLevelConfig as TutorialLevelConfig;
            if (m_Config == null)
            {
                Log.Error("TutorialLevelEntity: missing {0}.", nameof(TutorialLevelConfig));
                LevelHost?.NotifyLevelEntityLoadFailed("missing tutorial config");
                if (GameEntry.Entity != null)
                {
                    GameEntry.Entity.HideEntity(this);
                }

                return;
            }

            base.OnLevelShow();
        }

        protected override void OnLevelBegin()
        {
            base.OnLevelBegin();
            m_Phase = TutorialPhase.Walking;

            if (m_Config.WalkEndPoint != null)
            {

                m_WalkEndRelay = m_Config.WalkEndPoint.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
                BindTriggerRelay(m_WalkEndRelay);
            }

            if (m_Config.RideEndPoint != null)
            {
                m_RideEndRelay = m_Config.RideEndPoint.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
            }

            SetDisplayBikeVisible(true);
            SpawnCyclistOnlyAt(m_Config.PlayerSpawn, InputMode.Stunt);
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句1),
                -1f);
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句7),
                -1f);
        }

        protected override void OnPlayerEntityShowSuccess(ShowEntitySuccessEventArgs ne)
        {
            base.OnPlayerEntityShowSuccess(ne);
            if (ne.Entity.Id == CyclistEntityId)
            {
                LevelHost?.SetBlockAllInput(false);
            }
        }

        protected override void OnLevelHide(bool isShutdown)
        {
            m_ActiveInfoMessageIds.Clear();
            GameEntry.UI.CloseAllInfoMessages();
            UnsubscribeMountEvent();
            KillRidingTipsDelayTween();
            if (m_WalkEndRelay != null)
            {
                m_WalkEndRelay.BindLevelEntity(null);
            }

            if (m_RideEndRelay != null)
            {
                m_RideEndRelay.BindLevelEntity(null);
            }

            m_Config = null;
            base.OnLevelHide(isShutdown);
        }

        public override void OnLevelTriggerRelay(LevelEntityTriggerRelay relay, Collider other)
        {
            if (relay == null || other == null || LevelHost == null || LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            if (!TryGetColliderEntity(other, out Entity entity))
            {
                return;
            }

            if (m_Phase == TutorialPhase.Walking && relay == m_WalkEndRelay)
            {
                if (!IsMainCyclistEntity(entity))
                {
                    return;
                }

                OnWalkEndReached();
                return;
            }

            if (m_Phase == TutorialPhase.Riding && relay == m_RideEndRelay)
            {
                if (!IsMainBikeEntity(entity))
                {
                    return;
                }

                OnRideEndReached();
            }
        }

        private void OnWalkEndReached()
        {
            if (m_Config.WalkEndPoint == null)
            {
                Log.Error("TutorialLevelEntity: walk end point is missing.");
                return;
            }

            CloseAllInfoTips();
            SetDisplayBikeVisible(false);
            Transform bikeSpawnPoint = m_Config.DisplayBike != null ? m_Config.DisplayBike : m_Config.WalkEndPoint;
            SpawnBikeAt(bikeSpawnPoint);
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句2),
                -1f);

            if (m_RideEndRelay != null)
            {
                BindTriggerRelay(m_RideEndRelay);
            }

            SubscribeMountEvent();
            m_Phase = TutorialPhase.Riding;
        }

        private void SubscribeMountEvent()
        {
            if (m_SubscribedMountEvent || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(CyclistMountedBikeEvent.EventId, OnCyclistMountedBike);
            m_SubscribedMountEvent = true;
        }

        private void UnsubscribeMountEvent()
        {
            if (!m_SubscribedMountEvent || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(CyclistMountedBikeEvent.EventId, OnCyclistMountedBike);
            m_SubscribedMountEvent = false;
        }

        private void OnCyclistMountedBike(object sender, GameEventArgs e)
        {
            CyclistMountedBikeEvent ne = e as CyclistMountedBikeEvent;
            if (ne == null || m_Phase != TutorialPhase.Riding || ne.Cyclist == null)
            {
                return;
            }

            if (!IsMainCyclistEntity(ne.Cyclist))
            {
                return;
            }

            UnsubscribeMountEvent();
            OnCyclistMounted();
        }

        private void OnCyclistMounted()
        {
            CloseAllInfoTips();
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句3),
                RidingTipPhaseDuration);

            KillRidingTipsDelayTween();
            m_RidingTipsDelayTween = DOVirtual.DelayedCall(RidingTipPhaseDuration, () =>
            {
                m_RidingTipsDelayTween = null;
                ShowPermanentRidingTips();
            });
        }

        private void ShowPermanentRidingTips()
        {
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句4),
                -1f);
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句5),
                -1f);
        }

        private void KillRidingTipsDelayTween()
        {
            if (m_RidingTipsDelayTween != null && m_RidingTipsDelayTween.IsActive())
            {
                m_RidingTipsDelayTween.Kill();
            }

            m_RidingTipsDelayTween = null;
        }

        private void OnRideEndReached()
        {
            CloseAllInfoTips();
            GameEntry.Setting.SetCloudSyncedBool(Constant.Setting.TutorialCompleted, true);
            GameEntry.Setting.Save();
            RequestLevelComplete("TutorialComplete");
        }

        private void SetDisplayBikeVisible(bool visible)
        {
            if (m_Config?.DisplayBike == null)
            {
                return;
            }

            m_Config.DisplayBike.gameObject.SetActive(visible);
        }


    }
}
