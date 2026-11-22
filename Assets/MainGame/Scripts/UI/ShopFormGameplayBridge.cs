using System;

namespace MainGame
{
    /// <summary>
    /// 商店界面开关时向流程通知场景/菜单展示实体回收与恢复时机，避免 UI 直接依赖具体 Procedure。
    /// </summary>
    public static class ShopFormGameplayBridge
    {
        /// <summary>关内玩家/展示实体 Hide 后等待若干帧再 Show，便于对象池复用同一预制实例。</summary>
        public const int EntityRecycleWaitFrames = 3;

        public enum ShopLoadoutChangeKind
        {
            None = 0,
            CyclistOrBike = 1,
            AccessoriesOnly = 2,
        }

        public readonly struct ShopClosedArgs
        {
            public ShopClosedArgs(ShopLoadoutChangeKind changeKind)
            {
                ChangeKind = changeKind;
            }

            public ShopLoadoutChangeKind ChangeKind { get; }
        }

        /// <summary>在 <see cref="ShopForm.OnOpen"/> 中触发，供菜单回收展示实体、关内回收车手与车辆。</summary>
        public static event Action ShopOpened;

        /// <summary>在 <see cref="ShopForm"/> 关闭且展示实体已 Hide 后触发，供菜单/关内延迟恢复。</summary>
        public static event Action<ShopClosedArgs> ShopClosed;

        public static void RaiseShopOpened()
        {
            ShopOpened?.Invoke();
            ProgressObserverBridge.NotifyShopOpened();
        }

        public static void RaiseShopClosed(ShopClosedArgs args)
        {
            ShopClosed?.Invoke(args);
        }
    }
}
