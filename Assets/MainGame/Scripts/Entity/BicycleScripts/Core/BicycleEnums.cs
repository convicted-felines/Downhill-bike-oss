using System;
using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 自行车类型
    /// </summary>
    public enum BicycleType
    {
        Standard,      // 普通自行车
        Suspension,    // 减震自行车
        Ragdoll,       // 布偶系统自行车
        Full          // 全功能自行车
    }

    /// <summary>
    /// 特技摇杆八方向（格斗游戏风格）
    /// </summary>
    public enum StuntJoystickDirection
    {
        None = 0,
        上,
        下,
        左,
        右,
        上左,
        上右,
        下左,
        下右
    }

    [System.Serializable]
    public struct InputRequirement
    {
        [Tooltip("摇杆方向（格斗游戏风格八方向）。使用 Horizontal+Vertical 轴判定")]
        public StuntJoystickDirection inputDirection;
    }

    [System.Serializable]
    public struct KeyRequirement
    {
        public KeyCode key;
    }

    [Serializable]
    public class StuntCombination
    {
        public string action; // 使用特技名称作为标识
        
        // 步骤列表（按顺序执行）
        public List<StuntStepCombination> steps = new List<StuntStepCombination>();
        
        // 当前完成的步骤索引
        public int currentStepIndex = 0;
        // 进入当前步骤的时间（用于 keyTimeWindow 超时重置）
        public float stepEnterTime;

        public float keyTimeWindow = 0.5f; // 组合键时间窗口
        public float triggerWindow = 0.5f;// 技能触发后有效时间
        /// <summary> 特技动画/执行持续时间（秒），供 UI 执行阶段进度条 </summary>
        public float stuntDuration = 2f;
    }

    [Serializable]
    public class StuntStepCombination
    {
        // 该步骤需要的按键（无按键要求时为 KeyCode.None；有按键时仅 A/B/X/Y）
        public KeyCode requiredKey = KeyCode.None;
        // 该步骤需要的摇杆方向（None 表示无摇杆要求）。可与按键组合：摇杆+按键时在按键按下瞬间检查摇杆方向
        public StuntJoystickDirection requiredDirection = StuntJoystickDirection.None;

        /// <summary> 本步骤最近一次满足的按键在全局输入流中的令牌 id（-1 表示无或未登记，纯摇杆步骤不用） </summary>
        public int lastMatchedInputTokenId = -1;

        // 按键/摇杆+按键 输入时间记录
        public float keyThroughTime;
        // 仅摇杆 输入时间记录
        public float axisThroughTime;
        // 摇杆上一帧是否在有效区域内（仅摇杆模式边沿触发用）
        public bool axisWasInValidRegion;
    }

    public struct ActiveStuntStruct
    {
        public int id;
        public string action; // 使用特技名称作为标识
    }


    public enum CyclistState
    {
        行走,
        骑行,
        摔落,
        起身,
    }

    /// <summary> 自行车控制模式（与骑手 <see cref="CyclistState"/> 独立，由挂载锁与骑行 flag 推导）。 </summary>
    public enum BikeControlState
    {
        空闲,
        上车锁定,
        骑行,
    }

}