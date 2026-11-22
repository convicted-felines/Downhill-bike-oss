namespace MainGame
{
    public static class CableTransferTowerPartUtility
    {
        public static bool TryGetSlot(MiniGameEnum miniGameType, out CableTransferTowerPartSlot slot)
        {
            switch (miniGameType)
            {
                case MiniGameEnum.拾取物塔身:
                    slot = CableTransferTowerPartSlot.Post;
                    return true;
                case MiniGameEnum.拾取物塔顶:
                    slot = CableTransferTowerPartSlot.Cable;
                    return true;
                case MiniGameEnum.拾取物滑轮:
                    slot = CableTransferTowerPartSlot.Pulley;
                    return true;
                default:
                    slot = default;
                    return false;
            }
        }

        public static MiniGameEnum GetMiniGameType(CableTransferTowerPartSlot slot)
        {
            switch (slot)
            {
                case CableTransferTowerPartSlot.Post:
                    return MiniGameEnum.拾取物塔身;
                case CableTransferTowerPartSlot.Cable:
                    return MiniGameEnum.拾取物塔顶;
                case CableTransferTowerPartSlot.Pulley:
                    return MiniGameEnum.拾取物滑轮;
                default:
                    return MiniGameEnum.Unknown;
            }
        }

        public static CableTransferTowerPartFlags ToFlag(CableTransferTowerPartSlot slot)
        {
            switch (slot)
            {
                case CableTransferTowerPartSlot.Post:
                    return CableTransferTowerPartFlags.Post;
                case CableTransferTowerPartSlot.Cable:
                    return CableTransferTowerPartFlags.Cable;
                case CableTransferTowerPartSlot.Pulley:
                    return CableTransferTowerPartFlags.Pulley;
                default:
                    return CableTransferTowerPartFlags.None;
            }
        }
    }
}
