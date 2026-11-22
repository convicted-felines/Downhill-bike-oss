using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MainGame
{
    /// <summary>
    /// 新 Input System 动作集：运行时构建，覆盖玩法与 UI 导航。
    /// 手柄经 <see cref="Gamepad"/>（XInput 语义）读取，避开旧 InputManager 双枚举幽灵轴。
    /// </summary>
    public sealed class GameplayInputActions : IDisposable
    {
        public InputActionAsset Asset { get; }

        public InputActionMap GameplayMap { get; }
        public InputActionMap UiMap { get; }

        public InputAction Move { get; }
        public InputAction Look { get; }
        public InputAction RT { get; }
        public InputAction LT { get; }
        public InputAction ButtonA { get; }
        public InputAction ButtonB { get; }
        public InputAction ButtonX { get; }
        public InputAction ButtonY { get; }
        public InputAction ButtonL { get; }
        public InputAction ButtonR { get; }
        public InputAction Menu { get; }
        public InputAction Back { get; }
        public InputAction DebugFall { get; }

        public InputAction UiNavigate { get; }
        public InputAction UiSubmit { get; }
        public InputAction UiCancel { get; }

        private bool m_GameplayEnabled = true;
        private bool m_UiEnabled = true;

        public GameplayInputActions()
        {
            Asset = ScriptableObject.CreateInstance<InputActionAsset>();
            Asset.name = "GameplayInputActions";

            GameplayMap = Asset.AddActionMap("Gameplay");
            UiMap = Asset.AddActionMap("UI");

            Move = GameplayMap.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            Look = GameplayMap.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            RT = GameplayMap.AddAction("RT", InputActionType.Value, expectedControlLayout: "Axis");
            LT = GameplayMap.AddAction("LT", InputActionType.Value, expectedControlLayout: "Axis");
            ButtonA = GameplayMap.AddAction("ButtonA", InputActionType.Button);
            ButtonB = GameplayMap.AddAction("ButtonB", InputActionType.Button);
            ButtonX = GameplayMap.AddAction("ButtonX", InputActionType.Button);
            ButtonY = GameplayMap.AddAction("ButtonY", InputActionType.Button);
            ButtonL = GameplayMap.AddAction("ButtonL", InputActionType.Button);
            ButtonR = GameplayMap.AddAction("ButtonR", InputActionType.Button);
            DebugFall = GameplayMap.AddAction("DebugFall", InputActionType.Button);

            // Menu/Back 放 UI Map：BlockAllInput 禁用玩法时仍可开设置/特技表
            Menu = UiMap.AddAction("Menu", InputActionType.Button);
            Back = UiMap.AddAction("Back", InputActionType.Button);
            UiNavigate = UiMap.AddAction("Navigate", InputActionType.Value, expectedControlLayout: "Vector2");
            UiSubmit = UiMap.AddAction("Submit", InputActionType.Button);
            UiCancel = UiMap.AddAction("Cancel", InputActionType.Button);

            AddGameplayBindings();
            AddUiBindings();
        }

        private void AddGameplayBindings()
        {
            // Move: WASD / arrows / left stick
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick");

            // Look: mouse delta / right stick
            Look.AddBinding("<Mouse>/delta");
            Look.AddBinding("<Gamepad>/rightStick");

            // Triggers: keyboard W/S digital + gamepad analog (XInput 0~1)
            RT.AddBinding("<Keyboard>/w");
            RT.AddBinding("<Gamepad>/rightTrigger");
            LT.AddBinding("<Keyboard>/s");
            LT.AddBinding("<Gamepad>/leftTrigger");

            // Face / shoulders — 与旧 InputManager 键位一致（u/i/o/p、l/r）
            ButtonA.AddBinding("<Keyboard>/u");
            ButtonA.AddBinding("<Gamepad>/buttonSouth");
            ButtonB.AddBinding("<Keyboard>/i");
            ButtonB.AddBinding("<Gamepad>/buttonEast");
            ButtonX.AddBinding("<Keyboard>/o");
            ButtonX.AddBinding("<Keyboard>/space");
            ButtonX.AddBinding("<Gamepad>/buttonWest");
            ButtonY.AddBinding("<Keyboard>/p");
            ButtonY.AddBinding("<Gamepad>/buttonNorth");
            ButtonL.AddBinding("<Keyboard>/l");
            ButtonL.AddBinding("<Gamepad>/leftShoulder");
            ButtonR.AddBinding("<Keyboard>/r");
            ButtonR.AddBinding("<Gamepad>/rightShoulder");

            DebugFall.AddBinding("<Keyboard>/backspace");
        }

        private void AddUiBindings()
        {
            Menu.AddBinding("<Keyboard>/escape");
            Menu.AddBinding("<Gamepad>/start");
            Back.AddBinding("<Gamepad>/select");

            UiNavigate.AddBinding("<Gamepad>/leftStick");
            UiNavigate.AddCompositeBinding("2DVector")
                .With("Up", "<Gamepad>/dpad/up")
                .With("Down", "<Gamepad>/dpad/down")
                .With("Left", "<Gamepad>/dpad/left")
                .With("Right", "<Gamepad>/dpad/right");
            UiSubmit.AddBinding("<Gamepad>/buttonSouth");
            UiCancel.AddBinding("<Gamepad>/buttonEast");
        }

        public void EnableAll()
        {
            SetGameplayEnabled(true);
            SetUiEnabled(true);
        }

        public void DisableAll()
        {
            SetGameplayEnabled(false);
            SetUiEnabled(false);
        }

        public void SetGameplayEnabled(bool enabled)
        {
            m_GameplayEnabled = enabled;
            if (enabled)
            {
                GameplayMap.Enable();
            }
            else
            {
                GameplayMap.Disable();
            }
        }

        public void SetUiEnabled(bool enabled)
        {
            m_UiEnabled = enabled;
            if (enabled)
            {
                UiMap.Enable();
            }
            else
            {
                UiMap.Disable();
            }
        }

        public bool IsGameplayEnabled => m_GameplayEnabled;
        public bool IsUiEnabled => m_UiEnabled;

        /// <summary>
        /// 键鼠移动：只读键盘，避免与手柄合成。
        /// </summary>
        public static Vector2 ReadKeyboardMove()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return Vector2.zero;
            }

            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
            {
                x -= 1f;
            }

            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
            {
                x += 1f;
            }

            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)
            {
                y -= 1f;
            }

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)
            {
                y += 1f;
            }

            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        /// <summary>
        /// 鼠标视角增量（近似旧 Mouse X/Y 量级）。
        /// </summary>
        public static Vector2 ReadMouseLookDelta()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return Vector2.zero;
            }

            return mouse.delta.ReadValue() * 0.05f;
        }

        public static float ReadKeyboardTriggerW()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.wKey.isPressed ? 1f : 0f;
        }

        public static float ReadKeyboardTriggerS()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.sKey.isPressed ? 1f : 0f;
        }

        public static Gamepad CurrentGamepad
        {
            get
            {
                if (Gamepad.current != null)
                {
                    return Gamepad.current;
                }

                return Gamepad.all.Count > 0 ? Gamepad.all[0] : null;
            }
        }

        public static void WriteButtonState(
            InputData inputData,
            KeyCode key,
            ButtonControl button,
            InputSourceType source)
        {
            if (button == null)
            {
                return;
            }

            if (button.wasPressedThisFrame)
            {
                inputData.SetKeyInput(key, KEYACTION.down, source);
            }
            else if (button.wasReleasedThisFrame)
            {
                inputData.SetKeyInput(key, KEYACTION.up, source);
            }
            else if (button.isPressed)
            {
                inputData.SetKeyInput(key, KEYACTION.active, source);
            }
        }

        public static void WriteKeyboardButtonState(
            InputData inputData,
            KeyCode logicalKey,
            KeyControl keyControl,
            InputSourceType source,
            params KeyControl[] altKeys)
        {
            bool down = keyControl != null && keyControl.wasPressedThisFrame;
            bool up = keyControl != null && keyControl.wasReleasedThisFrame;
            bool held = keyControl != null && keyControl.isPressed;

            if (altKeys != null)
            {
                for (int i = 0; i < altKeys.Length; i++)
                {
                    KeyControl alt = altKeys[i];
                    if (alt == null)
                    {
                        continue;
                    }

                    down = down || alt.wasPressedThisFrame;
                    up = up || alt.wasReleasedThisFrame;
                    held = held || alt.isPressed;
                }
            }

            if (down)
            {
                inputData.SetKeyInput(logicalKey, KEYACTION.down, source);
            }
            else if (up && !held)
            {
                inputData.SetKeyInput(logicalKey, KEYACTION.up, source);
            }
            else if (held)
            {
                inputData.SetKeyInput(logicalKey, KEYACTION.active, source);
            }
        }

        public void Dispose()
        {
            DisableAll();
            if (Asset != null)
            {
                UnityEngine.Object.Destroy(Asset);
            }
        }
    }
}
