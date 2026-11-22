using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 金币拾取瞬间生成的粒子特效，播放完成后自动隐藏。
    /// 对应 <see cref="MiniGameLogicIds.GoldPickupEffect"/>。
    /// </summary>
    public sealed class GoldPickupEffectEntity : Entity
    {
        private const float DefaultLifetimeSeconds = 5f;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            if (!(userData is GoldPickupEffectEntityData))
            {
                Log.Error("{0}: userData is not {1}.", nameof(GoldPickupEffectEntity), nameof(GoldPickupEffectEntityData));
                return;
            }

            RestartParticleSystems();
            DelayHide(ResolveLifetimeSeconds());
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
