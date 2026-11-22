namespace MainGame
{
    public sealed class RollingStoneMiniGameEntityData : EntityData
    {
        public RollingStoneMiniGameEntityData(int entityId, int configId) : base(entityId, configId)
        {
        }

        public UnityEngine.Vector3 InitialVelocity { get; set; }

        public float LifetimeSeconds { get; set; }

        public override void Clear()
        {
            base.Clear();
            InitialVelocity = UnityEngine.Vector3.zero;
            LifetimeSeconds = 0f;
        }
    }
}
