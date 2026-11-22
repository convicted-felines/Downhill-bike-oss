using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    public partial class BikeController
    {
        #region 视觉模拟

        /// <summary>
        /// 物理步后同步车轮视觉：
        /// 前轮按“前叉偏转 + 局部Y悬挂滑动”近似；
        /// 后轮在配置后车轴时由轴枢 -Z 指向碰撞体中心且视觉仅滚动；
        /// 未配置后车轴时按“局部X/Z保持基准 + 局部Y跟随碰撞体 + 局部自转”实现悬挂视觉。
        /// 特技期间仅保留车轮 X 轴滚动，不驱动前叉/悬挂/后轴位姿。
        /// </summary>
        private void UpdateWheelVisualsFromPhysics()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return;

            if (m_IsBikeStuntExecuting)
            {
                UpdateWheelVisualSpinOnly();
                return;
            }

            SyncFrontWheelVisualToForkSuspension();
            SyncRearWheelVisualToSuspension();
        }

        /// <summary>
        /// 特技动画驱动车身/前叉/车轮位姿时，仅按碰撞体 rpm 更新车轮视觉局部 X 轴滚动。
        /// </summary>
        private void UpdateWheelVisualSpinOnly()
        {
            if (!bikePreCon.WheelVisualBaselinesCached)
                return;

            List<WheelCollider> frontColliders = bikePreCon.frontWheelColliders;
            List<GameObject> frontVisuals = bikePreCon.frontWheelVisual;
            if (frontColliders != null && frontVisuals != null)
            {
                int frontCount = Mathf.Min(frontColliders.Count, frontVisuals.Count);
                if (frontCount > 0)
                    ApplyFrontWheelSpinOnly(frontColliders, frontVisuals, frontCount);
            }

            List<WheelCollider> rearColliders = bikePreCon.rearWheelColliders;
            List<GameObject> rearVisuals = bikePreCon.rearWheelVisual;
            if (rearColliders != null && rearVisuals != null)
            {
                int rearCount = Mathf.Min(rearColliders.Count, rearVisuals.Count);
                if (rearCount > 0)
                    ApplyRearWheelSpinOnly(rearColliders, rearVisuals, rearCount);
            }
        }

        private void SyncFrontWheelVisualToForkSuspension()
        {
            if (bikePreCon == null
                || !bikePreCon.WheelVisualBaselinesCached
                || !bikePreCon.hasBikeObjects
                || bikePreCon.FrameFork == null
                || bikePreCon.FrameForkSuspension == null)
                return;

            List<WheelCollider> colliders = bikePreCon.frontWheelColliders;
            List<GameObject> visuals = bikePreCon.frontWheelVisual;
            if (colliders == null || visuals == null)
                return;

            int n = Mathf.Min(colliders.Count, visuals.Count);
            if (n <= 0)
                return;

            Transform fork = bikePreCon.FrameFork;
            Transform forkSuspension = bikePreCon.FrameForkSuspension;

            // 用前轮碰撞体偏航角驱动前叉自身 Y 轴偏转。
            WheelCollider steerSource = null;
            for (int i = 0; i < n; i++)
            {
                if (colliders[i] != null)
                {
                    steerSource = colliders[i];
                    break;
                }
            }

            int steerSourceIndex = -1;
            if (steerSource != null)
            {
                // 直接使用 WheelCollider 的转向角，避免从包含车轮自转的四元数里拆 Y 角产生 180° 翻转。
                float steerAngle = steerSource.steerAngle;
                fork.localRotation = bikePreCon.FrameForkBaseLocalRotation * Quaternion.Euler(0f, steerAngle, 0f);
                for (int i = 0; i < n; i++)
                {
                    if (colliders[i] == steerSource)
                    {
                        steerSourceIndex = i;
                        break;
                    }
                }
            }

            // 只读取碰撞体位置 Y，并映射为前叉悬挂在前叉局部 Y 轴上的滑动。
            if (steerSourceIndex >= 0 && steerSourceIndex < bikePreCon.FrontWheelColliderBaseLocalY.Count)
            {
                steerSource.GetWorldPose(out Vector3 colliderWorldPos, out _);
                float colliderLocalY = fork.InverseTransformPoint(colliderWorldPos).y;
                float deltaY = colliderLocalY - bikePreCon.FrontWheelColliderBaseLocalY[steerSourceIndex];

                Vector3 suspensionLocalPos = bikePreCon.FrontForkSuspensionBaseLocalPos;
                suspensionLocalPos.y += deltaY;
                forkSuspension.localPosition = suspensionLocalPos;
            }

            ApplyFrontWheelSpinOnly(colliders, visuals, n);
        }

        private void ApplyFrontWheelSpinOnly(List<WheelCollider> colliders, List<GameObject> visuals, int count)
        {
            // 前轮视觉仅模拟前进/后退滚动；转向与悬挂由父级（前叉/前叉悬挂）承载。
            for (int i = 0; i < count; i++)
            {
                WheelCollider col = colliders[i];
                GameObject visual = visuals[i];
                if (col == null || visual == null || i >= bikePreCon.FrontWheelVisualBaseLocalRotation.Count || i >= m_frontWheelSpinAngles.Count)
                    continue;

                m_frontWheelSpinAngles[i] += col.rpm * 6f * Time.deltaTime;
                Quaternion spinRotation = Quaternion.Euler(m_frontWheelSpinAngles[i], 0f, 0f);
                visual.transform.localRotation = bikePreCon.FrontWheelVisualBaseLocalRotation[i] * spinRotation;
            }
        }

        /// <summary>
        /// 每次 OnShow 将 pooled 实例的视觉节点还原到预制体记录的基准姿态（滚动角由 ResetWheelSpinAngles 清零）。
        /// </summary>
        private void ApplyWheelVisualBaselinePose()
        {
            if (bikePreCon == null || !bikePreCon.WheelVisualBaselinesCached || !bikePreCon.hasBikeObjects)
                return;

            if (bikePreCon.FrameFork != null)
                bikePreCon.FrameFork.localRotation = bikePreCon.FrameForkBaseLocalRotation;
            if (bikePreCon.FrameForkSuspension != null)
                bikePreCon.FrameForkSuspension.localPosition = bikePreCon.FrontForkSuspensionBaseLocalPos;

            List<GameObject> frontVisuals = bikePreCon.frontWheelVisual;
            if (frontVisuals != null)
            {
                int count = Mathf.Min(frontVisuals.Count, bikePreCon.FrontWheelVisualBaseLocalRotation.Count);
                for (int i = 0; i < count; i++)
                {
                    GameObject visual = frontVisuals[i];
                    if (visual != null)
                        visual.transform.localRotation = bikePreCon.FrontWheelVisualBaseLocalRotation[i];
                }
            }

            List<GameObject> rearVisuals = bikePreCon.rearWheelVisual;
            if (rearVisuals != null)
            {
                int count = Mathf.Min(rearVisuals.Count, bikePreCon.RearWheelVisualBaseLocalRotation.Count);
                for (int i = 0; i < count; i++)
                {
                    GameObject visual = rearVisuals[i];
                    if (visual == null)
                        continue;

                    if (i < bikePreCon.RearWheelVisualBaseLocalPosition.Count)
                        visual.transform.localPosition = bikePreCon.RearWheelVisualBaseLocalPosition[i];
                    visual.transform.localRotation = bikePreCon.RearWheelVisualBaseLocalRotation[i];
                }
            }
        }

        private void EnsureWheelSpinAngleLists()
        {
            if (bikePreCon == null || !bikePreCon.WheelVisualBaselinesCached)
                return;

            ResizeSpinAngleList(m_frontWheelSpinAngles, bikePreCon.FrontWheelVisualBaseLocalRotation.Count);
            ResizeSpinAngleList(m_rearWheelSpinAngles, bikePreCon.RearWheelVisualBaseLocalRotation.Count);
        }

        private static void ResizeSpinAngleList(List<float> spinAngles, int targetCount)
        {
            while (spinAngles.Count < targetCount)
                spinAngles.Add(0f);

            if (spinAngles.Count > targetCount)
                spinAngles.RemoveRange(targetCount, spinAngles.Count - targetCount);
        }

        private void ResetWheelSpinAngles()
        {
            EnsureWheelSpinAngleLists();
            for (int i = 0; i < m_frontWheelSpinAngles.Count; i++)
                m_frontWheelSpinAngles[i] = 0f;
            for (int i = 0; i < m_rearWheelSpinAngles.Count; i++)
                m_rearWheelSpinAngles[i] = 0f;
        }

        private void SyncRearWheelVisualToSuspension()
        {
            List<WheelCollider> colliders = bikePreCon.rearWheelColliders;
            List<GameObject> visuals = bikePreCon.rearWheelVisual;
            if (colliders == null || visuals == null)
                return;

            int n = Mathf.Min(colliders.Count, visuals.Count);
            if (n <= 0)
                return;

            if (bikePreCon.rearWheelAxleTransform != null)
            {
                SyncRearWheelAxleAndSpinOnlyVisuals(colliders, visuals, n);
                return;
            }

            SyncRearWheelVisualLegacySuspension(colliders, visuals, n);
        }

        /// <summary>
        /// 后车轴模式：轴枢 -Z 指向后轮碰撞体中心，后轮视觉仅模拟滚动。
        /// </summary>
        private void SyncRearWheelAxleAndSpinOnlyVisuals(List<WheelCollider> colliders, List<GameObject> visuals, int count)
        {
            if (!bikePreCon.WheelVisualBaselinesCached)
                return;

            WheelCollider axleTargetCollider = null;
            for (int i = 0; i < count; i++)
            {
                if (colliders[i] != null)
                {
                    axleTargetCollider = colliders[i];
                    break;
                }
            }

            if (axleTargetCollider != null)
                OrientRearWheelAxleTowardCollider(bikePreCon.rearWheelAxleTransform, axleTargetCollider);

            ApplyRearWheelSpinOnly(colliders, visuals, count);
        }

        private void ApplyRearWheelSpinOnly(List<WheelCollider> colliders, List<GameObject> visuals, int count)
        {
            if (!bikePreCon.WheelVisualBaselinesCached)
                return;

            for (int i = 0; i < count; i++)
            {
                WheelCollider col = colliders[i];
                GameObject visual = visuals[i];
                if (col == null || visual == null
                    || i >= bikePreCon.RearWheelVisualBaseLocalRotation.Count
                    || i >= m_rearWheelSpinAngles.Count)
                    continue;

                ApplyRearWheelSpinToVisual(col, visual.transform, i);
            }
        }

        private static void OrientRearWheelAxleTowardCollider(Transform axleTransform, WheelCollider targetCollider)
        {
            targetCollider.GetWorldPose(out Vector3 colliderWorldPos, out _);
            Vector3 toWheelCenter = colliderWorldPos - axleTransform.position;
            if (toWheelCenter.sqrMagnitude < 1e-6f)
                return;

            Vector3 referenceUp = Vector3.up;
            Transform upSource = axleTransform.parent;
            if (upSource != null)
                referenceUp = upSource.up;

            Vector3 negativeZDirection = toWheelCenter.normalized;
            if (Vector3.Cross(negativeZDirection, referenceUp).sqrMagnitude < 1e-6f)
                referenceUp = Vector3.Cross(negativeZDirection, Vector3.right).sqrMagnitude > 1e-6f
                    ? Vector3.right
                    : Vector3.forward;

            axleTransform.rotation = Quaternion.LookRotation(-negativeZDirection, referenceUp);
        }

        /// <summary>
        /// 未配置后车轴时的旧逻辑：后轮视觉局部 Y 跟随碰撞体中心。
        /// </summary>
        private void SyncRearWheelVisualLegacySuspension(List<WheelCollider> colliders, List<GameObject> visuals, int count)
        {
            if (!bikePreCon.WheelVisualBaselinesCached)
                return;

            for (int i = 0; i < count; i++)
            {
                WheelCollider col = colliders[i];
                GameObject visual = visuals[i];
                if (col == null || visual == null
                    || i >= bikePreCon.RearWheelVisualBaseLocalPosition.Count
                    || i >= bikePreCon.RearWheelVisualBaseLocalRotation.Count
                    || i >= bikePreCon.RearWheelColliderBaseLocalY.Count
                    || i >= m_rearWheelSpinAngles.Count)
                    continue;

                Transform visualTransform = visual.transform;
                Transform visualParent = visualTransform.parent;
                if (visualParent == null)
                    continue;

                col.GetWorldPose(out Vector3 colliderWorldPos, out _);
                float colliderLocalY = visualParent.InverseTransformPoint(colliderWorldPos).y;
                float deltaY = colliderLocalY - bikePreCon.RearWheelColliderBaseLocalY[i];

                Vector3 localPos = bikePreCon.RearWheelVisualBaseLocalPosition[i];
                localPos.y += deltaY;
                visualTransform.localPosition = localPos;

                ApplyRearWheelSpinToVisual(col, visualTransform, i);
            }
        }

        private void ApplyRearWheelSpinToVisual(WheelCollider col, Transform visualTransform, int index)
        {
            m_rearWheelSpinAngles[index] += col.rpm * 6f * Time.deltaTime;
            Quaternion spinRotation = Quaternion.Euler(m_rearWheelSpinAngles[index], 0f, 0f);
            visualTransform.localRotation = bikePreCon.RearWheelVisualBaseLocalRotation[index] * spinRotation;
        }

        /// <summary>
        /// 更新视觉对象的旋转（车头、脚蹬；车轮位姿与滚动由 <see cref="UpdateWheelVisualsFromPhysics"/> 经物理提供）
        /// </summary>
        private void UpdateVisualRotation()
        {
            if (bikePreCon == null || !bikePreCon.hasBikeObjects)
                return;

            bool isGrounded = m_UpdateFrame.Grounded;
            UpdateVisualLean(isGrounded);
            UpdateVisualSway(isGrounded);

            UpdateCrank_ArmRotation(isGrounded);
        }

        private void EnsureBikeLeanRoot()
        {
            if (m_bikeLeanRoot != null)
                return;

            if (bikePreCon == null)
                return;
            m_bikeLeanRoot = bikePreCon.bikeRoot;

            if (m_bikeLeanRoot != null)
                m_bikeLeanBaseLocalRotation = m_bikeLeanRoot.localRotation;
        }

        private void EnsureVisualSwayRoot()
        {
            if (m_visualSwayRoot != null)
                return;

            if (bikePreCon == null)
                return;
            m_visualSwayRoot = bikePreCon.visualLeanRoot;

            if (m_visualSwayRoot != null)
                m_visualSwayBaseLocalRotation = m_visualSwayRoot.localRotation;
        }

        private void UpdateVisualLean(bool isGrounded)
        {
            EnsureBikeLeanRoot();
            if (m_bikeLeanRoot == null || bikePreCon == null)
                return;

            bool wasHoldingLeanForStunt = m_bikeLeanAirborneTime >= BikeLeanAirborneHoldSeconds;

            if (!isGrounded)
                m_bikeLeanAirborneTime += Time.deltaTime;
            else
                m_bikeLeanAirborneTime = 0f;

            // 持续离地才停止写入，避免颠簸导致短暂离地并把当时的倾斜烘焙进基准旋转
            if (m_bikeLeanAirborneTime >= BikeLeanAirborneHoldSeconds)
                return;

            if (wasHoldingLeanForStunt)
                m_bikeLeanCurrentAngle = 0f;

            float leanMultiplier = bikePreCon.speedLeanCurve != null
                ? bikePreCon.speedLeanCurve.Evaluate(bikePreCon.speedRatio)
                : 1f;
            float steerLean = m_inputHorizontal * bikePreCon.maxLeanAngle * leanMultiplier;
            float bankLean = isGrounded ? CalculateSurfaceBankLeanTarget() : 0f;
            float targetLean = SelectDominantLeanAngle(bankLean, steerLean);
            m_bikeLeanCurrentAngle = Mathf.Lerp(m_bikeLeanCurrentAngle, targetLean, Time.deltaTime * BankLeanApproachSpeed);
            m_bikeLeanRoot.localRotation = m_bikeLeanBaseLocalRotation * Quaternion.Euler(0f, 0f, m_bikeLeanCurrentAngle);
        }

        private void UpdateVisualSway(bool isGrounded)
        {
            EnsureVisualSwayRoot();
            if (m_visualSwayRoot == null || bikePreCon == null)
                return;

            const float minPeriod = 0.08f;
            const float swayApproachSpeed = 14f;

            float targetSway = 0f;
            if (isGrounded && m_forwardValue > 0.001f)
            {
                float speedRatio = bikePreCon.speedRatio;
                float angleMul = bikePreCon.visualSwayAngleSpeedCurve != null && bikePreCon.visualSwayAngleSpeedCurve.length > 0
                    ? Mathf.Clamp01(bikePreCon.visualSwayAngleSpeedCurve.Evaluate(speedRatio))
                    : 1f;
                float periodMul = bikePreCon.visualSwayPeriodSpeedCurve != null && bikePreCon.visualSwayPeriodSpeedCurve.length > 0
                    ? Mathf.Max(0.05f, bikePreCon.visualSwayPeriodSpeedCurve.Evaluate(speedRatio))
                    : 1f;

                float amplitudeDeg = bikePreCon.visualSwayMaxAngle * angleMul * Mathf.Clamp01(m_forwardValue);
                if (m_IsSprinting && bikePreCon.sprintVisualSwayAngleMultiplier > 0f)
                {
                    amplitudeDeg *= bikePreCon.sprintVisualSwayAngleMultiplier;
                }
                float periodSec = Mathf.Max(minPeriod, bikePreCon.visualSwayMaxPeriod * periodMul);

                m_visualSwayPhase += (Mathf.PI * 2f / periodSec) * Time.deltaTime;
                targetSway = Mathf.Sin(m_visualSwayPhase) * amplitudeDeg;
            }

            m_visualSwaySmoothedAngle = Mathf.Lerp(m_visualSwaySmoothedAngle, targetSway, Time.deltaTime * swayApproachSpeed);
            m_visualSwayRoot.localRotation = m_visualSwayBaseLocalRotation * Quaternion.Euler(0f, 0f, m_visualSwaySmoothedAngle);
        }

        private void ResetVisualLeanPose()
        {
            m_bikeLeanAirborneTime = 0f;
            m_bikeLeanCurrentAngle = 0f;
            m_smoothedSurfaceBankSignedRoll = 0f;
            m_visualSwayPhase = 0f;
            m_visualSwaySmoothedAngle = 0f;
            if (m_bikeLeanRoot != null)
                m_bikeLeanRoot.localRotation = m_bikeLeanBaseLocalRotation;
            if (m_visualSwayRoot != null)
                m_visualSwayRoot.localRotation = m_visualSwayBaseLocalRotation;
        }

        /// <summary>
        /// 更新动力齿轮的旋转。
        /// 模拟角色蹬踏板：仅当角色施加前进力且在地面时，按自行车速度旋转曲柄；空中或不施加前进力时曲柄不旋转。
        /// 左右脚踏板为动力齿轮子物体，对其局部 X 轴施加与曲柄相反的旋转以保持踏板水平。
        /// </summary>
        private void UpdateCrank_ArmRotation(bool isGrounded)
        {
            if (bikePreCon.powerGear == null)
                return;

            EnsureCrankVisualCache();

            bool isApplyingForwardForce = m_forwardValue > 0f;
            if (isGrounded && isApplyingForwardForce)
            {
                float forwardSpeed = m_UpdateFrame.ForwardSpeed;
                float crankRotationSpeedDegPerSec = Mathf.Abs(forwardSpeed) * bikePreCon.crankRotationSpeedRatio;
                float maxCrankSpeed = bikePreCon.maxCrankRotationSpeedDegPerSec;
                if (maxCrankSpeed > 0f)
                    crankRotationSpeedDegPerSec = Mathf.Min(crankRotationSpeedDegPerSec, maxCrankSpeed);
                if (crankRotationSpeedDegPerSec != 0f)
                    m_crankAngle += crankRotationSpeedDegPerSec * Time.deltaTime;
            }

            ApplyCrankVisualPose();
        }

        private void EnsureCrankVisualCache()
        {
            if (m_crankVisualCacheReady)
                return;

            Transform powerGearTransform = bikePreCon.powerGear.transform;
            m_powerGearBaseLocalRotation = powerGearTransform.localRotation;
            m_crankAngle = 0f;

            if (bikePreCon.leftPedal != null)
                m_leftPedalBaseLocalRotation = bikePreCon.leftPedal.transform.localRotation;
            if (bikePreCon.rightPedal != null)
                m_rightPedalBaseLocalRotation = bikePreCon.rightPedal.transform.localRotation;

            m_crankVisualCacheReady = true;
        }

        private void ApplyCrankVisualPose()
        {
            bikePreCon.powerGear.transform.localRotation =
                m_powerGearBaseLocalRotation * Quaternion.Euler(m_crankAngle, 0f, 0f);

            Quaternion pedalCounterRotation = Quaternion.Euler(-m_crankAngle, 0f, 0f);
            if (bikePreCon.leftPedal != null)
                bikePreCon.leftPedal.transform.localRotation = m_leftPedalBaseLocalRotation * pedalCounterRotation;
            if (bikePreCon.rightPedal != null)
                bikePreCon.rightPedal.transform.localRotation = m_rightPedalBaseLocalRotation * pedalCounterRotation;
        }

        #endregion
    }
}
