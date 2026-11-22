using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 关卡实体启动参数：由流程在 Show 前构造；玩法配置在预制体 <see cref="LevelEntityConfigBase"/> 上。
    /// </summary>
    public sealed class LevelEntityBootstrapData : EntityData
    {
        public LevelEntityBootstrapData(int entityId, int typeId)
            : base(entityId, typeId)
        {
        }

        public ILevelEntityHost LevelHost { get; set; }

        public string PrefabAssetName { get; set; }

        public int LevelId { get; set; }

        public string OtherData { get; set; }

        public override void Clear()
        {
            LevelHost = null;
            PrefabAssetName = null;
            LevelId = 0;
            OtherData = null;
            base.Clear();
        }
    }
}
