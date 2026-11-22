namespace MainGame
{
    /// <summary>
    /// 传送线缆塔上的部件槽位，与 <see cref="MiniGameEnum"/> 中拾取物类型一一对应。
    /// </summary>
    public enum CableTransferTowerPartSlot
    {
        Post = 0,
        Cable = 1,
        Pulley = 2,
    }

    [System.Flags]
    public enum CableTransferTowerPartFlags
    {
        None = 0,
        Post = 1 << 0,
        Cable = 1 << 1,
        Pulley = 1 << 2,
    }
}
