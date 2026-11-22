using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 商店界面：单一滑动列表，由 CommonButton 切换车辆 / 角色 / 饰品；切换时回收行并重建当前分类；同一次运行内记住上次查看的分类及各分类滚动位置。
    /// 每类列表 = 配置表商店行（金币/广告可购的始终列出；其余货币仅已拥有后列出）+ 无商店行但已拥有的持有物（如默认车/角色）；展示顺序按对应类型配置表 Id（与 DRShop.GoodsId 一致）升序。
    /// 列表为虚拟滚动：仅保留视口附近若干行实例，数据量再大也不按条数全量实例化。
    /// </summary>
    public class ShopForm : UGuiForm
    {
        #region 序列化字段与运行时状态

        /// <summary>商店分类切换按钮（车辆 / 角色 / 饰品）。</summary>
        [SerializeField] private CommonButton m_ListCategoryButtonBike;
        [SerializeField] private CommonButton m_ListCategoryButtonCyclist;
        [SerializeField] private CommonButton m_ListCategoryButtonAccessory;
        [SerializeField] private ScrollRect m_ListScroll;
        [SerializeField] [Tooltip("商品行模板根物体；须有 ShopListRowTemplateView 并拖好名称 / 价格 / 装备 / 购买（推荐），否则退回按子节点「名称」「价格」「装备」「购买」查找。")]
        private GameObject m_GoodsRowTemplate;

        [SerializeField] [Tooltip("右侧渲染模型用的 RawImage；在此区域水平拖动可旋转展示模型。")]
        private RawImage m_ShopDisplayRawImage;

        [SerializeField] [Tooltip("水平拖动 1 屏幕像素对应绕 Y 轴旋转的角度（度）。")]
        private float m_ShopDisplayYawDegreesPerPixel = 0.35f;

        [SerializeField] [Tooltip("Horizontal_Right 轴每满量程每秒绕 Y 轴旋转的角度（度）；用于手柄右摇杆左右旋转展示模型。")]
        private float m_ShopDisplayYawDegreesPerSecond = 120f;

        [SerializeField] [Tooltip("Vertical_Right 轴每满量程每秒列表 verticalNormalizedPosition 变化量；用于手柄右摇杆上下滑动商品列表。")]
        private float m_ListJoystickScrollPerSecond = 0.85f;

        [SerializeField] [Tooltip("虚拟列表：商店行固定高度（须与「商品单元」预制体行高一致）。≤0 时用模板 RectTransform 或默认 202。")]
        private float m_VirtualShopRowHeight;

        /// <summary>本窗体实例化的商店商品行（虚拟列表池；挂在 <see cref="m_RowStorageRoot"/> 或 content 下）。</summary>
        private readonly List<RectTransform> m_ShopGoodsRows = new List<RectTransform>();

        private ShopVirtualListEntry[] m_VirtualShopEntries;

        private int m_VirtualTotalCount;

        private float m_VirtualActiveRowHeight;

        private readonly List<int> m_ShopVirtualLastDataIndex = new List<int>();

        private VerticalLayoutGroup m_ListContentVerticalLayout;

        private ContentSizeFitter m_ListContentSizeFitter;

        /// <summary>挂在商店界面下的暂存节点：未参与当前列表展示的行父到此并隐藏，下次打开或切换分类时复用。</summary>
        private RectTransform m_RowStorageRoot;

        /// <summary>与 <see cref="ShopListPanelType"/> 枚举顺序一致（0=车辆 … 2=饰品）。</summary>
        private readonly UnityAction[] m_OnListCategoryClickActions = new UnityAction[3];

        private UnityAction<Vector2> m_OnListScrollValueChanged;

        /// <summary>同一次游戏运行内上次查看的分类（关闭界面后再打开仍恢复）。</summary>
        private static ShopListPanelType s_SessionActiveListPanel = ShopListPanelType.Bike;

        /// <summary>同一次游戏运行内各分类列表的 <see cref="ScrollRect.normalizedPosition"/>（关闭界面后再打开仍恢复）。</summary>
        private static readonly Vector2[] s_SessionScrollByPanel =
        {
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
        };

        private Coroutine m_RestoreScrollCoroutine;

        private Coroutine m_ShopDisplayOpenCoroutine;

        private bool m_SuppressScrollPositionSave;

        /// <summary>当前可见列表；仅在切换分类按钮或打开界面时与 UI 同步。</summary>
        private ShopListPanelType m_ActiveListPanel = ShopListPanelType.Bike;

        private int m_ShopDisplayEntityId;

        private ShopDisplayModel m_ShopDisplayModel;

        private bool m_ShopDisplayDragActive;

        private float m_ShopDisplayLastPointerX;

        /// <summary>打开商店前 <see cref="ControlComponent.BlockAllInput"/> 是否为 true，关闭时按需恢复。</summary>
        private bool m_ShopRestoreBlockAllInputOnClose;

        /// <summary>打开商店前游戏是否处于暂停（<see cref="BaseComponent.IsGamePaused"/>），关闭时按需恢复暂停以便关内预览动画播放。</summary>
        private bool m_ShopRestorePausedGameOnClose;

        /// <summary>
        /// 本次打开商店期间右侧 3D 预览用的车手/车辆配置表 Id；未拥有的商品点「装备」仅改预览，
        /// 已拥有时与持久化装备同步写入，另一槽位仍保持本次会话中已选的预览 Id。
        /// </summary>
        private int m_ShopPreviewCyclistTableId;

        private int m_ShopPreviewBikeTableId;

        /// <summary>未拥有饰品点「装备」时的预览列表；null 时右侧饰品与当前预览角色持久化装备一致。</summary>
        private List<int> m_ShopAccessoryPreviewTableIds;

        /// <summary>本次打开商店瞬间的持久化装备快照，用于关闭时判断关内刷新分支。</summary>
        private int m_LoadoutSnapCyclistId;
        private int m_LoadoutSnapBikeId;
        private List<int> m_LoadoutSnapAccessoryIds;

        /// <summary>激励广告购买：用户点击购买后待入库完成时自动装备的商店行 Id；金币购买不走此字段。</summary>
        private int m_PendingAutoEquipShopId;

        private enum ShopListPanelType
        {
            Bike = 0,
            Cyclist = 1,
            Accessory = 2,
        }

        /// <summary>单列虚拟列表的一项：<see cref="DRShop"/> 配置行，或已拥有但 <see cref="DRShop"/> 无对应商品 Id 的持有物。</summary>
        private readonly struct ShopVirtualListEntry
        {
            public readonly DRShop Shop;
            public readonly string OrphanGoodsType;
            public readonly int OrphanGoodsId;

            private ShopVirtualListEntry(DRShop shop, string orphanGoodsType, int orphanGoodsId)
            {
                Shop = shop;
                OrphanGoodsType = orphanGoodsType;
                OrphanGoodsId = orphanGoodsId;
            }

            public static ShopVirtualListEntry FromShopRow(DRShop shop)
            {
                return new ShopVirtualListEntry(shop, null, 0);
            }

            public static ShopVirtualListEntry FromOrphanOwned(string goodsType, int goodsId)
            {
                return new ShopVirtualListEntry(null, goodsType, goodsId);
            }

            public bool IsOrphanOwnedEntry => Shop == null;
        }

        #endregion

        #region Unity 生命周期

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            EnsureGoodsRowTemplates();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            PlayerLoadoutExtension.EnsureDefaults();
            m_LoadoutSnapCyclistId = PlayerLoadoutExtension.GetEquippedCyclistId();
            m_LoadoutSnapBikeId = PlayerLoadoutExtension.GetEquippedBikeId();
            m_LoadoutSnapAccessoryIds = PlayerLoadoutExtension.GetEquippedAccessoryIds(m_LoadoutSnapCyclistId);
            m_ShopPreviewCyclistTableId = m_LoadoutSnapCyclistId;
            m_ShopPreviewBikeTableId = m_LoadoutSnapBikeId;
            m_ShopAccessoryPreviewTableIds = null;
            m_PendingAutoEquipShopId = 0;
            PlayerLoadoutExtension.LoadoutChanged += OnPlayerLoadoutChanged;
            BindListScrollSaver();
            BindListCategoryButtons();
            SelectDefaultListPanel();
            BuildRowsForPanel(m_ActiveListPanel);
            GameEntry.UI.OpenPersistentGoldForm();

            if (GameEntry.Control != null)
            {
                m_ShopRestoreBlockAllInputOnClose = GameEntry.Control.BlockAllInput;
                GameEntry.Control.EnableAllGameControl();
            }

            if (GameEntry.Base != null)
            {
                m_ShopRestorePausedGameOnClose = GameEntry.Base.IsGamePaused;
            }
            else
            {
                m_ShopRestorePausedGameOnClose = false;
            }

            ShopFormGameplayBridge.RaiseShopOpened();

            if (m_ShopRestorePausedGameOnClose)
            {
                GameEntry.Base.ResumeGame();
            }

            StopShopDisplayOpenCoroutine();
            m_ShopDisplayOpenCoroutine = StartCoroutine(CoOpenShopDisplayModelAfterSceneRecycle());
        }

        protected override void OnResume()
        {
            base.OnResume();
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            StopShopDisplayOpenCoroutine();

            PlayerLoadoutExtension.LoadoutChanged -= OnPlayerLoadoutChanged;
            SaveScrollForPanel(m_ActiveListPanel);
            s_SessionActiveListPanel = m_ActiveListPanel;
            StopRestoreScrollCoroutine(releaseSuppress: true);
            UnbindListScrollSaver();
            UnbindListCategoryButtons();
            ParkAllGoodsRows();
            GameEntry.UI.ClosePersistentGoldForm();

            GameEntry.Entity.HideEntity(m_ShopDisplayEntityId);
            m_ShopDisplayModel = null;
            m_ShopDisplayDragActive = false;

            ShopFormGameplayBridge.RaiseShopClosed(new ShopFormGameplayBridge.ShopClosedArgs(ClassifyLoadoutChangeSinceOpen()));

            if (GameEntry.Control != null && m_ShopRestoreBlockAllInputOnClose)
            {
                GameEntry.Control.BlockAllGameConrol();
            }

            if (GameEntry.Base != null && m_ShopRestorePausedGameOnClose)
            {
                GameEntry.Base.PauseGame();
                m_ShopRestorePausedGameOnClose = false;
            }

            base.OnClose(isShutdown, userData);
        }

