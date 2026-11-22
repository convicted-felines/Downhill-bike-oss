using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 主界面抖音扩展：分享、添加到侧边栏。与主界面同步开关，不抢手柄导航。
    /// </summary>
    public class MenuForm_DouYinAdditional : UGuiForm
    {
        private const string DefaultShareTitle = "一起来玩速降单车吧！";

        /// <summary>触屏为主，不抢主界面的手柄选中。</summary>
        public override bool CaptureGamepadNavigation => false;

        public override bool CanCloseByGamepadB => false;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            BindButtons();
        }

        /// <summary>主界面「分享」按钮。</summary>
        public void OnClickShare()
        {
            if (GameEntry.Platform == null)
            {
                Log.Warning("[MenuForm_DouYinAdditional] Platform is null.");
                return;
            }

            if (!GameEntry.Platform.TryShare(DefaultShareTitle))
            {
                Log.Warning("[MenuForm_DouYinAdditional] Share failed or unsupported.");
            }
        }

        /// <summary>主界面「添加到侧边栏」按钮：先弹出示例引导，确认后再跳转侧边栏。</summary>
        public void OnClickAddToSidebar()
        {
            if (GameEntry.UI == null)
            {
                Log.Warning("[MenuForm_DouYinAdditional] UI is null.");
                return;
            }

            GameEntry.UI.OpenUIForm(UIFormEnum.抖音添加侧边栏示例, new TTAddSideExampleFormData(ExecuteAddToSidebar));
        }

        /// <summary>确认引导后：调用平台 NavigateToSidebar → TT.NavigateToScene(scene=sidebar)。</summary>
        private void ExecuteAddToSidebar()
        {
            if (GameEntry.Platform == null)
            {
                Log.Warning("[MenuForm_DouYinAdditional] Platform is null.");
                return;
            }

            Log.Info("[MenuForm_DouYinAdditional] Confirm add-to-sidebar, invoke NavigateToSidebar.");
            if (!GameEntry.Platform.TryInvokeCustomFeature(DouYinMiniGamePlatformService.CustomFeatureNavigateToSidebar))
            {
                Log.Warning("[MenuForm_DouYinAdditional] NavigateToSidebar failed or unsupported.");
            }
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
                if (buttonName == "分享")
                {
                    button.m_OnClick.RemoveAllListeners();
                    button.m_OnClick.AddListener(OnClickShare);
                }
                else if (buttonName == "添加侧边栏")
                {
                    button.m_OnClick.RemoveAllListeners();
                    button.m_OnClick.AddListener(OnClickAddToSidebar);
                }
            }
        }
    }
}
