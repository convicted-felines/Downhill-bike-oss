using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 进入起身状态时传入 <see cref="CyclistEntity.ChangeState"/> 的 userData，
    /// 由 <see cref="CyclistAction_getUp"/> 执行布偶姿势缓动与起身动画。
    /// </summary>
    public sealed class CyclistGetUpEnterData
    {
        public Vector3 FallAnchorWorld { get; }
        public Quaternion FallAnchorRotation { get; }
        public RagdollEntity Ragdoll { get; }

        private CyclistGetUpEnterData(
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            RagdollEntity ragdoll)
        {
            FallAnchorWorld = fallAnchorWorld;
            FallAnchorRotation = fallAnchorRotation;
            Ragdoll = ragdoll;
        }

        public static CyclistGetUpEnterData Create(
            Vector3 fallAnchorWorld,
            Quaternion fallAnchorRotation,
            RagdollEntity ragdoll)
        {
            return new CyclistGetUpEnterData(fallAnchorWorld, fallAnchorRotation, ragdoll);
        }
    }
}
