using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        private const float BankLeanApproachSpeed = 8f;

        /// <summary>
        /// 采样接地车轮的平均地面法线。
        /// </summary>
        private bool TrySampleAverageGroundNormal(out Vector3 averageNormal)
        {
            averageNormal = Vector3.zero;
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return false;

            int hitCount = 0;
            AccumulateWheelGroundNormals(bikePreCon.frontWheelColliders, ref averageNormal, ref hitCount);
            AccumulateWheelGroundNormals(bikePreCon.rearWheelColliders, ref averageNormal, ref hitCount);

            if (hitCount <= 0)
                return false;

            averageNormal = (averageNormal / hitCount).normalized;
            return true;
        }

        private static void AccumulateWheelGroundNormals(List<WheelCollider> wheels, ref Vector3 sum, ref int hitCount)
        {
            if (wheels == null)
                return;

            for (int i = 0; i < wheels.Count; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null || !wheel.isGrounded || !wheel.GetGroundHit(out WheelHit hit))
                    continue;

                sum += hit.normal;
                hitCount++;
            }
        }

        /// <summary>
        /// 根据坡面侧倾方向、速度与等高线对齐度，计算目标坡面横向倾斜角（度，绕车身局部 Z）。
        /// 沿等高线方向满速时为 ±maxSurfaceBankLeanAngle，速度为 0 时为 0，中间按 speed/maxSpeed 线性插值。
        /// </summary>
        private float CalculateSurfaceBankLeanTarget()
        {
            if (bikePreCon == null || !bikePreCon.enableSurfaceBankLean)
            {
                m_smoothedSurfaceBankSignedRoll = 0f;
                return 0f;
            }

            float maxBankLean = bikePreCon.maxSurfaceBankLeanAngle;
            if (maxBankLean <= 0f)
            {
                m_smoothedSurfaceBankSignedRoll = 0f;
                return 0f;
            }

            if (!TrySampleAverageGroundNormal(out Vector3 surfaceNormal))
            {
                m_smoothedSurfaceBankSignedRoll = Mathf.Lerp(
                    m_smoothedSurfaceBankSignedRoll,
                    0f,
                    Time.deltaTime * bikePreCon.surfaceBankSlopeSmoothSpeed);
                return 0f;
            }

            Vector3 bikeForward = transform.forward;
            Vector3 bikeUp = transform.up;
            Vector3 normalLateral = Vector3.ProjectOnPlane(surfaceNormal, bikeForward);
            if (normalLateral.sqrMagnitude < 1e-6f)
            {
                m_smoothedSurfaceBankSignedRoll = Mathf.Lerp(
                    m_smoothedSurfaceBankSignedRoll,
                    0f,
                    Time.deltaTime * bikePreCon.surfaceBankSlopeSmoothSpeed);
                return 0f;
            }

            float rawSignedRoll = Vector3.SignedAngle(bikeUp, normalLateral.normalized, bikeForward);
            float smoothSpeed = bikePreCon.surfaceBankSlopeSmoothSpeed;
            m_smoothedSurfaceBankSignedRoll = Mathf.Lerp(
                m_smoothedSurfaceBankSignedRoll,
                rawSignedRoll,
                Time.deltaTime * smoothSpeed);

            float slopeWeight = EvaluateSurfaceBankSlopeWeight(Mathf.Abs(m_smoothedSurfaceBankSignedRoll));
            if (slopeWeight <= 0f)
                return 0f;

            Vector3 slopeGradient = Vector3.ProjectOnPlane(surfaceNormal, Vector3.up);
            if (slopeGradient.sqrMagnitude < 1e-6f)
                return 0f;

            slopeGradient.Normalize();
            Vector3 contourDir = Vector3.Cross(Vector3.up, slopeGradient).normalized;

            Vector3 velocityHorizontal = Vector3.ProjectOnPlane(bikePreCon.velocity, Vector3.up);
            float horizontalSpeed = velocityHorizontal.magnitude;
            float speedRatio = bikePreCon.speedRatio;
            if (speedRatio <= 0f)
                return 0f;

            float alignWeight = horizontalSpeed > 1e-4f
                ? Mathf.Abs(Vector3.Dot(velocityHorizontal / horizontalSpeed, contourDir))
                : 0f;

            float bankSign = Mathf.Sign(m_smoothedSurfaceBankSignedRoll);
            if (bankSign == 0f)
                bankSign = Mathf.Sign(rawSignedRoll);

            return bankSign * maxBankLean * speedRatio * alignWeight * slopeWeight;
        }

        /// <summary>
        /// min 以下权重为 0，min ~ min+fade 线性升至 1，避免硬阈值导致倾斜/回正跳变。
        /// </summary>
        private float EvaluateSurfaceBankSlopeWeight(float slopeRollMagnitude)
        {
            if (bikePreCon == null)
                return 0f;

            float fadeStart = bikePreCon.minSurfaceBankSlopeAngle;
            float fadeEnd = fadeStart + Mathf.Max(0.01f, bikePreCon.surfaceBankSlopeFadeAngle);
            return Mathf.Clamp01(Mathf.InverseLerp(fadeStart, fadeEnd, slopeRollMagnitude));
        }

        private static float SelectDominantLeanAngle(float bankLean, float steerLean)
        {
            return Mathf.Abs(bankLean) >= Mathf.Abs(steerLean) ? bankLean : steerLean;
        }
    }
}
