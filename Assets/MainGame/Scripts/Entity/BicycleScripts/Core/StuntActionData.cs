using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MainGame
{
    [CreateAssetMenu(menuName = "Bike/Stunt Action Data")]
    public class StuntActionData : ScriptableObject
    {
        [Header("基本信息")]
        public string stuntDisplayName = "New Stunt";

        [Header("触发条件（按步骤顺序）")]
        [Tooltip("特技触发步骤列表，步骤按顺序执行。每步可为：仅按键、仅摇杆、或摇杆+按键（摇杆+按键时在按键按下瞬间检查摇杆方向）。不能为两个按键或两个摇杆。")]
        public List<StuntStep> stuntSteps = new List<StuntStep>();

        [Header("时间参数")]
        [Tooltip("从满足触发条件开始，允许执行特技的时间窗口（秒）")]
        public float triggerWindow = 0.5f;
        [Tooltip("按键输入窗口（秒）")]
        public float keyTimeWindow = 0.5f;

        [Tooltip("特技动画总时长（秒）")]
        public float stuntDuration = 2f;

        [Header("动画")]
        [Tooltip("角色骑行特技：Animator 触发器参数名（必填）。自行车 Legacy 特技：BikeControllerPrefabData.bikeStuntAnimation 上片段名（可选，无同名片段则仅播角色动画）。物理动画模式下角色仍使用本字段，车身改由根节点 DOTween 旋转。")]
        public string animationName = "Stunt_Anim";
        [Tooltip("自行车 Legacy 车身动画播放速度。正数正向播放，负数倒播（如前后空翻共用同一片段时用正负区分方向）；绝对值为倍率，0 视为 1。")]
        public float animationSpeed = 1f;

        [Tooltip("勾选后自行车不走 Legacy 车身动画，改为在特技时长内对实体根刚体施加下方欧拉角增量（世界坐标轴）。")]
        public bool isPhysicalAnimation = false;

        [Tooltip("物理动画：特技期间对自行车实体根节点施加的欧拉角增量（度，世界坐标轴）。例如 180° 转身填 (0, 180, 0)。")]
        public Vector3 physicalRotationDelta = Vector3.zero;

        [Header("音频")]
        [Tooltip("特技触发时播放的音效 ID（对应 Sound 表；小于 1000 视为不播放）")]
        public int stuntSoundId = 0;

        [Header("奖励与分数")]
        [Tooltip("特技完整执行结束后，为自行车增加的冲刺蓄力值（触地/摔落中断不发放）")]
        public float sprintChargeReward = 0f;

        [Tooltip("特技分数，供特技释放关卡等分数计算使用")]
        public int stuntScore = 0;

        [Header("基础动作配置")]
        [Tooltip("是否为基础动作（单步触发，用于即时反馈，如单键/摇杆+单键）")]
        public bool isBasicAction = false;

        public StuntActionDTO ToDTO()
        {
            var dto = new StuntActionDTO
            {
                displayName = stuntDisplayName,
                stuntType = stuntDisplayName, // 使用显示名称作为特技类型标识
                triggerWindow = triggerWindow,
                keyTimeWindow = keyTimeWindow,
                stuntDuration = stuntDuration,
                animationName = animationName,
                animationSpeed = animationSpeed,
                isPhysicalAnimation = isPhysicalAnimation,
                physicalRotationDelta = physicalRotationDelta,
                stuntSoundId = stuntSoundId,
                sprintChargeReward = sprintChargeReward,
                stuntScore = stuntScore,
                isBasicAction = isBasicAction
            };

            // 转换步骤
            foreach (var step in stuntSteps)
            {
                var stepDto = new StuntStepDTO();
                if (step.requiredKey != KeyCode.None)
                    stepDto.requiredKeys.Add(new KeyRequirementDTO { keyName = step.requiredKey.ToString() });
                if (step.requiredInput.inputDirection != StuntJoystickDirection.None)
                {
                    stepDto.requiredInputs.Add(new InputRequirementDTO
                    {
                        inputDirection = step.requiredInput.inputDirection.ToString()
                    });
                }
                dto.stuntSteps.Add(stepDto);
            }

            return dto;
        }

        public string GetReleaseInputDisplayText()
        {
            if (stuntSteps == null || stuntSteps.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < stuntSteps.Count; i++)
            {
                string stepText = StuntStepToDisplayText(stuntSteps[i]);
                if (string.IsNullOrEmpty(stepText))
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(" / ");
                }

                sb.Append(stepText);
            }

            return sb.ToString();
        }

        private static string StuntStepToDisplayText(StuntStep step)
        {
            bool hasKey = step.requiredKey != KeyCode.None;
            bool hasDirection = step.requiredInput.inputDirection != StuntJoystickDirection.None;

            if (hasDirection && hasKey)
            {
                return $"{JoystickDirectionToArrow(step.requiredInput.inputDirection)} + {KeyCodeToDisplayText(step.requiredKey)}";
            }

            if (hasDirection)
            {
                return JoystickDirectionToArrow(step.requiredInput.inputDirection);
            }

            return hasKey ? KeyCodeToDisplayText(step.requiredKey) : string.Empty;
        }

        private static string JoystickDirectionToArrow(StuntJoystickDirection direction)
        {
            switch (direction)
            {
                case StuntJoystickDirection.上:
                    return "↑";
                case StuntJoystickDirection.下:
                    return "↓";
                case StuntJoystickDirection.左:
                    return "←";
                case StuntJoystickDirection.右:
                    return "→";
                case StuntJoystickDirection.上左:
                    return "↖";
                case StuntJoystickDirection.上右:
                    return "↗";
                case StuntJoystickDirection.下左:
                    return "↙";
                case StuntJoystickDirection.下右:
                    return "↘";
                default:
                    return string.Empty;
            }
        }

        private static string KeyCodeToDisplayText(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.A:
                case KeyCode.JoystickButton0:
                    return "A";
                case KeyCode.B:
                case KeyCode.JoystickButton1:
                    return "B";
                case KeyCode.X:
                case KeyCode.JoystickButton2:
                    return "X";
                case KeyCode.Y:
                case KeyCode.JoystickButton3:
                    return "Y";
                default:
                    return key.ToString();
            }
        }

