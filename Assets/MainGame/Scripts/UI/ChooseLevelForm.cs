using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class ChooseLevelForm : UGuiForm
    {
        private struct GameLevelRowData
        {
            public int Id;
            public string Name;
            public string EntityName;
            public int SceneId;
            public int ProcedureId;
        }

        private struct ChapterData
        {
            public int ChapterId;
            public string ChapterName;
            public List<GameLevelRowData> Levels;
        }

        [SerializeField] private CommonButton m_LevelButtonTemplate;
        [SerializeField] private TMP_Text m_ChapterNameText;
        [SerializeField] private ScrollRect m_ChapterList;

        [SerializeField] private CommonButton m_forwardPageButton;
        [SerializeField] private CommonButton m_backwardPageButton;

        private readonly List<CommonButton> m_LevelButtonPool = new List<CommonButton>();
        private readonly List<ChapterData> m_Chapters = new List<ChapterData>();
        private ProcedureMenu m_ProcedureMenu;
        private LayoutElement m_ChapterContentLayoutElement;
        private Coroutine m_AlignChapterListCoroutine;
        private int m_CurrentChapterIndex;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            m_ProcedureMenu = userData as ProcedureMenu;
            if (m_ProcedureMenu == null)
            {
                Log.Error("Choose level form ProcedureMenu is null.");
                return;
            }

            BindPageButtons();
            LoadChaptersFromDataTable();
            m_CurrentChapterIndex = ResolveLastViewedChapterIndex();
            RefreshCurrentChapter();
            GameEntry.UI.OpenPersistentStaminaForm();
        }

        protected override void OnResume()
        {
            base.OnResume();
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            SaveLastViewedChapter();
            StopAlignChapterListCoroutine();
            ResetChapterContentLayoutElement();
            UnbindPageButtons();
            HideAllLevelButtons();
            m_Chapters.Clear();
            m_CurrentChapterIndex = 0;
            m_ProcedureMenu = null;
            GameEntry.UI.ClosePersistentStaminaForm();
            base.OnClose(isShutdown, userData);
        }

        private void SaveLastViewedChapter()
        {
            if (m_Chapters.Count == 0 || m_CurrentChapterIndex < 0 || m_CurrentChapterIndex >= m_Chapters.Count)
            {
                return;
            }

            SettingComponent setting = GameEntry.Setting;
            if (setting == null)
            {
                return;
            }

            int chapterId = m_Chapters[m_CurrentChapterIndex].ChapterId;
            if (setting.GetInt(Constant.Setting.LastViewedChapterId, 0) == chapterId)
            {
                return;
            }

            setting.SetInt(Constant.Setting.LastViewedChapterId, chapterId);
            setting.Save();
        }

        /// <summary>恢复上次查看的章节；对应章节不存在时回退到第一章。</summary>
        private int ResolveLastViewedChapterIndex()
        {
            if (m_Chapters.Count == 0)
            {
                return 0;
            }

            SettingComponent setting = GameEntry.Setting;
            int lastChapterId = setting != null
                ? setting.GetInt(Constant.Setting.LastViewedChapterId, 0)
                : 0;
            if (lastChapterId > 0)
            {
                for (int i = 0; i < m_Chapters.Count; i++)
                {
                    if (m_Chapters[i].ChapterId == lastChapterId)
                    {
                        return i;
                    }
                }
            }

            return 0;
        }

        private void BindPageButtons()
        {
            if (m_forwardPageButton != null)
            {
                m_forwardPageButton.m_OnClick.RemoveListener(OnClickForwardPage);
                m_forwardPageButton.m_OnClick.AddListener(OnClickForwardPage);
            }

            if (m_backwardPageButton != null)
            {
                m_backwardPageButton.m_OnClick.RemoveListener(OnClickBackwardPage);
                m_backwardPageButton.m_OnClick.AddListener(OnClickBackwardPage);
            }
        }

        private void UnbindPageButtons()
        {
            if (m_forwardPageButton != null)
            {
                m_forwardPageButton.m_OnClick.RemoveListener(OnClickForwardPage);
            }

            if (m_backwardPageButton != null)
            {
                m_backwardPageButton.m_OnClick.RemoveListener(OnClickBackwardPage);
            }
        }

        private void OnClickForwardPage()
        {
            if (m_CurrentChapterIndex >= m_Chapters.Count - 1)
            {
                return;
            }

            m_CurrentChapterIndex++;
            RefreshCurrentChapter();
        }

        private void OnClickBackwardPage()
        {
            if (m_CurrentChapterIndex <= 0)
            {
                return;
            }

            m_CurrentChapterIndex--;
            RefreshCurrentChapter();
        }

        private void RefreshCurrentChapter()
        {
            if (m_Chapters.Count == 0)
            {
                HideAllLevelButtons();
                RefreshChapterNameText(string.Empty);
                ResetChapterContentLayoutElement();
                RefreshPageButtons();
                return;
            }

            m_CurrentChapterIndex = Mathf.Clamp(m_CurrentChapterIndex, 0, m_Chapters.Count - 1);
            ChapterData chapter = m_Chapters[m_CurrentChapterIndex];
            RefreshChapterNameText(chapter.ChapterName);

            List<GameLevelRowData> levelRows = chapter.Levels;
            for (int i = 0; i < levelRows.Count; i++)
            {
                GameLevelRowData level = levelRows[i];
                CommonButton button = GetOrCreateLevelButton(i);
                if (button == null)
                {
                    Log.Warning("Can not create level button for id '{0}'.", level.Id);
                    continue;
                }

                ConfigureLevelButton(button, level);
            }

            for (int i = levelRows.Count; i < m_LevelButtonPool.Count; i++)
            {
                HideLevelButton(m_LevelButtonPool[i]);
            }

            RequestAlignChapterListContent();
            RefreshPageButtons();
            SaveLastViewedChapter();
        }

        private void RefreshChapterNameText(string chapterName)
        {
            if (m_ChapterNameText == null)
            {
                return;
            }

            m_ChapterNameText.text = string.IsNullOrEmpty(chapterName)
                ? string.Empty
                : ResolveLocalizedText(chapterName);
        }

        private void RefreshPageButtons()
        {
            bool hasChapters = m_Chapters.Count > 0;
            if (m_backwardPageButton != null)
            {
                m_backwardPageButton.gameObject.SetActive(hasChapters);
                SetPageButtonInteractable(m_backwardPageButton, hasChapters && m_CurrentChapterIndex > 0);
            }

            if (m_forwardPageButton != null)
            {
                m_forwardPageButton.gameObject.SetActive(hasChapters);
                SetPageButtonInteractable(m_forwardPageButton, hasChapters && m_CurrentChapterIndex < m_Chapters.Count - 1);
            }
        }

        private static void SetPageButtonInteractable(CommonButton button, bool interactable)
        {
            if (button == null)
            {
                return;
            }

            CanvasGroup canvasGroup = button.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.interactable = interactable;
                canvasGroup.blocksRaycasts = interactable;
            }

            button.RefreshVisualState();
        }

        private void RequestAlignChapterListContent()
        {
            StopAlignChapterListCoroutine();
            m_AlignChapterListCoroutine = StartCoroutine(AlignChapterListContentCoroutine());
        }

        private void StopAlignChapterListCoroutine()
        {
            if (m_AlignChapterListCoroutine == null)
            {
                return;
            }

            StopCoroutine(m_AlignChapterListCoroutine);
            m_AlignChapterListCoroutine = null;
        }

        private IEnumerator AlignChapterListContentCoroutine()
        {
            yield return null;
            ApplyChapterListContentAlignment();
            yield return null;
            ApplyChapterListContentAlignment();
            m_AlignChapterListCoroutine = null;
        }

        private void ApplyChapterListContentAlignment()
        {
            if (m_ChapterList == null || m_ChapterList.content == null || m_ChapterList.viewport == null)
            {
                return;
            }

            RectTransform content = m_ChapterList.content;
            RectTransform viewport = m_ChapterList.viewport;
            LayoutElement layoutElement = GetChapterContentLayoutElement(content);

            layoutElement.minHeight = 0f;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();

            float gridHeight = content.rect.height;
            float viewportHeight = viewport.rect.height;
            if (viewportHeight <= 0f)
            {
                return;
            }

            content.anchoredPosition = Vector2.zero;

            if (gridHeight <= viewportHeight)
            {
                layoutElement.minHeight = viewportHeight;
            }
            else
            {
                layoutElement.minHeight = 0f;
                m_ChapterList.verticalNormalizedPosition = 1f;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            m_ChapterList.horizontalNormalizedPosition = 0f;
        }

        private LayoutElement GetChapterContentLayoutElement(RectTransform content)
        {
            if (m_ChapterContentLayoutElement != null)
            {
                return m_ChapterContentLayoutElement;
            }

            m_ChapterContentLayoutElement = content.GetComponent<LayoutElement>();
            if (m_ChapterContentLayoutElement == null)
            {
                m_ChapterContentLayoutElement = content.gameObject.AddComponent<LayoutElement>();
            }

            return m_ChapterContentLayoutElement;
        }

        private void ResetChapterContentLayoutElement()
        {
            if (m_ChapterContentLayoutElement != null)
            {
                m_ChapterContentLayoutElement.minHeight = 0f;
            }
        }

        private Transform GetChapterListContent()
        {
            if (m_ChapterList == null)
            {
                Log.Warning("Chapter list scroll rect is not assigned.");
                return null;
            }

            return m_ChapterList.content;
        }

        private CommonButton GetOrCreateLevelButton(int index)
        {
            Transform content = GetChapterListContent();
            if (content == null || m_LevelButtonTemplate == null)
            {
                return null;
            }

            while (m_LevelButtonPool.Count <= index)
            {
                if (m_LevelButtonPool.Count == 0)
                {
                    m_LevelButtonTemplate.transform.SetParent(content, false);
                    m_LevelButtonPool.Add(m_LevelButtonTemplate);
                    continue;
                }

                GameObject buttonGo = Instantiate(m_LevelButtonTemplate.gameObject, content);
                buttonGo.name = string.Format("LevelButton_{0}", m_LevelButtonPool.Count + 1);
                m_LevelButtonPool.Add(buttonGo.GetOrAddComponent<CommonButton>());
            }

            return m_LevelButtonPool[index];
        }

        private void ConfigureLevelButton(CommonButton button, GameLevelRowData level)
        {
            button.gameObject.SetActive(true);
            button.m_OnClick.RemoveAllListeners();

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);

            // EntityName 留空表示关卡尚未制作完成，点击仅提示敬请期待，不走进关逻辑。
            if (string.IsNullOrEmpty(level.EntityName))
            {
                if (label != null)
                {
                    label.text = ResolveLevelDisplayName(level);
                }

                button.m_OnClick.AddListener(OnClickUnavailableLevel);
                return;
            }

            string displayName;
            ProcedureEnum procedureEnum;
            string sceneName;
            bool isValid = TryResolveLevelEntry(level, out displayName, out procedureEnum, out sceneName);

            if (label != null)
            {
                label.text = displayName;
            }

            if (isValid)
            {
                int levelId = level.Id;
                button.m_OnClick.AddListener(() => OnClickLevel(levelId, procedureEnum, sceneName));
            }
        }

        private string ResolveLevelDisplayName(GameLevelRowData level)
        {
            if (level.Id <= 0)
            {
                return "未配置关卡";
            }

            return string.IsNullOrEmpty(level.Name)
                ? string.Format("关卡{0}", level.Id)
                : ResolveLocalizedText(level.Name);
        }

        private bool TryResolveLevelEntry(GameLevelRowData level, out string displayName, out ProcedureEnum procedureEnum, out string sceneName)
        {
            displayName = "未配置关卡";
            procedureEnum = ProcedureEnum.Unknown;
            sceneName = string.Empty;

            if (level.Id <= 0)
            {
                return false;
            }

            displayName = ResolveLevelDisplayName(level);
            procedureEnum = (ProcedureEnum)level.ProcedureId;
            if (procedureEnum == ProcedureEnum.Unknown || procedureEnum == ProcedureEnum.菜单流程)
            {
                Log.Warning("GameLevel '{0}' has invalid procedure id '{1}'.", level.Id, level.ProcedureId);
                return false;
            }

            DRScene drScene = GameEntry.DataTable.GetDataRow<DRScene>(level.SceneId);
            if (drScene == null || string.IsNullOrEmpty(drScene.AssetName))
            {
                Log.Warning("GameLevel '{0}' can not resolve scene id '{1}'.", level.Id, level.SceneId);
                return false;
            }

            sceneName = drScene.AssetName;
            return true;
        }

        private void LoadChaptersFromDataTable()
        {
            m_Chapters.Clear();

            DRGameLevel[] drGameLevels = GameEntry.DataTable.GetDataTable<DRGameLevel>().GetAllDataRows();
            if (drGameLevels == null || drGameLevels.Length == 0)
            {
                Log.Warning("GameLevel data table not found or has no rows.");
                return;
            }

            Dictionary<int, ChapterData> chapterMap = new Dictionary<int, ChapterData>();
            for (int i = 0; i < drGameLevels.Length; i++)
            {
                DRGameLevel row = drGameLevels[i];
                if (row == null)
                {
                    continue;
                }

                ChapterData chapter;
                if (!chapterMap.TryGetValue(row.ChapterId, out chapter))
                {
                    chapter = new ChapterData
                    {
                        ChapterId = row.ChapterId,
                        ChapterName = row.ChapterName,
                        Levels = new List<GameLevelRowData>()
                    };
                    chapterMap.Add(row.ChapterId, chapter);
                }

                chapter.Levels.Add(new GameLevelRowData
                {
                    Id = row.Id,
                    Name = row.Name,
                    EntityName = row.EntityName,
                    SceneId = row.SceneId,
                    ProcedureId = row.ProcedureId
                });
            }

            foreach (KeyValuePair<int, ChapterData> pair in chapterMap)
            {
                pair.Value.Levels.Sort((left, right) => left.Id.CompareTo(right.Id));
                m_Chapters.Add(pair.Value);
            }

            m_Chapters.Sort((left, right) => left.ChapterId.CompareTo(right.ChapterId));
        }

        private void OnClickUnavailableLevel()
        {
            string message = GameEntry.Localization != null
                ? GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.敬请期待)
                : null;
            if (string.IsNullOrEmpty(message))
            {
                message = UITranslationEnum.敬请期待.ToString();
            }

            if (GameEntry.UI != null)
            {
                GameEntry.UI.OpenLogForm(message);
            }
        }

        private void OnClickLevel(int levelId, ProcedureEnum procedureEnum, string sceneName)
        {
            if (m_ProcedureMenu == null)
            {
                Log.Error("Choose level form ProcedureMenu is null.");
                return;
            }

            if (!GameEntry.BuiltinData.HasEnoughStaminaForLevel(levelId))
            {
                int required = ResolveLevelStaminaCost(levelId);
                Log.Warning("体力不足，无法进入关卡。required={0}", required);
                if (GameEntry.Platform != null)
                {
                    GameEntry.Platform.HandleInsufficientStamina(required, () => TryEnterLevelAfterStaminaResolved(levelId, procedureEnum, sceneName));
                }
                else if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("体力不足，无法进入关卡。");
                }

                return;
            }

            EnterSelectedLevel(levelId, procedureEnum, sceneName);
        }

        private void TryEnterLevelAfterStaminaResolved(int levelId, ProcedureEnum procedureEnum, string sceneName)
        {
            if (m_ProcedureMenu == null)
            {
                return;
            }

            if (!GameEntry.BuiltinData.HasEnoughStaminaForLevel(levelId))
            {
                Log.Warning("体力仍不足，无法进入关卡。");
                if (GameEntry.UI != null)
                {
                    GameEntry.UI.OpenLogForm("体力不足，无法进入关卡。");
                }

                return;
            }

            EnterSelectedLevel(levelId, procedureEnum, sceneName);
        }

        private void EnterSelectedLevel(int levelId, ProcedureEnum procedureEnum, string sceneName)
        {
            Log.Info("Click level id={0} {1} {2}.", levelId, procedureEnum, sceneName);

            GameEntry.BuiltinData.SetCurrentLevelId(levelId);
            m_ProcedureMenu.StartGame(procedureEnum, sceneName);
        }

        private static int ResolveLevelStaminaCost(int levelId)
        {
            DRGameLevel row = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            return row != null ? Mathf.Max(0, row.Stamina) : 0;
        }

        private string ResolveLocalizedText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return key;
            }

            return GameEntry.Localization.GetUITranslationString(key);
        }

        private static void HideLevelButton(CommonButton button)
        {
            if (button == null)
            {
                return;
            }

            button.m_OnClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }

        private void HideAllLevelButtons()
        {
            for (int i = 0; i < m_LevelButtonPool.Count; i++)
            {
                HideLevelButton(m_LevelButtonPool[i]);
            }
        }

        public void FullStamina()
        {
            GameEntry.BuiltinData.RefillStaminaToMax();
        }
    }
}
