using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 自由模式玩家出生点持久化（按放置点 SpotId 记录）。
    /// </summary>
    public static class SpawnPointPersistenceUtility
    {
        public static int GetSavedSpawnSpotId()
        {
            if (GameEntry.Setting == null)
            {
                return 0;
            }

            return GameEntry.Setting.GetInt(Constant.Setting.FreeModeSpawnPointSpotId, 0);
        }

        public static void SetSavedSpawnSpotId(int spotId)
        {
            if (spotId <= 0 || GameEntry.Setting == null)
            {
                return;
            }

            GameEntry.Setting.SetCloudSyncedInt(Constant.Setting.FreeModeSpawnPointSpotId, spotId);
            GameEntry.Setting.Save();
        }

        /// <summary>
        /// 解析出生位置：优先已保存的出生点，否则使用 SpotId 最小的出生点并写入持久化。
        /// </summary>
        public static bool TryResolveSpawnPose(MiniGameSpotManifest manifest, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (manifest == null)
            {
                return false;
            }

            int savedSpotId = GetSavedSpawnSpotId();
            if (savedSpotId > 0 && manifest.TryGetSpawnPointEntry(savedSpotId, out MiniGameSpotManifestEntry savedEntry))
            {
                position = savedEntry.Position;
                rotation = savedEntry.Rotation;
                return true;
            }

            if (!manifest.TryGetMinimumSpawnPointEntry(out MiniGameSpotManifestEntry defaultEntry))
            {
                return false;
            }

            position = defaultEntry.Position;
            rotation = defaultEntry.Rotation;
            SetSavedSpawnSpotId(defaultEntry.SpotId);
            return true;
        }
    }
}
