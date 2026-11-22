using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 限时/总计时玩法公共基类：按需 Show 路径点实体，隐藏时 Hide；默认根节点碰撞体作为开始确认触发器。
    /// </summary>
    public abstract class WaypointChallengeMiniGameEntityBase : ConfirmStartMiniGameEntityBase, IMiniGameWaypointHost, IMiniGameSessionAbortable
    {
        private MiniGameStartPromptTrigger m_StartTriggerRelay;
        private readonly Dictionary<int, int> m_ActiveWaypointEntities = new Dictionary<int, int>();
        private readonly List<int> m_ActiveChallengeSessionEntities = new List<int>();
        private MiniGameSpotWaypointData[] m_Waypoints;
        private MiniGameSpotChallengeSessionEntry[] m_ChallengeSessionSpots = System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
        private float m_TimeLimitSeconds;
        private int m_ConfiguredWaypointCount;

        private bool m_TrackingChallengeStats;
        private float m_ChallengeElapsedSeconds;
        private float m_TraveledDistanceMeters;
        private Vector3 m_LastTrackPosition;
        private bool m_HasLastTrackPosition;

        private int m_GuideArrowEntityId;
        private bool m_HasGuideArrow;
        private DirectionalArrowEntityData m_GuideArrowData;
        private int m_PendingGuideArrowWaypoint = -1;

        protected float TimeLimitSeconds => m_TimeLimitSeconds;

        protected int WaypointCount => m_ConfiguredWaypointCount;

        /// <summary>是否使用根节点开始确认触发器；限时触发等玩法可关闭。</summary>
        protected virtual bool UseStartPromptTrigger => true;

        protected bool TryGetWaypointWorldPosition(int waypointIndex, out Vector3 position)
        {
            if (m_Waypoints == null
                || waypointIndex < 0
                || waypointIndex >= m_ConfiguredWaypointCount)
            {
                position = default;
                return false;
            }

            position = m_Waypoints[waypointIndex].Position;
            return true;
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            if (!TryResolveChallengeConfig())
            {
                Log.Warning("{0}: missing waypoint challenge config.", GetType().Name);
                return;
            }

            BindStartTriggerRelay();
            ApplyIdleTriggerState();
            OnChallengeReset();
            ResetChallengeStats();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            OnChallengeStopped();
            MiniGameCountdownUtility.CloseIfSession(this);
            HideGuideArrow();
            ResetChallengeStats();
            UnbindStartTriggerRelay();
            HideAllWaypointEntities();
            HideChallengeSessionEntities();
            base.OnHide(isShutdown, userData);
        }

        /// <summary>玩家主动退出当前限时挑战（关闭倒计时并回到待机，不弹失败结果）。</summary>
        public void AbortSession()
        {
            if (!IsGameSessionActive)
            {
                return;
            }

            OnChallengeStopped();
            MiniGameCountdownUtility.Close();
            StopChallengeStats();
            HideGuideArrow();
            HideChallengeSessionEntities();
            ApplyIdleTriggerState();
            ResetGameSession();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            UpdateChallengeStats(elapseSeconds);

            if (m_PendingGuideArrowWaypoint >= 0 && !m_HasGuideArrow)
            {
                TryApplyGuideArrow();
            }
        }

        protected override void HandleStartPromptConfirmed()
        {
            if (IsGameSessionActive || !CanOpenStartPrompt())
            {
                return;
            }

            SpawnChallengeSessionEntities();
            BeginChallengeStats();
            base.HandleStartPromptConfirmed();
        }

        void IMiniGameWaypointHost.HandleWaypointTriggerEnter(int waypointIndex, Collider other)
        {
            HandleWaypointTriggerEnter(waypointIndex, other);
        }

        protected abstract void OnChallengeReset();

        protected abstract void OnChallengeStopped();

        protected abstract void HandleWaypointTriggerEnter(int waypointIndex, Collider other);

        /// <summary>成功经过当前路径点时播放提示音。</summary>
        protected void PlayWaypointPassedSound()
        {
            if (GameEntry.Sound != null)
            {
                GameEntry.Sound.PlaySound(SoundEnum.经过触发点);
            }
        }

        protected void SetWaypointEntityActive(int waypointIndex, bool active)
        {
            if (active)
            {
                ShowWaypointEntity(waypointIndex);
                return;
            }

            HideWaypointEntity(waypointIndex);
        }

        protected void SetAllWaypointEntitiesActive(bool active)
        {
            if (!active)
            {
                HideAllWaypointEntities();
                return;
            }

            for (int i = 0; i < m_ConfiguredWaypointCount; i++)
            {
                ShowWaypointEntity(i);
            }
        }

        protected void SetStartTriggerActive(bool active)
        {
            if (!UseStartPromptTrigger)
            {
                active = false;
            }

            Collider startTrigger = GetComponent<Collider>();
            if (startTrigger != null)
            {
                // 碰撞体在实体根节点上，只能改 enabled，不可 SetActive 整节点。
                startTrigger.enabled = active;
            }
        }

        protected abstract void ApplyIdleTriggerState();

        /// <summary>无确认弹窗时直接开始挑战（如限时触发碰到首个路径点）。</summary>
        protected void BeginChallengeWithoutPrompt()
        {
            HandleStartPromptConfirmed();
        }

        protected virtual string BuildChallengeSuccessResultMessage(float elapsedSeconds, float traveledDistanceMeters)
        {
            return MiniGameStartPromptUtility.BuildChallengeSuccessMessage(
                MiniGameData,
                elapsedSeconds,
                traveledDistanceMeters);
        }

        protected void TryCompleteChallenge()
        {
            float elapsedSeconds = m_ChallengeElapsedSeconds;
            float traveledDistance = m_TraveledDistanceMeters;
            StopChallengeStats();
            HideGuideArrow();

            HideChallengeSessionEntities();
            MiniGameStartPromptUtility.TryOpenResult(
                BuildChallengeSuccessResultMessage(elapsedSeconds, traveledDistance));
            TryCompleteTrigger();
        }

        /// <summary>
        /// 倒计时超时：失败提示后重置玩法会话。
        /// </summary>
        protected void HandleChallengeTimeout()
        {
            StopChallengeStats();
            HideGuideArrow();
            HideChallengeSessionEntities();
            ApplyIdleTriggerState();
            ResetGameSession();
            MiniGameStartPromptUtility.TryOpenResult(
                MiniGameStartPromptUtility.BuildChallengeFailureMessage(MiniGameData));
        }

        /// <summary>
        /// 显示/刷新指向当前路径点的指引箭头（跟随自行车根节点）。
        /// </summary>
        protected void RefreshGuideArrow(int waypointIndex)
        {
            m_PendingGuideArrowWaypoint = waypointIndex;
            TryApplyGuideArrow();
        }

        protected void HideGuideArrow()
        {
            m_PendingGuideArrowWaypoint = -1;

            if (!m_HasGuideArrow || GameEntry.Entity == null)
            {
                m_HasGuideArrow = false;
                m_GuideArrowEntityId = 0;
                m_GuideArrowData = null;
                return;
            }

            GameEntry.Entity.HideEntity(m_GuideArrowEntityId);
            m_HasGuideArrow = false;
            m_GuideArrowEntityId = 0;
            m_GuideArrowData = null;
        }

        private void TryApplyGuideArrow()
        {
            int waypointIndex = m_PendingGuideArrowWaypoint;
            if (waypointIndex < 0
                || waypointIndex >= m_ConfiguredWaypointCount
                || m_Waypoints == null
                || GameEntry.Entity == null)
            {
                HideGuideArrow();
                return;
            }

            if (GameEntry.UI == null || GameEntry.UI.WorldUIRoot == null)
            {
                Log.Warning("Cannot show directional arrow: WorldUIRoot is not assigned.");
                m_PendingGuideArrowWaypoint = -1;
                return;
            }

            if (!MiniGamePlayerUtility.TryGetMainBikeRootTransform(out Transform bikeRoot))
            {
                return;
            }

            Vector3 pointTarget = m_Waypoints[waypointIndex].Position;
            if (m_HasGuideArrow && m_GuideArrowData != null)
            {
                m_GuideArrowData.FollowTarget = bikeRoot;
                m_GuideArrowData.PointTarget = pointTarget;
                return;
            }

            m_GuideArrowEntityId = CommonUtility.TemporaryId;
            m_GuideArrowData = new DirectionalArrowEntityData(m_GuideArrowEntityId)
            {
                FollowTarget = bikeRoot,
                PointTarget = pointTarget,
            };

            GameEntry.Entity.ShowDirectionalArrow(m_GuideArrowData);
            m_HasGuideArrow = true;
        }

        protected void HideChallengeSessionEntities()
        {
            MiniGameSpotChallengeSessionUtility.HideSpawnedEntities(m_ActiveChallengeSessionEntities);
        }

        private void BeginChallengeStats()
        {
            ResetChallengeStats();
            m_TrackingChallengeStats = true;
            if (MiniGamePlayerUtility.TryGetMainPlayerTrackPosition(out Vector3 position))
            {
                m_LastTrackPosition = position;
                m_HasLastTrackPosition = true;
            }
        }

        private void StopChallengeStats()
        {
            m_TrackingChallengeStats = false;
        }

        private void ResetChallengeStats()
        {
            m_TrackingChallengeStats = false;
            m_ChallengeElapsedSeconds = 0f;
            m_TraveledDistanceMeters = 0f;
            m_LastTrackPosition = default;
            m_HasLastTrackPosition = false;
        }

        private void UpdateChallengeStats(float elapseSeconds)
        {
            if (!m_TrackingChallengeStats || !IsGameSessionActive)
            {
                return;
            }

            if (elapseSeconds > 0f)
            {
                m_ChallengeElapsedSeconds += elapseSeconds;
            }

            if (!MiniGamePlayerUtility.TryGetMainPlayerTrackPosition(out Vector3 position))
            {
                return;
            }

            if (m_HasLastTrackPosition)
            {
                m_TraveledDistanceMeters += Vector3.Distance(m_LastTrackPosition, position);
            }

            m_LastTrackPosition = position;
            m_HasLastTrackPosition = true;
        }

        private void SpawnChallengeSessionEntities()
        {
            HideChallengeSessionEntities();

            if (m_ChallengeSessionSpots == null || m_ChallengeSessionSpots.Length == 0)
            {
                return;
            }

            for (int i = 0; i < m_ChallengeSessionSpots.Length; i++)
            {
                MiniGameSpotChallengeSessionEntry entry = m_ChallengeSessionSpots[i];
                int entityId = MiniGameSpotChallengeSessionUtility.SpawnEntry(entry);
                if (entityId != 0)
                {
                    m_ActiveChallengeSessionEntities.Add(entityId);
                }
            }
        }

        private bool TryResolveChallengeConfig()
        {
            m_TimeLimitSeconds = 0f;
            m_Waypoints = null;
            m_ChallengeSessionSpots = System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
            m_ConfiguredWaypointCount = 0;
            m_ActiveWaypointEntities.Clear();

            if (MiniGameData == null)
            {
                return false;
            }

            MiniGameSpotWaypointData[] waypoints = MiniGameData.Waypoints;
            if (waypoints == null || waypoints.Length == 0 || MiniGameData.TimeLimitSeconds <= 0f)
            {
                return false;
            }

            m_Waypoints = waypoints;
            m_ConfiguredWaypointCount = waypoints.Length;
            m_TimeLimitSeconds = MiniGameData.TimeLimitSeconds;
            m_ChallengeSessionSpots = MiniGameData.ChallengeSessionSpots
                ?? System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
            return true;
        }

        private void ShowWaypointEntity(int waypointIndex)
        {
            if (waypointIndex < 0 || waypointIndex >= m_ConfiguredWaypointCount || m_Waypoints == null || GameEntry.Entity == null)
            {
                return;
            }

            if (m_ActiveWaypointEntities.ContainsKey(waypointIndex))
            {
                return;
            }

            MiniGameSpotWaypointData waypoint = m_Waypoints[waypointIndex];
            int entityId = GameEntry.Entity.ShowMiniGameWaypointCollider(
                this,
                waypointIndex,
                waypoint.Position,
                waypoint.Rotation,
                waypoint.Scale);

            if (entityId != 0)
            {
                m_ActiveWaypointEntities[waypointIndex] = entityId;
            }
        }

        private void HideWaypointEntity(int waypointIndex)
        {
            if (!m_ActiveWaypointEntities.TryGetValue(waypointIndex, out int entityId))
            {
                return;
            }

            m_ActiveWaypointEntities.Remove(waypointIndex);
            if (GameEntry.Entity != null && GameEntry.Entity.HasEntity(entityId))
            {
                GameEntry.Entity.HideEntity(entityId);
            }
        }

        private void HideAllWaypointEntities()
        {
            if (m_ActiveWaypointEntities.Count == 0)
            {
                return;
            }

            int[] entityIds = new int[m_ActiveWaypointEntities.Count];
            m_ActiveWaypointEntities.Values.CopyTo(entityIds, 0);
            m_ActiveWaypointEntities.Clear();

            if (GameEntry.Entity == null)
            {
                return;
            }

            for (int i = 0; i < entityIds.Length; i++)
            {
                if (GameEntry.Entity.HasEntity(entityIds[i]))
                {
                    GameEntry.Entity.HideEntity(entityIds[i]);
                }
            }
        }

        private void BindStartTriggerRelay()
        {
            if (!UseStartPromptTrigger)
            {
                UnbindStartTriggerRelay();
                SetStartTriggerActive(false);
                return;
            }

            Collider startTrigger = GetComponent<Collider>();
            if (startTrigger == null)
            {
                return;
            }

            m_StartTriggerRelay = startTrigger.GetComponent<MiniGameStartPromptTrigger>();
            if (m_StartTriggerRelay == null)
            {
                m_StartTriggerRelay = startTrigger.gameObject.AddComponent<MiniGameStartPromptTrigger>();
            }

            m_StartTriggerRelay.Bind(this);
        }

        private void UnbindStartTriggerRelay()
        {
            if (m_StartTriggerRelay != null)
            {
                m_StartTriggerRelay.Unbind();
            }
        }
    }
}
