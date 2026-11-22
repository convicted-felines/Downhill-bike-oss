using GameFramework;
using GameFramework.Entity;
using GameFramework.Resource;
using MainGame;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Unity.Mathematics;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class ControlComponent : GameFrameworkComponent
    {

        [SerializeField]
        private bool m_blockAllInput = true;

        [SerializeField]
        private bool m_blockLocomotionInput;
        [Header("Input Source Enable/Disable")]
        [SerializeField]
        private bool m_enableKeyboardMouse = true;
        [SerializeField]
        private bool m_enableJoystick = true;
        [SerializeField]
        private bool m_enableTouchScreen = true;
        [Range(0, 1)]
        [SerializeField]
        public float m_availableStuntAxisValue = 0.6f;

        private HashSet<InputSourceType> m_enableInputSources = new HashSet<InputSourceType>();

        private InputManagerBase m_currentInputManager = null;

        private Dictionary<InputMode, InputManagerBase> m_InputManagerDict = new Dictionary<InputMode, InputManagerBase>();

        private Dictionary<InputSourceType, int> m_InputSourcePriority = new Dictionary<InputSourceType, int>()
        {
            { InputSourceType.Keyboard_Mouse, 10 },
            { InputSourceType.Joystick,20 },
            { InputSourceType.TouchScreen, 30 }
        };
        private InputData m_InputData = new InputData();

        /// <summary> 当前由 UI 虚拟按钮按住的键（与键鼠/手柄并行，在 UpdataInput 之前写入 TouchScreen 源） </summary>
        private readonly HashSet<KeyCode> m_VirtualTouchHeldKeys = new HashSet<KeyCode>();
        private readonly HashSet<KeyCode> m_VirtualTouchPrevHeldKeys = new HashSet<KeyCode>();

        /// <summary>
        /// 空中状态提供者（由主控实体如 BikeController 注册），仅在 IsAirborne 为 true 时进行特技/基础动作检测
        /// </summary>
        private Func<bool> m_IsAirborneProvider;

        /// <summary>
        /// 当前受控自行车实体。
        /// 特技输入系统本身不依赖它，仅供外部系统查询当前控制对象。
        /// </summary>
        private Entity m_MainBikeEntity;

        private GameplayInputActions m_GameplayInput;

        public BicycleCamera bicycleCamera;

        public ScreenControlForm screenControlForm;

        public GameControlForm gameControlForm;

        /// <summary>新 Input System 动作集（Menu/UI 热键与玩法共用）。</summary>
        public GameplayInputActions GameplayInput => m_GameplayInput;

        protected override void Awake()
        {
            base.Awake();
            EnsureGameplayInputCreated();
            PointerInputUtility.EnsureInitialized();
            InputSystemUiBootstrap.EnsureInputSystemUiModule();
        }

        void Start()
        {
            UpdateDisabledInputSourcesFromSerializedFields();
            EnsureGameplayInputCreated();
            SyncGameplayMapToBlockState();
            SetInputManager(InputMode.Stunt);
        }

        private void OnDestroy()
        {
            if (m_GameplayInput != null)
            {
                m_GameplayInput.Dispose();
                m_GameplayInput = null;
            }
        }

        private void EnsureGameplayInputCreated()
        {
            if (m_GameplayInput != null)
            {
                return;
            }

            m_GameplayInput = new GameplayInputActions();
            m_GameplayInput.EnableAll();
        }

        private void SyncGameplayMapToBlockState()
        {
            if (m_GameplayInput == null)
            {
                return;
            }

            // BlockAllInput 只关玩法 Map；UI Map（导航/Menu/Back）保持启用
            m_GameplayInput.SetGameplayEnabled(!m_blockAllInput);
            m_GameplayInput.SetUiEnabled(true);
        }

        private void Update()
        {
            m_InputData.clearDataUpdate();

            if (!m_blockAllInput)
            {
                ApplyVirtualTouchScreenInput();
                m_currentInputManager?.UpdataInput(ref m_InputData);
            }

            // UI 手柄导航独立于 BlockAllInput（菜单封锁玩法输入时仍可操作界面）
            UIGamepadNavigation.Tick();

            // Start / Esc 打开游戏内设置；Back 打开特技解锁：独立于 BlockAllInput，也不依赖 GameOptionForm 是否被 Pause
            TryOpenGameSettingFromMenuHotkey();
            TryOpenStuntUnlockFromBackHotkey();
        }

        /// <summary>
        /// 手柄 Start 与 Esc 打开游戏内设置。不走玩法输入管线，避免通关封锁输入后失效。
        /// </summary>
        private void TryOpenGameSettingFromMenuHotkey()
        {
            bool menuDown = m_GameplayInput != null && m_GameplayInput.Menu.WasPressedThisFrame();
            if (!menuDown || GameEntry.UI == null)
            {
                return;
            }

            // 仅局内（游戏选项窗口已加载）响应
            if (GameEntry.UI.GetUIForm(UIFormEnum.游戏选项窗口) == null)
            {
                return;
            }

            if (GameEntry.UI.GetUIForm(UIFormEnum.游戏内设置窗口) != null)
            {
                return;
            }

            Log.Info("菜单热键打开游戏内设置");
            GameEntry.UI.OpenUIForm(UIFormEnum.游戏内设置窗口, null);
        }

        /// <summary>
        /// 手柄 Select/Back 打开特技解锁窗口，对应 GameOptionForm 上的特技解锁按钮。
        /// </summary>
        private void TryOpenStuntUnlockFromBackHotkey()
        {
            bool backDown = m_GameplayInput != null && m_GameplayInput.Back.WasPressedThisFrame();
            if (!backDown || GameEntry.UI == null)
            {
                return;
            }

            if (GameEntry.UI.GetUIForm(UIFormEnum.游戏选项窗口) == null)
            {
                return;
            }

            if (GameEntry.UI.GetUIForm(UIFormEnum.特技解锁窗口) != null)
            {
                return;
            }

            Log.Info("Back 热键打开特技解锁窗口");
            GameEntry.UI.OpenUIForm(UIFormEnum.特技解锁窗口, null);
        }

        /// <summary>
        /// UI 已消费手柄导航/确认/取消时，从本帧输入中抹掉对应 Joystick 源，避免穿透到载具等玩法。
        /// </summary>
        public void SuppressGamepadUiConsumedInput(bool navigate, bool submit, bool cancel)
        {
            if (navigate)
            {
                m_InputData.ClearAxisInput("Horizontal", InputSourceType.Joystick);
                m_InputData.ClearAxisInput("Vertical", InputSourceType.Joystick);
            }

            if (submit)
            {
                m_InputData.ClearKeyInput(KeyCode.A, InputSourceType.Joystick);
            }

            if (cancel)
            {
                m_InputData.ClearKeyInput(KeyCode.B, InputSourceType.Joystick);
            }
        }

        /// <summary>
        /// 将虚拟触屏按钮状态写入 TouchScreen 输入源（含 down/active/up，供 GetKey / GetKeyDown 与手柄、键盘并存）。
        /// 必须在每帧 UpdataInput 之前调用。
        /// </summary>
        private void ApplyVirtualTouchScreenInput()
        {
            if (!m_enableInputSources.Contains(InputSourceType.TouchScreen))
            {
                return;
            }

            const InputSourceType touch = InputSourceType.TouchScreen;

            //前一帧没有这这个按键，这一帧出现表示按下，这一帧还有表示持续按住
            foreach (var key in m_VirtualTouchHeldKeys)
            {
                if (!m_VirtualTouchPrevHeldKeys.Contains(key))
                {
                    m_InputData.SetKeyInput(key, KEYACTION.down, touch);
                }
                else
                {
                    m_InputData.SetKeyInput(key, KEYACTION.active, touch);
                }
            }

            //前一帧按下的按键这一帧没有就表示按键抬起
            foreach (var key in m_VirtualTouchPrevHeldKeys)
            {
                if (!m_VirtualTouchHeldKeys.Contains(key))
                {
                    m_InputData.SetKeyInput(key, KEYACTION.up, touch);
                }
            }
            //保存当前帧按下的按键
            m_VirtualTouchPrevHeldKeys.Clear();
            foreach (var k in m_VirtualTouchHeldKeys)
            {
                m_VirtualTouchPrevHeldKeys.Add(k);
            }
        }

        /// <summary>
        /// UI 虚拟按钮按下/按住为 true，抬起为 false；与键盘、手柄同一套 GetKey / GetKeyDown 读取。
        /// </summary>
        public void SetVirtualTouchKeyHeld(KeyCode key, bool held)
        {
            if (held)
            {
                m_VirtualTouchHeldKeys.Add(key);
            }
            else
            {
                m_VirtualTouchHeldKeys.Remove(key);
            }
        }

        /// <summary>
        /// 关闭触屏操作界面等场景下调用，避免未收到 PointerUp 导致按键卡住。
        /// </summary>
        public void ClearVirtualTouchKeys()
        {
            m_VirtualTouchHeldKeys.Clear();
            m_VirtualTouchPrevHeldKeys.Clear();
        }

        /// <summary>
        /// 提前创建 Racing/Stunt 输入管理器（与 <see cref="SetInputManager"/> 一致），以便在流程 OnEnter 早于 SetInputManager 时仍能写入特技配置。
        /// </summary>
        private void EnsureStuntInputManagersCreated()
        {
            if (!m_InputManagerDict.ContainsKey(InputMode.Racing))
            {
                m_InputManagerDict.Add(InputMode.Racing, new InputManager_Racing(this));
            }

            if (!m_InputManagerDict.ContainsKey(InputMode.Stunt))
            {
                m_InputManagerDict.Add(InputMode.Stunt, new InputManager_Stunt(this));
            }
        }

        /// <summary>
        /// 设置需要参与检测的特技动作列表（用于特技与基础动作检测）
        /// </summary>
        public void SetStuntActionConfigs(IEnumerable<StuntActionData> stuntActions)
        {
            EnsureStuntInputManagersCreated();
            if (m_InputManagerDict.TryGetValue(InputMode.Stunt, out var manager) && manager is InputManager_Stunt stuntManager)
            {
                stuntManager.SetStuntActionConfigs(stuntActions);
            }
        }

        /// <summary>
        /// 刷新特技输入配置（从当前特技动作列表重新同步，当获得新技能时调用）
        /// </summary>
        public void RefreshStuntInputConfigs()
        {
            if (m_currentInputManager is InputManager_Stunt stuntManager)
            {
                stuntManager.SyncFromStuntActionConfigs();
            }
            else if (m_InputManagerDict.ContainsKey(InputMode.Stunt))
            {
                if (m_InputManagerDict[InputMode.Stunt] is InputManager_Stunt stuntManagerInDict)
                {
                    stuntManagerInDict.SyncFromStuntActionConfigs();
                }
            }
        }


        public void SetInputManager(InputMode mode)
        {
            switch (mode)
            {
                case InputMode.Racing:
                    if (!m_InputManagerDict.ContainsKey(InputMode.Racing))
                    {
                        m_InputManagerDict.Add(InputMode.Racing, new InputManager_Racing(this));
                    }
                    m_currentInputManager = m_InputManagerDict[InputMode.Racing];
                    break;
                case InputMode.Stunt:
                    if (!m_InputManagerDict.ContainsKey(InputMode.Stunt))
                    {
                        m_InputManagerDict.Add(InputMode.Stunt, new InputManager_Stunt(this));
                    }
                    m_currentInputManager = m_InputManagerDict[InputMode.Stunt];
                    break;
                case InputMode.free:
                    m_currentInputManager = null;
                    break;
                default:
                    m_currentInputManager = null;
                    break;
            }
            m_currentInputManager?.OnEnable();
        }


        public float GetInputAxis(string axisName)
        {
            if (BlockLocomotionInput && IsLocomotionAxis(axisName))
            {
                return 0f;
            }

            var axisValue = 0.0f;
            // 按优先级从高到低检查各个输入源
            foreach (var source in m_InputSourcePriority.OrderByDescending(kv => kv.Value))
            {
                var sourceType = source.Key;
                if (!m_enableInputSources.Contains(sourceType)) { continue; }
                axisValue = m_InputData.GetAxis(axisName, sourceType);

                if (Math.Abs(axisValue) > 0.01f)
                {
                    return axisValue;
                }
            }

            return axisValue;
        }
        public bool GetKey(KeyCode key)
        {
            // 按优先级从高到低检查各个输入源
            // 这里尝试逐层寻找，尽量返回有效的输入

            foreach (var source in m_InputSourcePriority.OrderByDescending(kv => kv.Value))
            {

                var sourceType = source.Key;
                if (!m_enableInputSources.Contains(sourceType)) { continue; }

                if (m_InputData.GetKey(key, sourceType))
                {
                    return true;
                }

                // Log.Info("Checking key {0} for source {1}", key, sourceType);
                // return m_InputData.GetKey(key, sourceType);
            }

            return false; // 如果没有有效的输入源，则返回默认值
        }
        public bool GetKeyUp(KeyCode key)
        {
            // 按优先级从高到低检查各个输入源
            foreach (var source in m_InputSourcePriority.OrderByDescending(kv => kv.Value))
            {
                var sourceType = source.Key;
                if (!m_enableInputSources.Contains(sourceType)) { continue; }
                if (m_InputData.GetKeyUp(key, sourceType))
                {
                    return true;
                }

            }
            return false;
        }
        public bool GetKeyDown(KeyCode key)
        {
            // 按优先级从高到低检查各个输入源
            foreach (var source in m_InputSourcePriority.OrderByDescending(kv => kv.Value))
            {
                var sourceType = source.Key;
                if (!m_enableInputSources.Contains(sourceType)) { continue; }
                if (m_InputData.GetKeyDown(key, sourceType))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 消费本帧指定按键，避免同一 Down 被上车/下车等互斥逻辑各处理一次。
        /// </summary>
        public void ConsumeKey(KeyCode key)
        {
            foreach (InputSourceType sourceType in m_InputSourcePriority.Keys)
            {
                m_InputData.ClearKeyInput(key, sourceType);
            }
        }

        /// <summary>
        /// 获取当前已经触发的某个动作的id 所有触发的动作都有唯一id
        /// </summary>
        /// <param name="stuntAction"></param>
        /// <returns></returns>
        public List<int> GetStuntActionId(string stuntAction)
        {
            var ids = new List<int>();
            foreach (var stuntActionId in m_InputData.StuntActions)
            {
                if (stuntActionId.Value == stuntAction)
                {
                    ids.Add(stuntActionId.Key);
                }
            }
            return ids;
        }

        public bool IsStuntAvailable(int id)
        {
            return m_InputData.StuntActions.ContainsKey(id);
        }

        public IReadOnlyList<string> GetTriggeredBasicActions()
        {
            return m_InputData.BasicActionsTriggered;
        }

        public void SetInputData(string axisName, float value, InputSourceType type)
        {
            if (BlockAllInput)
            {
                return;
            }

            if (BlockLocomotionInput && IsLocomotionAxis(axisName))
            {
                return;
            }

            m_InputData.SetAxisInput(axisName, value, type);

        }

        public void SetInputData(KeyCode key, KEYACTION action, InputSourceType type)
        {
            if (BlockAllInput) { return; }
            if (type == InputSourceType.TouchScreen)
            {
                if (action == KEYACTION.active || action == KEYACTION.down)
                {
                    SetVirtualTouchKeyHeld(key, true);
                }
                else if (action == KEYACTION.up || action == KEYACTION.none)
                {
                    SetVirtualTouchKeyHeld(key, false);
                }

                return;
            }

            m_InputData.SetKeyInput(key, action, type);
        }


        public bool BlockAllInput
        {
            get { return m_blockAllInput; }
            set
            {
                if (m_blockAllInput == value)
                {
                    return;
                }

                m_blockAllInput = value;
                SyncGameplayMapToBlockState();
            }
        }

        /// <summary>
        /// 仅屏蔽角色移动轴（Horizontal / Vertical / RT / LT），视角与其他按键仍可输入。
        /// </summary>
        public bool BlockLocomotionInput
        {
            get { return m_blockLocomotionInput; }
            set { m_blockLocomotionInput = value; }
        }

        private static bool IsLocomotionAxis(string axisName)
        {
            return axisName == "Horizontal" || axisName == "Vertical" || axisName == "RT" || axisName == "LT";
        }

        /// <summary>
        /// 关闭所有游戏控制
        /// </summary>
        public void BlockAllGameConrol()
        {
            BlockAllInput = true;
        }
        public void EnableAllGameControl()
        {
            BlockAllInput = false;
        }

        // 禁用指定输入源的方法
        public void DisableInputSource(InputSourceType sourceType)
        {
            m_enableInputSources.Add(sourceType);
            SyncSerializedFields();
        }

        // 启用指定输入源的方法
        public void EnableInputSource(InputSourceType sourceType)
        {
            m_enableInputSources.Remove(sourceType);
            SyncSerializedFields();
        }

        // 检查指定输入源是否被禁用
        public bool IsInputSourceDisabled(InputSourceType sourceType)
        {
            return m_enableInputSources.Contains(sourceType);
        }

        //获取所有被禁用的输入源
        public IEnumerable<InputSourceType> GetDisabledInputSources()
        {
            return m_enableInputSources;
        }

        // 清除所有输入源禁用状态
        public void ClearDisabledInputSources()
        {
            m_enableInputSources.Clear();
        }

        private void UpdateDisabledInputSourcesFromSerializedFields()
        {
            m_enableInputSources.Clear();

            if (m_enableKeyboardMouse)
                m_enableInputSources.Add(InputSourceType.Keyboard_Mouse);

            if (m_enableJoystick)
                m_enableInputSources.Add(InputSourceType.Joystick);

            if (m_enableTouchScreen)
                m_enableInputSources.Add(InputSourceType.TouchScreen);
        }

        private void SyncSerializedFields()
        {
            m_enableKeyboardMouse = m_enableInputSources.Contains(InputSourceType.Keyboard_Mouse);
            m_enableJoystick = m_enableInputSources.Contains(InputSourceType.Joystick);
            m_enableTouchScreen = m_enableInputSources.Contains(InputSourceType.TouchScreen);
        }



        public bool enableKeyboardMouse
        {
            get { return m_enableKeyboardMouse; }
            set { m_enableKeyboardMouse = value; }
        }

        public bool enableJoystick
        {
            get { return m_enableJoystick; }
            set { m_enableJoystick = value; }
        }
        public bool enableTouchScreen
        {
            get { return m_enableTouchScreen; }
            set { m_enableTouchScreen = value; }
        }

        /// <summary>
        /// 设置空中状态提供者（由主控实体如 BikeController 注册）
        /// </summary>
        public void SetIsAirborneProvider(Func<bool> provider)
        {
            m_IsAirborneProvider = provider;
        }

        /// <summary>
        /// 当前是否在空中（用于特技/基础动作检测）
        /// </summary>
        public bool IsAirborne => m_IsAirborneProvider != null && m_IsAirborneProvider();

        /// <summary>
        /// 设置当前受控自行车实体。
        /// </summary>
        public void SetMainBikeEntity(Entity bikeEntity)
        {
            m_MainBikeEntity = bikeEntity;
        }

        /// <summary>
        /// 获取当前主控自行车实体
        /// </summary>
        public Entity MainBikeEntity => m_MainBikeEntity;

        /// <summary>
        /// 将指定名称的待执行特技输入标记为已使用。
        /// 应由实际执行该特技的外部对象在开始执行时调用。
        /// </summary>
        public void ConsumeStuntByName(string stuntName)
        {
            if (m_currentInputManager is InputManager_Stunt stuntManager)
                stuntManager.ConsumeStuntByName(stuntName, ref m_InputData);
        }

        /// <summary>
        /// 尝试取出一个仍在有效期内且尚未使用的特技输入。
        /// 应由外部执行方在满足执行条件时主动调用。
        /// </summary>
        /// <returns>特技名称与是否成功取出</returns>
        public (int stuntId, string stuntName, bool success) TryConsumeValidStunt()
        {
            if (m_currentInputManager is InputManager_Stunt stuntManager)
                return stuntManager.TryConsumeValidStunt(ref m_InputData);
            return (-1, null, false);
        }
    }









}