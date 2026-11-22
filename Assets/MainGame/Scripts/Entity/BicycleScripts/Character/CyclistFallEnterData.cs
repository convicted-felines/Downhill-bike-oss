using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 进入摔落状态时传入 <see cref="CyclistEntity.ChangeState"/> 的 userData，
    /// 由 <see cref="CyclistAction_fall"/> 统一处理脱钩、隐藏实体、生成布偶等。
    /// </summary>
    public sealed class CyclistFallEnterData
    {
        public Vector3 RagdollInitialVelocity { get; }
        public bool DetachFromBike { get; }
        /// <summary>摔落后起身倒计时（秒）；≤0 时使用 <see cref="CyclistPrefabConfig.FallRecoverDelay"/>。</summary>
        public float RecoverDelaySeconds { get; }
        /// <summary>非 null 时倒计时结束后由该策略接管恢复（如传送至存档点），否则使用默认布偶起身逻辑。</summary>
        public ICyclistFallRecoveryHandler CustomRecoveryHandler { get; }

        /// <summary>
        /// 摔落触发瞬间采集的骨骼世界空间姿态；须在自行车中断/回正逻辑之前采集并传入。
        /// </summary>
        public RagdollBonePoseSnapshot BonePoseSnapshot { get; }

        private CyclistFallEnterData(
            Vector3 ragdollInitialVelocity,
            bool detachFromBike,
            float recoverDelaySeconds,
            ICyclistFallRecoveryHandler customRecoveryHandler,
            RagdollBonePoseSnapshot bonePoseSnapshot)
        {
            RagdollInitialVelocity = ragdollInitialVelocity;
            DetachFromBike = detachFromBike;
            RecoverDelaySeconds = recoverDelaySeconds;
            CustomRecoveryHandler = customRecoveryHandler;
            BonePoseSnapshot = bonePoseSnapshot;
        }

        /// <summary>特技身体碰撞摔落：继承自行车速度并脱钩。</summary>
        public static CyclistFallEnterData ForStuntCollision(
            Vector3 bikeVelocity,
            RagdollBonePoseSnapshot bonePoseSnapshot,
            float recoverDelaySeconds = 0f)
        {
            return new CyclistFallEnterData(bikeVelocity, detachFromBike: true, recoverDelaySeconds, customRecoveryHandler: null, bonePoseSnapshot);
        }

        /// <summary>关卡摔落区域：可指定恢复延迟与自定义恢复策略。</summary>
        public static CyclistFallEnterData ForLevelFall(
            Vector3 initialVelocity,
            bool detachFromBike,
            float recoverDelaySeconds,
            ICyclistFallRecoveryHandler customRecoveryHandler,
            RagdollBonePoseSnapshot bonePoseSnapshot)
        {
            return new CyclistFallEnterData(initialVelocity, detachFromBike, recoverDelaySeconds, customRecoveryHandler, bonePoseSnapshot);
        }

        /// <summary>调试或关卡脚本触发的摔落。</summary>
        public static CyclistFallEnterData ForDebug(
            Vector3? initialVelocity = null,
            bool detachFromBike = false,
            float recoverDelaySeconds = 0f,
            RagdollBonePoseSnapshot bonePoseSnapshot = null)
        {
            return new CyclistFallEnterData(initialVelocity ?? Vector3.zero, detachFromBike, recoverDelaySeconds, customRecoveryHandler: null, bonePoseSnapshot);
        }
    }
}
