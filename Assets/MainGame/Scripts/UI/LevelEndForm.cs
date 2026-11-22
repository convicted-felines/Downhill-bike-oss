using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 关卡结束弹窗传入数据。关卡 Id 由弹窗打开时从 BuiltinData 当前关卡信息读取。
    /// </summary>
    public class LevelEndFormData
    {
        /// <summary>当前游戏流程，用于返回主页或重新加载关卡。</summary>
        public ProcedureGame ProcedureGame;

        /// <summary>是否为关卡通关（否则为失败）。</summary>
        public bool IsVictory;
    }

    /// <summary>
    /// 关卡结束弹窗：通关或失败后展示结果，并提供返回主页、下一关、再试一次入口。
    /// 按钮文案由 UGuiForm 按子物体名称走 UITranslation 自动翻译，此处不再覆盖。
    /// </summary>
    public class LevelEndForm : UGuiForm
    {
        [SerializeField] private TMPro.TMP_Text m_TitleText;
        [SerializeField] private TMPro.TMP_Text m_LevelNameText;
        [SerializeField] private GameObject m_NextLevelButton;
        [SerializeField] private GameObject m_RetryButton;

        private ProcedureGame m_ProcedureGame;
        private int m_LevelId;
        private bool m_IsVictory;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            var data = userData as LevelEndFormData;
            if (data == null)
            {
                Log.Warning("LevelEndForm open with invalid userData.");
                return;
            }

            m_ProcedureGame = data.ProcedureGame;
            m_IsVictory = data.IsVictory;
            m_LevelId = GameEntry.BuiltinData.GetCurrentLevelId();

            GameEntry.Base.GameSpeed = 0.5f;

            if (m_TitleText != null)
            {
                m_TitleText.text = m_IsVictory ? "关卡通过" : "关卡失败";
            }

            if (m_NextLevelButton != null)
            {
                m_NextLevelButton.SetActive(CanEnterLevel(m_LevelId + 1));
            }

            if (m_RetryButton != null)
            {
                m_RetryButton.SetActive(!m_IsVictory);
            }

            string levelName = ResolveLevelName(m_LevelId);
            if (m_IsVictory)
            {
                ApplyVictorySettlement(m_LevelId);
            }

            GameEntry.BuiltinData.SetCurrentLevelId(0);

            if (m_LevelNameText != null)
            {
                m_LevelNameText.text = string.IsNullOrEmpty(levelName)
                    ? (m_LevelId > 0 ? string.Format("关卡 {0}", m_LevelId) : (m_IsVictory ? "完成" : string.Empty))
                    : levelName;
            }
        }

        public void BackToMenu()
        {
            if (m_ProcedureGame == null)
            {
                return;
            }

            Close(true);
            m_ProcedureGame.BackToMenu();
        }

        public override void CloseByGamepadB()
        {
            BackToMenu();
        }

        public void OnNextLevel()
        {
            if (m_ProcedureGame == null || m_LevelId <= 0)
            {
                return;
            }

            int targetLevelId = m_LevelId + 1;
            Close(true);

            if (!m_ProcedureGame.TryStartLevel(targetLevelId))
            {
                Log.Warning("LevelEndForm failed to start level {0}.", targetLevelId);
                GameEntry.UI.OpenLogForm("下一关暂不可用。");
            }
        }

        public void OnRetry()
        {
            if (m_ProcedureGame == null || m_LevelId <= 0)
            {
                return;
            }

            Close(true);

            if (!m_ProcedureGame.TryStartLevel(m_LevelId))
            {
                Log.Warning("LevelEndForm failed to restart level {0}.", m_LevelId);
                GameEntry.UI.OpenLogForm("无法重新加载关卡。");
            }
        }

        private static bool CanEnterLevel(int levelId)
        {
            if (levelId <= 0)
            {
                return false;
            }

            DRGameLevel drLevel = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            if (drLevel == null || string.IsNullOrEmpty(drLevel.EntityName))
            {
                return false;
            }

            ProcedureEnum procedureEnum = (ProcedureEnum)drLevel.ProcedureId;
            if (procedureEnum == ProcedureEnum.Unknown || procedureEnum == ProcedureEnum.菜单流程)
            {
                return false;
            }

            DRScene drScene = GameEntry.DataTable.GetDataRow<DRScene>(drLevel.SceneId);
            return drScene != null && !string.IsNullOrEmpty(drScene.AssetName);
        }

        private static string ResolveLevelName(int levelId)
        {
            if (levelId <= 0)
            {
                return null;
            }

            DRGameLevel drLevel = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            return drLevel != null ? drLevel.Name : null;
        }

        private void ApplyVictorySettlement(int levelId)
        {
            if (levelId <= 0)
            {
                return;
            }

            int baseGold = m_ProcedureGame != null ? Mathf.Max(0, m_ProcedureGame.ConfigGoldReward) : 0;
            int settlementGold = GameEntry.BuiltinData != null
                ? GameEntry.BuiltinData.ResolveLevelSettlementGold(true, baseGold)
                : baseGold;
            if (settlementGold > 0)
            {
                GameEntry.Setting.AddGameGold(settlementGold);
            }

            GameEntry.Setting.MarkLevelCompleted(levelId);
        }
    }
}
