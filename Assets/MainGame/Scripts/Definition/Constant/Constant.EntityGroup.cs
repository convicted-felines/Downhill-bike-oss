namespace MainGame
{
    public static partial class Constant
    {
        /// <summary>
        /// 实体组：按对象池生命周期策略划分，而非业务模块。
        /// </summary>
        public static class EntityGroup
        {
            /// <summary>车手、自行车、饰品、展示模型。</summary>
            public const string Bicycle = "Bicycle";

            /// <summary>骑行相机（单例，Hide 后不保留池实例）。</summary>
            public const string Camera = "Camera";

            /// <summary>关卡实体（每局 1 个，切关复用）。</summary>
            public const string Level = "Level";

            /// <summary>关卡内长驻的小游戏点位实体。</summary>
            public const string MiniGameSpot = "MiniGameSpot";

            /// <summary>高频短生命周期小游戏实体（滚石、路径点、塔上掉落物等）。</summary>
            public const string MiniGameDynamic = "MiniGameDynamic";

            /// <summary>纯视觉特效实体。</summary>
            public const string Effect = "Effect";

            /// <summary>跟随玩家的世界空间 UI 实体。</summary>
            public const string UIWorld = "UIWorld";

            /// <summary>地形块滑动窗口实体。</summary>
            public const string Terrain = "Terrain";

            /// <summary>摔落布偶（重型物理，极少并发）。</summary>
            public const string RagDoll = "RagDoll";

            /// <summary>系统/菜单逻辑实体（ProgressObserver、商店展示等）。</summary>
            public const string System = "System";
        }
    }
}
