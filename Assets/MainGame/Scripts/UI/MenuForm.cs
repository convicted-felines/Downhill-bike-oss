using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class MenuForm : UGuiForm
    {
        [SerializeField] private TMP_Text m_GoldText;

        private ProcedureMenu m_procedureMenu;

        private bool m_canStartGame = false;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            m_canStartGame = false;
            m_procedureMenu = userData as ProcedureMenu;
            if (m_procedureMenu == null)
            {
                Log.Error("Menu form ProcedureMain is null.");
                return;
            }

            m_canStartGame = true;
            RefreshGoldDisplay();
        }

        protected override void OnResume()
        {
            base.OnResume();
            RefreshGoldDisplay();
        }

        /// <summary>
        /// 从持久化数据刷新金币显示；金币变化不频繁时可在适当时机手动调用。
        /// </summary>
        public void RefreshGoldDisplay()
        {
            if (m_GoldText == null)
            {
                return;
            }

            int gold = GameEntry.Setting.GetGameGold();
            m_GoldText.text = string.Format("金币 {0}", gold);
        }

        public void OnClickStartGame()
        {
            if (!m_canStartGame) { return; }

            OpenChooseLevelForm();
        }

        public void OnClickCareerMode()
        {
            if (!m_canStartGame) { return; }

            OpenChooseLevelForm();
        }

        public void OnClickFreeMode()
        {
            if (!m_canStartGame) { return; }
            m_procedureMenu.StartGame(ProcedureEnum.自由模式流程, SceneEnum.自由模式场景);
        }

        public void OnClickSettingBut()
        {
            GameEntry.UI.OpenUIForm(UIFormEnum.主界面设置, this);
            // GameEntry.UI.OpenUIForm(UIFormEnum.游戏内设置窗口, this);
        }

        public void OnClickSuntUnlockButtno()
        {
            GameEntry.UI.OpenUIForm(UIFormEnum.特技解锁窗口,this);
        }

        /// <summary>
        /// 主界面「商店」按钮绑定：打开商店界面。
        /// </summary>
        public void OnClickShop()
        {
            if (!m_canStartGame)
            {
                return;
            }

            GameEntry.UI.OpenUIForm(UIFormEnum.商店窗口, this);
        }

        private void OpenChooseLevelForm()
        {
            // string assetName = AssetUtility.GetUIFormAsset("ChooseLevelForm");
            // if (GameEntry.UI.IsLoadingUIForm(assetName) || GameEntry.UI.HasUIForm(assetName))
            // {
            //     return;
            // }

            // GameEntry.UI.OpenUIForm(assetName, "Default", Constant.AssetPriority.UIFormAsset, false, m_procedureMenu);

            GameEntry.UI.OpenUIForm(UIFormEnum.关卡选择窗口, m_procedureMenu);
        }
    }

}