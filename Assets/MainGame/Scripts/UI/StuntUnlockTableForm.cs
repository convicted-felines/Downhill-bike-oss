using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 游戏内特技解锁表与成就列表。未解锁/未获得项的名称等字段显示为问号。
    /// 列表为固定行高的虚拟滚动，仅实例化视口附近若干行。
    /// </summary>
    public class StuntUnlockTableForm : UGuiForm
    {
        private enum DisplayTab
        {
            Stunt,
            Achievement,
        }

        /// <summary>本次运行内记住最后查看的标签页，关闭窗口后再打开仍保持。</summary>
        private static DisplayTab s_SessionDisplayTab = DisplayTab.Stunt;

        [Header("运行时列表")]
        [Tooltip("特技解锁列表 ScrollRect，运行时会把特技单元复制到 content 下。")]
        [SerializeField] private ScrollRect m_StuntList;
        [Tooltip("特技单元模板，需放在列表 content 下或任意可 Instantiate 的位置。模板根上须有 StuntUnlockTableRowView 并拖好三处文本。模板本身会在运行时隐藏。")]
        [SerializeField] private RectTransform m_StuntUnitTemplate;
        [Tooltip("可选：无数据或配置错误时显示的文本。")]
        [SerializeField] private TMP_Text m_EmptyText;
        [SerializeField] [Tooltip("虚拟列表行高；≤0 时用模板 RectTransform 高度或默认 202。")]
        private float m_VirtualRowHeight;
        [SerializeField] [Tooltip("Vertical_Right 轴每满量程每秒列表 verticalNormalizedPosition 变化量；用于手柄右摇杆上下滑动列表。")]
        private float m_ListJoystickScrollPerSecond = 0.85f;

        private readonly List<RectTransform> m_CellPool = new List<RectTransform>();
        private readonly List<int> m_CellLastDataIndex = new List<int>();
        private List<BuiltinDataComponent.StuntUnlockTableRow> m_CachedStuntRows;
        private List<BuiltinDataComponent.AchievementUnlockTableRow> m_CachedAchievementRows;
        private DisplayTab m_CurrentTab;
        private int m_VirtualTotalCount;
        private float m_ActiveRowHeight;
        private RectTransform m_RowStorageRoot;
        private VerticalLayoutGroup m_ListContentVerticalLayout;
        private ContentSizeFitter m_ListContentSizeFitter;
        private UnityAction<Vector2> m_OnScrollValueChanged;
        private bool m_ScrollVirtualBound;
        /// <summary>打开时若游戏尚未暂停则由本窗口负责暂停，关闭时才 Resume；从设置等已暂停界面叠开时不抢 Resume。</summary>
        private bool m_ResumeGameOnClose;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            HideTemplate();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            m_CurrentTab = s_SessionDisplayTab;
            RefreshRows();

            // 与 GameSettingForm 一致：PauseGame 不会停 AudioSource，须主动停玩法循环音。
            m_ResumeGameOnClose = !GameEntry.Base.IsGamePaused;
            GameEntry.Base.PauseGame();
            GameplaySoundUtility.StopAllLoops();
        }

        protected override void OnResume()
        {
            base.OnResume();
            RefreshRows();
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            ReleaseVirtualList();
            base.OnClose(isShutdown, userData);
        }

        public void RefreshRows()
        {
            if (m_CurrentTab == DisplayTab.Achievement)
            {
                RefreshAchievementRows();
                return;
            }

            RefreshStuntRows();
        }

        public void OnClickShowStunts()
        {
            if (m_CurrentTab == DisplayTab.Stunt)
            {
                return;
            }

            m_CurrentTab = DisplayTab.Stunt;
            s_SessionDisplayTab = DisplayTab.Stunt;
            RefreshRows();
        }

        public void OnClickShowAchievements()
        {
            if (m_CurrentTab == DisplayTab.Achievement)
            {
                return;
            }

            m_CurrentTab = DisplayTab.Achievement;
            s_SessionDisplayTab = DisplayTab.Achievement;
            RefreshRows();
        }

        public void OnClickClose()
        {
            if (m_ResumeGameOnClose)
            {
                GameEntry.Base.ResumeGame();
            }

            m_ResumeGameOnClose = false;
            Close();
        }

        public override void CloseByGamepadB()
        {
            OnClickClose();
        }

