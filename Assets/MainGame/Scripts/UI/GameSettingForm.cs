using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class GameSettingForm : UGuiForm
    {
        [Header("音量设置")]
        [SerializeField] private Slider m_MusicVolumeSlider = null;
        [SerializeField] private Slider m_SoundVolumeSlider = null;

        [Header("触屏控制")]
        [SerializeField] private Toggle m_TouchControlToggle = null;

        [Header("前进控制")]
        [SerializeField] private Toggle m_JoystickForwardToggle = null;
        [SerializeField] private Toggle m_TriggerForwardToggle = null;

        [Header("自由模式按钮")]
        [SerializeField] private GameObject m_ShopButton = null;
        [SerializeField] private GameObject m_LeaveMiniGameButton = null;

        private bool m_IsRefreshingView = false;
        private bool m_TouchControlAtOpen = false;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            GameEntry.Base.PauseGame();
            GameplaySoundUtility.StopAllLoops();
            RefreshView();
            RefreshFreeModeActionButtons();
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            if (!isShutdown)
            {
                ApplyTouchControlPreferenceIfChanged(switchControlUi: true);
            }

            m_IsRefreshingView = false;
            if (m_JoystickForwardToggle != null)
            {
                m_JoystickForwardToggle.onValueChanged.RemoveListener(OnJoystickForwardToggleChanged);
            }

            if (m_TriggerForwardToggle != null)
            {
                m_TriggerForwardToggle.onValueChanged.RemoveListener(OnTriggerForwardToggleChanged);
            }

            base.OnClose(isShutdown, userData);
        }

        public void CloseSettingForm()
        {
            GameEntry.Base.ResumeGame();
            Close();
        }

        public override void CloseByGamepadB()
        {
            CloseSettingForm();
        }

        private void OnMusicVolumeChanged(float value)
        {
            if (m_IsRefreshingView)
            {
                return;
            }

            GameEntry.Sound.SetVolume("Music", value);
        }

        private void OnSoundVolumeChanged(float value)
        {
            if (m_IsRefreshingView)
            {
                return;
            }

            GameEntry.Sound.SetVolume("Sound", value);
        }



        private void RefreshView()
        {
            m_IsRefreshingView = true;

            if (m_MusicVolumeSlider != null)
            {
                m_MusicVolumeSlider.SetValueWithoutNotify(GameEntry.Sound.GetVolume("Music"));
                m_MusicVolumeSlider.onValueChanged.RemoveAllListeners();
                m_MusicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            }

            if (m_SoundVolumeSlider != null)
            {
                m_SoundVolumeSlider.SetValueWithoutNotify(GameEntry.Sound.GetVolume("Sound"));
                m_SoundVolumeSlider.onValueChanged.RemoveAllListeners();
                m_SoundVolumeSlider.onValueChanged.AddListener(OnSoundVolumeChanged);
            }

            m_TouchControlAtOpen = UIExtension.ResolveUseTouchControl();
            if (m_TouchControlToggle != null)
            {
                m_TouchControlToggle.SetIsOnWithoutNotify(m_TouchControlAtOpen);
            }

            RefreshDriveControlToggles();

            m_IsRefreshingView = false;
        }

        private void RefreshDriveControlToggles()
        {
            bool useJoystickForward = UIExtension.ResolveUseJoystickForwardControl();
            if (m_JoystickForwardToggle != null)
            {
                m_JoystickForwardToggle.onValueChanged.RemoveListener(OnJoystickForwardToggleChanged);
                m_JoystickForwardToggle.SetIsOnWithoutNotify(useJoystickForward);
                m_JoystickForwardToggle.onValueChanged.AddListener(OnJoystickForwardToggleChanged);
            }

            if (m_TriggerForwardToggle != null)
            {
                m_TriggerForwardToggle.onValueChanged.RemoveListener(OnTriggerForwardToggleChanged);
                m_TriggerForwardToggle.SetIsOnWithoutNotify(!useJoystickForward);
                m_TriggerForwardToggle.onValueChanged.AddListener(OnTriggerForwardToggleChanged);
            }
        }

        private void OnJoystickForwardToggleChanged(bool isOn)
        {
            if (m_IsRefreshingView || !isOn)
            {
                return;
            }

            UIExtension.SetUseJoystickForwardControl(true);
            SyncDriveControlTogglePair(true);
        }

        private void OnTriggerForwardToggleChanged(bool isOn)
        {
            if (m_IsRefreshingView || !isOn)
            {
                return;
            }

            UIExtension.SetUseJoystickForwardControl(false);
            SyncDriveControlTogglePair(false);
        }

        private void SyncDriveControlTogglePair(bool useJoystickForward)
        {
            m_IsRefreshingView = true;
            if (m_JoystickForwardToggle != null)
            {
                m_JoystickForwardToggle.SetIsOnWithoutNotify(useJoystickForward);
            }

            if (m_TriggerForwardToggle != null)
            {
                m_TriggerForwardToggle.SetIsOnWithoutNotify(!useJoystickForward);
            }

            m_IsRefreshingView = false;
        }

        /// <summary>
        /// 玩家修改过触屏开关时：写入持久化；需要时切换当前控制 UI。
        /// </summary>
        private void ApplyTouchControlPreferenceIfChanged(bool switchControlUi)
        {
            if (m_TouchControlToggle == null)
            {
                return;
            }

            bool useTouchControl = m_TouchControlToggle.isOn;
            if (useTouchControl == m_TouchControlAtOpen)
            {
                return;
            }

            if (GameEntry.Setting != null)
            {
                GameEntry.Setting.SetBool(Constant.Setting.UseTouchControl, useTouchControl);
                GameEntry.Setting.Save();
            }

            m_TouchControlAtOpen = useTouchControl;

            if (switchControlUi)
            {
                GameEntry.UI.SwitchGameControl(useTouchControl);
            }

            // Log.Info("游戏内设置：触屏控制偏好已更新。useTouch={0}, switchUi={1}", useTouchControl, switchControlUi);
        }

        /// <summary>
        /// 关卡模式：只保留「回到菜单」，隐藏商店与离开游戏。
        /// 自由模式：倒计时小玩法进行中显示「离开游戏」、隐藏商店；否则显示商店、隐藏离开。
        /// </summary>
        private void RefreshFreeModeActionButtons()
        {
            bool isFreeMode = GameEntry.Procedure != null
                && GameEntry.Procedure.CurrentProcedure is Procedure_FreeMode;
            bool leaveMiniGame = isFreeMode && MiniGameCountdownUtility.HasActiveAbortableSession;

            if (m_ShopButton != null)
            {
                m_ShopButton.SetActive(isFreeMode && !leaveMiniGame);
            }

            if (m_LeaveMiniGameButton != null)
            {
                m_LeaveMiniGameButton.SetActive(leaveMiniGame);
            }
        }

        public void OnClickBackToMenu()
        {
            Log.Info("回到主菜单");
            // 回菜单会拆掉控制 UI，只落盘偏好即可。
            ApplyTouchControlPreferenceIfChanged(switchControlUi: false);
            ProcedureGame procedureGame = GameEntry.Procedure.CurrentGameProcedure();
            if (procedureGame != null)
            {
                procedureGame.StartGame(ProcedureEnum.菜单流程, SceneEnum.菜单场景);
            }
        }

        public void OnClickSuntUnlockButtno()
        {
            GameEntry.UI.OpenUIForm(UIFormEnum.特技解锁窗口, this);
        }

        /// <summary>游戏内设置：打开商店（自由模式关内换装等依赖 <see cref="ShopFormGameplayBridge"/>）。</summary>
        public void OnClickShop()
        {
            GameEntry.UI.OpenUIForm(UIFormEnum.商店窗口, this);
        }

        /// <summary>自由模式：主动退出当前倒计时小玩法。</summary>
        public void OnClickLeaveMiniGame()
        {
            MiniGameCountdownUtility.TryAbortActiveSession();
            CloseSettingForm();
        }
    }
}
