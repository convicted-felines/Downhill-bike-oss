using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 小游戏开始确认弹窗传入数据。
    /// </summary>
    public sealed class MiniGameStartPromptFormData
    {
        public IMiniGameStartPromptHost Host { get; }

        public string Message { get; }

        /// <summary>点击开始时扣除的体力；0 表示不扣。</summary>
        public int StaminaCost { get; }

        /// <summary>结果提示（胜利/失败）：确认与关闭均只关闭弹窗，不开始挑战、不扣体力。</summary>
        public bool IsResultPrompt { get; }

        public MiniGameStartPromptFormData(IMiniGameStartPromptHost host, string message, int staminaCost = 0, bool isResultPrompt = false)
        {
            Host = host;
            Message = message;
            StaminaCost = staminaCost;
            IsResultPrompt = isResultPrompt;
        }
    }

    /// <summary>
    /// 小游戏开始确认弹窗：展示说明，提供「开始游戏」「关闭」按钮。
    /// 不抢左摇杆/移动输入，允许步行穿过触发区；手柄 A 需在弹窗出现后重新按下才确认。
    /// </summary>
    public sealed class MiniGameStartPromptForm : UGuiForm
    {
        [SerializeField] private TMP_Text m_MessageText;

        private MiniGameStartPromptFormData m_Data;

        /// <summary>为 true 后才接受手柄 A 确认，避免进区时正按着 A 被误确认。</summary>
        private bool m_GamepadSubmitArmed;

        public bool IsBoundTo(IMiniGameStartPromptHost host)
        {
            return host != null && m_Data != null && ReferenceEquals(m_Data.Host, host);
        }

        /// <summary>不捕获左摇杆导航，避免走进范围时角色停下。</summary>
        public override bool CaptureGamepadNavigation => false;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            m_Data = userData as MiniGameStartPromptFormData;
            if (m_Data == null)
            {
                Log.Warning("MiniGameStartPromptForm open with invalid userData.");
                Close(true);
                return;
            }

            if (m_MessageText != null)
            {
                m_MessageText.text = string.IsNullOrEmpty(m_Data.Message) ? "要开始挑战吗？" : m_Data.Message;
            }

            // 打开瞬间若手柄 A 已按下（长按穿过），先不武装，等松开后再接受确认
            m_GamepadSubmitArmed = !IsGamepadAHeld();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (!m_GamepadSubmitArmed && !IsGamepadAHeld())
            {
                m_GamepadSubmitArmed = true;
            }
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            m_Data = null;
            m_GamepadSubmitArmed = false;
            base.OnClose(isShutdown, userData);
        }

        public void OnStartButtonClick()
        {
            if (m_Data == null)
            {
                return;
            }

            if (m_Data.IsResultPrompt)
            {
                m_Data.Host?.OnStartPromptDismissed();
                Close(true);
                return;
            }

            int staminaCost = Mathf.Max(0, m_Data.StaminaCost);
            if (staminaCost > 0)
            {
                if (GameEntry.BuiltinData == null || !GameEntry.BuiltinData.TryConsumeStamina(staminaCost))
                {
                    // 平台可能改用同一弹窗展示补体力提示，会关掉当前窗；回调勿依赖 m_Data。
                    IMiniGameStartPromptHost host = m_Data.Host;
                    if (GameEntry.Platform != null)
                    {
                        GameEntry.Platform.HandleInsufficientStamina(staminaCost, () => TryConfirmStartAfterStaminaResolved(host, staminaCost));
                    }
                    else if (GameEntry.UI != null)
                    {
                        GameEntry.UI.OpenLogForm("体力不足，无法开始。");
                    }

                    return;
                }
            }

            ConfirmStartAndClose();
        }

        private void TryConfirmStartAfterStaminaResolved(IMiniGameStartPromptHost host, int staminaCost)
        {
            staminaCost = Mathf.Max(0, staminaCost);
            if (staminaCost > 0)
            {
                if (GameEntry.BuiltinData == null || !GameEntry.BuiltinData.TryConsumeStamina(staminaCost))
                {
                    if (GameEntry.UI != null)
                    {
                        GameEntry.UI.OpenLogForm("体力不足，无法开始。");
                    }

                    return;
                }
            }

            host?.OnStartPromptConfirmed();

            // 原弹窗可能已被补体力弹窗替换关闭；若仍是本窗则一并关掉。
            if (m_Data != null)
            {
                Close(true);
            }
        }

        private void ConfirmStartAndClose()
        {
            if (m_Data == null)
            {
                return;
            }

            m_Data.Host?.OnStartPromptConfirmed();
            Close(true);
        }

        public void OnCloseButtonClick()
        {
            m_Data?.Host?.OnStartPromptDismissed();
            Close(true);
        }

        /// <summary>
        /// 手柄 A 快捷确认。仅在已武装（打开后曾松开过 A）时生效。
        /// </summary>
        public bool TryConfirmWithGamepadA()
        {
            if (!m_GamepadSubmitArmed)
            {
                return false;
            }

            OnStartButtonClick();
            return true;
        }

        public override void CloseByGamepadB()
        {
            OnCloseButtonClick();
        }

        private static bool IsGamepadAHeld()
        {
            Gamepad pad = Gamepad.current;
            if (pad != null && pad.buttonSouth.isPressed)
            {
                return true;
            }

            GameplayInputActions actions = GameEntry.Control != null ? GameEntry.Control.GameplayInput : null;
            return actions != null && actions.UiSubmit.IsPressed();
        }
    }
}
