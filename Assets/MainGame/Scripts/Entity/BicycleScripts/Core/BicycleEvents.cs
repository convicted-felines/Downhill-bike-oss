using System;
using GameFramework;
using GameFramework.Event;
using UnityEngine;

namespace MainGame
{


   
    #region 基础动作事件

    /// <summary>
    /// 基础动作触发事件（使用框架事件系统）
    /// 当输入符合配置时发送，由车手选择接收并执行动作。支持 BikeController 与 BicycleEntity。
    /// </summary>
    public class BasicActionTriggeredEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(BasicActionTriggeredEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源实体（自行车，如 BikeController 或 BicycleEntity） </summary>
        public Entity Source { get; set; }
        /// <summary> 动作名称 </summary>
        public string ActionName { get; set; }
        /// <summary> 特技配置（含 stuntDuration、animationName 等） </summary>
        public StuntActionData Config { get; set; }

        public static BasicActionTriggeredEvent Create(Entity source, string actionName, StuntActionData config)
        {
            var e = ReferencePool.Acquire<BasicActionTriggeredEvent>();
            e.Source = source;
            e.ActionName = actionName;
            e.Config = config;
            return e;
        }

        public override void Clear()
        {
            Source = null;
            ActionName = null;
            Config = null;
        }
    }

    #endregion

    #region 特技输入与触发事件

    /// <summary>
    /// 特技步骤输入成功事件（用于特技输入显示 UI）
    /// 当玩家在时间窗口内成功输入特技的某一步按键时触发
    /// </summary>
    public class StuntStepInputEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntStepInputEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 特技名称 </summary>
        public string StuntName { get; set; }
        /// <summary> 输入的按键 </summary>
        public KeyCode Key { get; set; }
        /// <summary> 本步骤要求的摇杆八方向（与按键二选一或并存；纯方向步骤时 Key 为 None） </summary>
        public StuntJoystickDirection JoystickDirection { get; set; }
        /// <summary> 该按键剩余有效时间（秒） </summary>
        public float RemainingTime { get; set; }
        /// <summary> 步骤索引（0 为第一步） </summary>
        public int StepIndex { get; set; }
        /// <summary> 按键总有效时间窗口 </summary>
        public float KeyTimeWindow { get; set; }
        /// <summary> 截至本步骤的输入链签名（用于 UI 按前缀合并显示行） </summary>
        public string ChainSignature { get; set; }

        public static StuntStepInputEvent Create(string stuntName, KeyCode key, StuntJoystickDirection joystickDirection, float remainingTime, int stepIndex, float keyTimeWindow, string chainSignature)
        {
            var e = ReferencePool.Acquire<StuntStepInputEvent>();
            e.StuntName = stuntName;
            e.Key = key;
            e.JoystickDirection = joystickDirection;
            e.RemainingTime = remainingTime;
            e.StepIndex = stepIndex;
            e.KeyTimeWindow = keyTimeWindow;
            e.ChainSignature = chainSignature;
            return e;
        }

