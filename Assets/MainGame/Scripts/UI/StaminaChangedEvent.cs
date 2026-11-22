using GameFramework;
using GameFramework.Event;

namespace MainGame
{
    /// <summary>
    /// 体力数量变化事件（使用框架事件系统）。
    /// </summary>
    public sealed class StaminaChangedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StaminaChangedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary>变更前体力。</summary>
        public int PreviousStamina { get; private set; }

        /// <summary>变更后体力。</summary>
        public int CurrentStamina { get; private set; }

        /// <summary>体力上限。</summary>
        public int MaxStamina { get; private set; }

        /// <summary>实际变化量（current - previous）。</summary>
        public int Delta => CurrentStamina - PreviousStamina;

        public static StaminaChangedEvent Create(int previousStamina, int currentStamina, int maxStamina)
        {
            StaminaChangedEvent e = ReferencePool.Acquire<StaminaChangedEvent>();
            e.PreviousStamina = previousStamina;
            e.CurrentStamina = currentStamina;
            e.MaxStamina = maxStamina;
            return e;
        }

        public override void Clear()
        {
            PreviousStamina = 0;
            CurrentStamina = 0;
            MaxStamina = 0;
        }
    }
}