#if UNITY_2017_3_OR_NEWER
        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#else
        protected internal override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#endif
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            // 本窗口 OnOpen 会 PauseGame，elapseSeconds 为 0，须用真实时间驱动列表滑动。
            UpdateListJoystickScroll(realElapseSeconds);
        }

        /// <summary>
        /// 右摇杆上下滑动当前特技/成就列表（与商店列表一致）。
        /// 使用真实流逝时间，以便在 PauseGame 后仍可滑动。
        /// </summary>
        private void UpdateListJoystickScroll(float realElapseSeconds)
        {
            if (GameEntry.Control == null || realElapseSeconds <= 0f)
            {
                return;
            }

            if (m_StuntList == null || !m_StuntList.vertical)
            {
                return;
            }

            float vertical = GameEntry.Control.GetInputAxis("Vertical_Right");
            if (Mathf.Abs(vertical) <= 0.15f)
            {
                return;
            }

            float next = m_StuntList.verticalNormalizedPosition
                + vertical * m_ListJoystickScrollPerSecond * realElapseSeconds;
            m_StuntList.verticalNormalizedPosition = Mathf.Clamp01(next);
        }

        private void RefreshStuntRows()
        {
            ReleaseVirtualList();
            HideTemplate();

            if (!ValidateReferences())
            {
                SetEmptyText("特技解锁表 UI 未就绪（检查 ScrollRect、模板及模板上的 StuntUnlockTableRowView）");
                return;
            }

            if (GameEntry.BuiltinData == null)
            {
                SetEmptyText("特技数据未初始化");
                return;
            }

            List<BuiltinDataComponent.StuntUnlockTableRow> rows = GameEntry.BuiltinData.BuildStuntUnlockTableRows();
            if (rows == null || rows.Count == 0)
            {
                SetEmptyText("暂无特技配置");
                return;
            }

            m_CachedStuntRows = rows;
            SetupVirtualList(rows.Count);
        }

        private void RefreshAchievementRows()
        {
            ReleaseVirtualList();
            HideTemplate();

            if (!ValidateReferences())
            {
                SetEmptyText("成就列表 UI 未就绪（检查 ScrollRect、模板及模板上的 StuntUnlockTableRowView）");
                return;
            }

            if (GameEntry.BuiltinData == null)
            {
                SetEmptyText("成就数据未初始化");
                return;
            }

            List<BuiltinDataComponent.AchievementUnlockTableRow> rows = GameEntry.BuiltinData.BuildAchievementUnlockTableRows();
            if (rows == null || rows.Count == 0)
            {
                SetEmptyText("暂无成就配置");
                return;
            }

            m_CachedAchievementRows = rows;
            SetupVirtualList(rows.Count);
        }

        private void SetupVirtualList(int rowCount)
        {
            SetEmptyText(null);
            ResetListScrollPosition();

            RectTransform content = m_StuntList.content;
            m_VirtualTotalCount = rowCount;
            m_ActiveRowHeight = ResolveRowHeight();

            float viewH = GetViewportHeight();
            int poolSize = ComputeVirtualPoolSize(viewH, m_ActiveRowHeight, rowCount);
            EnsureCellPool(poolSize);
            ApplyVirtualContentHeight(content, rowCount, m_ActiveRowHeight);

            ResetCellIndexCaches();
            RefreshVirtualCells();
            BindScrollVirtual();
        }

        private void ResetListScrollPosition()
        {
            if (m_StuntList != null)
            {
                m_StuntList.verticalNormalizedPosition = 1f;
            }
        }

        private void ReleaseVirtualList()
        {
            UnbindScrollVirtual();
            m_CachedStuntRows = null;
            m_CachedAchievementRows = null;
            m_VirtualTotalCount = 0;
            m_ActiveRowHeight = 0f;
            ParkAllCells();
        }

        private RectTransform GetOrCreateRowStorageRoot()
        {
            if (m_RowStorageRoot != null)
            {
                return m_RowStorageRoot;
            }

            var go = new GameObject("StuntUnlockTableForm_RowStorage", typeof(RectTransform));
            m_RowStorageRoot = go.GetComponent<RectTransform>();
            m_RowStorageRoot.SetParent(transform, false);
            m_RowStorageRoot.localScale = Vector3.one;
            m_RowStorageRoot.anchorMin = Vector2.zero;
            m_RowStorageRoot.anchorMax = Vector2.one;
            m_RowStorageRoot.offsetMin = Vector2.zero;
            m_RowStorageRoot.offsetMax = Vector2.zero;
            go.SetActive(false);
            return m_RowStorageRoot;
        }

        private void EnsureCellPool(int poolSize)
        {
            if (m_StuntUnitTemplate == null)
            {
                return;
            }

            if (poolSize < 0)
            {
                poolSize = 0;
            }

            RectTransform storage = GetOrCreateRowStorageRoot();
            while (m_CellPool.Count > poolSize)
            {
                int last = m_CellPool.Count - 1;
                RectTransform rt = m_CellPool[last];
                m_CellPool.RemoveAt(last);
                if (m_CellLastDataIndex.Count > 0)
                {
                    m_CellLastDataIndex.RemoveAt(m_CellLastDataIndex.Count - 1);
                }

                if (rt != null)
                {
                    Destroy(rt.gameObject);
                }
            }

            while (m_CellPool.Count < poolSize)
            {
                RectTransform newRow = Instantiate(m_StuntUnitTemplate, storage, false);
                newRow.gameObject.SetActive(false);
                m_CellPool.Add(newRow);
                m_CellLastDataIndex.Add(-1);
            }
        }

        private void ParkAllCells()
        {
            RectTransform storage = GetOrCreateRowStorageRoot();
            for (int i = 0; i < m_CellPool.Count; i++)
            {
                RectTransform rt = m_CellPool[i];
                if (rt != null)
                {
                    rt.SetParent(storage, false);
                    rt.gameObject.SetActive(false);
                }

                if (i < m_CellLastDataIndex.Count)
                {
                    m_CellLastDataIndex[i] = -1;
                }
            }
        }

        private float ResolveRowHeight()
        {
            if (m_VirtualRowHeight > 0.5f)
            {
                return m_VirtualRowHeight;
            }

            if (m_StuntUnitTemplate != null && m_StuntUnitTemplate.rect.height > 0.5f)
            {
                return m_StuntUnitTemplate.rect.height;
            }

            return 202f;
        }

        private float GetViewportHeight()
        {
            if (m_StuntList == null)
            {
                return 400f;
            }

            RectTransform viewport = m_StuntList.viewport != null ? m_StuntList.viewport : (RectTransform)m_StuntList.transform;
            float h = viewport.rect.height;
            if (h < 1f)
            {
                return 400f;
            }

            return h;
        }

        private static int ComputeVirtualPoolSize(float viewportHeight, float rowHeight, int dataCount)
        {
            if (rowHeight < 0.01f)
            {
                rowHeight = 100f;
            }

            if (dataCount <= 0)
            {
                return 0;
            }

            int visible = Mathf.CeilToInt(viewportHeight / rowHeight) + 3;
            int pool = Mathf.Max(8, visible);
            return Mathf.Min(pool, dataCount + 2);
        }

        private void PrepareListContentForVirtualLayout(RectTransform content)
        {
            if (content == null)
            {
                return;
            }

            if (m_ListContentVerticalLayout == null)
            {
                m_ListContentVerticalLayout = content.GetComponent<VerticalLayoutGroup>();
            }

            if (m_ListContentVerticalLayout != null)
            {
                m_ListContentVerticalLayout.enabled = false;
            }

            if (m_ListContentSizeFitter == null)
            {
                m_ListContentSizeFitter = content.GetComponent<ContentSizeFitter>();
            }

            if (m_ListContentSizeFitter != null)
            {
                m_ListContentSizeFitter.enabled = false;
            }
        }

        private void ApplyVirtualContentHeight(RectTransform content, int itemCount, float rowHeight)
        {
            if (content == null)
            {
                return;
            }

            PrepareListContentForVirtualLayout(content);
            float viewH = GetViewportHeight();
            float totalH = Mathf.Max(viewH, itemCount * rowHeight);
            content.sizeDelta = new Vector2(content.sizeDelta.x, totalH);
        }

        private static void LayoutVirtualListCell(RectTransform cell, int dataIndex, float rowHeight, RectTransform content)
        {
            if (cell == null || content == null)
            {
                return;
            }

            cell.SetParent(content, false);
            cell.anchorMin = new Vector2(0f, 1f);
            cell.anchorMax = new Vector2(1f, 1f);
            cell.pivot = new Vector2(0.5f, 1f);
            cell.sizeDelta = new Vector2(0f, rowHeight);
            cell.anchoredPosition = new Vector2(0f, -dataIndex * rowHeight);
        }

        private void ResetCellIndexCaches()
        {
            for (int i = 0; i < m_CellLastDataIndex.Count; i++)
            {
                m_CellLastDataIndex[i] = -1;
            }
        }

        private void BindScrollVirtual()
        {
            if (m_StuntList == null || m_ScrollVirtualBound)
            {
                return;
            }

            m_OnScrollValueChanged = _ => RefreshVirtualCells();
            m_StuntList.onValueChanged.AddListener(m_OnScrollValueChanged);
            m_ScrollVirtualBound = true;
        }

        private void UnbindScrollVirtual()
        {
            if (m_StuntList != null && m_OnScrollValueChanged != null)
            {
                m_StuntList.onValueChanged.RemoveListener(m_OnScrollValueChanged);
            }

            m_OnScrollValueChanged = null;
            m_ScrollVirtualBound = false;
        }

        private void RefreshVirtualCells()
        {
            if (m_StuntList == null || m_StuntList.content == null || m_VirtualTotalCount <= 0)
            {
                return;
            }

            if (m_CurrentTab == DisplayTab.Achievement)
            {
                if (m_CachedAchievementRows == null)
                {
                    return;
                }
            }
            else if (m_CachedStuntRows == null)
            {
                return;
            }

            RectTransform viewport = m_StuntList.viewport != null ? m_StuntList.viewport : (RectTransform)m_StuntList.transform;
            float viewH = viewport.rect.height;
            if (viewH < 1f)
            {
                viewH = GetViewportHeight();
            }

            float rowH = m_ActiveRowHeight > 0.5f ? m_ActiveRowHeight : ResolveRowHeight();
            int total = m_VirtualTotalCount;
            RectTransform content = m_StuntList.content;
            float scrollable = Mathf.Max(0f, content.rect.height - viewH);
            float offsetFromTop = (1f - m_StuntList.verticalNormalizedPosition) * scrollable;
            int first = Mathf.FloorToInt(offsetFromTop / rowH);
            if (first < 0)
            {
                first = 0;
            }

            if (total > 0 && first >= total)
            {
                first = total - 1;
            }

            for (int i = 0; i < m_CellPool.Count; i++)
            {
                int dataIdx = first + i;
                RectTransform rowRt = m_CellPool[i];
                if (rowRt == null)
                {
                    continue;
                }

                if (dataIdx < 0 || dataIdx >= total)
                {
                    rowRt.gameObject.SetActive(false);
                    continue;
                }

                if (!rowRt.TryGetComponent(out StuntUnlockTableRowView rowView))
                {
                    Log.Warning("特技单元缺少 StuntUnlockTableRowView，跳过该池位。");
                    rowRt.gameObject.SetActive(false);
                    continue;
                }

                rowRt.gameObject.SetActive(true);
                LayoutVirtualListCell(rowRt, dataIdx, rowH, content);

                if (i < m_CellLastDataIndex.Count && m_CellLastDataIndex[i] != dataIdx)
                {
                    m_CellLastDataIndex[i] = dataIdx;
                    if (m_CurrentTab == DisplayTab.Achievement)
                    {
                        rowView.SetAchievementRow(m_CachedAchievementRows[dataIdx]);
                    }
                    else
                    {
                        rowView.SetRow(m_CachedStuntRows[dataIdx]);
                    }
                }
            }
        }

        private bool ValidateReferences()
        {
            if (m_StuntList == null || m_StuntList.content == null || m_StuntUnitTemplate == null)
            {
                return false;
            }

            return m_StuntUnitTemplate.TryGetComponent(out StuntUnlockTableRowView rowView) && rowView.HasAllTextBindings;
        }

        private void HideTemplate()
        {
            if (m_StuntUnitTemplate != null)
            {
                m_StuntUnitTemplate.gameObject.SetActive(false);
            }
        }

        private void SetEmptyText(string text)
        {
            if (m_EmptyText == null)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text);
            m_EmptyText.gameObject.SetActive(show);
            if (show)
            {
                m_EmptyText.text = text;
            }
        }
    }
}
