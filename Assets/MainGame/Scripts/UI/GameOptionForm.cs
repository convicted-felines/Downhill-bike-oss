using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class GameOptionForm : UGuiForm
    {
        /// <summary>常驻游戏 Overlay：不抢左摇杆，避免与载具操控冲突。</summary>
        public override bool CaptureGamepadNavigation => false;

        /// <summary>不因手柄 B 关闭，避免误关游戏内快捷入口。</summary>
        public override bool CanCloseByGamepadB => false;

        public void ClickGameSetting()
        {
            Log.Info("点击游戏内设置");
            GameEntry.UI.OpenUIForm(UIFormEnum.游戏内设置窗口, null);
        }

        public void OnClickSuntUnlockButton()
        {
            GameEntry.UI.OpenUIForm(UIFormEnum.特技解锁窗口, this);
        }
    }
}
