namespace MainGame
{
    public sealed class MiniGameWaypointColliderEntityData : EntityData
    {
        public MiniGameWaypointColliderEntityData(int entityId, int configId) : base(entityId, configId)
        {
        }

        public IMiniGameWaypointHost Host { get; set; }

        public int WaypointIndex { get; set; }

        public override void Clear()
        {
            base.Clear();
            Host = null;
            WaypointIndex = -1;
        }
    }
}
