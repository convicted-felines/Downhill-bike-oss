using DG.Tweening;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 蓄力专用 IK 行为：
    /// 进入状态时采样当前各 IK 权重为起点，在状态内按蓄力百分比插值到满蓄力命名配置。
    /// </summary>
    public class CyclistIKChargeStateBehaviour : StateMachineBehaviour
    {
        [Tooltip("蓄力 100% 时使用的 IK 配置（如 onbike_charge）")]
        public string toIkConfigName = "onbike_charge";

        [Tooltip("蓄力百分比映射曲线，可做前慢后快/前快后慢")]
        public AnimationCurve chargeToIkCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        private float m_CurrentAppliedProgress;
        private CyclistEntity m_cyclist;
        private Tween m_ChargeIkTween;
        private IKWeightConfig m_ChargeFromSnapshot;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (layerIndex != 0 || string.IsNullOrEmpty(toIkConfigName))
            {
                return;
            }

            KillChargeTween();
            m_ChargeFromSnapshot = null;
            m_CurrentAppliedProgress = 0f;
            m_cyclist = animator != null ? animator.GetComponentInParent<CyclistEntity>() : null;
            if (m_cyclist == null)
            {
                return;
            }

            // 清掉其它状态进入时留下的 IK 权重补间，避免与即时 ApplyChargeProgress 同帧抢写。
            m_cyclist.KillCyclingIkWeightBlendTweens();

            if (!m_cyclist.TryBuildCurrentCyclingIkWeightSnapshot(out m_ChargeFromSnapshot) || m_ChargeFromSnapshot == null)
            {
                return;
            }

            // 进入蓄力时先应用 0% 进度（保持当前采样值）。
            ApplyChargeProgress(0f);

            float fullChargeDuration = GetFullChargeDuration();
            if (fullChargeDuration <= 0f)
            {
                ApplyChargeProgress(1f);
                return;
            }

            float tweenProgress = 0f;
            m_ChargeIkTween = DOVirtual.Float(0f, 1f, fullChargeDuration, value =>
            {
                tweenProgress = value;
                ApplyChargeProgress(tweenProgress);
            }).SetEase(Ease.Linear);
            m_cyclist.TagCyclingIkTween(m_ChargeIkTween);
        }

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (layerIndex != 0)
            {
                return;
            }

            // 切到下一状态时：终止蓄力补间，数值由下一状态 OnStateEnter 或代码侧恢复逻辑接管。
            KillChargeTween();
            m_ChargeFromSnapshot = null;
        }

        private void ApplyChargeProgress(float chargeNormalized)
        {
            if (m_cyclist == null || m_ChargeFromSnapshot == null)
            {
                return;
            }

            float targetProgress = chargeToIkCurve != null
                ? Mathf.Clamp01(chargeToIkCurve.Evaluate(Mathf.Clamp01(chargeNormalized)))
                : Mathf.Clamp01(chargeNormalized);

            m_CurrentAppliedProgress = targetProgress;
            m_cyclist.TryApplyCyclingIKByProgress(m_ChargeFromSnapshot, toIkConfigName, m_CurrentAppliedProgress);
        }

        private float GetFullChargeDuration()
        {
            var bikeController = m_cyclist != null ? m_cyclist._BikeController : null;
            var prefabData = bikeController != null ? bikeController._BikeControllerPrefabData : null;
            if (prefabData == null)
            {
                return 0.2f;
            }

            float chargeSpeed = prefabData.bunnyHopChargeUpStrength;
            float maxStrength = prefabData.maxBunnyHopStrength;
            if (chargeSpeed <= 1e-5f || maxStrength <= 1e-5f)
            {
                return 0.2f;
            }

            return maxStrength / chargeSpeed;
        }

        private void KillChargeTween()
        {
            if (m_ChargeIkTween != null && m_ChargeIkTween.IsActive())
            {
                m_ChargeIkTween.Kill(complete: false);
            }

            m_ChargeIkTween = null;
        }

        // 问题记录（2026-04）：
        // OnStateUpdate 里直接改 MultiParentConstraint sourceWeights，可能在同帧后续被 Animator/Rig 回写覆盖。
        // 解决：蓄力 IK 改为 OnStateEnter 启动线性 Tween 驱动，OnStateExit 立即 Kill，避免同帧抢写。
    }
}
