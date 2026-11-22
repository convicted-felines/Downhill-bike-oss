using UnityGameFramework.Runtime;

namespace MainGame
{
    [ProgressObserver(
        ProgressObserverIds.ShopCollector,
        ProgressObserverSpawnMode.OnSignal,
        ProgressObserverSignal.ShopOpened,
        typeof(ProcedureFlowBase))]
    public sealed class ShopCollectorObserver : ProgressObserverEntity
    {
        protected override void OnObserverStart()
        {
            ProgressObserverBridge.ShopPurchaseCompleted += OnShopPurchaseCompleted;
            TryCompleteIfAllOwned();
        }

        private void OnShopPurchaseCompleted(int shopId)
        {
            TryCompleteIfAllOwned();
        }

        private void TryCompleteIfAllOwned()
        {
            if (!AreAllShopItemsOwned())
            {
                return;
            }

            CompleteObserver(() => GameEntry.BuiltinData?.TryObtainAchievement(AchievementEnum.收藏家));
        }

        private static bool AreAllShopItemsOwned()
        {
            if (GameEntry.DataTable == null)
            {
                return false;
            }

            var table = GameEntry.DataTable.GetDataTable<DRShop>();
            if (table == null)
            {
                return false;
            }

            DRShop[] rows = table.GetAllDataRows();
            if (rows == null || rows.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < rows.Length; i++)
            {
                DRShop shop = rows[i];
                if (shop == null)
                {
                    continue;
                }

                if (!PlayerLoadoutExtension.IsShopContentOwned(shop))
                {
                    return false;
                }
            }

            return true;
        }

        protected override void OnObserverStop(bool isShutdown)
        {
            ProgressObserverBridge.ShopPurchaseCompleted -= OnShopPurchaseCompleted;
        }
    }
}
