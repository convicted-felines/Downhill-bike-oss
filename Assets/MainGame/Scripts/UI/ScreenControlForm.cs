using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{

    public class ScreenControlForm : UGuiForm
    {

        // public void OnPressX()
        // {
        //     Log.Info("OnPressX");
        //     GameEntry.Control.SetInputData(KeyCode.X, KEYACTION.active, InputSourceType.TouchScreen);
        // }
        // public void OnPressY()
        // {
        //     Log.Info("OnPressY");
        //     GameEntry.Control.SetInputData(KeyCode.Y, KEYACTION.active, InputSourceType.TouchScreen);
        // }
        // public void OnPressA()
        // {
        //     Log.Info("OnPressA");
        //     GameEntry.Control.SetInputData(KeyCode.A, KEYACTION.active, InputSourceType.TouchScreen);
        // }
        // public void OnPressB()
        // {
        //     Log.Info("OnPressB");
        //     GameEntry.Control.SetInputData(KeyCode.B, KEYACTION.active, InputSourceType.TouchScreen);
        // }


        public void OnclickPauseButton()
        {
            Log.Info("打开暂停窗口");
            GameEntry.UI.OpenUIForm(UIFormEnum.游戏内设置窗口, this);
        }


    }

}