#if UNITY_EDITOR
        public static StuntActionData FromDTO(StuntActionDTO dto)
        {
            StuntActionData action = ScriptableObject.CreateInstance<StuntActionData>();

            action.stuntDisplayName = dto.displayName;

            action.triggerWindow = dto.triggerWindow;
            action.keyTimeWindow = dto.keyTimeWindow;
            action.stuntDuration = dto.stuntDuration;
            action.animationName = dto.animationName;
            action.animationSpeed = dto.animationSpeed;
            action.isPhysicalAnimation = dto.isPhysicalAnimation;
            action.physicalRotationDelta = dto.physicalRotationDelta;
            action.stuntSoundId = dto.stuntSoundId;
            action.sprintChargeReward = dto.sprintChargeReward;
            action.stuntScore = dto.stuntScore;

            // 处理基础动作配置
            action.isBasicAction = dto.isBasicAction;

            // 步骤
            action.stuntSteps.Clear();
            foreach (var stepDto in dto.stuntSteps)
            {
                var step = new StuntStep();
                if (stepDto.requiredKeys != null && stepDto.requiredKeys.Count > 0)
                {
                    if (System.Enum.TryParse(stepDto.requiredKeys[0].keyName, out KeyCode key))
                        step.requiredKey = key;
                    else
                        Debug.LogWarning($"无法解析按键: {stepDto.requiredKeys[0].keyName}");
                }
                if (stepDto.requiredInputs != null && stepDto.requiredInputs.Count > 0)
                {
                    var dtoInput = stepDto.requiredInputs[0];
                    if (!string.IsNullOrEmpty(dtoInput.inputDirection) &&
                        System.Enum.TryParse(dtoInput.inputDirection, out StuntJoystickDirection dir))
                    {
                        step.requiredInput = new InputRequirement { inputDirection = dir };
                    }
                }
                action.stuntSteps.Add(step);
            }

            return action;
        }
#endif
    }


    [System.Serializable]
    public class StuntStep
    {
        [Tooltip("该步骤需要的按键（A/B/X/Y 四选一；未勾选使用按键时为无按键）")]
        public KeyCode requiredKey = KeyCode.None;
        [Tooltip("该步骤需要的摇杆方向（八方向，格斗游戏风格）。可与按键组合：摇杆+按键时在按键按下瞬间检查摇杆方向")]
        public InputRequirement requiredInput = new InputRequirement();
    }

    [System.Serializable]
    public class StuntActionDTO
    {
        public string displayName;
        public string stuntType; // 枚举转字符串

        public List<StuntStepDTO> stuntSteps = new List<StuntStepDTO>();

        public float triggerWindow;
        public float keyTimeWindow;
        public float stuntDuration;
        public string animationName;
        public float animationSpeed;
        public bool isPhysicalAnimation;
        public Vector3 physicalRotationDelta;
        public int stuntSoundId;
        public float sprintChargeReward;
        public int stuntScore;

        public bool isBasicAction;
    }

    [System.Serializable]
    public class StuntStepDTO
    {
        public List<KeyRequirementDTO> requiredKeys = new List<KeyRequirementDTO>();
        public List<InputRequirementDTO> requiredInputs = new List<InputRequirementDTO>();
    }

    [System.Serializable]
    public class KeyRequirementDTO
    {
        public string keyName; // KeyCode 转字符串
    }

    [System.Serializable]
    public class InputRequirementDTO
    {
        public string inputDirection;
    }
    [System.Serializable]
    public class StuntDatabaseDTO
    {
        public List<StuntActionDTO> stuntActions = new List<StuntActionDTO>();
    }

    
}