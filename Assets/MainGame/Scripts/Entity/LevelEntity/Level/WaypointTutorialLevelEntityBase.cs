using System.Collections.Generic;
using DG.Tweening;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 路径点竞速关卡基类：生成角色与车辆，进入关卡即显示首个路径点，上车后依次引导至通关。
    /// 子类可覆盖提示文案；车型由预制体 <see cref="RacingLevelConfig.SpawnBikeType"/> 配置。
    /// </summary>
    public abstract class WaypointTutorialLevelEntityBase : LevelEntityBase
    {
        private const float DefaultBikeRightOffset = 1f;

        private RacingLevelConfig m_Config;
        private Transform[] m_Waypoints;
        private LevelEntityTriggerRelay[] m_WaypointRelays;
        private int m_CurrentWaypointIndex;
        private int m_CompletedLapCount;
        private bool m_SubscribedMountEvent;
        private bool m_HasMounted;
        private Tween m_MountedTipCloseTween;
        private readonly List<long> m_ActiveInfoMessageIds = new List<long>();

        protected long ShowInfoTip(string message, float durationSeconds = -1f)
        {
            long id = GameEntry.UI.ShowInfoMessageList(message, durationSeconds);
            if (id != 0)
            {
                m_ActiveInfoMessageIds.Add(id);
            }

            return id;
        }

        protected void CloseAllInfoTips()
        {
            for (int i = 0; i < m_ActiveInfoMessageIds.Count; i++)
            {
                GameEntry.UI.CloseInfoMessage(m_ActiveInfoMessageIds[i]);
            }

            m_ActiveInfoMessageIds.Clear();
        }

        protected virtual void ShowInitialTip()
        {
        }

        protected virtual void ShowMountedTip()
        {
        }

        /// <summary>到达第一个路径点后，延迟关闭上车提示的秒数；小于 0 表示不自动关闭。</summary>
        protected virtual float MountedTipCloseDelayAfterFirstWaypoint => -1f;

        protected override void OnLevelShow()
        {
            m_Config = PrefabLevelConfig as RacingLevelConfig;
            if (m_Config == null)
            {
                Log.Error("{0}: missing {1}.", GetType().Name, nameof(RacingLevelConfig));
                LevelHost?.NotifyLevelEntityLoadFailed("missing waypoint tutorial config");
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
            m_HasMounted = false;
            m_CurrentWaypointIndex = 0;
            m_CompletedLapCount = 0;
            m_Waypoints = null;
            m_WaypointRelays = null;
            ResolveWaypoints();
            InitializeWaypoints();
            BindCurrentWaypoint();

            SpawnPlayerAndBike();
            ShowInitialTip();
            SubscribeMountEvent();
        }

        protected override void OnPlayerEntityShowSuccess(ShowEntitySuccessEventArgs ne)
        {
            base.OnPlayerEntityShowSuccess(ne);
            if (ne.Entity.Id == m_CyclistId)
            {
                LevelHost?.SetBlockAllInput(false);
            }
        }

        protected override void OnLevelHide(bool isShutdown)
        {
            m_ActiveInfoMessageIds.Clear();
            GameEntry.UI.CloseAllInfoMessages();
            UnsubscribeMountEvent();
            KillMountedTipCloseTween();
            UnbindAllWaypointRelays();
            m_Config = null;
            m_Waypoints = null;
            m_WaypointRelays = null;
            base.OnLevelHide(isShutdown);
        }

        public override void OnLevelTriggerRelay(LevelEntityTriggerRelay relay, Collider other)
        {
            if (relay == null || other == null || LevelHost == null || LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            if (!m_HasMounted || m_WaypointRelays == null || m_CurrentWaypointIndex >= m_WaypointRelays.Length)
            {
                return;
            }

            if (relay != m_WaypointRelays[m_CurrentWaypointIndex])
            {
                return;
            }

            if (!TryGetColliderEntity(other, out Entity entity) || !IsMainBikeEntity(entity))
            {
                return;
            }

            OnCurrentWaypointReached();
        }

        private void SpawnPlayerAndBike()
        {
            Transform spawnPoint = m_Config.PlayerSpawn;
            if (spawnPoint == null)
            {
                Log.Error("{0}: PlayerSpawn is missing.", GetType().Name);
                return;
            }

            if (LevelHost == null)
            {
                return;
            }

            Vector3 spawnPosition = spawnPoint.position;
            Quaternion spawnRotation = spawnPoint.rotation;
            Vector3 bikeSpawnPos = spawnPosition + spawnPoint.right * DefaultBikeRightOffset;

            LevelHost.RequestEarlyBicycleCamera();
            LevelHost.SetInputMode(InputMode.Stunt);
            LevelHost.SetBlockAllInput(true);
            BeginPlayerSpawnTracking();

            m_CyclistId = LevelHost.SpawnCyclistFromLoadout(spawnPosition, spawnRotation);
            if (m_Config.SpawnBikeType == BikeEnum.Unknown)
            {
                m_BikeId = LevelHost.SpawnBikeFromLoadout(bikeSpawnPos, spawnRotation);
            }
            else
            {
                m_BikeId = GameEntry.Entity.SpawnBikeByTableId((int)m_Config.SpawnBikeType, bikeSpawnPos, spawnRotation);
            }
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
            if (ne == null || m_HasMounted || ne.Cyclist == null)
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
            m_HasMounted = true;
            CloseAllInfoTips();
            ShowMountedTip();

            if (m_WaypointRelays == null || m_WaypointRelays.Length == 0)
            {
                CloseAllInfoTips();
                RequestLevelComplete("WaypointTutorialComplete");
                return;
            }
        }

        private void ResolveWaypoints()
        {
            m_Waypoints = m_Config?.GetWaypoints() ?? System.Array.Empty<Transform>();
        }

        private void InitializeWaypoints()
        {
            ResolveWaypoints();
            if (m_Waypoints == null || m_Waypoints.Length == 0)
            {
                Log.Warning("{0}: no waypoints configured.", GetType().Name);
                m_WaypointRelays = System.Array.Empty<LevelEntityTriggerRelay>();
                return;
            }

            m_WaypointRelays = new LevelEntityTriggerRelay[m_Waypoints.Length];
            float triggerRadius = m_Config.WaypointTriggerRadius;
            for (int i = 0; i < m_Waypoints.Length; i++)
            {
                Transform waypoint = m_Waypoints[i];
                if (waypoint == null)
                {
                    continue;
                }

                EnsureWaypointTriggerCollider(waypoint, triggerRadius);
                m_WaypointRelays[i] = waypoint.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
            }
        }

        private static void EnsureWaypointTriggerCollider(Transform waypoint, float radius)
        {
            Collider collider = waypoint.GetComponent<Collider>();
            if (collider == null)
            {
                SphereCollider sphereCollider = waypoint.gameObject.AddComponent<SphereCollider>();
                sphereCollider.isTrigger = true;
                sphereCollider.radius = radius;
                return;
            }

            collider.isTrigger = true;
        }

        private void BindCurrentWaypoint()
        {
            UnbindAllWaypointRelays();
            SetAllWaypointsActive(false);
            if (m_WaypointRelays == null || m_CurrentWaypointIndex < 0 || m_CurrentWaypointIndex >= m_WaypointRelays.Length)
            {
                return;
            }

            if (m_Waypoints != null && m_CurrentWaypointIndex < m_Waypoints.Length)
            {
                Transform waypoint = m_Waypoints[m_CurrentWaypointIndex];
                if (waypoint != null)
                {
                    waypoint.gameObject.SetActive(true);
                }
            }

            LevelEntityTriggerRelay relay = m_WaypointRelays[m_CurrentWaypointIndex];
            if (relay != null)
            {
                BindTriggerRelay(relay);
            }
        }

        private void SetAllWaypointsActive(bool active)
        {
            if (m_Waypoints == null)
            {
                return;
            }

            for (int i = 0; i < m_Waypoints.Length; i++)
            {
                Transform waypoint = m_Waypoints[i];
                if (waypoint != null)
                {
                    waypoint.gameObject.SetActive(active);
                }
            }
        }

        private void UnbindAllWaypointRelays()
        {
            if (m_WaypointRelays == null)
            {
                return;
            }

            for (int i = 0; i < m_WaypointRelays.Length; i++)
            {
                if (m_WaypointRelays[i] != null)
                {
                    m_WaypointRelays[i].BindLevelEntity(null);
                }
            }
        }

        private void OnCurrentWaypointReached()
        {
            if (GameEntry.Sound != null)
            {
                GameEntry.Sound.PlaySound(SoundEnum.经过触发点);
            }

            if (m_CurrentWaypointIndex == 0 && m_CompletedLapCount == 0)
            {
                ScheduleMountedTipCloseAfterFirstWaypoint();
            }

            if (m_WaypointRelays != null && m_CurrentWaypointIndex >= 0 && m_CurrentWaypointIndex < m_WaypointRelays.Length)
            {
                LevelEntityTriggerRelay relay = m_WaypointRelays[m_CurrentWaypointIndex];
                if (relay != null)
                {
                    relay.BindLevelEntity(null);
                }
            }

            m_CurrentWaypointIndex++;
            if (m_WaypointRelays == null || m_CurrentWaypointIndex >= m_WaypointRelays.Length)
            {
                m_CompletedLapCount++;
                if (m_CompletedLapCount >= m_Config.RequiredLapCount)
                {
                    SetAllWaypointsActive(false);
                    CloseAllInfoTips();
                    RequestLevelComplete("WaypointTutorialComplete");
                    return;
                }

                m_CurrentWaypointIndex = 0;
                BindCurrentWaypoint();
                return;
            }

            BindCurrentWaypoint();
        }

        private void ScheduleMountedTipCloseAfterFirstWaypoint()
        {
            float delaySeconds = MountedTipCloseDelayAfterFirstWaypoint;
            if (delaySeconds < 0f)
            {
                return;
            }

            KillMountedTipCloseTween();
            m_MountedTipCloseTween = DOVirtual.DelayedCall(delaySeconds, () =>
            {
                m_MountedTipCloseTween = null;
                CloseAllInfoTips();
            });
        }

        private void KillMountedTipCloseTween()
        {
            if (m_MountedTipCloseTween != null && m_MountedTipCloseTween.IsActive())
            {
                m_MountedTipCloseTween.Kill();
            }

            m_MountedTipCloseTween = null;
        }
    }
}
