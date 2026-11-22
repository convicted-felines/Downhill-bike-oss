using DG.Tweening;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BikeController
    {
        #region 自行车特技动画

        /// <summary> 未在 <see cref="BikeControllerPrefabData"/> 配置片段名时的后备名。 </summary>
        private const string BikeStuntIdleClipNameFallback = "idle";

        private Tween m_BikeStuntNaturalStopTween;
        private Tween m_BikeStuntPhysicalRotationTween;
        private Tween m_BikeBunnyHopAnimTween;

        /// <summary> 特技逻辑执行中（仅由配置的 stuntDuration 计时驱动，与动画播放状态无关）。 </summary>
        private bool m_IsBikeStuntExecuting = false;

        /// <summary> 当前特技为物理根节点旋转（非 Legacy 车身动画）。 </summary>
        private bool m_IsBikeStuntPhysicalAnimation = false;

        private int m_CurrentBikeStuntId = -1;
        private string m_CurrentBikeStuntName;

        private void TryExecutePendingInputActions()
        {
            if (GameEntry.Control == null || GameEntry.Control.MainBikeEntity != this)
                return;
            if (!m_Capabilities.ConsumeActionInput || bikePreCon?.bikeStuntAnimation == null)
                return;

            if (m_Capabilities.AirborneStuntInput && TryExecutePendingStuntInput())
                return;

            TryExecutePendingBasicActionInput();
        }

        private bool TryExecutePendingStuntInput()
        {
            var (stuntId, stuntName, success) = GameEntry.Control.TryConsumeValidStunt();
            if (!success || string.IsNullOrEmpty(stuntName))
                return false;

            StuntActionData stuntData = GetStuntDataByName(stuntName);
            if (stuntData == null)
            {
                Log.Error($"找不到特技：{stuntName}");
                return false;
            }

            Log.Info("触发自行车动画");
            PlayBikeStuntAnimation(stuntData, stuntId);
            return true;
        }

        private void TryExecutePendingBasicActionInput()
        {
            var actionNames = GameEntry.Control.GetTriggeredBasicActions();
            if (actionNames == null || actionNames.Count == 0)
                return;

            for (int i = 0; i < actionNames.Count; i++)
            {
                string actionName = actionNames[i];
                if (string.IsNullOrEmpty(actionName))
                    continue;

                StuntActionData stuntData = GetStuntDataByName(actionName);
                if (stuntData == null)
                    continue;

                PlayBikeStuntAnimation(stuntData, -1);
                return;
            }
        }

        /// <summary>
        /// 角色在执行特技时发生身体碰撞，自行车处理自己的特技中断与清理，骑手的摔落逻辑由 <see cref="CyclistEntity"/> 自行处理。
        /// </summary>
        public void HandleRiderStuntBodyCollision()
        {
            if (m_CurrentRider == null || !m_CurrentRider.IsRiderStuntLogicActive())
                return;

            AbortBikeStuntOnRiderFall();
            if (bikePreCon != null && bikePreCon.hasBikeObjects)
                ApplyTorqueToWheels(0f, 0f);

            UnavailableBike();
        }

        /// <summary>
        /// 骑手摔落离开骑行：立即终止特技逻辑，并播放一次 idle 还原车身姿态，避免特技片段硬中断导致部件错位。
        /// </summary>
        public void AbortBikeStuntOnRiderFall()
        {
            bool riderStuntActive = m_CurrentRider != null && m_CurrentRider.IsRiderStuntLogicActive();
            if (!m_IsBikeStuntExecuting && !riderStuntActive)
            {
                return;
            }

            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();
            CompleteBikeStuntImmediately();
            RestoreBikeStuntVisualIdle();
        }

        /// <summary>
        /// 播放自行车特技（Legacy 车身动画或物理根节点旋转）。
        /// 车身 Legacy 片段可选：无对应片段时仍进入特技流程并通知角色播放。
        /// </summary>
        private void PlayBikeStuntAnimation(StuntActionData stuntData, int stuntId)
        {
            if (bikePreCon == null || stuntData == null)
                return;

            if (stuntData.isPhysicalAnimation)
            {
                PlayBikePhysicalStunt(stuntData, stuntId);
                return;
            }

            if (string.IsNullOrEmpty(stuntData.animationName))
            {
                Log.Warning($"自行车特技 [{stuntData.stuntDisplayName}]：未配置 animationName，无法触发角色动画。");
                return;
            }

            BeginBikeStuntExecution(stuntData, stuntId, physicalAnimation: false);

            if (TryPlayBikeLegacyStuntClip(stuntData))
            {
                Log.Info($"播放自行车特技[{stuntData.stuntDisplayName}]动画[{stuntData.animationName}]");
            }
            else
            {
                Log.Info($"自行车特技 [{stuntData.stuntDisplayName}] 无车身 Legacy 片段，仅触发角色动画 [{stuntData.animationName}]。");
            }

            ScheduleBikeStuntNaturalStop(stuntData);
        }

        /// <summary>
        /// 若预制体 Legacy Animation 上存在与配置同名的片段则播放；否则跳过（仅角色动画特技）。
        /// </summary>
        private bool TryPlayBikeLegacyStuntClip(StuntActionData stuntData)
        {
            if (bikePreCon?.bikeStuntAnimation == null)
                return false;

            Animation anim = bikePreCon.bikeStuntAnimation;
            AnimationState st = anim[stuntData.animationName];
            if (st == null)
                return false;

            PrepareBikeStuntAnimationPlayback();
            float speed = stuntData.animationSpeed;
            if (Mathf.Approximately(speed, 0f))
                speed = 1f;

            // wrapMode 跟 AnimationClip 资源配置走，不在代码里覆盖
            if (st.clip != null)
                st.wrapMode = st.clip.wrapMode;
            st.speed = speed;
            // 负速度倒播须从末尾起播，否则 time=0 时片段立即结束
            st.time = speed < 0f ? st.length : 0f;
            anim.Play(stuntData.animationName, PlayMode.StopSameLayer);
            return true;
        }

        /// <summary>
        /// 物理动画：对实体根刚体施加 DOTween 旋转；角色仍由 StuntExecutedEvent 触发 animationName。
        /// </summary>
        private void PlayBikePhysicalStunt(StuntActionData stuntData, int stuntId)
        {
            Rigidbody rb = bikePreCon.bikeRigigbody;
            if (rb == null)
            {
                Log.Error($"自行车特技 [{stuntData.stuntDisplayName}]：物理动画需要根节点 Rigidbody。");
                return;
            }

            if (stuntData.physicalRotationDelta == Vector3.zero)
            {
                Log.Warning($"自行车特技 [{stuntData.stuntDisplayName}]：已勾选物理动画但旋转增量为零。");
            }

            Log.Info($"播放自行车物理特技[{stuntData.stuntDisplayName}]旋转[{stuntData.physicalRotationDelta}]");
            BeginBikeStuntExecution(stuntData, stuntId, physicalAnimation: true);
            PrepareBikeStuntAnimationPlayback();

            float duration = stuntData.stuntDuration > 0f ? stuntData.stuntDuration : 1f;
            KillBikeStuntPhysicalRotationTween();
            m_BikeStuntPhysicalRotationTween = rb
                .DORotate(stuntData.physicalRotationDelta, duration, RotateMode.WorldAxisAdd)
                .SetEase(Ease.Linear)
                .SetLink(gameObject);

            ScheduleBikeStuntNaturalStop(stuntData);
        }

        private void BeginBikeStuntExecution(StuntActionData stuntData, int stuntId, bool physicalAnimation)
        {
            if (GameEntry.Event != null)
                GameEntry.Event.Fire(this, StuntExecutedEvent.Create(this, stuntId, stuntData.stuntDisplayName, "Bike"));

            // 空中俯仰扭矩会残留角速度；特技期间关闭 AirPitchControl 后若不清除，车身会继续慢慢旋转。
            ClearBikeRigidbodyAngularVelocity();

            m_IsBikeStuntExecuting = true;
            m_IsBikeStuntPhysicalAnimation = physicalAnimation;
            m_CurrentBikeStuntId = stuntId;
            m_CurrentBikeStuntName = stuntData.stuntDisplayName;
            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();
            RefreshCapabilities();
            PlayStuntSound(stuntData);
        }

        /// <summary> 清空根刚体角速度，避免特技开始前摇杆俯仰残留自旋。 </summary>
        private void ClearBikeRigidbodyAngularVelocity()
        {
            Rigidbody rb = bikePreCon != null ? bikePreCon.bikeRigigbody : null;
            if (rb == null)
                return;

            rb.angularVelocity = Vector3.zero;
        }

        private void ScheduleBikeStuntNaturalStop(StuntActionData stuntData)
        {
            float duration = stuntData.stuntDuration > 0f ? stuntData.stuntDuration : 1f;
            m_BikeStuntNaturalStopTween = DOVirtual.DelayedCall(duration, () =>
            {
                m_BikeStuntNaturalStopTween = null;
                CompleteBikeStuntAfterDuration();
            }).SetLink(gameObject);
        }

        /// <summary>
        /// 配置的 stuntDuration 到达：结束特技逻辑，并播放 idle 打断车身片段（含 Loop）以复位姿态。
        /// </summary>
        private void CompleteBikeStuntAfterDuration()
        {
            if (!m_IsBikeStuntExecuting)
                return;

            if (m_IsBikeStuntPhysicalAnimation)
                KillBikeStuntPhysicalRotationTween();

            ApplySprintChargeRewardOnFullCompletion();
            FireBikeStuntExecutedCompleted(isFullCompletion: true);
            CompleteBikeStuntImmediately();
            RestoreBikeStuntVisualIdle();
        }

        /// <summary>
        /// 特技执行中轮子触地：立即结束特技逻辑，并播放一次 idle 片段恢复车身姿态（纯视觉，不参与逻辑）。
        /// </summary>
        private void TryAbortBikeStuntByGroundContact()
        {
            if (!m_IsBikeStuntExecuting || !m_PhysicsFrame.Grounded)
                return;

            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();

            if (GameEntry.Event != null)
                GameEntry.Event.Fire(this, StuntAbortedByGroundContactEvent.Create(this));

            FireBikeStuntExecutedCompleted(isFullCompletion: false);
            CompleteBikeStuntImmediately();
            RestoreBikeStuntVisualIdle();
        }

        /// <summary> 触地打断或摔落中断后：停止当前车身特技片段并播放 idle（不参与特技逻辑计时）。 </summary>
        private void RestoreBikeStuntVisualIdle()
        {
            InterruptBikeStuntAnimationPlayback();
            PlayBikeStuntIdleClipAndGetDuration();
        }

        /// <summary> 特技完整执行结束后发放冲刺蓄力奖励。 </summary>
        private void ApplySprintChargeRewardOnFullCompletion()
        {
            StuntActionData stuntData = GetStuntDataByName(m_CurrentBikeStuntName);
            if (stuntData == null || stuntData.sprintChargeReward <= 0f)
                return;

            AddSprintCharge(stuntData.sprintChargeReward);
        }

        private void FireBikeStuntExecutedCompleted(bool isFullCompletion)
        {
            if (GameEntry.Event == null || string.IsNullOrEmpty(m_CurrentBikeStuntName))
                return;

            StuntActionData stuntData = GetStuntDataByName(m_CurrentBikeStuntName);
            int stuntScore = stuntData != null ? stuntData.stuntScore : 0;
            GameEntry.Event.Fire(this, StuntExecutedCompletedEvent.Create(this, m_CurrentBikeStuntId, m_CurrentBikeStuntName, "Bike", stuntScore, isFullCompletion));
        }

        private void CompleteBikeStuntImmediately()
        {
            KillAllBikeStuntTweens();
            m_IsBikeStuntExecuting = false;
            m_IsBikeStuntPhysicalAnimation = false;
            m_CurrentBikeStuntId = -1;
            m_CurrentBikeStuntName = null;
            RefreshCapabilities();
        }

        /// <summary> 手动触发车身 idle 视觉还原（保持 Animation 组件启用）。 </summary>
        public void StopBikeStuntAnimation()
        {
            SetBikeStuntResourcesIdle();
        }

        /// <summary> 立即停止车身 Legacy 特技片段与物理旋转 Tween，不播放 idle 还原。 </summary>
        private void InterruptBikeStuntAnimationPlayback()
        {
            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();
            KillBikeBunnyHopAnimTween();

            if (bikePreCon?.bikeStuntAnimation == null)
            {
                return;
            }

            Animation anim = bikePreCon.bikeStuntAnimation;
            anim.Stop();
            anim.enabled = true;
            foreach (AnimationState s in anim)
            {
                s.speed = 1f;
            }
        }

        /// <summary>
        /// <paramref name="playIdleRestoreClip"/> 为 true：结束特技并播放预制体上配置的默认轨；为 false：仅在即将播放特技前整理状态（不打断则由后续 <c>Play(特技)</c> 接管）。
        /// 全程不关闭车身 <see cref="Animation"/>。
        /// </summary>
        private void SetBikeStuntResourcesIdle(bool playIdleRestoreClip = true)
        {
            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();
            if (bikePreCon == null)
                return;

            Animation anim = bikePreCon.bikeStuntAnimation;
            if (anim == null)
                return;

            anim.enabled = true;
            foreach (AnimationState s in anim)
                s.speed = 1f;

            if (playIdleRestoreClip)
                PlayBikeStuntIdleClipAndGetDuration();
        }

        private void PrepareBikeStuntAnimationPlayback()
        {
            if (bikePreCon == null || bikePreCon.bikeStuntAnimation == null)
                return;
            bikePreCon.bikeStuntAnimation.enabled = true;
            foreach (AnimationState s in bikePreCon.bikeStuntAnimation)
                s.speed = 1f;
        }

        private float PlayBikeStuntIdleClipAndGetDuration()
        {
            if (bikePreCon?.bikeStuntAnimation == null)
                return 0.1f;

            return PlayBikeStuntIdleClip(bikePreCon.bikeStuntAnimation);
        }

        private float PlayBikeStuntIdleClip(Animation anim)
        {
            if (anim == null || bikePreCon == null)
                return 0.1f;

            string clipName = bikePreCon.bikeStuntIdleClipName;
            if (string.IsNullOrEmpty(clipName))
                clipName = BikeStuntIdleClipNameFallback;

            if (anim[clipName] == null)
            {
                Log.Warning($"自行车特技结束：Animation 上缺少名为 [{clipName}] 的片段（或在 BikeControllerPrefabData 上配置的名称与 Animation 列表不一致），无法还原车身姿态。");
                return 0.1f;
            }

            anim.enabled = true;
            AnimationState idle = anim[clipName];
            idle.wrapMode = WrapMode.Once;
            idle.speed = 1f;
            idle.normalizedTime = 0f;
            anim.Play(clipName, PlayMode.StopSameLayer);
            return idle.length / Mathf.Max(idle.speed, 0.01f);
        }

        private void KillBikeStuntNaturalStopTween()
        {
            if (m_BikeStuntNaturalStopTween != null)
            {
                m_BikeStuntNaturalStopTween.Kill();
                m_BikeStuntNaturalStopTween = null;
            }
        }

        private void KillBikeStuntPhysicalRotationTween()
        {
            if (m_BikeStuntPhysicalRotationTween != null)
            {
                m_BikeStuntPhysicalRotationTween.Kill();
                m_BikeStuntPhysicalRotationTween = null;
            }
        }

        /// <summary> 兔跳起跳瞬间播放车身 Legacy 起跳片段；特技执行中不抢占。 </summary>
        private void PlayBikeBunnyHopAnimation(float chargeNormalized)
        {
            if (m_IsBikeStuntExecuting || bikePreCon?.bikeStuntAnimation == null)
                return;

            bool isStrongJump = chargeNormalized > StrongBunnyHopChargeThreshold;
            string clipName = isStrongJump ? bikePreCon.bikeBunnyHopClipName : bikePreCon.bikeBunnyHopWeakClipName;
            if (string.IsNullOrEmpty(clipName))
            {
                clipName = bikePreCon.bikeBunnyHopClipName;
            }

            if (string.IsNullOrEmpty(clipName))
                return;

            Animation anim = bikePreCon.bikeStuntAnimation;
            if (anim[clipName] == null)
            {
                Log.Warning($"兔跳起跳：Animation 上找不到名为 [{clipName}] 的片段。");
                return;
            }

            KillBikeBunnyHopAnimTween();
            PrepareBikeStuntAnimationPlayback();

            AnimationState st = anim[clipName];
            st.wrapMode = WrapMode.Once;
            st.speed = 1f;
            anim.Play(clipName, PlayMode.StopSameLayer);

            float duration = st.length / Mathf.Max(st.speed, 0.01f);
            m_BikeBunnyHopAnimTween = DOVirtual.DelayedCall(duration, () =>
            {
                m_BikeBunnyHopAnimTween = null;
                if (!m_IsBikeStuntExecuting)
                    PlayBikeStuntIdleClipAndGetDuration();
            }).SetLink(gameObject);
        }

        private void KillBikeBunnyHopAnimTween()
        {
            if (m_BikeBunnyHopAnimTween != null)
            {
                m_BikeBunnyHopAnimTween.Kill();
                m_BikeBunnyHopAnimTween = null;
            }
        }

        private void NullAllBikeStuntTweenRefs()
        {
            m_BikeStuntNaturalStopTween = null;
            m_BikeStuntPhysicalRotationTween = null;
            m_BikeBunnyHopAnimTween = null;
        }

        private void KillAllBikeStuntTweens()
        {
            KillBikeStuntNaturalStopTween();
            KillBikeStuntPhysicalRotationTween();
            KillBikeBunnyHopAnimTween();
        }

        /// <summary> 实体隐藏/回收时：仅停止特技调度，不播放 idle。车身 Animation 保持启用。 </summary>
        private void CleanupBikeStuntOnEntityHide(bool isShutdown)
        {
            if (isShutdown)
            {
                // 关场景时 DOTween 单例可能已销毁，此时 Kill 会重新生成 [DOTween] 对象并触发 Unity 警告。
                NullAllBikeStuntTweenRefs();
            }
            else
            {
                KillAllBikeStuntTweens();
            }

            m_IsBikeStuntExecuting = false;
            m_IsBikeStuntPhysicalAnimation = false;
            m_CurrentBikeStuntId = -1;
            m_CurrentBikeStuntName = null;
            RefreshCapabilities();
        }

        /// <summary>
        /// 播放特技音效，并绑定到当前自行车实体（用于 3D 空间跟随）。
        /// </summary>
        private void PlayStuntSound(StuntActionData stuntData)
        {
            if (stuntData == null || stuntData.stuntSoundId < 1000 || GameEntry.Sound == null)
                return;

            GameEntry.Sound.PlaySound(stuntData.stuntSoundId, this);
        }

        /// <summary>
        /// 按名称获取特技数据：全局模式下从全局特技目录解析；否则从当前骑手预制体配置读取。
        /// </summary>
        private StuntActionData GetStuntDataByName(string stuntName)
        {
            if (string.IsNullOrEmpty(stuntName))
            {
                return null;
            }

            return GameEntry.BuiltinData != null ? GameEntry.BuiltinData.ResolveStuntActionData(stuntName) : null;
        }

        #endregion
    }
}
