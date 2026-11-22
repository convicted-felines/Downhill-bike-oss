using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 跑酷关卡：沿路径点通关；线性存档点记录复活位置；摔落区域触发布偶后传送回最近存档点。
    /// </summary>
    public sealed class ParkourLevelEntity : WaypointTutorialLevelEntityBase
    {
        private const float BikeBehindCyclistOffset = 0.75f;

        private ParkourLevelConfig m_ParkourConfig;
        private Transform[] m_Checkpoints;
        private LevelEntityTriggerRelay[] m_CheckpointRelays;
        private LevelEntityTriggerRelay[] m_FallTriggerRelays;
        private int m_NextCheckpointIndex;
        private Transform m_LastCheckpointTransform;
        private bool m_IsFallRecoveryPending;
        private readonly ParkourFallRecoveryHandler m_FallRecoveryHandler;

        public ParkourLevelEntity()
        {
            m_FallRecoveryHandler = new ParkourFallRecoveryHandler(this);
        }

        protected override void OnLevelShow()
        {
            m_ParkourConfig = PrefabLevelConfig as ParkourLevelConfig;
            if (m_ParkourConfig == null)
            {
                Log.Error("{0}: missing {1}.", GetType().Name, nameof(ParkourLevelConfig));
                LevelHost?.NotifyLevelEntityLoadFailed("missing parkour level config");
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
            m_NextCheckpointIndex = 0;
            m_LastCheckpointTransform = m_ParkourConfig.PlayerSpawn;
            m_IsFallRecoveryPending = false;
            m_Checkpoints = null;
            m_CheckpointRelays = null;
            m_FallTriggerRelays = null;

            InitializeCheckpoints();
            InitializeFallTriggers();
            BindCurrentCheckpoint();
            BindAllFallTriggers();

            base.OnLevelBegin();
        }

        protected override void OnLevelHide(bool isShutdown)
        {
            UnbindAllCheckpointRelays();
            UnbindAllFallTriggerRelays();
            m_ParkourConfig = null;
            m_Checkpoints = null;
            m_CheckpointRelays = null;
            m_FallTriggerRelays = null;
            m_LastCheckpointTransform = null;
            m_IsFallRecoveryPending = false;
            base.OnLevelHide(isShutdown);
        }

        public override void OnLevelTriggerRelay(LevelEntityTriggerRelay relay, Collider other)
        {
            if (relay == null || other == null || LevelHost == null || LevelHost.IsStandardGameplayFinished)
            {
                return;
            }

            if (TryHandleFallTrigger(relay, other))
            {
                return;
            }

            if (TryHandleCheckpointTrigger(relay, other))
            {
                return;
            }

            base.OnLevelTriggerRelay(relay, other);
        }

        private void InitializeCheckpoints()
        {
            m_Checkpoints = m_ParkourConfig?.GetCheckpoints() ?? System.Array.Empty<Transform>();
            if (m_Checkpoints.Length == 0)
            {
                m_CheckpointRelays = System.Array.Empty<LevelEntityTriggerRelay>();
                return;
            }

            m_CheckpointRelays = new LevelEntityTriggerRelay[m_Checkpoints.Length];
            float triggerRadius = m_ParkourConfig.CheckpointTriggerRadius;
            for (int i = 0; i < m_Checkpoints.Length; i++)
            {
                Transform checkpoint = m_Checkpoints[i];
                if (checkpoint == null)
                {
                    continue;
                }

                EnsureTriggerCollider(checkpoint, triggerRadius);
                m_CheckpointRelays[i] = checkpoint.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
            }
        }

        private void InitializeFallTriggers()
        {
            Transform[] fallTriggers = m_ParkourConfig?.GetFallTriggers() ?? System.Array.Empty<Transform>();
            if (fallTriggers.Length == 0)
            {
                m_FallTriggerRelays = System.Array.Empty<LevelEntityTriggerRelay>();
                return;
            }

            m_FallTriggerRelays = new LevelEntityTriggerRelay[fallTriggers.Length];
            for (int i = 0; i < fallTriggers.Length; i++)
            {
                Transform trigger = fallTriggers[i];
                if (trigger == null)
                {
                    continue;
                }

                EnsureTriggerColliderIsTrigger(trigger);
                m_FallTriggerRelays[i] = trigger.gameObject.GetOrAddComponent<LevelEntityTriggerRelay>();
            }
        }

        private void BindCurrentCheckpoint()
        {
            UnbindAllCheckpointRelays();
            SetAllCheckpointsActive(false);

            if (m_CheckpointRelays == null || m_NextCheckpointIndex < 0 || m_NextCheckpointIndex >= m_CheckpointRelays.Length)
            {
                return;
            }

            if (m_Checkpoints != null && m_NextCheckpointIndex < m_Checkpoints.Length)
            {
                Transform checkpoint = m_Checkpoints[m_NextCheckpointIndex];
                if (checkpoint != null)
                {
                    checkpoint.gameObject.SetActive(true);
                }
            }

            LevelEntityTriggerRelay relay = m_CheckpointRelays[m_NextCheckpointIndex];
            if (relay != null)
            {
                BindTriggerRelay(relay);
            }
        }

        private void BindAllFallTriggers()
        {
            UnbindAllFallTriggerRelays();
            if (m_FallTriggerRelays == null)
            {
                return;
            }

            for (int i = 0; i < m_FallTriggerRelays.Length; i++)
            {
                BindTriggerRelay(m_FallTriggerRelays[i]);
            }
        }

        private bool TryHandleCheckpointTrigger(LevelEntityTriggerRelay relay, Collider other)
        {
            if (m_CheckpointRelays == null || m_NextCheckpointIndex >= m_CheckpointRelays.Length)
            {
                return false;
            }

            if (relay != m_CheckpointRelays[m_NextCheckpointIndex])
            {
                return false;
            }

            if (!IsPlayerCollider(other))
            {
                return false;
            }

            m_LastCheckpointTransform = m_Checkpoints[m_NextCheckpointIndex];
            if (m_CheckpointRelays[m_NextCheckpointIndex] != null)
            {
                m_CheckpointRelays[m_NextCheckpointIndex].BindLevelEntity(null);
            }

            m_NextCheckpointIndex++;
            BindCurrentCheckpoint();
            return true;
        }

        private bool TryHandleFallTrigger(LevelEntityTriggerRelay relay, Collider other)
        {
            if (m_FallTriggerRelays == null || m_IsFallRecoveryPending)
            {
                return false;
            }

            bool isFallTrigger = false;
            for (int i = 0; i < m_FallTriggerRelays.Length; i++)
            {
                if (relay == m_FallTriggerRelays[i])
                {
                    isFallTrigger = true;
                    break;
                }
            }

            if (!isFallTrigger || !IsPlayerCollider(other))
            {
                return false;
            }

            CyclistEntity cyclist = GameEntry.BuiltinData.GetGlobalTemporaryData("mainCyclist") as CyclistEntity;
            if (cyclist == null || cyclist.cyclistState == CyclistState.摔落 || cyclist.cyclistState == CyclistState.起身)
            {
                return true;
            }

            Vector3 initialVelocity = ResolveFallInitialVelocity(cyclist);
            bool detachFromBike = cyclist.cyclistState == CyclistState.骑行;
            RagdollBonePoseSnapshot bonePoseSnapshot = cyclist.CaptureRagdollBonePoseSnapshot();
            if (detachFromBike)
            {
                BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
                bike?.HandleRiderStuntBodyCollision();
            }

            m_IsFallRecoveryPending = true;

            cyclist.ChangeState(
                CyclistState.摔落,
                CyclistFallEnterData.ForLevelFall(
                    initialVelocity,
                    detachFromBike,
                    m_ParkourConfig.FallRecoverDelaySeconds,
                    m_FallRecoveryHandler,
                    bonePoseSnapshot));

            return true;
        }

        private static Vector3 ResolveFallInitialVelocity(CyclistEntity cyclist)
        {
            BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (cyclist.cyclistState == CyclistState.骑行
                && bike != null
                && bike._BikeControllerPrefabData != null)
            {
                return bike._BikeControllerPrefabData.velocity;
            }

            return Vector3.zero;
        }

        private bool IsPlayerCollider(Collider other)
        {
            if (!TryGetColliderEntity(other, out Entity entity))
            {
                return false;
            }

            return IsMainCyclistEntity(entity) || IsMainBikeEntity(entity);
        }

        private void RecoverMainPlayerAtLastCheckpoint(CyclistEntity cyclist)
        {
            Transform anchor = m_LastCheckpointTransform != null
                ? m_LastCheckpointTransform
                : m_ParkourConfig.PlayerSpawn;
            if (anchor == null)
            {
                m_IsFallRecoveryPending = false;
                return;
            }

            Vector3 spawnPosition = anchor.position;
            Quaternion spawnRotation = anchor.rotation;
            Vector3 bikePosition = EntityExtension.GetBikeSpawnPositionSeparatedFromCyclist(
                spawnPosition,
                spawnRotation,
                BikeBehindCyclistOffset);

            if (cyclist != null && cyclist.cyclistState == CyclistState.骑行)
            {
                cyclist.ForceExitCyclingToWalk();
            }

            if (cyclist != null)
            {
                CyclistRagdollRecoveryUtility.ApplyRecoverToExplicitPose(cyclist, spawnPosition, spawnRotation);
            }

            BikeController bike = GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController;
            if (bike != null)
            {
                if (bike._BikeControllerPrefabData != null && bike._BikeControllerPrefabData.bikeRigigbody != null)
                {
                    Rigidbody rb = bike._BikeControllerPrefabData.bikeRigigbody;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                bike.CachedTransform.SetPositionAndRotation(bikePosition, spawnRotation);
            }

            if (cyclist != null)
            {
                LevelHost?.RetargetBicycleCameraTo(cyclist);
            }

            m_IsFallRecoveryPending = false;
        }

        private void SetAllCheckpointsActive(bool active)
        {
            if (m_Checkpoints == null)
            {
                return;
            }

            for (int i = 0; i < m_Checkpoints.Length; i++)
            {
                Transform checkpoint = m_Checkpoints[i];
                if (checkpoint != null)
                {
                    checkpoint.gameObject.SetActive(active);
                }
            }
        }

        private void UnbindAllCheckpointRelays()
        {
            if (m_CheckpointRelays == null)
            {
                return;
            }

            for (int i = 0; i < m_CheckpointRelays.Length; i++)
            {
                if (m_CheckpointRelays[i] != null)
                {
                    m_CheckpointRelays[i].BindLevelEntity(null);
                }
            }
        }

        private void UnbindAllFallTriggerRelays()
        {
            if (m_FallTriggerRelays == null)
            {
                return;
            }

            for (int i = 0; i < m_FallTriggerRelays.Length; i++)
            {
                if (m_FallTriggerRelays[i] != null)
                {
                    m_FallTriggerRelays[i].BindLevelEntity(null);
                }
            }
        }

        private static void EnsureTriggerCollider(Transform target, float radius)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
            {
                SphereCollider sphereCollider = target.gameObject.AddComponent<SphereCollider>();
                sphereCollider.isTrigger = true;
                sphereCollider.radius = radius;
                return;
            }

            collider.isTrigger = true;
        }

        private static void EnsureTriggerColliderIsTrigger(Transform target)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
            {
                Log.Warning("ParkourLevelEntity: fall trigger '{0}' has no collider.", target.name);
                return;
            }

            collider.isTrigger = true;
        }

        private sealed class ParkourFallRecoveryHandler : ICyclistFallRecoveryHandler
        {
            private readonly ParkourLevelEntity m_Owner;

            public ParkourFallRecoveryHandler(ParkourLevelEntity owner)
            {
                m_Owner = owner;
            }

            public void RecoverFromFall(CyclistEntity cyclist, CyclistFallRecoveryContext context)
            {
                m_Owner.RecoverMainPlayerAtLastCheckpoint(cyclist);
            }
        }
    }
}
