namespace MainGame
{
    public sealed class CableTransferTowerCableEffectEntityData : EntityData
    {
        public CableTransferTowerCableEffectEntityData(int entityId, int configId) : base(entityId, configId)
        {
        }

        public int SpotIdA { get; set; }

        public int SpotIdB { get; set; }

        /// <summary>
        /// 线缆延长动画起点塔 SpotId；0 表示无延长动画，直接显示完整线。
        /// </summary>
        public int RevealSourceSpotId { get; set; }

        /// <summary>
        /// 线缆从起点延长到终点的秒数；&lt;=0 表示立即完整显示。
        /// </summary>
        public float RevealDuration { get; set; }

        public override void Clear()
        {
            base.Clear();
            SpotIdA = 0;
            SpotIdB = 0;
            RevealSourceSpotId = 0;
            RevealDuration = 0f;
        }
    }
}
