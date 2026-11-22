using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 滚石触发器：玩家进入后在配置的多个生成点创建滚石；触发后进入冷却，冷却结束才可再次生成。
    /// 对应 <see cref="MiniGameLogicIds.RollingStoneTrigger"/>。
    /// </summary>
    public sealed class RollingStoneTriggerMiniGameEntity : MiniGameEntityBase
    {
        private RollingStoneTriggerMiniGamePrefabConfig m_PrefabConfig;
        private RollingStoneTriggerRelay m_TriggerRelay;
        private MiniGameSpotRollingStoneSpawnData[] m_SpawnPoints = System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
        private float m_SpawnCooldownSeconds = MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;
        private float m_CooldownRemaining;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            m_PrefabConfig = GetComponent<RollingStoneTriggerMiniGamePrefabConfig>();
            if (m_PrefabConfig == null)
            {
                Log.Error("{0}: missing {1}.", nameof(RollingStoneTriggerMiniGameEntity), nameof(RollingStoneTriggerMiniGamePrefabConfig));
                return;
            }

            if (!m_PrefabConfig.TryResolveMissingReferences())
            {
                Log.Error("{0}: missing trigger collider.", nameof(RollingStoneTriggerMiniGameEntity));
            }
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);
            m_CooldownRemaining = 0f;

            if (MiniGameData == null)
            {
                m_SpawnPoints = System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
                return;
            }

            m_SpawnCooldownSeconds = MiniGameData.RollingStoneSpawnCooldownSeconds > 0f
                ? MiniGameData.RollingStoneSpawnCooldownSeconds
                : MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;
            m_SpawnPoints = MiniGameData.RollingStoneSpawns ?? System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            ApplyTriggerLayout(MiniGameData.RollingStoneTrigger);
            BindTriggerRelay();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            UnbindTriggerRelay();
            m_CooldownRemaining = 0f;
            m_SpawnPoints = System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            base.OnHide(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (m_CooldownRemaining <= 0f)
            {
                return;
            }

            m_CooldownRemaining -= realElapseSeconds;
            if (m_CooldownRemaining < 0f)
            {
                m_CooldownRemaining = 0f;
            }
        }

        internal void HandleRollingStoneTriggerEnter(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            if (m_CooldownRemaining > 0f || m_SpawnPoints == null || m_SpawnPoints.Length == 0)
            {
                return;
            }

            SpawnRollingStones();
            m_CooldownRemaining = m_SpawnCooldownSeconds;
        }

        private void BindTriggerRelay()
        {
            if (m_PrefabConfig == null)
            {
                return;
            }

            Collider trigger = m_PrefabConfig.Trigger;
            if (trigger == null)
            {
                Log.Warning("{0}: missing trigger collider, cannot bind relay.", nameof(RollingStoneTriggerMiniGameEntity));
                return;
            }

            m_TriggerRelay = trigger.GetComponent<RollingStoneTriggerRelay>();
            if (m_TriggerRelay == null)
            {
                m_TriggerRelay = trigger.gameObject.AddComponent<RollingStoneTriggerRelay>();
            }

            m_TriggerRelay.Bind(this);
        }

        private void ApplyTriggerLayout(MiniGameSpotRollingStoneTriggerData triggerLayout)
        {
            if (!triggerLayout.HasValue || m_PrefabConfig == null)
            {
                return;
            }

            Collider trigger = m_PrefabConfig.Trigger;
            if (trigger == null)
            {
                return;
            }

            triggerLayout.ApplyTo(trigger);
        }

        private void UnbindTriggerRelay()
        {
            if (m_TriggerRelay != null)
            {
                m_TriggerRelay.Unbind();
                m_TriggerRelay = null;
            }
        }

        private void SpawnRollingStones()
        {
            if (GameEntry.Entity == null)
            {
                return;
            }

            for (int i = 0; i < m_SpawnPoints.Length; i++)
            {
                MiniGameSpotRollingStoneSpawnData spawnPoint = m_SpawnPoints[i];
                if (!MiniGameSpotRollingStoneConfigUtility.IsRollingStoneType(spawnPoint.RockType))
                {
                    Log.Warning(
                        "{0}: spawn point {1} uses unsupported rock type {2}.",
                        nameof(RollingStoneTriggerMiniGameEntity),
                        i,
                        spawnPoint.RockType);
                    continue;
                }

                GameEntry.Entity.ShowRollingStone(
                    spawnPoint.RockType,
                    spawnPoint.Position,
                    spawnPoint.Rotation,
                    spawnPoint.Scale,
                    spawnPoint.ResolveInitialVelocity());
            }
        }
    }
}
