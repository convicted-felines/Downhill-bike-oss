//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

namespace MainGame
{
    public static partial class Constant
    {
        public static class Setting
        {
            public const string Language = "Setting.Language";
            public const string SoundGroupMuted = "Setting.{0}Muted";
            public const string SoundGroupVolume = "Setting.{0}Volume";
            public const string MusicMuted = "Setting.MusicMuted";
            public const string MusicVolume = "Setting.MusicVolume";
            public const string SoundMuted = "Setting.SoundMuted";
            public const string SoundVolume = "Setting.SoundVolume";
            public const string UISoundMuted = "Setting.UISoundMuted";
            public const string UISoundVolume = "Setting.UISoundVolume";
            public const string CloudSyncRegistry = "Setting.CloudSync.Registry";
            public const string CloudSyncSchemaVersion = "Setting.CloudSync.Version";
            public const string CloudSyncDirty = "Setting.CloudSync.Dirty";
            /// <summary>已通关关卡 Id 列表，逗号分隔。</summary>
            public const string LevelCompletedIds = "Setting.LevelCompletedIds";
            /// <summary>玩家持有游戏金币（持久化）。</summary>
            public const string GameGold = "Setting.GameGold";
            /// <summary>当前装备的车辆表 Id（DRBike.Id）。</summary>
            public const string PlayerEquippedBikeId = "Setting.PlayerEquippedBikeId";
            /// <summary>当前装备的车手表 Id（DRCyclist.Id）。</summary>
            public const string PlayerEquippedCyclistId = "Setting.PlayerEquippedCyclistId";
            /// <summary>已拥有的车辆 Id 列表，逗号分隔。</summary>
            public const string PlayerOwnedBikeIds = "Setting.PlayerOwnedBikeIds";
            /// <summary>已拥有的车手 Id 列表，逗号分隔。</summary>
            public const string PlayerOwnedCyclistIds = "Setting.PlayerOwnedCyclistIds";
            /// <summary>已拥有的饰品 Id 列表（预留，逗号分隔）。</summary>
            public const string PlayerOwnedAccessoryIds = "Setting.PlayerOwnedAccessoryIds";
            /// <summary>指定角色已装备的饰品 Id 列表，逗号分隔；键为 string.Format(PlayerEquippedAccessoryIdsKeyFormat, cyclistTableId)。无该键时回退 DRCyclist.InitialEquipment（/ 分隔）。</summary>
            public const string PlayerEquippedAccessoryIdsKeyFormat = "Setting.PlayerEquippedAccessoryIds.{0}";
            /// <summary>商店某行商品（DRShop.Id）已观看激励广告次数；键为 string.Format(ShopRewardedAdWatchedKeyFormat, shopRowId)。</summary>
            public const string ShopRewardedAdWatchedKeyFormat = "Setting.ShopRewardedAdWatched.{0}";
            /// <summary>是否已完成新手教程（完成后进入游戏不再进入教程流程）。</summary>
            public const string TutorialCompleted = "Setting.TutorialCompleted";
            /// <summary>选关界面上次查看的章节 Id（DRGameLevel.ChapterId）。</summary>
            public const string LastViewedChapterId = "Setting.LastViewedChapterId";
            /// <summary>自由模式当前出生点放置点 SpotId。</summary>
            public const string FreeModeSpawnPointSpotId = "Setting.FreeMode.SpawnPointSpotId";
            /// <summary>是否使用触屏控制窗口。无此键时按平台自动判定。</summary>
            public const string UseTouchControl = "Setting.UseTouchControl";
            /// <summary>骑行前进是否用左摇杆竖直轴。false 为 RT/LT 扳机。无此键时按首次打开的屏幕控制 UI 决定。</summary>
            public const string UseJoystickForwardControl = "Setting.UseJoystickForwardControl";
        }

    }
}
