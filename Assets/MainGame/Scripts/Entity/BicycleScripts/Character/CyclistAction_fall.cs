using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 摔落状态：进入时脱钩、隐藏实体、生成布偶（仅身体部位物理模拟）。
    /// 倒计时结束后按自定义策略或默认布偶跟随点起身（见 <see cref="CyclistRagdollRecoveryUtility"/>）。
    /// </summary>
    public class CyclistAction_fall : CyclistActionMode
    {
        private const float DefaultRecoverDelay = 3f;

        private Vector3 m_FallAnchorWorld;
        private Quaternion m_FallAnchorRotation;
        private Vector3 m_FollowBoneLocalOffsetFromRoot;
        private float m_RecoverDelay;
        private float m_ElapsedTime;
        private bool m_RecoveryTriggered;
        private ICyclistFallRecoveryHandler m_CustomRecoveryHandler;

        public CyclistAction_fall(CyclistEntity cyclist) : base(cyclist) { }

        public override CyclistState State => CyclistState.摔落;

        public override void OnEnter(object userData = null)
        {
            var enterData = userData as CyclistFallEnterData ?? CyclistFallEnterData.ForDebug();

            Transform cyclistRoot = _CyclistEntity.CachedTransform;
            m_FallAnchorWorld = cyclistRoot.position;
            m_FallAnchorRotation = cyclistRoot.rotation;
            m_FollowBoneLocalOffsetFromRoot = CyclistRagdollRecoveryUtility.ResolveFollowBoneLocalOffsetFromRoot(
                cyclistRoot,
                _CyclistEntity.CyclistPrefabConfig);
            m_CustomRecoveryHandler = enterData.CustomRecoveryHandler;

            m_RecoveryTriggered = false;
            m_ElapsedTime = 0f;
            m_RecoverDelay = enterData.RecoverDelaySeconds > 0f
                ? enterData.RecoverDelaySeconds
                : GetRecoverDelayFromConfig();

            // 优先使用进入摔落前（自行车中断/回正之前）已采集的快照；若无则在此刻补采。
            RagdollBonePoseSnapshot bonePoseSnapshot = enterData.BonePoseSnapshot != null && enterData.BonePoseSnapshot.IsValid
                ? enterData.BonePoseSnapshot
                : _CyclistEntity.CaptureRagdollBonePoseSnapshot();

            _CyclistEntity.ModifyHealth(-1);

            if (enterData.DetachFromBike)
            {
                GameEntry.Entity.DetachEntity(_CyclistEntity);
            }

            _CyclistEntity.ForceApplyIkWeightsImmediate("步行");
            _CyclistEntity.ResetAnimatorToWalkIdle();
            GameplaySoundUtility.PlayOneShot(SoundEnum.角色摔倒, _CyclistEntity, 1f);
            SetCyclistPresentationActive(false);
            _CyclistEntity.SpawnFallRagdoll(enterData.RagdollInitialVelocity, bonePoseSnapshot);
        }

        public override void OnExit(object userData = null) { }

        public override void OnUpdate(float deltaTime)
        {
            if (m_RecoveryTriggered)
            {
                return;
            }

            m_ElapsedTime += deltaTime;
            if (m_ElapsedTime < m_RecoverDelay)
            {
                return;
            }

            TriggerStandUpRecovery();
        }

        public override void OnFixedUpdate(float fixedDeltaTime) { }

        public override void OnLateUpdate(float deltaTime) { }

        /// <summary>脱卡等流程打断摔落。</summary>
        public void CancelPendingRecovery()
        {
            m_RecoveryTriggered = true;
        }

        private float GetRecoverDelayFromConfig()
        {
            var config = _CyclistEntity.CyclistPrefabConfig;
            if (config != null && config.FallRecoverDelay > 0f)
            {
                return config.FallRecoverDelay;
            }

            return DefaultRecoverDelay;
        }

        private void TriggerStandUpRecovery()
        {
            if (m_RecoveryTriggered || _CyclistEntity.cyclistState != CyclistState.摔落)
            {
                return;
            }

            m_RecoveryTriggered = true;

            RagdollEntity ragdoll = CyclistEntity.FindActiveRagdollEntityFor(_CyclistEntity);

            if (m_CustomRecoveryHandler != null)
            {
                CyclistFallRecoveryContext context = CyclistFallRecoveryContext.Create(
                    m_FallAnchorWorld,
                    m_FallAnchorRotation,
                    m_FollowBoneLocalOffsetFromRoot,
                    ragdoll);
                m_CustomRecoveryHandler.RecoverFromFall(_CyclistEntity, context);
                return;
            }

            CyclistRagdollRecoveryUtility.BeginDefaultStandUpRecovery(
                _CyclistEntity,
                m_FallAnchorWorld,
                m_FallAnchorRotation,
                ragdoll);
        }

        private void SetCyclistPresentationActive(bool active)
        {
            _CyclistEntity.Visible = active;

            if (_CyclistEntity.CyclistAnimator != null)
            {
                _CyclistEntity.CyclistAnimator.enabled = active;
            }

            if (active)
            {
                _CyclistEntity.EnableWalkPhysics();
            }
            else
            {
                _CyclistEntity.DisableWalkPhysics();
            }
        }
    }
}