        public override void Clear()
        {
            StuntName = null;
            Key = KeyCode.None;
            JoystickDirection = StuntJoystickDirection.None;
            RemainingTime = 0;
            StepIndex = 0;
            KeyTimeWindow = 0;
            ChainSignature = null;
        }
    }

    /// <summary>
    /// 特技输入链过期事件（前置按键超时，整条链消失）
    /// </summary>
    public class StuntChainExpiredEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntChainExpiredEvent).GetHashCode();
        public override int Id => EventId;

        public string StuntName { get; set; }

        public static StuntChainExpiredEvent Create(string stuntName)
        {
            var e = ReferencePool.Acquire<StuntChainExpiredEvent>();
            e.StuntName = stuntName;
            return e;
        }

        public override void Clear()
        {
            StuntName = null;
        }
    }

    #endregion

    #region 特技生命周期事件

    /// <summary>
    /// 特技触发成功事件（用于特技输入显示 UI 显示特技图标/名称）
    /// </summary>
    public class StuntTriggeredEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntTriggeredEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 本次触发成功的唯一特技 id，用于 UI 绑定与精确清理 </summary>
        public int StuntId { get; set; }
        public string StuntName { get; set; }
        /// <summary> 触发后输入保持有效时间（秒），UI 等待执行阶段进度条 </summary>
        public float TriggerWindow { get; set; }
        /// <summary> 特技配置中的执行时长（秒），UI 在开始执行后以该窗口显示倒计时 </summary>
        public float StuntDuration { get; set; }

        public static StuntTriggeredEvent Create(int stuntId, string stuntName, float triggerWindow, float stuntDuration)
        {
            var e = ReferencePool.Acquire<StuntTriggeredEvent>();
            e.StuntId = stuntId;
            e.StuntName = stuntName;
            e.TriggerWindow = triggerWindow;
            e.StuntDuration = stuntDuration;
            return e;
        }

        public override void Clear()
        {
            StuntId = -1;
            StuntName = null;
            TriggerWindow = 0f;
            StuntDuration = 0f;
        }
    }

    /// <summary>
    /// 特技执行成功事件（当特技已开始播放/确认执行时发送）
    /// </summary>
    public class StuntExecutedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntExecutedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源实体（角色实体或自行车实体） </summary>
        public Entity Source { get; set; }
        /// <summary> 与触发阶段一致的唯一特技 id </summary>
        public int StuntId { get; set; }
        /// <summary> 特技显示名称 </summary>
        public string StuntName { get; set; }
        /// <summary> 触发来源（Character 或 Bike） </summary>
        public string SourceType { get; set; }

        public static StuntExecutedEvent Create(Entity source, int stuntId, string stuntName, string sourceType)
        {
            var e = ReferencePool.Acquire<StuntExecutedEvent>();
            e.Source = source;
            e.StuntId = stuntId;
            e.StuntName = stuntName;
            e.SourceType = sourceType;
            return e;
        }

        public override void Clear()
        {
            Source = null;
            StuntId = -1;
            StuntName = null;
            SourceType = null;
        }
    }

    /// <summary>
    /// 特技执行完毕事件（特技自然播放完后触发）
    /// </summary>
    public class StuntExecutedCompletedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntExecutedCompletedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源实体（角色实体或自行车实体） </summary>
        public Entity Source { get; set; }
        /// <summary> 与触发阶段一致的唯一特技 id </summary>
        public int StuntId { get; set; }
        /// <summary> 特技显示名称 </summary>
        public string StuntName { get; set; }
        /// <summary> 触发来源（Character 或 Bike） </summary>
        public string SourceType { get; set; }
        /// <summary> 配置的特技分数（供特技释放关卡等计分） </summary>
        public int StuntScore { get; set; }
        /// <summary> 是否为完整执行结束（false 表示触地等中断后仍发出完毕事件） </summary>
        public bool IsFullCompletion { get; set; }

        public static StuntExecutedCompletedEvent Create(Entity source, int stuntId, string stuntName, string sourceType, int stuntScore = 0, bool isFullCompletion = true)
        {
            var e = ReferencePool.Acquire<StuntExecutedCompletedEvent>();
            e.Source = source;
            e.StuntId = stuntId;
            e.StuntName = stuntName;
            e.SourceType = sourceType;
            e.StuntScore = stuntScore;
            e.IsFullCompletion = isFullCompletion;
            return e;
        }

        public override void Clear()
        {
            Source = null;
            StuntId = -1;
            StuntName = null;
            SourceType = null;
            StuntScore = 0;
            IsFullCompletion = false;
        }
    }

    /// <summary>
    /// 特技因轮子触地而终止事件。当自行车在执行特技中途轮子碰撞体接触地面时发送。
    /// </summary>
    public class StuntAbortedByGroundContactEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntAbortedByGroundContactEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源实体（触地时正在执行特技的自行车） </summary>
        public Entity Source { get; set; }

        public static StuntAbortedByGroundContactEvent Create(Entity source)
        {
            var e = ReferencePool.Acquire<StuntAbortedByGroundContactEvent>();
            e.Source = source;
            return e;
        }

        public override void Clear()
        {
            Source = null;
        }
    }

    /// <summary>
    /// 特技因角色身体碰撞而终止事件。当特技执行中角色身体撞到障碍物时发送，用于触发摔落人偶。
    /// </summary>
    public class StuntAbortedByBodyCollisionEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(StuntAbortedByBodyCollisionEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源实体（自行车） </summary>
        public Entity Source { get; set; }
        /// <summary> 碰撞接触点（可用于给人偶施加冲击方向） </summary>
        public Vector3 ContactPoint { get; set; }
        /// <summary> 碰撞法线 </summary>
        public Vector3 ContactNormal { get; set; }

        public static StuntAbortedByBodyCollisionEvent Create(Entity source, Vector3 contactPoint, Vector3 contactNormal)
        {
            var e = ReferencePool.Acquire<StuntAbortedByBodyCollisionEvent>();
            e.Source = source;
            e.ContactPoint = contactPoint;
            e.ContactNormal = contactNormal;
            return e;
        }

        public override void Clear()
        {
            Source = null;
            ContactPoint = Vector3.zero;
            ContactNormal = Vector3.zero;
        }
    }

    #endregion

    #region 角色状态与重生事件

    /// <summary>
    /// 角色生命值变动事件。用于UI或系统监听角色生命值更新。
    /// </summary>
    public class CyclistHealthChangedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(CyclistHealthChangedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 事件源角色实体 </summary>
        public CyclistEntity Source { get; set; }
        /// <summary> 变更前生命值 </summary>
        public int PreviousHealth { get; set; }
        /// <summary> 变更后生命值 </summary>
        public int CurrentHealth { get; set; }
        /// <summary> 角色生命上限 </summary>
        public int MaxHealth { get; set; }
        /// <summary> 实际生效的变更值（负数表示扣除；因上下限被截断时可能为 0） </summary>
        public int Delta { get; set; }
        /// <summary> 调用 <see cref="CyclistEntity.ModifyHealth"/> 时传入的原始变更量 </summary>
        public int RequestedDelta { get; set; }
        /// <summary> 是否已到零 </summary>
        public bool IsDead { get; set; }

        public static CyclistHealthChangedEvent Create(CyclistEntity source, int previousHealth, int currentHealth, int maxHealth, int actualDelta, int requestedDelta)
        {
            var e = ReferencePool.Acquire<CyclistHealthChangedEvent>();
            e.Source = source;
            e.PreviousHealth = previousHealth;
            e.CurrentHealth = currentHealth;
            e.MaxHealth = maxHealth;
            e.Delta = actualDelta;
            e.RequestedDelta = requestedDelta;
            e.IsDead = currentHealth <= 0;
            return e;
        }

        public override void Clear()
        {
            Source = null;
            PreviousHealth = 0;
            CurrentHealth = 0;
            MaxHealth = 0;
            Delta = 0;
            RequestedDelta = 0;
            IsDead = false;
        }
    }

    #endregion

    #region 人偶与恢复事件

    /// <summary>
    /// 摔落人偶站起就绪事件。人偶物理模拟一段时间后发送，携带髋部世界位姿供角色判定恢复位置。
    /// </summary>
    public class RagdollStandUpReadyEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(RagdollStandUpReadyEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary> 人偶实体 </summary>
        public Entity RagdollEntity { get; set; }
        /// <summary> 要恢复的骑手实体 </summary>
        public CyclistEntity CyclistToRestore { get; set; }
        /// <summary> 自行车（用于摄像机切回） </summary>
        public Entity BikeEntity { get; set; }
        /// <summary> 站起判定时布偶髋部（或根）的世界坐标。 </summary>
        public Vector3 HipsWorldPosition { get; set; }
        /// <summary> 是否提供了有效的髋部采样点。 </summary>
        public bool HasHipsWorldPosition { get; set; }

        public static RagdollStandUpReadyEvent Create(Entity ragdollEntity, CyclistEntity cyclist, Entity bike,
            Vector3 hipsWorldPosition, bool hasHipsWorldPosition)
        {
            var e = ReferencePool.Acquire<RagdollStandUpReadyEvent>();
            e.RagdollEntity = ragdollEntity;
            e.CyclistToRestore = cyclist;
            e.BikeEntity = bike;
            e.HipsWorldPosition = hipsWorldPosition;
            e.HasHipsWorldPosition = hasHipsWorldPosition;
            return e;
        }

        public override void Clear()
        {
            RagdollEntity = null;
            CyclistToRestore = null;
            BikeEntity = null;
            HipsWorldPosition = Vector3.zero;
            HasHipsWorldPosition = false;
        }
    }

    /// <summary>
    /// 角色生成摔落布偶时派发，供关卡统计等系统累计摔落次数（与特技中断等区分）。
    /// </summary>
    public class CyclistRagdollFallEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(CyclistRagdollFallEvent).GetHashCode();
        public override int Id => EventId;

        public CyclistEntity Source { get; set; }

        public static CyclistRagdollFallEvent Create(CyclistEntity source)
        {
            var e = ReferencePool.Acquire<CyclistRagdollFallEvent>();
            e.Source = source;
            return e;
        }

        public override void Clear()
        {
            Source = null;
        }
    }

    #endregion

    #region 关卡自行车与车手实体生成

    /// <summary>
    /// 关卡内自行车实体（<see cref="BikeController"/>）显示完成时派发，供统计、AI 等按车实例订阅。
    /// </summary>
    public class BicycleEntityCreatedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(BicycleEntityCreatedEvent).GetHashCode();
        public override int Id => EventId;

        /// <summary>实体 Id（与 <see cref="Entity.Id"/> 一致）。</summary>
        public int EntityId { get; private set; }

        /// <summary>配置表车辆类型 Id（DRBike.Id）。</summary>
        public int BikeTypeId { get; private set; }

        public static BicycleEntityCreatedEvent Create(BikeController bike)
        {
            var e = ReferencePool.Acquire<BicycleEntityCreatedEvent>();
            if (bike != null)
            {
                e.EntityId = bike.Id;
                e.BikeTypeId = bike.TypeId;
            }
            else
            {
                e.EntityId = 0;
                e.BikeTypeId = 0;
            }

            return e;
        }

        public override void Clear()
        {
            EntityId = 0;
            BikeTypeId = 0;
        }
    }

    /// <summary>
    /// 角色成功骑上自行车并完成挂接时派发。
    /// </summary>
    public class CyclistMountedBikeEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(CyclistMountedBikeEvent).GetHashCode();
        public override int Id => EventId;

        public CyclistEntity Cyclist { get; private set; }

        public BikeController Bike { get; private set; }

        public static CyclistMountedBikeEvent Create(CyclistEntity cyclist, BikeController bike)
        {
            var e = ReferencePool.Acquire<CyclistMountedBikeEvent>();
            e.Cyclist = cyclist;
            e.Bike = bike;
            return e;
        }

        public override void Clear()
        {
            Cyclist = null;
            Bike = null;
        }
    }

    /// <summary>
    /// 关卡内车手实体（<see cref="CyclistEntity"/>）显示完成时派发，供统计等按角色实例订阅。
    /// </summary>
    public class CyclistEntityCreatedEvent : GameEventArgs
    {
        public static readonly int EventId = typeof(CyclistEntityCreatedEvent).GetHashCode();
        public override int Id => EventId;

        public int EntityId { get; private set; }

        /// <summary>配置表车手类型 Id（DRCyclist.Id）。</summary>
        public int CyclistTypeId { get; private set; }

        public static CyclistEntityCreatedEvent Create(CyclistEntity cyclist)
        {
            var e = ReferencePool.Acquire<CyclistEntityCreatedEvent>();
            if (cyclist != null)
            {
                e.EntityId = cyclist.Id;
                e.CyclistTypeId = cyclist.TypeId;
            }
            else
            {
                e.EntityId = 0;
                e.CyclistTypeId = 0;
            }

            return e;
        }

        public override void Clear()
        {
            EntityId = 0;
            CyclistTypeId = 0;
        }
    }

    #endregion

}