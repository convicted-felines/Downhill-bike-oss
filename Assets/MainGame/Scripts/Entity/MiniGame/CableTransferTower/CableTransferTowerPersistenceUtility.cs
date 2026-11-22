using System.Collections.Generic;
using System.Globalization;

namespace MainGame
{
    /// <summary>
    /// 传送线缆塔已安装部件的持久化（按放置点 SpotId 区分）。
    /// </summary>
    public static class CableTransferTowerPersistenceUtility
    {
        private const string InstalledPartsKeyFormat = "Setting.CableTransferTower.{0}.InstalledParts";
        private const string SourceSpotKeyFormat = "Setting.CableTransferTower.{0}.SourceSpot.{1}";

        public static CableTransferTowerPartFlags GetInstalledParts(int spotId)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return CableTransferTowerPartFlags.None;
            }

            int raw = GameEntry.Setting.GetInt(BuildKey(spotId), 0);
            return (CableTransferTowerPartFlags)raw;
        }

        public static bool IsPartInstalled(int spotId, CableTransferTowerPartSlot slot)
        {
            CableTransferTowerPartFlags flags = GetInstalledParts(spotId);
            return (flags & CableTransferTowerPartUtility.ToFlag(slot)) != 0;
        }

        public static bool IsFullyAssembled(int spotId)
        {
            if (spotId <= 0)
            {
                return false;
            }

            CableTransferTowerPartFlags installedParts = GetInstalledParts(spotId);
            CableTransferTowerPartFlags requiredParts =
                CableTransferTowerPartFlags.Post | CableTransferTowerPartFlags.Cable | CableTransferTowerPartFlags.Pulley;
            return (installedParts & requiredParts) == requiredParts;
        }

        public static void SetPartInstalled(int spotId, CableTransferTowerPartSlot slot, bool installed)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return;
            }

            CableTransferTowerPartFlags flags = GetInstalledParts(spotId);
            CableTransferTowerPartFlags flag = CableTransferTowerPartUtility.ToFlag(slot);
            flags = installed ? flags | flag : flags & ~flag;
            GameEntry.Setting.SetCloudSyncedInt(BuildKey(spotId), (int)flags);
            GameEntry.Setting.Save();
        }

        public static void SetPartSourceSpotId(int towerSpotId, CableTransferTowerPartSlot slot, int sourceSpotId)
        {
            if (towerSpotId <= 0 || sourceSpotId <= 0 || GameEntry.Setting == null)
            {
                return;
            }

            GameEntry.Setting.SetCloudSyncedInt(BuildSourceSpotKey(towerSpotId, slot), sourceSpotId);
            GameEntry.Setting.Save();
        }

        public static int GetPartSourceSpotId(int towerSpotId, CableTransferTowerPartSlot slot)
        {
            if (towerSpotId <= 0 || GameEntry.Setting == null)
            {
                return 0;
            }

            return GameEntry.Setting.GetInt(BuildSourceSpotKey(towerSpotId, slot), 0);
        }

        public static void ApplyMountedDropItemSpotConsumedState(int towerSpotId)
        {
            ApplyMountedDropItemSpotConsumedState(towerSpotId, GetInstalledParts(towerSpotId));
        }

        /// <summary>
        /// 关卡开始、流式生成前：把所有已组装零件的来源放置点标为永久消耗，避免零件 Spot 先于塔加载时重复创建。
        /// </summary>
        public static void ApplyAllMountedDropItemSpotConsumedStates(MiniGameSpotManifest manifest)
        {
            if (manifest == null || manifest.Entries == null)
            {
                return;
            }

            IReadOnlyList<MiniGameSpotManifestEntry> entries = manifest.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = entries[i];
                if (entry == null
                    || entry.SpotId <= 0
                    || !MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(entry.MiniGameType))
                {
                    continue;
                }

                ApplyMountedDropItemSpotConsumedState(entry.SpotId);
            }
        }

        public static void ApplyMountedDropItemSpotConsumedState(int towerSpotId, CableTransferTowerPartFlags installedParts)
        {
            if (towerSpotId <= 0)
            {
                return;
            }

            TryMarkSourceSpotConsumed(towerSpotId, CableTransferTowerPartSlot.Post, installedParts);
            TryMarkSourceSpotConsumed(towerSpotId, CableTransferTowerPartSlot.Cable, installedParts);
            TryMarkSourceSpotConsumed(towerSpotId, CableTransferTowerPartSlot.Pulley, installedParts);
        }

        public static void MarkDropItemSpotMountedOnTower(int sourceSpotId, int towerSpotId, CableTransferTowerPartSlot slot)
        {
            if (sourceSpotId <= 0)
            {
                return;
            }

            if (towerSpotId > 0)
            {
                SetPartSourceSpotId(towerSpotId, slot, sourceSpotId);
            }

            MiniGameRefreshUtility.MarkCollected(sourceSpotId, -1);
        }

        private static void TryMarkSourceSpotConsumed(int towerSpotId, CableTransferTowerPartSlot slot, CableTransferTowerPartFlags installedParts)
        {
            if ((installedParts & CableTransferTowerPartUtility.ToFlag(slot)) == 0)
            {
                return;
            }

            int sourceSpotId = GetPartSourceSpotId(towerSpotId, slot);
            if (sourceSpotId > 0)
            {
                MiniGameRefreshUtility.MarkCollected(sourceSpotId, -1);
            }
        }

        private static string BuildKey(int spotId)
        {
            return string.Format(CultureInfo.InvariantCulture, InstalledPartsKeyFormat, spotId);
        }

        private static string BuildSourceSpotKey(int towerSpotId, CableTransferTowerPartSlot slot)
        {
            return string.Format(CultureInfo.InvariantCulture, SourceSpotKeyFormat, towerSpotId, (int)slot);
        }
    }
}
