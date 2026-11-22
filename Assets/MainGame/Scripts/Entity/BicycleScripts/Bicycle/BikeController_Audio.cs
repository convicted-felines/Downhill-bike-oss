using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        private bool m_AudioWasGrounded = true;
        private float m_AudioAirborneTime;
        private Vector3 m_AudioLastVelocity;
        private float m_BodyImpactCooldownRemain;

        private void StopBikeGameplaySounds()
        {
            GameplaySoundUtility.StopAllEntityLoops(Id);
        }

        /// <summary>下车时停掉依赖骑手输入的空转/刹车循环，保留胎噪供惯性滑动继续驱动。</summary>
        private void StopRiderDependentBikeSounds()
        {
            GameplaySoundUtility.StopLoop(Id, GameplayLoopSoundChannel.BikeCoast);
            GameplaySoundUtility.StopLoop(Id, GameplayLoopSoundChannel.BikeBrake);
        }

        private void ResetBikeImpactAudioState()
        {
            m_AudioWasGrounded = QueryGrounded();
            m_AudioAirborneTime = 0f;
            Rigidbody rb = bikePreCon != null ? bikePreCon.bikeRigigbody : null;
            m_AudioLastVelocity = rb != null ? rb.velocity : Vector3.zero;
            m_BodyImpactCooldownRemain = 0f;
        }

        /// <summary>
        /// 音频用接地：物理接地立即为真；离地需持续超过宽限才判为空中，
        /// 避免低悬挂在崎岖路面上循环音反复重启。
        /// </summary>
        private bool ResolveAudioGrounded(bool physicallyGrounded, float deltaTime)
        {
            if (physicallyGrounded)
            {
                m_AudioAirborneTime = 0f;
                return true;
            }

            m_AudioAirborneTime += deltaTime;
            return m_AudioAirborneTime < GameplaySoundTuning.GroundedAudioGraceSeconds;
        }

        private void UpdateBikeGameplaySounds(float deltaTime)
        {
            if (bikePreCon == null)
            {
                return;
            }

            // timeScale=0 时逻辑仍可能 Tick，且 AudioSource 不受暂停影响，需主动停掉循环音。
            if (GameEntry.Base != null && GameEntry.Base.IsGamePaused)
            {
                StopBikeGameplaySounds();
                return;
            }

            if (m_BodyImpactCooldownRemain > 0f)
            {
                m_BodyImpactCooldownRemain -= deltaTime;
            }

            int entityId = Id;
            float speed = bikePreCon.speed;
            bool audioGrounded = ResolveAudioGrounded(m_UpdateFrame.Grounded, deltaTime);

            UpdateBikeLandingSound(audioGrounded);
            UpdateBikeRollLoop(entityId, speed, audioGrounded);

            if (!m_IsRiding)
            {
                GameplaySoundUtility.StopLoop(entityId, GameplayLoopSoundChannel.BikeCoast);
                GameplaySoundUtility.StopLoop(entityId, GameplayLoopSoundChannel.BikeBrake);
                return;
            }

            UpdateBikeCoastLoop(entityId, speed, audioGrounded);
            UpdateBikeBrakeLoop(entityId, speed, audioGrounded);
        }

        /// <summary>
        /// 车轮离地→接地：取各接地轮法线方向的闭合速度 max(0,-Dot(v,n)) 作为冲击强度。
        /// </summary>
        private void UpdateBikeLandingSound(bool grounded)
        {
            Rigidbody rb = bikePreCon.bikeRigigbody;
            Vector3 velocity = rb != null ? rb.velocity : Vector3.zero;

            if (!m_AudioWasGrounded && grounded)
            {
                float impactSpeed = ResolveWheelLandingImpactSpeed(m_AudioLastVelocity);
                float volumeScale = GameplaySoundUtility.ImpactSpeedToVolumeRatio(impactSpeed);
                GameplaySoundUtility.PlayOneShot(SoundEnum.自行车着地冲击, this, volumeScale);
            }

            m_AudioWasGrounded = grounded;
            m_AudioLastVelocity = velocity;
        }

        private float ResolveWheelLandingImpactSpeed(Vector3 previousVelocity)
        {
            float maxImpact = 0f;
            AccumulateWheelLandingImpact(bikePreCon.frontWheelColliders, previousVelocity, ref maxImpact);
            AccumulateWheelLandingImpact(bikePreCon.rearWheelColliders, previousVelocity, ref maxImpact);
            return maxImpact;
        }

        private static void AccumulateWheelLandingImpact(List<WheelCollider> wheels, Vector3 previousVelocity, ref float maxImpact)
        {
            if (wheels == null)
            {
                return;
            }

            for (int i = 0; i < wheels.Count; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null || !wheel.isGrounded || !wheel.GetGroundHit(out WheelHit hit))
                {
                    continue;
                }

                float closing = -Vector3.Dot(previousVelocity, hit.normal);
                if (closing > maxImpact)
                {
                    maxImpact = closing;
                }
            }
        }

        /// <summary>
        /// 根节点车身 Collider 撞墙/树等：用法线闭合速度播车身碰撞音；贴地刮擦忽略。
        /// </summary>
        private void OnCollisionEnter(Collision collision)
        {
            if (bikePreCon == null || GameEntry.Sound == null)
            {
                return;
            }

            if (GameEntry.Base != null && GameEntry.Base.IsGamePaused)
            {
                return;
            }

            if (m_BodyImpactCooldownRemain > 0f || collision == null || collision.contactCount <= 0)
            {
                return;
            }

            if (collision.collider != null && collision.collider.GetComponentInParent<CyclistEntity>() != null)
            {
                return;
            }

            Collider bodyCollider = GetComponent<Collider>();
            if (bodyCollider == null)
            {
                return;
            }

            float bestClosing = 0f;
            bool hasSideImpact = false;
            int contactCount = collision.contactCount;
            for (int i = 0; i < contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (contact.thisCollider != bodyCollider)
                {
                    continue;
                }

                // 法线偏上：贴地/跳台，交给车轮落地音。
                if (contact.normal.y >= GameplaySoundTuning.BodyImpactMaxUpNormal)
                {
                    continue;
                }

                hasSideImpact = true;
                float closing = -Vector3.Dot(m_AudioLastVelocity, contact.normal);
                if (closing <= 0f)
                {
                    Rigidbody rb = bikePreCon.bikeRigigbody;
                    if (rb != null)
                    {
                        closing = -Vector3.Dot(rb.velocity, contact.normal);
                    }
                }

                if (closing > bestClosing)
                {
                    bestClosing = closing;
                }
            }

            if (!hasSideImpact)
            {
                return;
            }

            // 静态障碍也可用 relativeVelocity 补强。
            if (bestClosing < GameplaySoundTuning.ImpactMinSpeed && collision.relativeVelocity.sqrMagnitude > 1e-4f)
            {
                Vector3 avgNormal = Vector3.zero;
                int sideCount = 0;
                for (int i = 0; i < contactCount; i++)
                {
                    ContactPoint contact = collision.GetContact(i);
                    if (contact.thisCollider != bodyCollider || contact.normal.y >= GameplaySoundTuning.BodyImpactMaxUpNormal)
                    {
                        continue;
                    }

                    avgNormal += contact.normal;
                    sideCount++;
                }

                if (sideCount > 0)
                {
                    avgNormal /= sideCount;
                    bestClosing = Mathf.Max(bestClosing, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, avgNormal.normalized)));
                }
            }

            float volumeScale = GameplaySoundUtility.ImpactSpeedToVolumeRatio(bestClosing);
            if (volumeScale <= 0f)
            {
                return;
            }

            GameplaySoundUtility.PlayOneShot(SoundEnum.自行车车身碰撞, this, volumeScale);
            m_BodyImpactCooldownRemain = GameplaySoundTuning.BodyImpactCooldownSeconds;
        }

        /// <summary>自行车移动时胎噪/路噪；绑定车体，无论是否有人骑行。</summary>
        private void UpdateBikeRollLoop(int entityId, float speed, bool grounded)
        {
            if (grounded && speed >= GameplaySoundTuning.BikeRollMinSpeed)
            {
                float volumeScale = GameplaySoundUtility.SpeedToVolumeRatio(speed);
                if (!GameplaySoundUtility.TryEnsureLoop(SoundEnum.自行车胎噪路噪循环, this, GameplayLoopSoundChannel.BikeRoll, volumeScale))
                {
                    return;
                }

                GameplaySoundUtility.SetLoopVolumeBySpeed(entityId, GameplayLoopSoundChannel.BikeRoll, speed);
                return;
            }

            GameplaySoundUtility.StopLoop(entityId, GameplayLoopSoundChannel.BikeRoll);
        }

        /// <summary>骑行中未主动加速且未刹车时的空转咔咔声。</summary>
        private void UpdateBikeCoastLoop(int entityId, float speed, bool grounded)
        {
            bool hasDrive = m_forwardValue >= GameplaySoundTuning.BikeDriveInputThreshold;
            bool braking = m_brakeValue >= GameplaySoundTuning.BikeBrakeInputThreshold;

            if (grounded && !hasDrive && !braking && speed >= GameplaySoundTuning.BikeCoastMinSpeed)
            {
                float volumeScale = GameplaySoundUtility.SpeedToVolumeRatio(speed);
                if (!GameplaySoundUtility.TryEnsureLoop(SoundEnum.自行车滑行空转循环, this, GameplayLoopSoundChannel.BikeCoast, volumeScale))
                {
                    return;
                }

                GameplaySoundUtility.SetLoopVolumeBySpeed(entityId, GameplayLoopSoundChannel.BikeCoast, speed);
                return;
            }

            GameplaySoundUtility.StopLoop(entityId, GameplayLoopSoundChannel.BikeCoast);
        }

        /// <summary>前进按 B / 后退按 A 反向刹车时的摩擦循环；绑定车体。</summary>
        private void UpdateBikeBrakeLoop(int entityId, float speed, bool grounded)
        {
            float brakeSpeedThreshold = bikePreCon.forwardSpeedBrakeThreshold;
            bool braking = m_brakeValue >= GameplaySoundTuning.BikeBrakeInputThreshold;

            if (grounded && braking && speed > brakeSpeedThreshold)
            {
                float volumeScale = GameplaySoundUtility.SpeedToVolumeRatio(speed);
                if (!GameplaySoundUtility.TryEnsureLoop(SoundEnum.自行车刹车摩擦循环, this, GameplayLoopSoundChannel.BikeBrake, volumeScale))
                {
                    return;
                }

                GameplaySoundUtility.SetLoopVolumeBySpeed(entityId, GameplayLoopSoundChannel.BikeBrake, speed);
                return;
            }

            GameplaySoundUtility.StopLoop(entityId, GameplayLoopSoundChannel.BikeBrake);
        }
    }
}
