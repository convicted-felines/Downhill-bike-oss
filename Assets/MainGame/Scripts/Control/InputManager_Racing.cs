using UnityEngine;
using UnityEngine.InputSystem;

namespace MainGame
{
    public class InputManager_Racing : InputManagerBase
    {
        public InputManager_Racing(ControlComponent cont) : base(cont) { }

        public override void UpdataInput(ref InputData inputData)
        {
            if (controlComponent.GameplayInput == null)
            {
                return;
            }

            //-------------------------键盘 / 鼠标
            if (controlComponent.enableKeyboardMouse)
            {
                WriteKeyboardMouse(ref inputData);
            }

            //-------------------------手柄（Gamepad XInput 语义，避开旧 RT_J 幽灵轴）
            if (controlComponent.enableJoystick)
            {
                WriteGamepad(ref inputData);
            }

            //-------------------------触摸屏
            if (controlComponent.enableTouchScreen)
            {
                WriteTouchScreen(ref inputData);
            }
        }

        private static void WriteKeyboardMouse(ref InputData inputData)
        {
            const InputSourceType src = InputSourceType.Keyboard_Mouse;
            Keyboard kb = Keyboard.current;

            Vector2 move = GameplayInputActions.ReadKeyboardMove();
            inputData.SetAxisInput("Horizontal", move.x, src);
            inputData.SetAxisInput("Vertical", move.y, src);

            Vector2 look = GameplayInputActions.ReadMouseLookDelta();
            inputData.SetAxisInput("Horizontal_Right", look.x, src);
            inputData.SetAxisInput("Vertical_Right", look.y, src);

            if (kb != null)
            {
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.A, kb.uKey, src);
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.B, kb.iKey, src);
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.X, kb.oKey, src, kb.spaceKey);
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.Y, kb.pKey, src);
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.L, kb.lKey, src);
                GameplayInputActions.WriteKeyboardButtonState(inputData, KeyCode.R, kb.rKey, src);

                if (kb.escapeKey.wasPressedThisFrame)
                {
                    inputData.SetKeyInput(KeyCode.Escape, KEYACTION.down, src);
                }
            }

            // 扳机模式键鼠：W=RT、S=LT（与 Move 共用键，由前进控制设置决定读谁）
            inputData.SetAxisInput("RT", GameplayInputActions.ReadKeyboardTriggerW(), src);
            inputData.SetAxisInput("LT", GameplayInputActions.ReadKeyboardTriggerS(), src);
        }

        private static void WriteGamepad(ref InputData inputData)
        {
            const InputSourceType src = InputSourceType.Joystick;
            Gamepad pad = GameplayInputActions.CurrentGamepad;
            if (pad == null)
            {
                return;
            }

            Vector2 left = pad.leftStick.ReadValue();
            inputData.SetAxisInput("Horizontal", left.x, src);
            inputData.SetAxisInput("Vertical", left.y, src);

            Vector2 right = pad.rightStick.ReadValue();
            inputData.SetAxisInput("Horizontal_Right", right.x, src);
            inputData.SetAxisInput("Vertical_Right", right.y, src);

            // 标准 Gamepad 扳机为 0~1，不再经旧 InputManager 第 10 轴
            inputData.SetAxisInput("RT", Mathf.Clamp01(pad.rightTrigger.ReadValue()), src);
            inputData.SetAxisInput("LT", Mathf.Clamp01(pad.leftTrigger.ReadValue()), src);

            GameplayInputActions.WriteButtonState(inputData, KeyCode.A, pad.buttonSouth, src);
            GameplayInputActions.WriteButtonState(inputData, KeyCode.B, pad.buttonEast, src);
            GameplayInputActions.WriteButtonState(inputData, KeyCode.X, pad.buttonWest, src);
            GameplayInputActions.WriteButtonState(inputData, KeyCode.Y, pad.buttonNorth, src);
            GameplayInputActions.WriteButtonState(inputData, KeyCode.L, pad.leftShoulder, src);
            GameplayInputActions.WriteButtonState(inputData, KeyCode.R, pad.rightShoulder, src);

            if (pad.startButton.wasPressedThisFrame)
            {
                inputData.SetKeyInput(KeyCode.Escape, KEYACTION.down, src);
            }
        }

        private void WriteTouchScreen(ref InputData inputData)
        {
            const InputSourceType src = InputSourceType.TouchScreen;
            var th = controlComponent.gameControlForm?.GetHorizontalAxis() ?? 0f;
            var tv = controlComponent.gameControlForm?.GetVerticalAxis() ?? 0f;
            var th_r = controlComponent.gameControlForm?.GetLookHorizontalAxis() ?? 0f;
            var tv_r = controlComponent.gameControlForm?.GetLookVerticalAxis() ?? 0f;

            inputData.SetAxisInput("Horizontal", th, src);
            inputData.SetAxisInput("Vertical", tv, src);
            inputData.SetAxisInput("Horizontal_Right", th_r, src);
            inputData.SetAxisInput("Vertical_Right", tv_r, src);
            inputData.SetAxisInput("RT", controlComponent.gameControlForm?.GetRightTriggerAxis() ?? 0f, src);
            inputData.SetAxisInput("LT", controlComponent.gameControlForm?.GetLeftTriggerAxis() ?? 0f, src);
        }

        public override void OnDisable()
        {
        }

        public override void OnEnable()
        {
        }
    }
}
