using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 从场景放置点或运行时 Manifest 条目解析线缆传送塔滑行/展示配置。
    /// </summary>
    public static class MiniGameSpotCableTransferConfigUtility
    {
        public const float DefaultCableTransferDuration = 2.5f;
        public const float DefaultCableRevealDuration = 4f;
        public const float DefaultShowcaseCameraMoveDuration = 1f;

        public static bool IsCableTransferTowerType(MiniGameEnum miniGameType)
        {
            return miniGameType == MiniGameEnum.线缆传送塔;
        }

        public static float ResolveCableTransferDuration(IMiniGameSpotHost spot, MiniGameEnum miniGameType)
        {
            if (!IsCableTransferTowerType(miniGameType) || spot == null)
            {
                return DefaultCableTransferDuration;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                return ResolvePositiveDuration(sceneSpot.CableTransferDuration, DefaultCableTransferDuration);
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                return ResolvePositiveDuration(runtimeSpot.Entry.CableTransferDuration, DefaultCableTransferDuration);
            }

            return DefaultCableTransferDuration;
        }

        public static bool TryResolveShowcaseCamera(
            IMiniGameSpotHost spot,
            MiniGameEnum miniGameType,
            out Vector3 position,
            out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;

            if (!IsCableTransferTowerType(miniGameType) || spot == null)
            {
                return false;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                Transform cameraPoint = sceneSpot.ShowcaseCameraPoint;
                if (cameraPoint == null)
                {
                    return false;
                }

                position = cameraPoint.position;
                rotation = cameraPoint.rotation;
                return true;
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot
                && runtimeSpot.Entry != null
                && runtimeSpot.Entry.HasShowcaseCameraPoint)
            {
                position = runtimeSpot.Entry.ShowcaseCameraPosition;
                rotation = runtimeSpot.Entry.ShowcaseCameraRotation;
                return true;
            }

            return false;
        }

        public static float ResolveCableRevealDuration(IMiniGameSpotHost spot, MiniGameEnum miniGameType)
        {
            if (!IsCableTransferTowerType(miniGameType) || spot == null)
            {
                return DefaultCableRevealDuration;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                return ResolvePositiveDuration(sceneSpot.CableRevealDuration, DefaultCableRevealDuration);
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                return ResolvePositiveDuration(runtimeSpot.Entry.CableRevealDuration, DefaultCableRevealDuration);
            }

            return DefaultCableRevealDuration;
        }

        public static float ResolveShowcaseCameraMoveDuration(IMiniGameSpotHost spot, MiniGameEnum miniGameType)
        {
            if (!IsCableTransferTowerType(miniGameType) || spot == null)
            {
                return DefaultShowcaseCameraMoveDuration;
            }

            if (spot is MiniGameSpot sceneSpot)
            {
                return ResolvePositiveDuration(sceneSpot.ShowcaseCameraMoveDuration, DefaultShowcaseCameraMoveDuration);
            }

            if (spot is MiniGameRuntimeSpot runtimeSpot && runtimeSpot.Entry != null)
            {
                return ResolvePositiveDuration(
                    runtimeSpot.Entry.ShowcaseCameraMoveDuration,
                    DefaultShowcaseCameraMoveDuration);
            }

            return DefaultShowcaseCameraMoveDuration;
        }

        private static float ResolvePositiveDuration(float configuredDuration, float defaultDuration)
        {
            return configuredDuration > 0f ? configuredDuration : defaultDuration;
        }
    }
}
