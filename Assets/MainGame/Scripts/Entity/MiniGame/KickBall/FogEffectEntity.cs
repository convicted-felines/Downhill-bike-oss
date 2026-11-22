using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 足球进门时生成的雾气粒子特效，尺寸由创建数据指定，播放完成后自动隐藏。
    /// 对应 <see cref="MiniGameLogicIds.FogEffect"/>。
    /// </summary>
    public sealed class FogEffectEntity : Entity
    {
        private const float DefaultLifetimeSeconds = 2f;

        private FogEffectEntityData m_Data;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_Data = userData as FogEffectEntityData;
            if (m_Data == null)
            {
                Log.Error("{0}: userData is not {1}.", nameof(FogEffectEntity), nameof(FogEffectEntityData));
                return;
            }

            Vector3 scale = m_Data.Scale.sqrMagnitude > 0.0001f ? m_Data.Scale : Vector3.one;
            CachedTransform.localScale = scale;

            RestartParticleSystems();
            DelayHide(ResolveLifetimeSeconds());
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            CachedTransform.localScale = Vector3.one;
            m_Data = null;
            base.OnHide(isShutdown, userData);
        }

        private void RestartParticleSystems()
        {
            ParticleSystem[] particleSystems = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem ps = particleSystems[i];
                ps.Clear(true);
                ps.Play(true);
            }
        }

        private float ResolveLifetimeSeconds()
        {
            float maxDuration = 0f;
            ParticleSystem[] particleSystems = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem.MainModule main = particleSystems[i].main;
                float duration = main.duration + main.startDelay.constantMax;
                if (main.startLifetime.mode == ParticleSystemCurveMode.Constant
                    || main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants)
                {
                    duration += main.startLifetime.constantMax;
                }

                if (duration > maxDuration)
                {
                    maxDuration = duration;
                }
            }

            return maxDuration > 0f ? maxDuration : DefaultLifetimeSeconds;
        }
    }
}
