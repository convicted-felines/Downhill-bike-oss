using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 起身状态：激活角色实体并从游戏相机隐藏，在 LateUpdate 采样起身动画第 0 帧；
    /// 再让可见布偶缓动到该姿势，完成后显示角色并播放趴起身/坐起身动画。
    /// </summary>
    public class CyclistAction_getUp : CyclistActionMode
    {
        internal const float PoseBlendDuration = 0.4f;

        private enum GetUpPhase
        {
            PoseBlend,
            PlayingAnimation,
        }

        private GetUpPhase m_Phase;
        private float m_BlendElapsed;
        private RagdollEntity m_Ragdoll;
        private RagdollBonePoseSnapshot m_StartPoseSnapshot;
        private RagdollBonePoseSnapshot m_TargetPoseSnapshot;
        private string m_BoneRootName;
        private string m_GetUpAnimatorStateName;
        private bool m_StandUpPlaybackStarted;
        private bool m_IsCancelled;

        public CyclistAction_getUp(CyclistEntity cyclist) : base(cyclist) { }

        public override CyclistState State => CyclistState.起身;

        public override void OnEnter(object userData = null)
        {
            m_IsCancelled = false;
            m_StandUpPlaybackStarted = false;
            m_GetUpAnimatorStateName = null;
            m_BlendElapsed = 0f;

            var enterData = userData as CyclistGetUpEnterData;
            m_Ragdoll = enterData?.Ragdoll;

            if (!TryBeginStandUpSequence(enterData))
            {
                FallbackRecoverToWalk();
            }
        }

        public override void OnExit(object userData = null)
        {
            _CyclistEntity.RestoreCyclistLogicRenderersIfSuppressed();
            _CyclistEntity.RestoreStandUpRigIfDisabled();

            if (_CyclistEntity.CyclistAnimator != null)
            {
                _CyclistEntity.CyclistAnimator.speed = 1f;
            }
        }

        public override void OnUpdate(float deltaTime)
        {
            if (m_IsCancelled)
            {
                return;
            }

            switch (m_Phase)
            {
                case GetUpPhase.PoseBlend:
                    UpdatePoseBlend(deltaTime);
                    break;
                case GetUpPhase.PlayingAnimation:
                    UpdateStandUpAnimation();
                    break;
            }
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
            if (m_IsCancelled || m_Phase != GetUpPhase.PlayingAnimation)
            {
                return;
            }

            if (_CyclistEntity.TryGetCachedWalkAction(out CyclistAction_walk walkAction))
            {
                walkAction.TickStandUpGravityPhysics();
            }
        }

        /// <summary>脱卡等流程打断起身。</summary>
        public void CancelGetUp()
        {
            m_IsCancelled = true;
        }

        private bool TryBeginStandUpSequence(CyclistGetUpEnterData enterData)
        {
            if (enterData == null || m_Ragdoll == null || _CyclistEntity.CyclistPrefabConfig?.ragBoneRoot == null)
            {
                return false;
            }

            m_BoneRootName = _CyclistEntity.CyclistPrefabConfig.ragBoneRoot.name;
            if (string.IsNullOrEmpty(m_BoneRootName))
            {
                return false;
            }

            m_Ragdoll.FreezeForStandUpBlend();
            m_GetUpAnimatorStateName = CyclistRagdollRecoveryUtility.ResolveGetUpAnimatorStateName(m_Ragdoll);

            if (!m_Ragdoll.TryGetHipsWorldPosition(out Vector3 ragdollHipsWorld))
            {
                return false;
            }

            Quaternion initialRecoveryRotation = CyclistRagdollRecoveryUtility.ResolveRecoveryWorldRotation(
                enterData.FallAnchorRotation,
                m_Ragdoll);
            Vector3 initialRecoveryPosition = CyclistRagdollRecoveryUtility.ResolveRecoveryWorldPositionFromHips(
                _CyclistEntity.CachedTransform,
                _CyclistEntity.CyclistPrefabConfig,
                ragdollHipsWorld,
                initialRecoveryRotation);

            _CyclistEntity.ClearBikeControllerReference();
            _CyclistEntity.SetCyclistWorldPose(initialRecoveryPosition, initialRecoveryRotation);
            _CyclistEntity.EnterStandUpPoseBlendPresentation();
            _CyclistEntity.PrepareAnimatorForGetUpPoseSampling(m_GetUpAnimatorStateName);

            Quaternion alignedRecoveryRotation = CyclistRagdollRecoveryUtility.ResolveRecoveryWorldRotationAlignedToRagdollHipYaw(
                _CyclistEntity.CachedTransform,
                _CyclistEntity.CyclistPrefabConfig,
                m_Ragdoll,
                initialRecoveryRotation);
            Vector3 alignedRecoveryPosition = CyclistRagdollRecoveryUtility.ResolveRecoveryWorldPositionFromHips(
                _CyclistEntity.CachedTransform,
                _CyclistEntity.CyclistPrefabConfig,
                ragdollHipsWorld,
                alignedRecoveryRotation);

            _CyclistEntity.SetCyclistWorldPose(alignedRecoveryPosition, alignedRecoveryRotation);
            m_TargetPoseSnapshot = _CyclistEntity.CaptureGetUpTargetPoseSnapshot(
                m_BoneRootName,
                m_GetUpAnimatorStateName);

            m_StartPoseSnapshot = RagdollBonePoseSnapshot.CaptureFromHierarchy(
                m_Ragdoll.CachedTransform,
                m_BoneRootName);
            if (!m_TargetPoseSnapshot.IsValid || !m_StartPoseSnapshot.IsValid)
            {
                return false;
            }

            if (GameEntry.Control.bicycleCamera != null)
            {
                GameEntry.Control.bicycleCamera.BeginFollowPivotTransition(
                    _CyclistEntity.CachedTransform,
                    PoseBlendDuration);
            }

            m_Phase = GetUpPhase.PoseBlend;
            return true;
        }

        public override void OnLateUpdate(float deltaTime)
        {
            if (m_IsCancelled || m_Phase != GetUpPhase.PoseBlend)
            {
                return;
            }

            m_TargetPoseSnapshot = _CyclistEntity.CaptureGetUpTargetPoseSnapshot(
                m_BoneRootName,
                m_GetUpAnimatorStateName);
        }

        private void UpdatePoseBlend(float deltaTime)
        {
            if (m_Ragdoll == null || m_StartPoseSnapshot == null || m_TargetPoseSnapshot == null || !m_TargetPoseSnapshot.IsValid)
            {
                FallbackRecoverToWalk();
                return;
            }

            m_BlendElapsed += deltaTime;
            float blendT = PoseBlendDuration <= 0f ? 1f : Mathf.Clamp01(m_BlendElapsed / PoseBlendDuration);
            if (!m_StartPoseSnapshot.TryLerpApplyToRagdoll(
                    m_Ragdoll.CachedTransform,
                    m_BoneRootName,
                    m_TargetPoseSnapshot,
                    blendT,
                    m_Ragdoll.DetachLimbs))
            {
                FallbackRecoverToWalk();
                return;
            }

            m_Ragdoll.SyncPoseAfterManualEdit();

            if (blendT < 1f)
            {
                return;
            }

            BeginStandUpAnimation();
        }

        private void BeginStandUpAnimation()
        {
            CyclistRagdollRecoveryUtility.HideBoundRagdollIfAny(_CyclistEntity);
            m_Ragdoll = null;

            _CyclistEntity.BeginGetUpAnimationPlayback(m_GetUpAnimatorStateName);
            _CyclistEntity.ForceApplyIkWeightsImmediate("步行");
            _CyclistEntity.EnterStandUpPlaybackPresentation();
            _CyclistEntity.EnableWalkPhysics();

            m_StandUpPlaybackStarted = true;
            m_Phase = GetUpPhase.PlayingAnimation;
        }

        private void UpdateStandUpAnimation()
        {
            if (!_CyclistEntity.IsGetUpAnimationComplete(m_StandUpPlaybackStarted, m_GetUpAnimatorStateName))
            {
                return;
            }

            _CyclistEntity.ChangeState(CyclistState.行走);
        }

        private void FallbackRecoverToWalk()
        {
            Vector3 position = _CyclistEntity.CachedTransform.position;
            Quaternion rotation = _CyclistEntity.CachedTransform.rotation;
            CyclistRagdollRecoveryUtility.ApplyRecoverToExplicitPose(_CyclistEntity, position, rotation);
        }
    }
}
