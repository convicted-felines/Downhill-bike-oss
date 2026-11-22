using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 特技输入链中单个按键的显示信息
    /// </summary>
    public struct StuntDisplayKeyEntry
    {
        public KeyCode Key;
        public float RemainingTime;
    }

    public class InputManager_Stunt : InputManager_Racing
    {
        private static int m_stuntId = 0;
        private const string StuntTestLogTag = "[StuntTest]";

        private float m_availableStuntAxisValue = 0.6f;
        private Dictionary<ActiveStuntStruct, float> m_activateStuntActions = new Dictionary<ActiveStuntStruct, float>();//已识别且仍在有效期内的特技输入

        private List<StuntCombination> m_normalStuntConfigs = new List<StuntCombination>();
        /// <summary> 每个特技组合的显示按键链（用于 UI 显示与前置按键超时重置） </summary>
        private Dictionary<StuntCombination, List<StuntDisplayKeyEntry>> m_displayKeyChains = new Dictionary<StuntCombination, List<StuntDisplayKeyEntry>>();
        /// <summary> 每次有效特技按键按下生成唯一 id；组合特技完成时「拿走」这些棋子，其它仍引用被拿走 id 的路线才重置。 </summary>
        private int m_stuntKeyInputTokenSeq;
        private readonly Dictionary<KeyCode, int> m_keyTokenIdThisFrame = new Dictionary<KeyCode, int>();
        private readonly Dictionary<StuntCombination, List<int>> m_comboKeyTokenChain = new Dictionary<StuntCombination, List<int>>();
        private List<StuntActionData> m_basicActionConfigs = new List<StuntActionData>();
        private HashSet<string> m_loadedStuntNames = new(); // 已加载的特技名称（用于跟踪当前已加载的特技）
        private Dictionary<StuntActionData, bool> m_basicActionWasAllAxesInValidRegion = new Dictionary<StuntActionData, bool>(); // 基础动作摇杆上一帧是否全部在有效区

        private readonly List<StuntActionData> m_stuntActionConfigs = new List<StuntActionData>();
        private bool m_wasAirborneLastFrame;

        /// <summary>特技有效按键反馈音阶（do→si；超过 7 键后固定 si）。</summary>
        private static readonly SoundEnum[] s_StuntKeyFeedbackNotes =
        {
            SoundEnum.木琴do,
            SoundEnum.木琴re,
            SoundEnum.木琴mi,
            SoundEnum.木琴fa,
            SoundEnum.木琴so,
            SoundEnum.木琴la,
            SoundEnum.木琴si,
        };

        /// <summary>本帧待播反馈：key=输入分组（按键 token / 纯摇杆方向），value=(步骤索引, 链总长度)。</summary>
        private readonly Dictionary<int, Vector2Int> m_stuntKeyFeedbackCandidates = new Dictionary<int, Vector2Int>(8);

        public InputManager_Stunt(ControlComponent cont) : base(cont)
        {
            m_availableStuntAxisValue = cont.m_availableStuntAxisValue;
        }

        private static void StuntTestLog(string message)
        {
            Log.Info($"{StuntTestLogTag} {message}");
        }

        #region 特技判定
        public override void UpdataInput(ref InputData inputData)
        {
            base.UpdataInput(ref inputData);

            // if (controlComponent.enableKeyboardMouse)
            // {
            //     if (Input.GetButtonDown("A"))
            //     {
            //         inputData.SetKeyInput(KeyCode.A, KEYACTION.down, InputSourceType.Keyboard_Mouse);
            //     }
            //     if (Input.GetButtonDown("B"))
            //     {
            //         inputData.SetKeyInput(KeyCode.B, KEYACTION.down, InputSourceType.Keyboard_Mouse);
            //     }
            //     if (Input.GetButtonDown("X"))
            //     {
            //         inputData.SetKeyInput(KeyCode.X, KEYACTION.down, InputSourceType.Keyboard_Mouse);
            //     }
            //     if (Input.GetButtonDown("Y"))
            //     {
            //         inputData.SetKeyInput(KeyCode.Y, KEYACTION.down, InputSourceType.Keyboard_Mouse);
            //     }

            // }


            //-------------------------手柄

            // if (controlComponent.enableJoystick)
            // {
            //     if (Input.GetButtonDown("A_J"))
            //     {
            //         inputData.SetKeyInput(KeyCode.A, KEYACTION.down, InputSourceType.Joystick);
            //     }
            //     if (Input.GetButtonDown("B_J"))
            //     {
            //         inputData.SetKeyInput(KeyCode.B, KEYACTION.down, InputSourceType.Joystick);
            //     }
            //     if (Input.GetButtonDown("X_J"))
            //     {
            //         inputData.SetKeyInput(KeyCode.X, KEYACTION.down, InputSourceType.Joystick);
            //     }
            //     if (Input.GetButtonDown("Y_J"))
            //     {
            //         inputData.SetKeyInput(KeyCode.Y, KEYACTION.down, InputSourceType.Joystick);
            //     }
            // }



            // 空中限定：仅骑行且在空中时进行特技与基础动作检测（未骑行时自行车倒地接地会抖动，不参与判定）
            bool trackAirborneForStunt = IsStuntAirborneTrackingActive();
            bool isAirborneForStunt = trackAirborneForStunt && controlComponent.IsAirborne;

            if (isAirborneForStunt && !m_wasAirborneLastFrame)
            {
                StuntTestLog("进入空中，开始特技输入检测。");
            }
            else if (!isAirborneForStunt && m_wasAirborneLastFrame)
            {
                StuntTestLog("离开空中，暂停特技输入检测。");
                ClearStaleBuffersOnLanding(ref inputData);
            }
            m_wasAirborneLastFrame = isAirborneForStunt;

            if (isAirborneForStunt)
            {
                UpdateKeyPressHistory(ref inputData);      // 1. 仅更新按键/轴输入的时间记录
                UpdateDisplayChains();                     // 2. 更新显示链并处理前置按键超时（带动整链消失）
                UpdateStuntCombinationState();             // 3. 根据输入历史更新特技组合状态（步骤重置）
                UpdateActiveStuntDurations(ref inputData); // 4. 管理已激活特技的持续时间
                CheckStuntCombinations(ref inputData);     // 5. 判定组合特技是否完成
                CheckBasicActions(ref inputData);          // 6. 判定基础动作
            }
            else
            {
                // 着地后输入链 UI 仍保留，但显示倒计时必须在地面继续走，否则永不过期、StuntChainExpiredEvent 不会发出
                UpdateDisplayChains();
            }
        }

        public override void OnDisable() { }


        public override void OnEnable() { }

        /// <summary> 主控自行车处于骑行中时才跟踪空中/落地，避免未骑行时车体接地抖动误触发特技逻辑。 </summary>
        private bool IsStuntAirborneTrackingActive()
        {
            return controlComponent.MainBikeEntity is BikeController bike && bike.IsRiding;
        }

        /// <summary>
        /// 落地瞬间清空：有效特技窗口、组合输入进度、待执行基础动作标记。
        /// 避免短时离地期间积累的特技与按键链在再次离地时被立刻释放。
        /// 并通知特技输入显示窗：未完成输入 / 已触发但未开始执行的条立即隐藏
        /// （正在执行的条仍由触地中止逻辑切入停留消失；若车体随后再发同一事件则幂等）。
        /// </summary>
        private void ClearStaleBuffersOnLanding(ref InputData inputData)
        {
            m_activateStuntActions.Clear();
            inputData.ClearAllStuntActions();
            inputData.ClearBasicActionsTriggered();

            if (m_normalStuntConfigs != null)
            {
                foreach (var combination in m_normalStuntConfigs)
                {
                    if (combination != null)
                        ClearCombinationProgress(combination, true);
                }
            }

            if (m_basicActionConfigs != null)
            {
                foreach (var config in m_basicActionConfigs)
                {
                    if (config != null && m_basicActionWasAllAxesInValidRegion != null)
                        m_basicActionWasAllAxesInValidRegion[config] = false;
                }
            }

            // 多条空中特技排队时，若当前特技已播完、下一条尚未 Begin，落地不会走 TryAbortBikeStuntByGroundContact，
            // 仅清输入缓冲会导致 UI 上「已触发未执行」条一直挂到 TriggerWindow 倒完。此处补发同一落地中止事件供显示窗清除。
            if (GameEntry.Event != null)
            {
                var bike = controlComponent.MainBikeEntity as BikeController;
                GameEntry.Event.Fire(this, StuntAbortedByGroundContactEvent.Create(bike));
            }

            StuntTestLog("落地：已清空有效特技与特技输入链缓冲。");
        }

        /// <summary>
        /// 仅更新按键/轴输入的时间记录，不包含任何特技判定逻辑
        /// </summary>
        private void UpdateKeyPressHistory(ref InputData inputData)
        {
            m_keyTokenIdThisFrame.Clear();

            foreach (var combination in m_normalStuntConfigs)
            {
                if (combination.currentStepIndex >= combination.steps.Count)
                    continue;

                var currentStep = combination.steps[combination.currentStepIndex];
                bool hasKey = currentStep.requiredKey != KeyCode.None;
                bool hasAxis = currentStep.requiredDirection != StuntJoystickDirection.None;

                // 仅按键：记录按键按下
                if (hasKey && !hasAxis)
                {
                    if (controlComponent.GetKeyDown(currentStep.requiredKey))
                    {
                        currentStep.keyThroughTime = combination.keyTimeWindow;
                        currentStep.lastMatchedInputTokenId = AcquireInputTokenIdForKey(currentStep.requiredKey);
                        // StuntTestLog($"记录按键步骤: 特技[{combination.action}] 步骤[{combination.currentStepIndex + 1}/{combination.steps.Count}] 按键[{currentStep.requiredKey}] 窗口[{combination.keyTimeWindow:F2}s]");
                    }
                }
                // 仅摇杆：不在此记录，在 CheckStuntCombinations 中直接检查当前摇杆方向
                // 摇杆+按键：按键按下时检查摇杆方向
                else if (hasKey && hasAxis)
                {
                    if (controlComponent.GetKeyDown(currentStep.requiredKey))
                    {
                        float h = controlComponent.GetInputAxis("Horizontal");
                        float v = controlComponent.GetInputAxis("Vertical");
                        var currentDir = GetCurrentJoystickDirection(h, v);
                        if (IsJoystickDirectionMatch(currentDir, currentStep.requiredDirection))
                        {
                            currentStep.keyThroughTime = combination.keyTimeWindow;
                            currentStep.lastMatchedInputTokenId = AcquireInputTokenIdForKey(currentStep.requiredKey);
                            // StuntTestLog($"记录组合步骤: 特技[{combination.action}] 步骤[{combination.currentStepIndex + 1}/{combination.steps.Count}] 按键[{currentStep.requiredKey}] 方向[{currentStep.requiredDirection}]");
                        }
                        else
                        {
                            // StuntTestLog($"步骤输入方向不匹配: 特技[{combination.action}] 期望[{currentStep.requiredDirection}] 当前[{currentDir}]");
                        }
                    }
                }

                // 每帧递减按键输入存续时间（仅摇杆步骤无时间记录，直接检查当前值）
                if (currentStep.keyThroughTime > 0)
                {
                    currentStep.keyThroughTime -= Time.deltaTime;
                    if (currentStep.keyThroughTime < 0) currentStep.keyThroughTime = 0;
                }
            }
        }

        /// <summary>根据 Horizontal、Vertical 轴值获取当前摇杆八方向</summary>
        private StuntJoystickDirection GetCurrentJoystickDirection(float horizontal, float vertical)
        {
            float mag = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
            if (mag < m_availableStuntAxisValue) return StuntJoystickDirection.None;

            float angle = Mathf.Atan2(horizontal, vertical) * Mathf.Rad2Deg;
            if (angle < 0) angle += 360f;

            if (angle >= 337.5f || angle < 22.5f) return StuntJoystickDirection.上;
            if (angle >= 22.5f && angle < 67.5f) return StuntJoystickDirection.上右;
            if (angle >= 67.5f && angle < 112.5f) return StuntJoystickDirection.右;
            if (angle >= 112.5f && angle < 157.5f) return StuntJoystickDirection.下右;
            if (angle >= 157.5f && angle < 202.5f) return StuntJoystickDirection.下;
            if (angle >= 202.5f && angle < 247.5f) return StuntJoystickDirection.下左;
            if (angle >= 247.5f && angle < 292.5f) return StuntJoystickDirection.左;
            if (angle >= 292.5f && angle < 337.5f) return StuntJoystickDirection.上左;
            return StuntJoystickDirection.None;
        }

        /// <summary>当前摇杆方向是否匹配所需方向</summary>
        private static bool IsJoystickDirectionMatch(StuntJoystickDirection current, StuntJoystickDirection required)
        {
            return required != StuntJoystickDirection.None && current == required;
        }

        /// <summary>
        /// 更新显示链：递减各按键剩余时间，当前置按键超时时清除整链并重置组合
        /// </summary>
        private void UpdateDisplayChains()
        {
            foreach (var kv in m_displayKeyChains.ToList())
            {
                var combination = kv.Key;
                var chain = kv.Value;
                if (chain == null || chain.Count == 0) continue;

                for (int i = 0; i < chain.Count; i++)
                {
                    var entry = chain[i];
                    entry.RemainingTime -= Time.deltaTime;
                    if (entry.RemainingTime < 0) entry.RemainingTime = 0;
                    chain[i] = entry;
                }

                if (chain[0].RemainingTime <= 0)
                {
                    StuntTestLog($"输入链超时重置: 特技[{combination.action}]");
                    ClearCombinationProgress(combination, true);
                }
            }
        }

        /// <summary>
        /// 根据输入历史更新特技组合状态（当步骤输入全部过期时重置到第一步）
        /// </summary>
        private void UpdateStuntCombinationState()
        {
            foreach (var combination in m_normalStuntConfigs)
            {
                if (combination.currentStepIndex >= combination.steps.Count || combination.currentStepIndex == 0)
                    continue;

                var currentStep = combination.steps[combination.currentStepIndex];
                bool hasKey = currentStep.requiredKey != KeyCode.None;
                // 仅摇杆步骤不参与重置（每帧直接检查轴值）
                if (!hasKey) continue;

                // 按键/摇杆+按键步骤：有 keyThroughTime 则不重置；否则若超时则重置
                if (currentStep.keyThroughTime > 0) continue;
                if (Time.time - combination.stepEnterTime > combination.keyTimeWindow)
                {
                    StuntTestLog($"步骤等待超时重置: 特技[{combination.action}] 重置到第1步");
                    ClearCombinationProgress(combination, true);
                }
            }
        }

        /// <summary>
        /// 管理已激活特技的持续时间，过期则移除
        /// </summary>
        private void UpdateActiveStuntDurations(ref InputData inputData)
        {
            foreach (var stunt in m_activateStuntActions.Keys.ToList())
            {
                m_activateStuntActions[stunt] -= Time.deltaTime;
                if (m_activateStuntActions[stunt] <= 0)
                {
                    m_activateStuntActions.Remove(stunt);
                    inputData.RemoveStuntAction(stunt.id);
                    StuntTestLog($"特技持续结束: id[{stunt.id}] 动作[{stunt.action}]");
                }
            }
        }

        /// <summary>
        /// 将指定名称的特技输入标记为已使用，并从待执行列表中移除。
        /// </summary>
        public void ConsumeStuntByName(string stuntName, ref InputData inputData)
        {
            if (string.IsNullOrEmpty(stuntName) || m_activateStuntActions == null)
                return;
            foreach (var key in m_activateStuntActions.Keys.ToList())
            {
                if (key.action == stuntName && m_activateStuntActions[key] > 0f)
                {
                    m_activateStuntActions.Remove(key);
                    inputData.RemoveStuntAction(key.id);
                    StuntTestLog($"特技开始执行时消费: id[{key.id}] 动作[{stuntName}]");
                    return;
                }
            }
        }

        /// <summary>
        /// 尝试取出一个仍在有效期内的特技输入，并立即标记为已使用。
        /// </summary>
        public (int stuntId, string stuntName, bool success) TryConsumeValidStunt(ref InputData inputData)
        {
            if (m_activateStuntActions == null || m_activateStuntActions.Count == 0)
                return (-1, null, false);
            foreach (var key in m_activateStuntActions.Keys.ToList())
            {
                if (m_activateStuntActions[key] > 0f)
                {
                    int stuntId = key.id;
                    string action = key.action;
                    m_activateStuntActions.Remove(key);
                    inputData.RemoveStuntAction(stuntId);
                    StuntTestLog($"特技被消费执行: id[{stuntId}] 动作[{action}]");
                    return (stuntId, action, true);
                }
            }
            return (-1, null, false);
        }

        /// <summary>
        /// 检测基础动作（单步匹配，按键/摇杆按下即触发）
        /// </summary>
        private void CheckBasicActions(ref InputData inputData)
        {
            if (m_basicActionConfigs == null || m_basicActionConfigs.Count == 0)
                return;

            foreach (var config in m_basicActionConfigs)
            {
                if (config == null || config.stuntSteps == null || config.stuntSteps.Count == 0)
                    continue;

                var step = config.stuntSteps[0];
                bool hasKey = step.requiredKey != KeyCode.None;
                bool hasAxis = step.requiredInput.inputDirection != StuntJoystickDirection.None;
                bool inputOk = false;

                // 仅按键
                if (hasKey && !hasAxis)
                {
                    inputOk = controlComponent.GetKeyDown(step.requiredKey);
                }
                // 仅摇杆：边沿触发
                else if (!hasKey && hasAxis)
                {
                    float h = controlComponent.GetInputAxis("Horizontal");
                    float v = controlComponent.GetInputAxis("Vertical");
                    var currentDir = GetCurrentJoystickDirection(h, v);
                    if (!IsJoystickDirectionMatch(currentDir, step.requiredInput.inputDirection))
                    {
                        m_basicActionWasAllAxesInValidRegion[config] = false;
                        continue;
                    }
                    bool wasInValid = m_basicActionWasAllAxesInValidRegion.TryGetValue(config, out var w) && w;
                    m_basicActionWasAllAxesInValidRegion[config] = true;
                    if (wasInValid) continue;
                    inputOk = true;
                }
                // 摇杆+按键：按键按下时检查摇杆方向
                else if (hasKey && hasAxis)
                {
                    if (controlComponent.GetKeyDown(step.requiredKey))
                    {
                        float h = controlComponent.GetInputAxis("Horizontal");
                        float v = controlComponent.GetInputAxis("Vertical");
                        var currentDir = GetCurrentJoystickDirection(h, v);
                        inputOk = IsJoystickDirectionMatch(currentDir, step.requiredInput.inputDirection);
                    }
                }

                if (!inputOk) continue;

                inputData.AddBasicActionTriggered(config.stuntDisplayName);
                StuntTestLog($"基础动作触发: 动作[{config.stuntDisplayName}] 输入源[{(hasKey ? step.requiredKey.ToString() : step.requiredInput.inputDirection.ToString())}]");
                return;
            }
        }

        private void CheckStuntCombinations(ref InputData inputData)
        {
            m_stuntKeyFeedbackCandidates.Clear();

            foreach (StuntCombination combination in m_normalStuntConfigs)
            {
                if (combination.currentStepIndex >= combination.steps.Count)
                    continue;

                var currentStep = combination.steps[combination.currentStepIndex];
                bool hasKey = currentStep.requiredKey != KeyCode.None;
                bool hasAxis = currentStep.requiredDirection != StuntJoystickDirection.None;
                bool stepCompleted;
                if (hasKey)
                    stepCompleted = currentStep.keyThroughTime > 0;
                else if (hasAxis)
                {
                    float h = controlComponent.GetInputAxis("Horizontal");
                    float v = controlComponent.GetInputAxis("Vertical");
                    var currentDir = GetCurrentJoystickDirection(h, v);
                    stepCompleted = IsJoystickDirectionMatch(currentDir, currentStep.requiredDirection);
                }
                else
                    stepCompleted = false;

                if (stepCompleted)
                {
                    KeyCode displayKey = currentStep.requiredKey;
                    StuntJoystickDirection displayDir = currentStep.requiredDirection;
                    int completedStepIndex = combination.currentStepIndex;
                    int matchedTokenId = -1;
                    if (currentStep.requiredKey != KeyCode.None && currentStep.lastMatchedInputTokenId >= 0)
                    {
                        matchedTokenId = currentStep.lastMatchedInputTokenId;
                        if (!m_comboKeyTokenChain.TryGetValue(combination, out List<int> tokenChain))
                        {
                            tokenChain = new List<int>(4);
                            m_comboKeyTokenChain[combination] = tokenChain;
                        }

                        tokenChain.Add(matchedTokenId);
                        currentStep.lastMatchedInputTokenId = -1;
                    }

                    StuntTestLog($"步骤完成: 特技[{combination.action}] 步骤[{completedStepIndex + 1}/{combination.steps.Count}] 输入键[{currentStep.requiredKey}] 输入方向[{currentStep.requiredDirection}]");
                    currentStep.keyThroughTime = 0;

                    // 按键步骤、纯摇杆步骤、或摇杆+按键步骤完成均入显示链并通知 UI
                    if (displayKey != KeyCode.None || displayDir != StuntJoystickDirection.None)
                    {
                        if (!m_displayKeyChains.TryGetValue(combination, out var chain))
                        {
                            chain = new List<StuntDisplayKeyEntry>();
                            m_displayKeyChains[combination] = chain;
                        }

                        chain.Add(new StuntDisplayKeyEntry { Key = displayKey, RemainingTime = combination.keyTimeWindow });
                        RegisterStuntKeyFeedbackCandidate(matchedTokenId, displayDir, completedStepIndex, combination.steps.Count);
                        if (GameEntry.Event != null)
                        {
                            string chainSignature = BuildDisplayChainSignature(combination, completedStepIndex);
                            GameEntry.Event.Fire(this, StuntStepInputEvent.Create(combination.action, displayKey, displayDir, combination.keyTimeWindow, completedStepIndex, combination.keyTimeWindow, chainSignature));
                        }
                    }

                    combination.currentStepIndex++;
                    combination.stepEnterTime = Time.time;

                    // 如果所有步骤都完成了，触发特技
                    if (combination.currentStepIndex >= combination.steps.Count)
                    {
                        m_comboKeyTokenChain.TryGetValue(combination, out List<int> takenTokenList);
                        m_comboKeyTokenChain.Remove(combination);
                        HashSet<int> takenTokens = takenTokenList != null && takenTokenList.Count > 0
                            ? new HashSet<int>(takenTokenList)
                            : new HashSet<int>();
                        InvalidateCombosSharingConsumedTokens(takenTokens, combination);

                        ActiveStuntStruct stunt = new ActiveStuntStruct
                        {
                            id = m_stuntId++,
                            action = combination.action
                        };
                        m_activateStuntActions.Add(stunt, combination.triggerWindow);
                        inputData.SetStuntAction(stunt.id, stunt.action);
                        if (GameEntry.Event != null)
                            GameEntry.Event.Fire(this, StuntTriggeredEvent.Create(stunt.id, combination.action, combination.triggerWindow, combination.stuntDuration));
                        m_displayKeyChains.Remove(combination);

                        // 重置步骤索引
                        combination.currentStepIndex = 0;
                        StuntTestLog($"特技触发成功: id[{stunt.id}] 动作[{stunt.action}] 有效时间窗口[{combination.triggerWindow:F2}s]");
                    }
                }
            }

            FlushStuntKeyFeedback();
        }

        /// <summary>
        /// 同一物理输入可能推进多条特技链：按输入分组，取当前步骤最深者用于音阶
        /// （避免「以 B 开头的更长链 step0」盖掉「浮空 X→B 的 step1」导致连播两声 do）。
        /// </summary>
        private void RegisterStuntKeyFeedbackCandidate(int matchedTokenId, StuntJoystickDirection displayDir, int completedStepIndex, int chainLength)
        {
            // 有按键 token 时按 token 分组；纯摇杆按方向分组（取负值避免与 token 冲突）
            int groupKey = matchedTokenId >= 0 ? matchedTokenId : -1 - (int)displayDir;
            if (m_stuntKeyFeedbackCandidates.TryGetValue(groupKey, out Vector2Int existing))
            {
                // x=stepIndex，y=chainLength；优先更深步骤，同深度再取更长链
                if (existing.x > completedStepIndex
                    || (existing.x == completedStepIndex && existing.y >= chainLength))
                {
                    return;
                }
            }

            m_stuntKeyFeedbackCandidates[groupKey] = new Vector2Int(completedStepIndex, chainLength);
        }

        private void FlushStuntKeyFeedback()
        {
            if (m_stuntKeyFeedbackCandidates.Count == 0 || GameEntry.Sound == null)
            {
                return;
            }

            foreach (Vector2Int candidate in m_stuntKeyFeedbackCandidates.Values)
            {
                int noteIndex = Mathf.Clamp(candidate.x, 0, s_StuntKeyFeedbackNotes.Length - 1);
                GameEntry.Sound.PlaySound(s_StuntKeyFeedbackNotes[noteIndex]);
            }
        }

        private int AcquireInputTokenIdForKey(KeyCode key)
        {
            if (m_keyTokenIdThisFrame.TryGetValue(key, out int existing))
            {
                return existing;
            }

            int tid = ++m_stuntKeyInputTokenSeq;
            m_keyTokenIdThisFrame[key] = tid;
            return tid;
        }

        /// <summary>
        /// 清空组合进度、显示链与按键棋子记录；可选发出链过期事件供 UI 移除行。
        /// </summary>
        private void ClearCombinationProgress(StuntCombination combination, bool fireChainExpiredIfHadDisplay)
        {
            if (m_displayKeyChains.Remove(combination) && fireChainExpiredIfHadDisplay && GameEntry.Event != null)
            {
                GameEntry.Event.Fire(this, StuntChainExpiredEvent.Create(combination.action));
            }

            m_comboKeyTokenChain.Remove(combination);
            combination.currentStepIndex = 0;
            combination.stepEnterTime = 0f;
            if (combination.steps == null)
            {
                return;
            }

            foreach (StuntStepCombination step in combination.steps)
            {
                step.keyThroughTime = 0f;
                step.lastMatchedInputTokenId = -1;
            }
        }

        /// <summary>
        /// 特技完成时拿走本序列用过的按键 token；其它路线若仍挂着这些 token（共用同一颗「棋子」）则整路清空。
        /// </summary>
        private void InvalidateCombosSharingConsumedTokens(HashSet<int> takenTokenIds, StuntCombination triggeredCombination)
        {
            if (takenTokenIds == null || takenTokenIds.Count == 0)
            {
                return;
            }

            foreach (StuntCombination other in m_normalStuntConfigs)
            {
                if (other == triggeredCombination)
                {
                    continue;
                }

                if (!m_comboKeyTokenChain.TryGetValue(other, out List<int> chain) || chain == null || chain.Count == 0)
                {
                    continue;
                }

                for (int i = 0; i < chain.Count; i++)
                {
                    if (takenTokenIds.Contains(chain[i]))
                    {
                        StuntTestLog($"输入棋子被其它特技消费，重置链: 特技[{other.action}]");
                        ClearCombinationProgress(other, true);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// 构建截至指定步骤（含）的输入链签名，供 UI 按前缀合并显示行。
        /// </summary>
        private static string BuildDisplayChainSignature(StuntCombination combination, int throughStepIndexInclusive)
        {
            if (combination?.steps == null || combination.steps.Count == 0 || throughStepIndexInclusive < 0)
            {
                return string.Empty;
            }

            int limit = Mathf.Min(throughStepIndexInclusive, combination.steps.Count - 1);
            var sb = new StringBuilder(limit * 8);
            for (int i = 0; i <= limit; i++)
            {
                StuntStepCombination step = combination.steps[i];
                if (i > 0)
                {
                    sb.Append('|');
                }

                if (step.requiredKey != KeyCode.None)
                {
                    sb.Append('K').Append((int)step.requiredKey);
                }

                if (step.requiredDirection != StuntJoystickDirection.None)
                {
                    if (step.requiredKey != KeyCode.None)
                    {
                        sb.Append('+');
                    }

                    sb.Append('D').Append((int)step.requiredDirection);
                }
            }

            return sb.ToString();
        }

        public static int stuntId
        {
            get { return ++m_stuntId; }
        }

        #endregion




        #region 特技配置

        /// <summary>
        /// 设置需要检测的特技动作列表，并重建检测列表
        /// </summary>
        public void SetStuntActionConfigs(IEnumerable<StuntActionData> stuntActions)
        {
            m_stuntActionConfigs.Clear();
            if (stuntActions == null)
            {
                StuntTestLog("清空特技动作配置。");
            }
            else
            {
                foreach (StuntActionData stuntAction in stuntActions)
                {
                    if (stuntAction != null)
                    {
                        m_stuntActionConfigs.Add(stuntAction);
                    }
                }

                StuntTestLog($"设置特技动作配置: 数量[{m_stuntActionConfigs.Count}]");
            }
            BuildFromStuntActionConfigs();
        }

        /// <summary>
        /// 从当前特技动作列表重新同步需要检测的特技
        /// </summary>
        public void SyncFromStuntActionConfigs()
        {
            BuildFromStuntActionConfigs();
        }

        /// <summary>
        /// 将特技写入存档解锁列表并刷新检测（须配置 BuiltinData 全局特技目录）。
        /// </summary>
        /// <returns>是否新解锁成功</returns>
        public bool AddStuntToDetect(StuntActionData stunt)
        {
            if (stunt == null) return false;
            if (GameEntry.BuiltinData != null && GameEntry.BuiltinData.UsesGlobalStuntSystem)
            {
                return GameEntry.BuiltinData.TryUnlockStunt(stunt.stuntDisplayName);
            }

            Log.Warning("AddStuntToDetect: 未在 BuiltinData 上配置全局特技目录，无法解锁特技。");
            return false;
        }

        /// <summary>
        /// 从存档解锁中移除该特技并刷新检测（须配置 BuiltinData 全局特技目录）。
        /// </summary>
        /// <returns>是否确实移除过</returns>
        public bool RemoveStuntFromDetect(string stuntName)
        {
            if (string.IsNullOrEmpty(stuntName)) return false;
            if (GameEntry.BuiltinData != null && GameEntry.BuiltinData.UsesGlobalStuntSystem)
            {
                return GameEntry.BuiltinData.TryRemoveStuntUnlock(stuntName);
            }

            Log.Warning("RemoveStuntFromDetect: 未在 BuiltinData 上配置全局特技目录。");
            return false;
        }

        /// <summary>
        /// 从当前特技动作列表重建需要检测的特技列表与合成配置
        /// </summary>
        private void BuildFromStuntActionConfigs()
        {
            m_normalStuntConfigs.Clear();
            m_displayKeyChains.Clear();
            m_comboKeyTokenChain.Clear();
            m_basicActionConfigs.Clear();
            m_loadedStuntNames.Clear();

            if (m_stuntActionConfigs.Count == 0)
                return;

            foreach (var stuntConfig in m_stuntActionConfigs)
            {
                if (stuntConfig == null)
                    continue;

                if (stuntConfig.isBasicAction)
                {
                    m_basicActionConfigs.Add(stuntConfig);
                    m_loadedStuntNames.Add(stuntConfig.stuntDisplayName);
                    StuntTestLog($"加载基础动作: [{stuntConfig.stuntDisplayName}]");
                }
                else
                {
                    StuntCombination combination = CreateStuntCombination(stuntConfig);
                    m_normalStuntConfigs.Add(combination);
                    m_loadedStuntNames.Add(stuntConfig.stuntDisplayName);
                    StuntTestLog($"加载组合特技: [{stuntConfig.stuntDisplayName}] 步骤数[{combination.steps.Count}]");
                }
            }

            StuntTestLog($"配置加载完成: 组合特技[{m_normalStuntConfigs.Count}] 基础动作[{m_basicActionConfigs.Count}]");
        }

        private StuntCombination CreateStuntCombination(StuntActionData stuntConfig)
        {
            StuntCombination combination = new StuntCombination
            {
                action = stuntConfig.stuntDisplayName,
                keyTimeWindow = stuntConfig.keyTimeWindow,
                triggerWindow = stuntConfig.triggerWindow,
                stuntDuration = stuntConfig.stuntDuration,
                currentStepIndex = 0
            };
            foreach (var stepConfig in stuntConfig.stuntSteps)
            {
                StuntStepCombination step = new StuntStepCombination();
                if (stepConfig.requiredKey != KeyCode.None)
                    step.requiredKey = stepConfig.requiredKey;
                if (stepConfig.requiredInput.inputDirection != StuntJoystickDirection.None)
                {
                    step.requiredDirection = stepConfig.requiredInput.inputDirection;
                }
                combination.steps.Add(step);
            }
            return combination;
        }

        #endregion



    }


}