#if UNITY_2017_3_OR_NEWER
        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#else
        protected internal override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#endif
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            UpdateShopDisplayModelDrag(elapseSeconds);
        }

        #endregion

        #region Shop 关内刷新桥接

        private ShopFormGameplayBridge.ShopLoadoutChangeKind ClassifyLoadoutChangeSinceOpen()
        {
            int c = PlayerLoadoutExtension.GetEquippedCyclistId();
            int b = PlayerLoadoutExtension.GetEquippedBikeId();
            if (c != m_LoadoutSnapCyclistId || b != m_LoadoutSnapBikeId)
            {
                return ShopFormGameplayBridge.ShopLoadoutChangeKind.CyclistOrBike;
            }

            List<int> now = PlayerLoadoutExtension.GetEquippedAccessoryIds(c);
            if (!AccessoryIdListsEqual(now, m_LoadoutSnapAccessoryIds))
            {
                return ShopFormGameplayBridge.ShopLoadoutChangeKind.AccessoriesOnly;
            }

            return ShopFormGameplayBridge.ShopLoadoutChangeKind.None;
        }

        private static bool AccessoryIdListsEqual(List<int> a, List<int> b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a == null || b == null)
            {
                return false;
            }

            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

        #region 显示助手

        private bool HasListScroll()
        {
            // 检查 ScrollRect 和内容区域是否就绪。
            return m_ListScroll != null && m_ListScroll.content != null;
        }

        private RectTransform GetListScrollContent()
        {
            // 读取当前列表滚动内容的 RectTransform。
            return m_ListScroll != null ? m_ListScroll.content : null;
        }

        /// <summary>
        /// 显示展示模特
        /// </summary>
        public void ShowShopDisplayModel()
        {
            m_ShopDisplayEntityId = CommonUtility.PermanentId;
            ShopDisplayModelData data = new ShopDisplayModelData(m_ShopDisplayEntityId, 1) { AssetName = "ShopDisplayModel" };
            GameEntry.Entity.ShowShopDisplayModel(data);
            m_ShopDisplayModel = null;
        }

        private void StopShopDisplayOpenCoroutine()
        {
            if (m_ShopDisplayOpenCoroutine != null)
            {
                StopCoroutine(m_ShopDisplayOpenCoroutine);
                m_ShopDisplayOpenCoroutine = null;
            }
        }

        private IEnumerator CoOpenShopDisplayModelAfterSceneRecycle()
        {
            int waitFrames = ShopFormGameplayBridge.EntityRecycleWaitFrames;
            for (int i = 0; i < waitFrames; i++)
            {
                yield return null;
            }

            ShowShopDisplayModel();
            TryApplyShopDisplayPreview(m_ShopPreviewCyclistTableId, m_ShopPreviewBikeTableId, m_ShopAccessoryPreviewTableIds);
            m_ShopDisplayOpenCoroutine = null;
        }

        private void EnsureShopDisplayModel()
        {
            // 确保当前展示模型引用已缓存。
            if (m_ShopDisplayModel != null)
            {
                return;
            }

            if (GameEntry.Entity == null || !GameEntry.Entity.HasEntity(m_ShopDisplayEntityId))
            {
                return;
            }

            m_ShopDisplayModel = GameEntry.Entity.GetGameEntity(m_ShopDisplayEntityId) as ShopDisplayModel;
        }

        private void UpdateShopDisplayModelDrag(float elapseSeconds)
        {
            // 处理右侧展示模型区域的拖动旋转逻辑。
            UpdateShopJoystickAxes(elapseSeconds);

            if (m_ShopDisplayRawImage == null)
            {
                return;
            }

            EnsureShopDisplayModel();
            if (m_ShopDisplayModel == null)
            {
                return;
            }

            RectTransform rt = m_ShopDisplayRawImage.rectTransform;
            Canvas canvas = m_ShopDisplayRawImage.canvas;
            Camera uiCamera = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                uiCamera = canvas.worldCamera;
            }

            if (PointerInputUtility.TouchCount > 0)
            {
                if (!PointerInputUtility.TryGetTouch(0, out _, out Vector2 screenPos, out TouchPhase phase))
                {
                    return;
                }

                switch (phase)
                {
                    case TouchPhase.Began:
                        if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, uiCamera))
                        {
                            m_ShopDisplayDragActive = true;
                            m_ShopDisplayLastPointerX = screenPos.x;
                        }

                        break;
                    case TouchPhase.Moved:
                        if (m_ShopDisplayDragActive)
                        {
                            float dx = screenPos.x - m_ShopDisplayLastPointerX;
                            m_ShopDisplayLastPointerX = screenPos.x;
                            m_ShopDisplayModel.AddDisplayYawDegrees(-dx * m_ShopDisplayYawDegreesPerPixel);
                        }

                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        m_ShopDisplayDragActive = false;
                        break;
                }

                return;
            }

            Vector2 mousePos = PointerInputUtility.MousePosition;
            if (PointerInputUtility.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(rt, mousePos, uiCamera))
            {
                m_ShopDisplayDragActive = true;
                m_ShopDisplayLastPointerX = mousePos.x;
            }

            if (PointerInputUtility.GetMouseButtonUp(0))
            {
                m_ShopDisplayDragActive = false;
            }

            if (m_ShopDisplayDragActive && PointerInputUtility.GetMouseButton(0))
            {
                float dx = mousePos.x - m_ShopDisplayLastPointerX;
                m_ShopDisplayLastPointerX = mousePos.x;
                m_ShopDisplayModel.AddDisplayYawDegrees(-dx * m_ShopDisplayYawDegreesPerPixel);
            }
        }

        /// <summary>
        /// 右摇杆：左右旋转展示模型，上下滑动当前商品列表。
        /// </summary>
        private void UpdateShopJoystickAxes(float elapseSeconds)
        {
            if (GameEntry.Control == null || elapseSeconds <= 0f)
            {
                return;
            }

            float horizontal = GameEntry.Control.GetInputAxis("Horizontal_Right");
            if (Mathf.Abs(horizontal) > 0.15f)
            {
                EnsureShopDisplayModel();
                if (m_ShopDisplayModel != null)
                {
                    m_ShopDisplayModel.AddDisplayYawDegrees(
                        -horizontal * m_ShopDisplayYawDegreesPerSecond * elapseSeconds);
                }
            }

            float vertical = GameEntry.Control.GetInputAxis("Vertical_Right");
            if (Mathf.Abs(vertical) > 0.15f && m_ListScroll != null && m_ListScroll.vertical)
            {
                float next = m_ListScroll.verticalNormalizedPosition
                    + vertical * m_ListJoystickScrollPerSecond * elapseSeconds;
                m_ListScroll.verticalNormalizedPosition = Mathf.Clamp01(next);
            }
        }

        #endregion

        #region 列表行实例与虚拟滚动池（挂在本界面下复用，不主动 Destroy）

        /// <summary>
        /// 校验模板与滚动区域；模板隐藏。虚拟列表行按需 <see cref="Instantiate"/> 到暂存节点，展示时挂到 <see cref="ScrollRect.content"/>。
        /// </summary>
        private void EnsureGoodsRowTemplates()
        {
            RectTransform listContent = GetListScrollContent();
            if (listContent == null)
            {
                Log.Warning("ShopForm: scroll content not resolved; cannot init goods row templates.");
                return;
            }

            if (m_GoodsRowTemplate == null)
            {
                Log.Warning("ShopForm: GoodsButton template missing for shop list.");
                return;
            }

            m_GoodsRowTemplate.SetActive(false);
            WarnIfShopRowTemplateViewMissing(m_GoodsRowTemplate, "商品单元");
        }

        private static void WarnIfShopRowTemplateViewMissing(GameObject templateRoot, string label)
        {
            if (templateRoot == null)
            {
                return;
            }

            if (!templateRoot.TryGetComponent<ShopListRowTemplateView>(out ShopListRowTemplateView view) || view == null || !view.HasRequiredBindings)
            {
                Log.Warning(
                    "ShopForm: 模板「{0}」缺少 {1} 或未绑定名称/装备，将退回按子物体名称查找。",
                    label,
                    nameof(ShopListRowTemplateView));
            }
        }

        private RectTransform GetOrCreateRowStorageRoot()
        {
            if (m_RowStorageRoot != null)
            {
                return m_RowStorageRoot;
            }

            var go = new GameObject("ShopForm_RowStorage", typeof(RectTransform));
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

        private void EnsureShopGoodsVirtualPool(int poolSize)
        {
            if (m_GoodsRowTemplate == null)
            {
                return;
            }

            if (poolSize < 0)
            {
                poolSize = 0;
            }

            RectTransform storage = GetOrCreateRowStorageRoot();
            while (m_ShopGoodsRows.Count < poolSize)
            {
                GameObject go = Instantiate(m_GoodsRowTemplate, storage, false);
                go.SetActive(false);
                RectTransform rt = go.GetComponent<RectTransform>();
                if (rt == null)
                {
                    Destroy(go);
                    continue;
                }

                m_ShopGoodsRows.Add(rt);
                m_ShopVirtualLastDataIndex.Add(-1);
            }
        }

        private void ParkShopGoodsRows()
        {
            RectTransform storage = GetOrCreateRowStorageRoot();
            for (int i = 0; i < m_ShopGoodsRows.Count; i++)
            {
                RectTransform rt = m_ShopGoodsRows[i];
                if (rt != null)
                {
                    rt.SetParent(storage, false);
                    rt.gameObject.SetActive(false);
                }

                if (i < m_ShopVirtualLastDataIndex.Count)
                {
                    m_ShopVirtualLastDataIndex[i] = -1;
                }
            }
        }

        private void ParkAllGoodsRows()
        {
            ParkShopGoodsRows();
            ClearVirtualListRuntimeData();
        }

        private void ClearVirtualListRuntimeData()
        {
            m_VirtualShopEntries = null;
            m_VirtualTotalCount = 0;
            m_VirtualActiveRowHeight = 0f;
        }

        private float ResolveShopRowHeight()
        {
            if (m_VirtualShopRowHeight > 0.5f)
            {
                return m_VirtualShopRowHeight;
            }

            if (m_GoodsRowTemplate != null)
            {
                RectTransform rt = m_GoodsRowTemplate.GetComponent<RectTransform>();
                if (rt != null && rt.rect.height > 0.5f)
                {
                    return rt.rect.height;
                }
            }

            return 202f;
        }

        private float GetVirtualViewportHeight()
        {
            if (m_ListScroll == null)
            {
                return 400f;
            }

            RectTransform viewport = m_ListScroll.viewport != null ? m_ListScroll.viewport : (RectTransform)m_ListScroll.transform;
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
            float viewH = GetVirtualViewportHeight();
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

        private void ResetShopVirtualCellCaches()
        {
            for (int i = 0; i < m_ShopVirtualLastDataIndex.Count; i++)
            {
                m_ShopVirtualLastDataIndex[i] = -1;
            }
        }

        private void HideAllShopVirtualCells()
        {
            RectTransform storage = GetOrCreateRowStorageRoot();
            for (int i = 0; i < m_ShopGoodsRows.Count; i++)
            {
                RectTransform rt = m_ShopGoodsRows[i];
                if (rt != null)
                {
                    rt.SetParent(storage, false);
                    rt.gameObject.SetActive(false);
                }

                if (i < m_ShopVirtualLastDataIndex.Count)
                {
                    m_ShopVirtualLastDataIndex[i] = -1;
                }
            }
        }

        private void RefreshVirtualListIfActive()
        {
            if (m_ListScroll == null)
            {
                return;
            }

            if (m_VirtualShopEntries == null || m_VirtualTotalCount <= 0)
            {
                HideAllShopVirtualCells();
                return;
            }

            RefreshVirtualShopCells();
        }

        private void RefreshVirtualShopCells()
        {
            if (m_VirtualShopEntries == null || m_ListScroll == null || m_ListScroll.content == null)
            {
                return;
            }

            RectTransform viewport = m_ListScroll.viewport != null ? m_ListScroll.viewport : (RectTransform)m_ListScroll.transform;
            float viewH = viewport.rect.height;
            if (viewH < 1f)
            {
                viewH = GetVirtualViewportHeight();
            }

            float rowH = m_VirtualActiveRowHeight > 0.5f ? m_VirtualActiveRowHeight : ResolveShopRowHeight();
            int total = m_VirtualTotalCount;
            RectTransform content = m_ListScroll.content;
            float scrollable = Mathf.Max(0f, content.rect.height - viewH);
            float offsetFromTop = (1f - m_ListScroll.verticalNormalizedPosition) * scrollable;
            int first = Mathf.FloorToInt(offsetFromTop / rowH);
            if (first < 0)
            {
                first = 0;
            }

            if (total > 0 && first >= total)
            {
                first = total - 1;
            }

            for (int i = 0; i < m_ShopGoodsRows.Count; i++)
            {
                int dataIdx = first + i;
                RectTransform cell = m_ShopGoodsRows[i];
                if (cell == null)
                {
                    continue;
                }

                if (dataIdx < 0 || dataIdx >= total)
                {
                    cell.gameObject.SetActive(false);
                    continue;
                }

                cell.gameObject.SetActive(true);
                LayoutVirtualListCell(cell, dataIdx, rowH, content);
                if (i < m_ShopVirtualLastDataIndex.Count && m_ShopVirtualLastDataIndex[i] != dataIdx)
                {
                    m_ShopVirtualLastDataIndex[i] = dataIdx;
                    ConfigureShopListRow(cell.gameObject, m_VirtualShopEntries[dataIdx]);
                }
            }
        }

        private void BindListScrollSaver()
        {
            // 绑定滚动位置保存事件。
            if (m_ListScroll == null)
            {
                return;
            }

            m_OnListScrollValueChanged = _ => OnListScrollValueChanged();
            m_ListScroll.onValueChanged.AddListener(m_OnListScrollValueChanged);
        }

        private void UnbindListScrollSaver()
        {
            if (m_ListScroll != null && m_OnListScrollValueChanged != null)
            {
                m_ListScroll.onValueChanged.RemoveListener(m_OnListScrollValueChanged);
            }

            m_OnListScrollValueChanged = null;
        }

        private void OnListScrollValueChanged()
        {
            RefreshVirtualListIfActive();

            // 处理滚动变化并保存当前位置。
            if (m_SuppressScrollPositionSave)
            {
                return;
            }

            SaveScrollForPanel(m_ActiveListPanel);
        }

        private void SaveScrollForPanel(ShopListPanelType panel)
        {
            // 记录当前面板的滚动 normalizedPosition。
            if (m_ListScroll == null)
            {
                return;
            }

            s_SessionScrollByPanel[(int)panel] = m_ListScroll.normalizedPosition;
        }

        private void ScheduleRestoreScrollForPanel(ShopListPanelType panel)
        {
            // 延迟恢复当前面板的滚动位置。
            // 仅停止旧协程，不得在此处把 m_SuppressScrollPositionSave 设为 false，
            // 否则会立刻允许 onValueChanged 把「上一分类的滚动位置」写入当前分类槽位。
            StopRestoreScrollCoroutine(releaseSuppress: false);
            m_RestoreScrollCoroutine = StartCoroutine(CoRestoreScroll(panel));
        }

        private IEnumerator CoRestoreScroll(ShopListPanelType panel)
        {
            // 等待下一帧后再设置滚动位置，以确保布局完成。
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (m_ListScroll != null)
            {
                m_ListScroll.normalizedPosition = s_SessionScrollByPanel[(int)panel];
            }

            RefreshVirtualListIfActive();
            m_SuppressScrollPositionSave = false;
            m_RestoreScrollCoroutine = null;
        }

        private void StopRestoreScrollCoroutine(bool releaseSuppress)
        {
            // 停止滚动恢复协程并可选择解除屏蔽保存。
            if (m_RestoreScrollCoroutine != null)
            {
                StopCoroutine(m_RestoreScrollCoroutine);
                m_RestoreScrollCoroutine = null;
            }

            if (releaseSuppress)
            {
                m_SuppressScrollPositionSave = false;
            }
        }

        private CommonButton GetCategoryButtonForPanel(ShopListPanelType panel)
        {
            switch (panel)
            {
                case ShopListPanelType.Bike:
                    return m_ListCategoryButtonBike;
                case ShopListPanelType.Cyclist:
                    return m_ListCategoryButtonCyclist;
                case ShopListPanelType.Accessory:
                    return m_ListCategoryButtonAccessory;
                default:
                    return null;
            }
        }

        private void BindListCategoryButtons()
        {
            for (int i = 0; i < m_OnListCategoryClickActions.Length; i++)
            {
                ShopListPanelType panel = (ShopListPanelType)i;
                CommonButton button = GetCategoryButtonForPanel(panel);
                if (button == null)
                {
                    continue;
                }

                m_OnListCategoryClickActions[i] = () => OnListCategoryButtonClicked(panel);
                button.m_OnClick.AddListener(m_OnListCategoryClickActions[i]);
            }
        }

        private void UnbindListCategoryButtons()
        {
            for (int i = 0; i < m_OnListCategoryClickActions.Length; i++)
            {
                UnbindOneListCategoryButton(GetCategoryButtonForPanel((ShopListPanelType)i), m_OnListCategoryClickActions[i]);
                m_OnListCategoryClickActions[i] = null;
            }
        }

        private static void UnbindOneListCategoryButton(CommonButton button, UnityAction action)
        {
            if (button != null && action != null)
            {
                button.m_OnClick.RemoveListener(action);
            }
        }

        private void OnListCategoryButtonClicked(ShopListPanelType panel)
        {
            if (panel == m_ActiveListPanel)
            {
                return;
            }

            SaveScrollForPanel(m_ActiveListPanel);
            ParkShopGoodsRows();
            m_ActiveListPanel = panel;
            s_SessionActiveListPanel = panel;
            BuildRowsForPanel(panel);
        }

        public void add1000Gold()
        {
            GameEntry.UI.ShowGoldReward(1000, 2.5f);
        }

        #endregion

        #region 列表构建与行设置

        /// <summary>仅构建当前选中面板对应的列表（车辆 / 角色 / 饰品）。</summary>
        private void BuildRowsForPanel(ShopListPanelType panel)
        {
            m_SuppressScrollPositionSave = true;
            RebuildShopGoodsRowsForCategory(panel);
            ScheduleRestoreScrollForPanel(panel);
        }

        private void SelectDefaultListPanel()
        {
            m_ActiveListPanel = ResolveSessionListPanel();
        }

        /// <summary>恢复会话内上次查看的分类；对应按钮缺失时回退到车辆或首个可用分类。</summary>
        private ShopListPanelType ResolveSessionListPanel()
        {
            if (GetCategoryButtonForPanel(s_SessionActiveListPanel) != null)
            {
                return s_SessionActiveListPanel;
            }

            if (GetCategoryButtonForPanel(ShopListPanelType.Bike) != null)
            {
                return ShopListPanelType.Bike;
            }

            for (int i = 0; i < m_OnListCategoryClickActions.Length; i++)
            {
                ShopListPanelType candidate = (ShopListPanelType)i;
                if (GetCategoryButtonForPanel(candidate) != null)
                {
                    return candidate;
                }
            }

            return ShopListPanelType.Bike;
        }

        private static string GetGoodsTypeStringForShopPanel(ShopListPanelType shopPanel)
        {
            // 将面板类型映射到对应的商店商品类型字符串。
            switch (shopPanel)
            {
                case ShopListPanelType.Bike:
                    return PlayerLoadoutExtension.GoodsTypeBike;
                case ShopListPanelType.Cyclist:
                    return PlayerLoadoutExtension.GoodsTypeCyclist;
                case ShopListPanelType.Accessory:
                    return PlayerLoadoutExtension.GoodsTypeAccessory;
                default:
                    return null;
            }
        }

        /// <summary>金币或激励广告视为可在商店中购买；其余货币类型仅能在获得后显示并装备。</summary>
        private static bool IsStorePurchasableCurrency(string currencyType)
        {
            return currencyType == PlayerLoadoutExtension.CurrencyMoney
                || currencyType == PlayerLoadoutExtension.CurrencyRewardedAd;
        }

        private static bool ShouldListShopConfigRow(DRShop shop)
        {
            if (shop == null)
            {
                return false;
            }

            if (IsStorePurchasableCurrency(shop.CurrencyType))
            {
                return true;
            }

            return PlayerLoadoutExtension.IsShopContentOwned(shop);
        }

        private static IEnumerable<int> EnumerateOwnedGoodsIdsForType(string goodsType)
        {
            if (GameEntry.Setting == null)
            {
                yield break;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeBike)
            {
                foreach (int id in GameEntry.UI.ParseCsvIntIds(GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedBikeIds, "1")))
                {
                    yield return id;
                }

                yield break;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeCyclist)
            {
                foreach (int id in GameEntry.UI.ParseCsvIntIds(GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedCyclistIds, "1")))
                {
                    yield return id;
                }

                yield break;
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeAccessory)
            {
                foreach (int id in GameEntry.UI.ParseCsvIntIds(GameEntry.Setting.GetString(Constant.Setting.PlayerOwnedAccessoryIds, string.Empty)))
                {
                    yield return id;
                }
            }
        }

        private static void CollectGoodsIdsThatHaveShopRow(DRShop[] rowsForType, HashSet<int> intoSet)
        {
            intoSet.Clear();
            if (rowsForType == null)
            {
                return;
            }

            for (int i = 0; i < rowsForType.Length; i++)
            {
                DRShop r = rowsForType[i];
                if (r != null)
                {
                    intoSet.Add(r.GoodsId);
                }
            }
        }

        private List<ShopVirtualListEntry> BuildMergedVirtualShopEntries(string goodsType)
        {
            var merged = new List<ShopVirtualListEntry>();
            DRShop[] allShopForType = GameEntry.UI.GetSortedShopRowsByGoodsType(goodsType);
            if (allShopForType == null)
            {
                allShopForType = Array.Empty<DRShop>();
            }

            var goodsIdsWithAnyShopRow = new HashSet<int>();
            CollectGoodsIdsThatHaveShopRow(allShopForType, goodsIdsWithAnyShopRow);

            var listedGoodsIds = new HashSet<int>();
            for (int i = 0; i < allShopForType.Length; i++)
            {
                DRShop shop = allShopForType[i];
                if (!ShouldListShopConfigRow(shop))
                {
                    continue;
                }

                merged.Add(ShopVirtualListEntry.FromShopRow(shop));
                listedGoodsIds.Add(shop.GoodsId);
            }

            foreach (int ownedId in EnumerateOwnedGoodsIdsForType(goodsType))
            {
                if (listedGoodsIds.Contains(ownedId))
                {
                    continue;
                }

                if (goodsIdsWithAnyShopRow.Contains(ownedId))
                {
                    continue;
                }

                merged.Add(ShopVirtualListEntry.FromOrphanOwned(goodsType, ownedId));
            }

            merged.Sort(CompareShopVirtualListEntriesByGoodsTableId);
            return merged;
        }

        /// <summary>按对应类型配置表 Id（<see cref="DRShop.GoodsId"/> / 孤儿行的持有物 Id）升序排列列表项。</summary>
        private static int CompareShopVirtualListEntriesByGoodsTableId(ShopVirtualListEntry a, ShopVirtualListEntry b)
        {
            int idA = a.IsOrphanOwnedEntry ? a.OrphanGoodsId : a.Shop.GoodsId;
            int idB = b.IsOrphanOwnedEntry ? b.OrphanGoodsId : b.Shop.GoodsId;
            int byGoods = idA.CompareTo(idB);
            if (byGoods != 0)
            {
                return byGoods;
            }

            if (!a.IsOrphanOwnedEntry && !b.IsOrphanOwnedEntry)
            {
                return a.Shop.Id.CompareTo(b.Shop.Id);
            }

            return 0;
        }

        /// <summary>只刷新某一类商品的商店行（切换 Tab 时调用；内部会先假定当前行已按 <see cref="ParkShopGoodsRows"/> 暂存）。</summary>
        private void RebuildShopGoodsRowsForCategory(ShopListPanelType shopPanel)
        {
            if (m_GoodsRowTemplate == null)
            {
                Log.Warning("ShopForm: shop goods row template is missing.");
                return;
            }

            if (!HasListScroll())
            {
                Log.Warning("ShopForm: list scroll is missing.");
                return;
            }

            string typeFilter = GetGoodsTypeStringForShopPanel(shopPanel);
            if (string.IsNullOrEmpty(typeFilter))
            {
                return;
            }

            RectTransform targetContent = GetListScrollContent();
            if (targetContent == null)
            {
                return;
            }

            List<ShopVirtualListEntry> merged = BuildMergedVirtualShopEntries(typeFilter);
            ShopVirtualListEntry[] rows = merged.Count > 0 ? merged.ToArray() : Array.Empty<ShopVirtualListEntry>();
            m_VirtualShopEntries = rows;
            m_VirtualTotalCount = rows.Length;
            m_VirtualActiveRowHeight = ResolveShopRowHeight();

            float viewH = GetVirtualViewportHeight();
            int poolSize = ComputeVirtualPoolSize(viewH, m_VirtualActiveRowHeight, rows.Length);
            EnsureShopGoodsVirtualPool(poolSize);
            ApplyVirtualContentHeight(targetContent, rows.Length, m_VirtualActiveRowHeight);

            ResetShopVirtualCellCaches();
            RefreshVirtualShopCells();
        }

        private void ConfigureShopListRow(GameObject row, in ShopVirtualListEntry entry)
        {
            if (entry.IsOrphanOwnedEntry)
            {
                ConfigureOrphanOwnedGoodsRow(row, entry.OrphanGoodsType, entry.OrphanGoodsId);
                return;
            }

            ConfigureShopGoodsRowFromDrShop(row, entry.Shop);
        }

        private void ConfigureOrphanOwnedGoodsRow(GameObject row, string goodsType, int goodsId)
        {
            ResolveRowTemplateUi(row, out TMP_Text nameText, out TMP_Text priceText, out CommonButton equip, out CommonButton purchase);
            var ownedLine = new UIExtension.UiOwnedGoodsEntry(goodsType, goodsId);
            if (nameText != null)
            {
                nameText.text = GameEntry.UI.FormatOwnedGoodsInventoryLine(ownedLine);
            }

            if (priceText != null)
            {
                priceText.text = string.Empty;
            }

            bool accessoryEquipped = goodsType == PlayerLoadoutExtension.GoodsTypeAccessory
                && PlayerLoadoutExtension.IsAccessoryEquipped(goodsId, m_ShopPreviewCyclistTableId);

            if (equip != null)
            {
                int accessoryId = goodsId;
                WireAccessoryEquipButton(
                    equip,
                    goodsType == PlayerLoadoutExtension.GoodsTypeAccessory ? accessoryId : 0,
                    accessoryEquipped,
                    () => OnShopRowAccessoryUnequipClicked(accessoryId),
                    () => OnInventoryRowEquipClicked(goodsType, goodsId));
            }

            if (purchase != null)
            {
                purchase.gameObject.SetActive(false);
                purchase.m_OnClick.RemoveAllListeners();
            }
        }

        private void ConfigureShopGoodsRowFromDrShop(GameObject row, DRShop shop)
        {
            if (shop == null)
            {
                return;
            }

            bool owned = PlayerLoadoutExtension.IsShopContentOwned(shop);
            bool canPurchaseInStore = IsStorePurchasableCurrency(shop.CurrencyType);

            ResolveRowTemplateUi(row, out TMP_Text nameText, out TMP_Text priceText, out CommonButton equip, out CommonButton purchase);
            if (nameText != null)
            {
                nameText.text = GameEntry.UI.FormatShopGoodsRowNameText(shop);
            }

            if (priceText != null)
            {
                priceText.text = owned ? string.Empty : GameEntry.UI.FormatShopGoodsRowPriceText(shop);
            }

            int shopId = shop.Id;
            bool accessoryOwnedAndEquipped = shop.GoodsType == PlayerLoadoutExtension.GoodsTypeAccessory
                && owned
                && PlayerLoadoutExtension.IsAccessoryEquipped(shop.GoodsId, m_ShopPreviewCyclistTableId);

            if (equip != null)
            {
                int accessoryGoodsId = shop.GoodsId;
                WireAccessoryEquipButton(
                    equip,
                    shop.GoodsType == PlayerLoadoutExtension.GoodsTypeAccessory ? accessoryGoodsId : 0,
                    accessoryOwnedAndEquipped,
                    () => OnShopRowAccessoryUnequipClicked(accessoryGoodsId),
                    () => OnShopRowEquipClicked(shopId));
            }

            if (purchase != null)
            {
                bool showPurchase = !owned && canPurchaseInStore;
                purchase.gameObject.SetActive(showPurchase);
                purchase.m_OnClick.RemoveAllListeners();
                if (showPurchase)
                {
                    SetCommonButtonTranslatedText(purchase, UITranslationEnum.购买);
                    purchase.m_OnClick.AddListener(() => OnShopRowPurchaseClicked(shopId));
                }
            }
        }

        #endregion

        #region 行控件绑定

        /// <summary>优先使用行根上的 <see cref="ShopListRowTemplateView"/> 引用，缺省字段再按子物体名称补齐。</summary>
        private static void ResolveRowTemplateUi(GameObject row, out TMP_Text nameText, out TMP_Text priceText, out CommonButton equip, out CommonButton purchase)
        {
            nameText = null;
            priceText = null;
            equip = null;
            purchase = null;
            if (row == null)
            {
                return;
            }

            if (row.TryGetComponent<ShopListRowTemplateView>(out ShopListRowTemplateView view) && view != null)
            {
                nameText = view.NameText;
                priceText = view.PriceText;
                equip = view.EquipButton;
                purchase = view.PurchaseButton;
            }

            const string nameChild = "名称";
            const string priceChild = "价格";
            const string equipChild = "装备";
            const string purchaseChild = "购买";
            if (nameText == null)
            {
                nameText = FindTmpUnder(row.transform, nameChild);
            }

            if (priceText == null)
            {
                priceText = FindTmpUnder(row.transform, priceChild);
            }

            if (equip == null)
            {
                equip = FindCommonButtonUnder(row.transform, equipChild);
            }

            if (purchase == null)
            {
                purchase = FindCommonButtonUnder(row.transform, purchaseChild);
            }
        }

        /// <summary>
        /// 商店行与库存行共用的「装备 / 卸下」按钮绑定。
        /// 衣服 / 裤子已装备时不显示卸下（必穿槽位只能同类型替换）。
        /// </summary>
        private void WireAccessoryEquipButton(
            CommonButton equip,
            int accessoryTableId,
            bool accessoryEquipped,
            UnityAction onUnequip,
            UnityAction onEquip)
        {
            if (equip == null)
            {
                return;
            }

            if (accessoryEquipped && accessoryTableId > 0 && AccessoryConfigUtility.IsRequiredWearSlot(accessoryTableId))
            {
                equip.m_OnClick.RemoveAllListeners();
                equip.gameObject.SetActive(false);
                return;
            }

            equip.gameObject.SetActive(true);
            WireEquipButton(equip, accessoryEquipped, onUnequip, onEquip);
        }

        /// <summary>商店行与库存行共用的「装备 / 卸下」按钮绑定。</summary>
        private void WireEquipButton(CommonButton equip, bool accessoryEquipped, UnityAction onUnequip, UnityAction onEquip)
        {
            equip.m_OnClick.RemoveAllListeners();
            SetCommonButtonTranslatedText(
                equip,
                accessoryEquipped ? UITranslationEnum.卸下 : UITranslationEnum.装备);
            equip.m_OnClick.AddListener(accessoryEquipped ? onUnequip : onEquip);
        }

        private static Transform FindChildByName(Transform t, string childName)
        {
            // 在当前变换层级中查找指定名称的子节点。
            if (t == null)
            {
                return null;
            }

            for (int i = 0; i < t.childCount; i++)
            {
                Transform c = t.GetChild(i);
                if (c.name == childName)
                {
                    return c;
                }
            }

            return null;
        }

        private static TMP_Text FindTmpUnder(Transform row, string childName)
        {
            // 查找指定行下的 TMP_Text 元素。
            Transform t = FindChildByName(row, childName);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        private static CommonButton FindCommonButtonUnder(Transform row, string childName)
        {
            // 查找指定行下的 CommonButton 元素。
            Transform t = FindChildByName(row, childName);
            return t != null ? t.GetComponent<CommonButton>() : null;
        }

        private void SetCommonButtonTranslatedText(CommonButton button, UITranslationEnum translationEnum)
        {
            if (button == null || translationEnum == UITranslationEnum.Unknown)
            {
                return;
            }

            TMP_Text tmp = button.GetComponent<TMP_Text>();
            if (tmp == null)
            {
                tmp = button.GetComponentInChildren<TMP_Text>(true);
            }

            if (tmp != null)
            {
                string translated = GameEntry.Localization.GetUITranslationStringByTableId(translationEnum);
                if (translated != null)
                {
                    tmp.text = translated;
                }
            }
        }

        #endregion

        #region 行操作

        /// <summary>
        /// 商品列表行 — 装备：车/角色/饰品均在右侧预览；已拥有则持久化装备，未拥有饰品仅会话内预览列表、不写存档。
        /// </summary>
        private void OnShopRowEquipClicked(int shopId)
        {
            if (!GameEntry.UI.TryGetShopDataRow(shopId, out DRShop shop))
            {
                return;
            }

            PlayerLoadoutExtension.EnsureDefaults();
            if (shop.GoodsType == PlayerLoadoutExtension.GoodsTypeAccessory)
            {
                if (PlayerLoadoutExtension.IsShopContentOwned(shop))
                {
                    m_ShopAccessoryPreviewTableIds = null;
                    if (!PlayerLoadoutExtension.TryEquipShopContent(shop, out string errorMessage, m_ShopPreviewCyclistTableId) && !string.IsNullOrEmpty(errorMessage))
                    {
                        Log.Warning("ShopForm equip: {0}", errorMessage);
                    }
                }
                else
                {
                    if (PlayerLoadoutExtension.TryBuildAccessoryEquipPreviewList(shop.GoodsId, m_ShopPreviewCyclistTableId, out List<int> previewList, out string previewError))
                    {
                        m_ShopAccessoryPreviewTableIds = previewList;
                    }
                    else if (!string.IsNullOrEmpty(previewError))
                    {
                        Log.Warning("ShopForm equip preview: {0}", previewError);
                    }
                }
            }
            else if (PlayerLoadoutExtension.IsShopContentOwned(shop))
            {
                if (!PlayerLoadoutExtension.TryEquipShopContent(shop, out string errorMessage) && !string.IsNullOrEmpty(errorMessage))
                {
                    Log.Warning("ShopForm equip: {0}", errorMessage);
                }
            }

            if (shop.GoodsType == PlayerLoadoutExtension.GoodsTypeBike)
            {
                m_ShopPreviewBikeTableId = shop.GoodsId;
            }
            else if (shop.GoodsType == PlayerLoadoutExtension.GoodsTypeCyclist)
            {
                m_ShopPreviewCyclistTableId = shop.GoodsId;
            }

            TryApplyShopDisplayPreview(m_ShopPreviewCyclistTableId, m_ShopPreviewBikeTableId, m_ShopAccessoryPreviewTableIds);
        }

        /// <summary>
        /// 饰品栏 — 已装备时按钮为「卸下」（衣服 / 裤子为必穿槽位，不显示卸下，只能同类型替换）。
        /// </summary>
        private void OnShopRowAccessoryUnequipClicked(int accessoryGoodsId)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            m_ShopAccessoryPreviewTableIds = null;
            if (!PlayerLoadoutExtension.TryUnequipOwnedAccessory(accessoryGoodsId, out string errorMessage, m_ShopPreviewCyclistTableId) && !string.IsNullOrEmpty(errorMessage))
            {
                Log.Warning("ShopForm unequip accessory: {0}", errorMessage);
            }

            TryApplyShopDisplayPreview(m_ShopPreviewCyclistTableId, m_ShopPreviewBikeTableId, m_ShopAccessoryPreviewTableIds);
        }

        /// <summary>
        /// 商品列表行 — 购买：金币扣除并入库；广告货币则请求激励视频，多次观看进度持久化（见 <see cref="PlayerLoadoutExtension.CompleteRewardedPurchase"/>）。
        /// </summary>
        private void OnShopRowPurchaseClicked(int shopId)
        {
            if (!GameEntry.UI.TryGetShopDataRow(shopId, out DRShop shop))
            {
                return;
            }

            if (PlayerLoadoutExtension.IsShopContentOwned(shop))
            {
                return;
            }

            if (shop.CurrencyType == PlayerLoadoutExtension.CurrencyMoney)
            {
                if (PlayerLoadoutExtension.TryPurchaseWithMoney(shopId, out string errorMessage))
                {
                    OnShopRowEquipClicked(shopId);
                }
                else if (errorMessage == "金币不足")
                {
                    Log.Warning("ShopForm purchase: {0}", errorMessage);
                    if (GameEntry.Platform != null)
                    {
                        // 仅引导观看广告获得金币；不自动重试购买，避免玩家误以为未到账。
                        GameEntry.Platform.HandleInsufficientGold(shop.Price);
                    }
                    else if (GameEntry.UI != null)
                    {
                        GameEntry.UI.OpenLogForm(GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.金币不足, "金币不足"));
                    }
                }
                else if (!string.IsNullOrEmpty(errorMessage))
                {
                    Log.Warning("ShopForm purchase: {0}", errorMessage);
                }

                return;
            }

            if (shop.CurrencyType == PlayerLoadoutExtension.CurrencyRewardedAd)
            {
                m_PendingAutoEquipShopId = shopId;
                PlayerLoadoutExtension.RequestRewardedAdForShop(shopId);
            }
        }

        /// <summary>激励广告累计观看达标入库后，自动装备用户本次点击购买的商品。</summary>
        private void TryCompletePendingPurchaseAutoEquip()
        {
            if (m_PendingAutoEquipShopId <= 0)
            {
                return;
            }

            if (!GameEntry.UI.TryGetShopDataRow(m_PendingAutoEquipShopId, out DRShop shop))
            {
                m_PendingAutoEquipShopId = 0;
                return;
            }

            if (!PlayerLoadoutExtension.IsShopContentOwned(shop))
            {
                return;
            }

            int shopId = m_PendingAutoEquipShopId;
            m_PendingAutoEquipShopId = 0;
            OnShopRowEquipClicked(shopId);
        }

        private void OnPlayerLoadoutChanged()
        {
            TryCompletePendingPurchaseAutoEquip();
            RefreshCurrentCategoryGoodsRows();
            TryApplyShopDisplayPreview(m_ShopPreviewCyclistTableId, m_ShopPreviewBikeTableId, m_ShopAccessoryPreviewTableIds);
        }

        /// <summary>
        /// 购买或广告进度变化后刷新当前列表面板（保持滚动位置由 <see cref="ScheduleRestoreScrollForPanel"/> 恢复）。
        /// </summary>
        private void RefreshCurrentCategoryGoodsRows()
        {
            m_SuppressScrollPositionSave = true;
            ParkShopGoodsRows();
            RebuildShopGoodsRowsForCategory(m_ActiveListPanel);
            ScheduleRestoreScrollForPanel(m_ActiveListPanel);
        }

        /// <summary>
        /// 库存列表行 — 装备：库存均为已拥有，立即持久化当前装备并刷新右侧预览。
        /// </summary>
        private void OnInventoryRowEquipClicked(string goodsType, int goodsId)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            if (goodsType == PlayerLoadoutExtension.GoodsTypeAccessory)
            {
                m_ShopAccessoryPreviewTableIds = null;
            }

            if (!PlayerLoadoutExtension.TryEquipOwnedGoods(goodsType, goodsId, out string errorMessage, m_ShopPreviewCyclistTableId) && !string.IsNullOrEmpty(errorMessage))
            {
                Log.Warning("ShopForm inventory equip: {0}", errorMessage);
            }

            if (goodsType == PlayerLoadoutExtension.GoodsTypeBike)
            {
                m_ShopPreviewBikeTableId = goodsId;
            }
            else if (goodsType == PlayerLoadoutExtension.GoodsTypeCyclist)
            {
                m_ShopPreviewCyclistTableId = goodsId;
            }

            TryApplyShopDisplayPreview(m_ShopPreviewCyclistTableId, m_ShopPreviewBikeTableId, m_ShopAccessoryPreviewTableIds);
        }

        /// <summary>
        /// 将车手/车辆表 Id 应用到商店展示实体；若展示实体尚未完成加载则短时轮询一次。
        /// </summary>
        private void TryApplyShopDisplayPreview(int cyclistTableId, int bikeTableId, IList<int> accessoryPreviewTableIds = null)
        {
            EnsureShopDisplayModel();
            if (m_ShopDisplayModel != null)
            {
                m_ShopDisplayModel.SetPreviewCyclistAndBikeTableIds(cyclistTableId, bikeTableId, accessoryPreviewTableIds);
                return;
            }

            if (GameEntry.Entity == null || !GameEntry.Entity.HasEntity(m_ShopDisplayEntityId))
            {
                return;
            }

            StartCoroutine(CoTryApplyShopDisplayPreviewWhenReady(cyclistTableId, bikeTableId, accessoryPreviewTableIds));
        }

        private IEnumerator CoTryApplyShopDisplayPreviewWhenReady(int cyclistTableId, int bikeTableId, IList<int> accessoryPreviewTableIds = null)
        {
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                EnsureShopDisplayModel();
                if (m_ShopDisplayModel != null)
                {
                    m_ShopDisplayModel.SetPreviewCyclistAndBikeTableIds(cyclistTableId, bikeTableId, accessoryPreviewTableIds);
                    yield break;
                }

                if (GameEntry.Entity != null && !GameEntry.Entity.HasEntity(m_ShopDisplayEntityId))
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// 预留：库存列表行 — 购买按钮（预制体上无购买节点时不会绑定）。
        /// </summary>
        private void OnInventoryRowPurchaseClicked(string goodsType, int goodsId)
        {
        }

        public void closeshop()
        {
            Log.Info("关闭商店");
            Close();
        }

        public override void CloseByGamepadB()
        {
            closeshop();
        }

        #endregion
    }
}
