using System;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 抖音添加侧边栏示例窗口传入数据。
    /// </summary>
    public sealed class TTAddSideExampleFormData
    {
        public Action OnConfirm { get; }

        public TTAddSideExampleFormData(Action onConfirm)
        {
            OnConfirm = onConfirm;
        }
    }

    /// <summary>
    /// 抖音添加侧边栏示例：展示引导图，确认后再执行真正的添加到侧边栏逻辑。
    /// </summary>
    public class TTAddSideExampleForm : UGuiForm
    {
        private TTAddSideExampleFormData m_Data;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            BindButtons();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            m_Data = userData as TTAddSideExampleFormData;
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            m_Data = null;
            base.OnClose(isShutdown, userData);
        }

        /// <summary>
        /// 确认：关闭引导窗后执行回调（由主界面扩展调用 tt.navigateToScene 跳转侧边栏）。
        /// 官方要求：关闭当前界面并调用 navigateToScene。
        /// </summary>
        public void OnConfirmButtonClick()
        {
            Action onConfirm = m_Data?.OnConfirm;
            // 先关窗再跳转，与官方「关闭当前奖励界面并调用 tt.navigateToScene」一致。
            Close(true);
            onConfirm?.Invoke();
        }

        /// <summary>关闭：仅关闭窗口，不执行添加侧边栏。</summary>
        public void OnCloseButtonClick()
        {
            Close(true);
        }

        public override void CloseByGamepadB()
        {
            OnCloseButtonClick();
        }

        private void BindButtons()
        {
            CommonButton[] buttons = GetComponentsInChildren<CommonButton>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                CommonButton button = buttons[i];
                if (button == null)
                {
                    continue;
                }

                string buttonName = button.gameObject.name;
                if (buttonName == "StartButton" || buttonName == "确定" || buttonName == "确认")
                {
                    button.m_OnClick.RemoveAllListeners();
                    button.m_OnClick.AddListener(OnConfirmButtonClick);
                }
                else if (buttonName == "CloseButton" || buttonName == "关闭")
                {
                    button.m_OnClick.RemoveAllListeners();
                    button.m_OnClick.AddListener(OnCloseButtonClick);
                }
            }
        }
    }
}
