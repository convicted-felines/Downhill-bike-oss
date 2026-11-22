using System;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 默认平台服务。
    /// 当具体平台实现尚未接入时，用于兜底，避免业务层直接依赖 SDK。
    /// 体力不足时直接补满；金币不足时显示提示。
    /// </summary>
    public class DefaultPlatformService : PlatformServiceBase
    {
        public override PlatformType PlatformType
        {
            get
            {
                return PlatformComponent != null ? PlatformComponent.RuntimePlatformType : PlatformType.Unknown;
            }
        }

        /// <summary>
        /// 默认平台：体力不足时直接补满，业务可立即重试扣除。
        /// </summary>
        public override PlatformResourceResolveResult HandleInsufficientStamina(int requiredAmount, Action onResolved = null)
        {
            if (GameEntry.BuiltinData == null)
            {
                Log.Warning("DefaultPlatform: BuiltinData is null, cannot refill stamina.");
                return base.HandleInsufficientStamina(requiredAmount, onResolved);
            }

            Log.Info("DefaultPlatform: stamina insufficient (required={0}), refill to max.", requiredAmount);
            GameEntry.BuiltinData.RefillStaminaToMax();
            return NotifyStaminaResolvedImmediately(onResolved);
        }

        /// <summary>
        /// 默认平台：金币不足时显示提示，与现有业务提示一致。
        /// </summary>
        public override PlatformResourceResolveResult HandleInsufficientGold(int requiredAmount, Action onResolved = null)
        {
            return base.HandleInsufficientGold(requiredAmount, onResolved);
        }
    }
}
