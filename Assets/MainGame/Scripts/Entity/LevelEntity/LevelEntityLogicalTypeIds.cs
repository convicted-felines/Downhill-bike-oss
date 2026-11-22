namespace MainGame
{
    /// <summary>
    /// 关卡实体 <see cref="LevelEntityBootstrapData.TypeId"/> 编号。
    /// </summary>
    public static class LevelEntityLogicalTypeIds
    {
        public const int FreeMode = 1000;

        public const int Tutorial = 2000;

        public const int LevelGame = 2001;

        public const int OffRoadTutorial = 2002;

        public const int StuntTutorial = 2003;

        /// <summary>竞速关卡（沿路径点通关，车型由预制体配置）。</summary>
        public const int Racing = 2004;

        /// <summary>跑酷关卡（路径点通关、线性存档点与摔落复活）。</summary>
        public const int Parkour = 2005;
    }

    /// <summary>
    /// 与 <see cref="AssetUtility.GetLevelEntityPrefab"/> 及预制体文件名对应。
    /// </summary>
    public static class LevelEntityPrefabNames
    {
        public const string FreeModeLevel = "FreeModeLevel";
    }
}
