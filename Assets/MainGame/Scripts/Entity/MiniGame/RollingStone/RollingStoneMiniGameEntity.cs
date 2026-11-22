using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 滚石实体：带初速度的刚体，撞击玩家后使其摔落，并在配置时长后自动消失。
    /// 对应 <see cref="MiniGameLogicIds.RollingStone"/>。
    /// </summary>
    public sealed class RollingStoneMiniGameEntity : Entity
    {
        private const float DefaultLifetimeSeconds = 30f;
        private const float DefaultMinImpactSpeed = 0.5f;

        private RollingStoneMiniGameEntityData m_Data;
        private RollingStoneMiniGamePrefabConfig m_PrefabConfig;
        private Rigidbody m_Rigidbody;
        private float m_RemainingLifetime;
        private bool m_HasHitPlayer;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            TryResolveReferences(logErrors: true);
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_Data = userData as RollingStoneMiniGameEntityData;
            m_HasHitPlayer = false;

            if (m_Data == null)
            {
                Log.Error("{0}: userData is not RollingStoneMiniGameEntityData.", nameof(RollingStoneMiniGameEntity));
                return;
            }

            TryResolveReferences(logErrors: false);

            Vector3 scale = m_Data.Scale.sqrMagnitude > 0.0001f ? m_Data.Scale : Vector3.one;
            CachedTransform.localScale = scale;

            if (m_Rigidbody == null)
            {
                Log.Warning("{0}: missing rigidbody, rolling stone physics disabled.", nameof(RollingStoneMiniGameEntity));
                return;
            }

            m_Rigidbody.velocity = Vector3.zero;
            m_Rigidbody.angularVelocity = Vector3.zero;
            m_Rigidbody.velocity = m_Data.InitialVelocity;

            m_RemainingLifetime = ResolveLifetimeSeconds();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            if (m_Rigidbody != null)
            {
                m_Rigidbody.velocity = Vector3.zero;
                m_Rigidbody.angularVelocity = Vector3.zero;
            }

            CachedTransform.localScale = Vector3.one;
            m_Data = null;
            m_HasHitPlayer = false;
            m_RemainingLifetime = 0f;
            base.OnHide(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (m_RemainingLifetime <= 0f)
            {
                return;
            }

            m_RemainingLifetime -= realElapseSeconds;
            if (m_RemainingLifetime <= 0f)
            {
                HideSelf();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (m_HasHitPlayer || collision == null)
            {
                return;
            }

            Collider other = collision.collider;
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            CyclistEntity cyclist = MiniGamePlayerUtility.ResolveMainCyclistFromCollider(other);
            if (cyclist == null)
            {
                return;
            }

            Vector3 impactVelocity = m_Rigidbody != null ? m_Rigidbody.velocity : Vector3.zero;
            if (impactVelocity.magnitude < ResolveMinImpactSpeed())
            {
                return;
            }

            if (RollingStoneFallUtility.TryKnockDownCyclist(cyclist, impactVelocity))
            {
                m_HasHitPlayer = true;
            }
        }

        private void TryResolveReferences(bool logErrors)
        {
            if (m_PrefabConfig == null)
            {
                m_PrefabConfig = GetComponent<RollingStoneMiniGamePrefabConfig>()
                    ?? GetComponentInChildren<RollingStoneMiniGamePrefabConfig>(true);
            }

            if (m_PrefabConfig != null)
            {
                m_PrefabConfig.TryResolveMissingReferences();
                if (m_PrefabConfig.Rigidbody != null)
                {
                    m_Rigidbody = m_PrefabConfig.Rigidbody;
                }
            }

            if (m_Rigidbody == null)
            {
                m_Rigidbody = GetComponent<Rigidbody>() ?? GetComponentInChildren<Rigidbody>(true);
            }

            if (logErrors && m_Rigidbody == null)
            {
                Log.Error("{0}: failed to resolve rigidbody.", nameof(RollingStoneMiniGameEntity));
            }
        }

        private float ResolveLifetimeSeconds()
        {
            if (m_Data != null && m_Data.LifetimeSeconds > 0f)
            {
                return m_Data.LifetimeSeconds;
            }

            if (m_PrefabConfig != null && m_PrefabConfig.LifetimeSeconds > 0f)
            {
                return m_PrefabConfig.LifetimeSeconds;
            }

            return DefaultLifetimeSeconds;
        }

        private float ResolveMinImpactSpeed()
        {
            return m_PrefabConfig != null && m_PrefabConfig.MinImpactSpeed > 0f
                ? m_PrefabConfig.MinImpactSpeed
                : DefaultMinImpactSpeed;
        }

        private void HideSelf()
        {
            if (GameEntry.Entity != null)
            {
                GameEntry.Entity.HideEntity(this);
            }
        }
    }
}
