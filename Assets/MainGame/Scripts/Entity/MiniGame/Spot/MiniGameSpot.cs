using System.Collections;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 挂在自由模式场景中的小游戏放置点，根据枚举创建对应实体并管理刷新。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MiniGameSpot : MonoBehaviour, IMiniGameSpotHost
    {
        [SerializeField]
        private MiniGameEnum m_MiniGameType = MiniGameEnum.Unknown;

        [SerializeField]
        [Tooltip("开始确认弹窗的描述文案，对应 UITranslation 表枚举；Unknown 表示不显示描述。")]
        private UITranslationEnum m_DescriptionTranslation = UITranslationEnum.Unknown;

        [SerializeField]
        [Tooltip("同一场景内唯一，用于持久化刷新状态。")]
        private int m_SpotId = 1;

        [SerializeField]
        [Tooltip("线缆传送塔专用：单向指向的目标塔（拖拽场景中另一个 MiniGameSpot）；对方无需回指；其他玩法可留空。导出 Manifest 时写入对方 SpotId。")]
        private MiniGameSpot m_LinkedSpot;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("线缆传送塔专用：沿线缆滑到目标塔的秒数；其他玩法可忽略。")]
        private float m_CableTransferDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;

        [SerializeField]
        [Tooltip("线缆传送塔专用：组装完成展示时摄像机缓动到的机位点（建议放在本放置点子物体下）；未配置则不播放展示。")]
        private Transform m_ShowcaseCameraPoint;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("线缆传送塔专用：组装完成展示时连接线从本塔延长到目标塔的秒数。")]
        private float m_CableRevealDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableRevealDuration;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("线缆传送塔专用：组装完成展示时摄像机缓动到机位点/返回的秒数。")]
        private float m_ShowcaseCameraMoveDuration = MiniGameSpotCableTransferConfigUtility.DefaultShowcaseCameraMoveDuration;

        [SerializeField]
        [Min(0f)]
        [Tooltip("流式加载距离（米）。0 表示使用全局默认值。")]
        private float m_LoadDistance;

        [SerializeField]
        [Min(0)]
        [Tooltip("交互奖励金币。")]
        private int m_Reward;

        [SerializeField]
        [Min(0)]
        [Tooltip("弹出确认窗玩法（传送塔、路径点挑战等）点击开始时扣除的体力；0 表示不扣。")]
        private int m_StaminaCost;

        [SerializeField]
        [Tooltip("刷新时间（分钟）。0 为下一帧刷新，负数为只交互一次。")]
        private int m_RefreshTime;

        [SerializeField]
        [Tooltip("限时触发/总计时触发专用：路径点子节点父物体，按层级顺序作为路径点。")]
        private Transform m_WaypointsParent;

        [SerializeField]
        [Tooltip("限时触发/总计时触发专用：玩法会话子物体父节点，其子物体挂 MiniGameSpot 的将在开始玩法时创建，结束后回收；不会作为独立放置点流式加载。")]
        private Transform m_ChallengeSessionSpotsParent;

        [SerializeField]
        [Min(1f)]
        [Tooltip("限时触发/总计时触发/限时踢球/特技计分玩法专用：限时秒数。")]
        private float m_TimeLimitSeconds = 30f;

        [SerializeField]
        [Min(1)]
        [Tooltip("特技计分玩法专用：过关所需分数。")]
        private int m_RequiredScore = MiniGameSpotStuntScoringConfigUtility.DefaultRequiredScore;

        [SerializeField]
        [Tooltip("滚石触发器专用：滚石生成点子节点父物体，子物体需挂 MiniGameRollingStoneSpawnPoint。")]
        private Transform m_RollingStoneSpawnPointsParent;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("滚石触发器专用：触发后再次生成滚石的冷却时间（秒）。")]
        private float m_RollingStoneSpawnCooldownSeconds = MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;

        [SerializeField]
        [Tooltip("踢球玩法/限时踢球玩法专用：足球子节点父物体，子物体需挂 MiniGameKickBallBallPoint；Transform 决定足球位置、旋转与尺寸。球门请在本放置点下放置名为 Goal/球门 的触发器子物体。")]
        private Transform m_KickBallBallsParent;

        private int m_SpawnedEntityId;
        private bool m_WaitingRefresh;
        private Coroutine m_RefreshCoroutine;

        public MiniGameEnum MiniGameType => m_MiniGameType;

        public UITranslationEnum DescriptionTranslation => m_DescriptionTranslation;

        public int SpotId => m_SpotId;

        /// <summary>线缆传送塔配置的目标放置点引用；非传送塔或未配置时为 null。</summary>
        public MiniGameSpot LinkedSpot => m_LinkedSpot;

        /// <summary>目标放置点 SpotId；由 <see cref="LinkedSpot"/> 解析，未配置时为 0。</summary>
        public int LinkedSpotId => m_LinkedSpot != null ? m_LinkedSpot.SpotId : 0;

        public float CableTransferDuration => m_CableTransferDuration;

        /// <summary>线缆传送塔展示机位点；非传送塔或未配置时为 null。</summary>
        public Transform ShowcaseCameraPoint => m_ShowcaseCameraPoint;

        public float CableRevealDuration => m_CableRevealDuration;

        public float ShowcaseCameraMoveDuration => m_ShowcaseCameraMoveDuration;

        public float LoadDistance => m_LoadDistance;

        public int Reward => m_Reward;

        public int StaminaCost => m_StaminaCost;

        public int RefreshTime => m_RefreshTime;

        public float TimeLimitSeconds => m_TimeLimitSeconds;

        public int RequiredScore => m_RequiredScore;

        public Transform WaypointsParent => m_WaypointsParent;

        public Transform ChallengeSessionSpotsParent => m_ChallengeSessionSpotsParent;

        public Transform RollingStoneSpawnPointsParent => m_RollingStoneSpawnPointsParent;

        public float RollingStoneSpawnCooldownSeconds => m_RollingStoneSpawnCooldownSeconds;

        public Transform KickBallBallsParent => m_KickBallBallsParent;

        public MiniGameSpotWaypointData[] GetWaypointData()
        {
            if (m_WaypointsParent == null)
            {
                return System.Array.Empty<MiniGameSpotWaypointData>();
            }

            int childCount = m_WaypointsParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<MiniGameSpotWaypointData>();
            }

            var waypoints = new MiniGameSpotWaypointData[childCount];
            for (int i = 0; i < childCount; i++)
            {
                Transform waypoint = m_WaypointsParent.GetChild(i);
                waypoints[i] = new MiniGameSpotWaypointData(
                    waypoint.position,
                    waypoint.rotation,
                    waypoint.lossyScale);
            }

            return waypoints;
        }

        public MiniGameSpotChallengeSessionEntry[] GetChallengeSessionSpotData()
        {
            return MiniGameSpotChallengeSessionUtility.CollectFromSceneSpot(this);
        }

        public MiniGameSpotRollingStoneTriggerData GetRollingStoneTriggerData()
        {
            if (!MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(m_MiniGameType))
            {
                return MiniGameSpotRollingStoneTriggerData.None;
            }

            return MiniGameSpotRollingStoneConfigUtility.CaptureTriggerData(this);
        }

        public MiniGameSpotRollingStoneSpawnData[] GetRollingStoneSpawnData()
        {
            if (m_RollingStoneSpawnPointsParent == null)
            {
                return System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            }

            int childCount = m_RollingStoneSpawnPointsParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            }

            var spawnPoints = new System.Collections.Generic.List<MiniGameSpotRollingStoneSpawnData>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                Transform child = m_RollingStoneSpawnPointsParent.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                MiniGameRollingStoneSpawnPoint spawnPoint = child.GetComponent<MiniGameRollingStoneSpawnPoint>();
                if (spawnPoint == null)
                {
                    Log.Warning(
                        "MiniGameSpot '{0}': rolling stone spawn child '{1}' is missing {2}.",
                        name,
                        child.name,
                        nameof(MiniGameRollingStoneSpawnPoint));
                    continue;
                }

                spawnPoints.Add(spawnPoint.ToSpawnData());
            }

            return spawnPoints.ToArray();
        }

        public MiniGameSpotKickBallGoalData GetKickBallGoalData()
        {
            if (!MiniGameSpotKickBallConfigUtility.IsKickBallType(m_MiniGameType))
            {
                return MiniGameSpotKickBallGoalData.None;
            }

            return MiniGameSpotKickBallConfigUtility.CaptureGoalData(this);
        }

        public MiniGameSpotKickBallBallData[] GetKickBallBallData()
        {
            if (m_KickBallBallsParent == null)
            {
                return System.Array.Empty<MiniGameSpotKickBallBallData>();
            }

            int childCount = m_KickBallBallsParent.childCount;
            if (childCount == 0)
            {
                return System.Array.Empty<MiniGameSpotKickBallBallData>();
            }

            var balls = new System.Collections.Generic.List<MiniGameSpotKickBallBallData>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                Transform child = m_KickBallBallsParent.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                MiniGameKickBallBallPoint ballPoint = child.GetComponent<MiniGameKickBallBallPoint>();
                if (ballPoint == null)
                {
                    Log.Warning(
                        "MiniGameSpot '{0}': kick ball child '{1}' is missing {2}.",
                        name,
                        child.name,
                        nameof(MiniGameKickBallBallPoint));
                    continue;
                }

                balls.Add(ballPoint.ToBallData());
            }

            return balls.ToArray();
        }

        public void HideSpawned()
        {
            ClearSpawnedEntity();
        }

        public void TrySpawn()
        {
            if (m_MiniGameType == MiniGameEnum.Unknown)
            {
                Log.Warning("MiniGameSpot '{0}': MiniGameType is Unknown.", name);
                return;
            }

            if (m_SpawnedEntityId != 0 && GameEntry.Entity != null && GameEntry.Entity.HasEntity(m_SpawnedEntityId))
            {
                return;
            }

            DRMiniGame config = GameEntry.DataTable.GetDataRow<DRMiniGame>((int)m_MiniGameType);
            if (config == null)
            {
                Log.Warning("MiniGameSpot '{0}': missing config for {1}.", name, m_MiniGameType);
                return;
            }

            if (!MiniGameRefreshUtility.CanSpawn(m_SpotId, m_RefreshTime))
            {
                return;
            }

            if (!MiniGameRegistry.TryGetLogicType(config, out System.Type logicType))
            {
                Log.Warning(
                    "MiniGameSpot '{0}': no logic registered for config {1} (LogicId={2}).",
                    name,
                    m_MiniGameType,
                    MiniGameRegistry.ResolveLogicId(config));
                return;
            }

            m_SpawnedEntityId = GameEntry.Entity.ShowMiniGameEntity(
                logicType,
                this,
                config,
                transform.position,
                transform.rotation,
                transform.localScale);
        }

        public void NotifyEntityTriggered(int refreshTime)
        {
            MiniGameRefreshUtility.MarkCollected(m_SpotId, refreshTime);
            ClearSpawnedEntity();
            BeginRefreshAfterTrigger(refreshTime, refreshDelaySeconds: 0f);
        }

        public void NotifyEntityTriggeredDeferredHide(int refreshTime, float refreshDelaySeconds)
        {
            MiniGameRefreshUtility.MarkCollected(m_SpotId, refreshTime);
            m_SpawnedEntityId = 0;
            BeginRefreshAfterTrigger(refreshTime, refreshDelaySeconds);
        }

        public void ReleaseSpawnedEntityOwnership(int entityId)
        {
            if (entityId != 0 && m_SpawnedEntityId == entityId)
            {
                m_SpawnedEntityId = 0;
            }
        }

        private void BeginRefreshAfterTrigger(int refreshTime, float refreshDelaySeconds)
        {
            if (refreshTime < 0)
            {
                return;
            }

            if (refreshTime == 0)
            {
                if (refreshDelaySeconds > 0f)
                {
                    BeginDelayedImmediateRecycleRefresh(refreshDelaySeconds);
                }
                else
                {
                    BeginImmediateRecycleRefresh();
                }

                return;
            }

            BeginTimedRefresh(refreshTime);
        }

        private void OnDestroy()
        {
            StopRefreshCoroutine();
            ClearSpawnedEntity();
        }

        private void ClearSpawnedEntity()
        {
            if (m_SpawnedEntityId == 0 || GameEntry.Entity == null)
            {
                m_SpawnedEntityId = 0;
                return;
            }

            if (GameEntry.Entity.HasEntity(m_SpawnedEntityId))
            {
                GameEntry.Entity.HideEntity(m_SpawnedEntityId);
            }

            m_SpawnedEntityId = 0;
        }

        private void BeginImmediateRecycleRefresh()
        {
            StopRefreshCoroutine();
            m_RefreshCoroutine = StartCoroutine(WaitOneFrameAndRespawn());
        }

        private void BeginDelayedImmediateRecycleRefresh(float delaySeconds)
        {
            StopRefreshCoroutine();
            m_RefreshCoroutine = StartCoroutine(WaitDelayAndRespawn(delaySeconds));
        }

        private IEnumerator WaitOneFrameAndRespawn()
        {
            yield return null;
            m_RefreshCoroutine = null;
            TrySpawn();
        }

        private IEnumerator WaitDelayAndRespawn(float delaySeconds)
        {
            if (delaySeconds > 0f)
            {
                yield return new WaitForSeconds(delaySeconds);
            }

            yield return null;
            m_RefreshCoroutine = null;
            TrySpawn();
        }

        private void BeginTimedRefresh(int refreshTimeMinutes)
        {
            StopRefreshCoroutine();
            m_WaitingRefresh = true;
            m_RefreshCoroutine = StartCoroutine(WaitAndRespawn(refreshTimeMinutes));
        }

        private IEnumerator WaitAndRespawn(int refreshTimeMinutes)
        {
            while (m_WaitingRefresh && !MiniGameRefreshUtility.CanSpawn(m_SpotId, refreshTimeMinutes))
            {
                yield return new WaitForSecondsRealtime(1f);
            }

            m_WaitingRefresh = false;
            m_RefreshCoroutine = null;
            TrySpawn();
        }

        private void StopRefreshCoroutine()
        {
            if (m_RefreshCoroutine == null)
            {
                return;
            }

            StopCoroutine(m_RefreshCoroutine);
            m_RefreshCoroutine = null;
            m_WaitingRefresh = false;
        }
    }
}
