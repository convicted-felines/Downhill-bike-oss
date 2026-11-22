using GameFramework;
using GameFramework.Event;

namespace MainGame
{
    /// <summary>
    /// 游戏金币数量变化事件（使用框架事件系统）。
    /// </summary>
    public sealed class GameGoldChangedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(GameGoldChangedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary>变更前金币数量。</summary>
        public int PreviousGold { get; private set; }

        /// <summary>变更后金币数量。</summary>
        public int CurrentGold { get; private set; }

        /// <summary>实际变化量（current - previous）。</summary>
        public int Delta => CurrentGold - PreviousGold;

        public static GameGoldChangedEvent Create(int previousGold, int currentGold)
        {
            GameGoldChangedEvent e = ReferencePool.Acquire<GameGoldChangedEvent>();
            e.PreviousGold = previousGold;
            e.CurrentGold = currentGold;
            return e;
        }

        public override void Clear()
        {
            PreviousGold = 0;
            CurrentGold = 0;
        }
    }
}
