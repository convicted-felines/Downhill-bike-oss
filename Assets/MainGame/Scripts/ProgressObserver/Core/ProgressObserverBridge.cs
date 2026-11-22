using System;

namespace MainGame
{
    /// <summary>
    /// 外部信号入口：UI / 存档层只 Raise，观察逻辑在 <see cref="ProgressObserverEntity"/> 子类中实现。
    /// </summary>
    public static class ProgressObserverBridge
    {
        /// <summary>商店内购买成功（金币或激励广告发放后）。</summary>
        public static event Action<int> ShopPurchaseCompleted;

        public static void NotifyShopOpened()
        {
            GameEntry.ProgressObserver?.OnSignal(ProgressObserverSignal.ShopOpened);
        }

        public static void NotifyShopPurchaseCompleted(int shopId)
        {
            ShopPurchaseCompleted?.Invoke(shopId);
            GameEntry.ProgressObserver?.OnSignal(ProgressObserverSignal.ShopPurchaseCompleted, shopId);
        }

        public static void NotifyLevelReady(object context = null)
        {
            GameEntry.ProgressObserver?.OnSignal(ProgressObserverSignal.LevelReady, context);
        }

        /// <summary>自由模式中一座线缆传送塔组装完成（三种零件齐全）。</summary>
        public static void NotifyCableTransferTowerFullyAssembled(int spotId)
        {
            GameEntry.ProgressObserver?.OnSignal(ProgressObserverSignal.CableTransferTowerFullyAssembled, spotId);
        }

        /// <summary>自由模式中一个总计时触发玩法成功完成。</summary>
        public static void NotifyTotalTimeLimitedTriggerCompleted(int spotId)
        {
            GameEntry.ProgressObserver?.OnSignal(ProgressObserverSignal.TotalTimeLimitedTriggerCompleted, spotId);
        }
    }
}
