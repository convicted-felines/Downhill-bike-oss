namespace MainGame
{
    /// <summary>
    /// 滚石撞击玩家时的摔落处理。
    /// </summary>
    public static class RollingStoneFallUtility
    {
        public static bool TryKnockDownCyclist(CyclistEntity cyclist, UnityEngine.Vector3 impactVelocity)
        {
            if (cyclist == null || cyclist.cyclistState == CyclistState.摔落 || cyclist.cyclistState == CyclistState.起身)
            {
                return false;
            }

            UnityEngine.Vector3 initialVelocity = impactVelocity.sqrMagnitude > 0.01f
                ? impactVelocity
                : ResolveExistingVelocity(cyclist);

            bool detachFromBike = cyclist.cyclistState == CyclistState.骑行;
            RagdollBonePoseSnapshot bonePoseSnapshot = cyclist.CaptureRagdollBonePoseSnapshot();

            if (detachFromBike)
            {
                BikeController bike = GameEntry.BuiltinData != null
                    ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController
                    : null;
                bike?.HandleRiderStuntBodyCollision();
                if (bike != null && bike.IsRiding)
                {
                    bike.UnavailableBike();
                }
            }

            cyclist.ChangeState(
                CyclistState.摔落,
                CyclistFallEnterData.ForLevelFall(
                    initialVelocity,
                    detachFromBike,
                    recoverDelaySeconds: 0f,
                    customRecoveryHandler: null,
                    bonePoseSnapshot));

            return true;
        }

        private static UnityEngine.Vector3 ResolveExistingVelocity(CyclistEntity cyclist)
        {
            if (cyclist == null)
            {
                return UnityEngine.Vector3.zero;
            }

            if (cyclist.cyclistState == CyclistState.骑行)
            {
                BikeController bike = GameEntry.BuiltinData != null
                    ? GameEntry.BuiltinData.GetGlobalTemporaryData("mainBike") as BikeController
                    : null;
                if (bike != null && bike._BikeControllerPrefabData != null)
                {
                    return bike._BikeControllerPrefabData.velocity;
                }
            }
            else if (cyclist.cyclistState == CyclistState.行走)
            {
                UnityEngine.Rigidbody walkRigidbody = cyclist.WalkRigidbody;
                if (walkRigidbody != null)
                {
                    return walkRigidbody.velocity;
                }
            }

            return UnityEngine.Vector3.zero;
        }
    }
}
