using System.Collections.Generic;
using DG.Tweening;
using GameFramework.Event;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 特技输入显示 UI 窗体。
    /// 监听特技步骤输入 / 链过期 / 触发 / 开始执行 / 执行完毕，以及落地与身体碰撞摔出中止（共用一套清除规则：清未完成输入与未开始执行的条，保留执行中与停留消失中的条），在父容器中分行显示：触发后保留按键并在其后追加特技名；执行开始后当前行缓动置顶、其余行同步缓动到新槽位；执行完毕后停留一段时间再移除。
    /// Building 阶段按输入链前缀（ChainSignature）合并行，多个特技共享相同前缀时只占一行；路径分叉时自动拆行。
    /// 已触发条进度：等待消费阶段为 TriggerWindow 倒计时；开始执行后以 StuntDuration 倒计时。执行完毕或中途中断进入停留时不再补满进度条，冻结当前填充直至条目隐藏，便于看出剩余未执行比例。
    /// 预制体：行模板内需有 HorizontalLayoutGroup（或行根上直接挂），按键槽与特技标志模板内需 TMP_Text；特技进度 Image 可挂在模板根或子节点 Progress（建议 Filled）。
    /// </summary>
    public class StuntInputDisplayForm : UGuiForm
    {
        #region 字段与属性

        private enum ChainPhase
        {
            Building,
            Triggered
        }

        private sealed class KeySlotUi
        {
            public RectTransform Root;
            public TMP_Text Label;
            public Image Progress;
            public float Remaining;
            public float Window;
        }

        private sealed class ChainRowUi
        {
            public RectTransform Root;
            public Transform KeysHost;
            public string StuntName;
            /// <summary>Building 阶段截至当前步骤的输入链签名。</summary>
            public string ChainSignature;
            public readonly HashSet<string> CandidateStuntNames = new HashSet<string>();
            public int StuntId = -1;
            public ChainPhase Phase;
            public readonly List<KeySlotUi> Keys = new List<KeySlotUi>(4);
            public RectTransform StuntDisplayRoot;
            public Image StuntProgress;
            public float TriggerWaitRemaining;
            public float TriggerWaitWindow;
            public float StuntExecutionDuration;
            public bool ExecutionPhaseStarted;
            public float ExecutionRemaining;
            /// <summary>Bike 侧执行完毕事件已收到，进入停留倒计时。</summary>
            public bool ExecutionFinished;
            public float LingerRemaining;
        }

        [Header("特技输入显示 - 需在预制体中绑定")]
        [Tooltip("特技链行的父容器（建议 VerticalLayoutGroup）")]
        [SerializeField] private RectTransform m_ChainsContainer;
        [Tooltip("单行模板（行内或子级含 HorizontalLayoutGroup 作为按键宿主）")]
        [SerializeField] private RectTransform m_RowTemplate;
        [Tooltip("按键槽模板：含 TMP_Text；可选子物体 Progress 为进度 Image")]
        [SerializeField] private RectTransform m_KeySlotTemplate;
        [Tooltip("触发后特技名模板：含 TMP_Text；可选子物体 Progress 为进度 Image")]
        [SerializeField] private RectTransform m_StuntDisplayTemplate;

        [Tooltip("特技执行完毕（Bike 完成事件）后，条目在界面停留多久再移除")]
        [SerializeField] private float m_PostExecuteLingerDuration = 1.5f;

        [Tooltip("开始执行时整表重排（置顶行与其余行）的缓动时长（秒）；≤0 则立即重排")]
        [SerializeField] private float m_RowMoveToTopDuration = 0.22f;

        [SerializeField] private Ease m_RowMoveToTopEase = Ease.OutCubic;

        [Tooltip("特技执行中途中断时，按键槽与特技显示 Image 的着色（浅红色）")]
        [SerializeField] private Color m_InterruptedTintColor = new Color(1f, 0.55f, 0.55f, 1f);

        private readonly List<ChainRowUi> m_Rows = new List<ChainRowUi>(8);
        private bool m_EventsSubscribed;
        private Sequence m_RowReorderSequence;

        #endregion

        #region 生命周期方法

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            if (m_RowTemplate != null)
            {
                m_RowTemplate.gameObject.SetActive(false);
            }

            if (m_KeySlotTemplate != null)
            {
                m_KeySlotTemplate.gameObject.SetActive(false);
            }

            if (m_StuntDisplayTemplate != null)
            {
                m_StuntDisplayTemplate.gameObject.SetActive(false);
            }
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            SubscribeEvents();
        }

        protected override void OnClose(bool isShutdown, object userData)

        {
            UnsubscribeEvents();
            ClearAllRows();
            base.OnClose(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)

        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            if (m_Rows.Count == 0 || elapseSeconds <= 0f)
            {
                return;
            }

            // 删除行时同一下标会由后续行顶替，若在本帧内再 i-- 会跳过该行，快速连续过期时会出现残留 UI
            int i = m_Rows.Count - 1;
            while (i >= 0)
            {
                ChainRowUi row = m_Rows[i];
                bool removed = false;
                if (row.Phase == ChainPhase.Building)
                {
                    for (int k = 0; k < row.Keys.Count; k++)
                    {
                        KeySlotUi slot = row.Keys[k];
                        slot.Remaining -= elapseSeconds;
                        if (slot.Remaining < 0f)
                        {
                            slot.Remaining = 0f;
                        }

                        SetFill(slot.Progress, slot.Remaining, slot.Window);
                    }

                    // 与 InputManager_Stunt.UpdateDisplayChains 一致：chain[0] 归零即整链超时；避免事件未送达时输入条永久挂住
                    if (row.Keys.Count > 0 && row.Keys[0].Remaining <= 0f)
                    {
                        DestroyRowAt(i);
                        removed = true;
                    }
                }
                else
                {
                    removed = UpdateTriggeredRowProgress(row, elapseSeconds, i);
                }

                if (removed)
                {
                    if (i >= m_Rows.Count)
                    {
                        i = m_Rows.Count - 1;
                    }
                }
                else
                {
                    i--;
                }
            }
        }

        #endregion

        #region 事件处理

        private void SubscribeEvents()
        {
            if (m_EventsSubscribed || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(StuntStepInputEvent.EventId, OnStuntStepInput);
            GameEntry.Event.Subscribe(StuntChainExpiredEvent.EventId, OnStuntChainExpired);
            GameEntry.Event.Subscribe(StuntTriggeredEvent.EventId, OnStuntTriggered);
            GameEntry.Event.Subscribe(StuntExecutedEvent.EventId, OnStuntExecuted);
            GameEntry.Event.Subscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompleted);
            GameEntry.Event.Subscribe(StuntAbortedByGroundContactEvent.EventId, OnStuntAbortedByGroundContact);
            GameEntry.Event.Subscribe(StuntAbortedByBodyCollisionEvent.EventId, OnStuntAbortedByBodyCollision);
            m_EventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!m_EventsSubscribed || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(StuntStepInputEvent.EventId, OnStuntStepInput);
            GameEntry.Event.Unsubscribe(StuntChainExpiredEvent.EventId, OnStuntChainExpired);
            GameEntry.Event.Unsubscribe(StuntTriggeredEvent.EventId, OnStuntTriggered);
            GameEntry.Event.Unsubscribe(StuntExecutedEvent.EventId, OnStuntExecuted);
            GameEntry.Event.Unsubscribe(StuntExecutedCompletedEvent.EventId, OnStuntExecutedCompleted);
            GameEntry.Event.Unsubscribe(StuntAbortedByGroundContactEvent.EventId, OnStuntAbortedByGroundContact);
            GameEntry.Event.Unsubscribe(StuntAbortedByBodyCollisionEvent.EventId, OnStuntAbortedByBodyCollision);
            m_EventsSubscribed = false;
        }

        private void OnStuntStepInput(object sender, GameEventArgs e)
        {
            var evt = e as StuntStepInputEvent;
            if (evt == null || string.IsNullOrEmpty(evt.StuntName) || string.IsNullOrEmpty(evt.ChainSignature))
            {
                return;
            }

            if (m_ChainsContainer == null || m_RowTemplate == null || m_KeySlotTemplate == null)
            {
                return;
            }

            ChainRowUi row = ResolveBuildingRowForStepInput(evt);
            if (row.Keys.Count <= evt.StepIndex)
            {
                AppendKeySlot(row, evt);
            }

            row.CandidateStuntNames.Add(evt.StuntName);
            row.ChainSignature = evt.ChainSignature;
        }

        private void OnStuntChainExpired(object sender, GameEventArgs e)
        {
            var evt = e as StuntChainExpiredEvent;
            if (evt == null || string.IsNullOrEmpty(evt.StuntName))
            {
                return;
            }

            for (int i = m_Rows.Count - 1; i >= 0; i--)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase != ChainPhase.Building)
                {
                    continue;
                }

                if (!row.CandidateStuntNames.Remove(evt.StuntName))
                {
                    continue;
                }

                if (row.CandidateStuntNames.Count == 0)
                {
                    DestroyRowAt(i);
                }

                return;
            }
        }

        private void OnStuntTriggered(object sender, GameEventArgs e)
        {
            var evt = e as StuntTriggeredEvent;
            if (evt == null || evt.StuntId < 0 || string.IsNullOrEmpty(evt.StuntName))
            {
                return;
            }

            if (m_ChainsContainer == null || m_RowTemplate == null || m_StuntDisplayTemplate == null)
            {
                return;
            }

            ChainRowUi row = FindBuildingRowContainingStunt(evt.StuntName);
            if (row == null)
            {
                row = CreateEmptyBuildingRow(string.Empty);
                row.CandidateStuntNames.Add(evt.StuntName);
            }
            else if (row.CandidateStuntNames.Count > 1)
            {
                row = DetachStuntToOwnBuildingRow(row, evt.StuntName);
            }

            TransitionRowToTriggered(row, evt.StuntId, evt.StuntName, evt.TriggerWindow, evt.StuntDuration);
        }

        private void OnStuntExecuted(object sender, GameEventArgs e)
        {
            var evt = e as StuntExecutedEvent;
            if (evt == null || evt.StuntId < 0)
            {
                return;
            }

            int rowIndex = FindTriggeredRowIndex(evt.StuntId);
            if (rowIndex < 0)
            {
                return;
            }

            ChainRowUi row = m_Rows[rowIndex];
            if (row.ExecutionPhaseStarted)
            {
                return;
            }

            row.ExecutionPhaseStarted = true;
            float window = row.StuntExecutionDuration > 0.0001f ? row.StuntExecutionDuration : 0.01f;
            row.ExecutionRemaining = window;
            SetFill(row.StuntProgress, row.ExecutionRemaining, window);

            // 当前正在执行的特技条移到容器最上方（缓动），其余（含停留待消失的）顺序下移
            AnimateRowToTop(row);
        }

        private void OnStuntExecutedCompleted(object sender, GameEventArgs e)
        {
            var evt = e as StuntExecutedCompletedEvent;
            if (evt == null || evt.StuntId < 0)
            {
                return;
            }

            // 仅响应自行车侧的完成：角色 IK 复原用另一套 DelayedCall，若 stuntDuration 较短或默认 0.1s，
            // 会先于此处销毁 UI，表现为「执行进度刚拉满条就没了」。真正与车特技动画对齐的是 Bike 的完成事件。
            if (evt.SourceType != "Bike")
            {
                return;
            }

            int rowIndex = FindTriggeredRowIndex(evt.StuntId);
            if (rowIndex < 0)
            {
                return;
            }

            ChainRowUi row = m_Rows[rowIndex];
            if (row.ExecutionPhaseStarted)
            {
                if (row.ExecutionFinished)
                {
                    return;
                }

                TransitionTriggeredRowToPostExecuteLinger(row);
            }
        }

        /// <summary>
        /// 轮子触地：清除仍在输入中的链、以及已触发但尚未开始执行的条；已开始执行或已进入执行完毕停留阶段的条保留，按原有倒计时自然消失。
        /// </summary>
        private void OnStuntAbortedByGroundContact(object sender, GameEventArgs e)
        {
            if (e is StuntAbortedByGroundContactEvent)
            {
                ClearRowsForGroundContactAbort();
                BeginLingerForExecutingRowsInterruptedByLanding();
            }
        }

        /// <summary>
        /// 身体碰撞 / 摔出：与 <see cref="OnStuntAbortedByGroundContact"/> 相同的 UI 清除规则（视为同类落地中止）。
        /// </summary>
        private void OnStuntAbortedByBodyCollision(object sender, GameEventArgs e)
        {
            if (e is StuntAbortedByBodyCollisionEvent)
            {
                ClearRowsForGroundContactAbort();
                BeginLingerForExecutingRowsInterruptedByLanding();
            }
        }

        #endregion

        #region 核心功能实现

        /// <summary>
        /// 落地、身体碰撞或摔出中止时共用：去掉未完成按键配置的输入行，以及已触发但还未进入执行阶段的行；正在执行与执行完毕停留中的行不删。
        /// </summary>
        private void ClearRowsForGroundContactAbort()
        {
            for (int i = m_Rows.Count - 1; i >= 0; i--)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase == ChainPhase.Building)
                {
                    DestroyRowAt(i);
                    continue;
                }

                if (row.Phase == ChainPhase.Triggered && !row.ExecutionPhaseStarted)
                {
                    DestroyRowAt(i);
                }
            }
        }

        /// <summary>
        /// 落地 / 摔出类中止后，将仍在「执行中」的条切入停留消失，并将按键与特技显示 Image 标为浅红色。
        /// </summary>
        private void BeginLingerForExecutingRowsInterruptedByLanding()
        {
            for (int i = 0; i < m_Rows.Count; i++)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase != ChainPhase.Triggered || !row.ExecutionPhaseStarted || row.ExecutionFinished)
                {
                    continue;
                }

                TransitionTriggeredRowToPostExecuteLinger(row, interrupted: true);
            }
        }

        /// <summary>
        /// 进入停留阶段。正常播完不改颜色；中途中断时冻结进度并给按键 / 特技显示 Image 着浅红色。
        /// </summary>
        private void TransitionTriggeredRowToPostExecuteLinger(ChainRowUi row, bool interrupted = false)
        {
            row.ExecutionFinished = true;
            row.LingerRemaining = m_PostExecuteLingerDuration > 0f ? m_PostExecuteLingerDuration : 0.01f;
            if (interrupted)
            {
                ApplyInterruptedRowTint(row);
            }
        }

        /// <summary>
        /// 中途中断：特技链上的按键 Image 与特技显示 Image 改为浅红色。
        /// </summary>
        private void ApplyInterruptedRowTint(ChainRowUi row)
        {
            if (row == null)
            {
                return;
            }

            Color tint = m_InterruptedTintColor;
            for (int i = 0; i < row.Keys.Count; i++)
            {
                KeySlotUi slot = row.Keys[i];
                if (slot == null)
                {
                    continue;
                }

                if (slot.Progress != null)
                {
                    slot.Progress.color = tint;
                }

                if (slot.Root != null)
                {
                    Image rootImage = slot.Root.GetComponent<Image>();
                    if (rootImage != null && rootImage != slot.Progress)
                    {
                        rootImage.color = tint;
                    }
                }
            }

            if (row.StuntProgress != null)
            {
                row.StuntProgress.color = tint;
            }
            else if (row.StuntDisplayRoot != null)
            {
                Image stuntImage = row.StuntDisplayRoot.GetComponent<Image>();
                if (stuntImage != null)
                {
                    stuntImage.color = tint;
                }
            }
        }

        /// <summary>
        /// 按输入链前缀定位或创建 Building 行；路径分叉时从原行拆出并复制已有按键槽。
        /// </summary>
        private ChainRowUi ResolveBuildingRowForStepInput(StuntStepInputEvent evt)
        {
            ChainRowUi rowWithStunt = FindBuildingRowContainingStunt(evt.StuntName);
            ChainRowUi targetRow = FindBuildingRowBySignature(evt.ChainSignature);

            if (rowWithStunt != null && rowWithStunt != targetRow)
            {
                if (targetRow == null)
                {
                    targetRow = CreateEmptyBuildingRow(evt.ChainSignature);
                    CopyKeySlotsFromRow(rowWithStunt, targetRow, evt.StepIndex);
                }

                rowWithStunt.CandidateStuntNames.Remove(evt.StuntName);
                DestroyRowIfEmpty(rowWithStunt);
            }
            else if (targetRow == null)
            {
                targetRow = CreateEmptyBuildingRow(evt.ChainSignature);
            }

            return targetRow;
        }

        /// <summary>
        /// 共享前缀行中某一特技即将触发时，拆出独立行并复制已有按键槽，避免影响仍在输入中的其它候选。
        /// </summary>
        private ChainRowUi DetachStuntToOwnBuildingRow(ChainRowUi sharedRow, string stuntName)
        {
            if (sharedRow == null || string.IsNullOrEmpty(stuntName) || sharedRow.CandidateStuntNames.Count <= 1)
            {
                return sharedRow;
            }

            sharedRow.CandidateStuntNames.Remove(stuntName);

            ChainRowUi branch = CreateEmptyBuildingRow(sharedRow.ChainSignature);
            CopyKeySlotsFromRow(sharedRow, branch, sharedRow.Keys.Count);
            branch.CandidateStuntNames.Add(stuntName);
            return branch;
        }

        private ChainRowUi FindBuildingRowBySignature(string chainSignature)
        {
            if (string.IsNullOrEmpty(chainSignature))
            {
                return null;
            }

            for (int i = 0; i < m_Rows.Count; i++)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase == ChainPhase.Building && row.ChainSignature == chainSignature)
                {
                    return row;
                }
            }

            return null;
        }

        private ChainRowUi FindBuildingRowContainingStunt(string stuntName)
        {
            if (string.IsNullOrEmpty(stuntName))
            {
                return null;
            }

            for (int i = 0; i < m_Rows.Count; i++)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase == ChainPhase.Building && row.CandidateStuntNames.Contains(stuntName))
                {
                    return row;
                }
            }

            return null;
        }

        private void DestroyRowIfEmpty(ChainRowUi row)
        {
            if (row == null || row.CandidateStuntNames.Count > 0)
            {
                return;
            }

            int index = m_Rows.IndexOf(row);
            if (index >= 0)
            {
                DestroyRowAt(index);
            }
        }

        private ChainRowUi CreateEmptyBuildingRow(string chainSignature)
        {
            RectTransform rowRt = Instantiate(m_RowTemplate, m_ChainsContainer);
            rowRt.gameObject.SetActive(true);
            rowRt.SetAsLastSibling();

            var row = new ChainRowUi
            {
                Root = rowRt,
                KeysHost = ResolveKeysHost(rowRt),
                ChainSignature = chainSignature ?? string.Empty,
                Phase = ChainPhase.Building
            };
            m_Rows.Add(row);
            return row;
        }

        private void CopyKeySlotsFromRow(ChainRowUi source, ChainRowUi dest, int count)
        {
            if (source == null || dest == null || count <= 0)
            {
                return;
            }

            count = Mathf.Min(count, source.Keys.Count);
            for (int i = 0; i < count; i++)
            {
                DuplicateKeySlot(dest, source.Keys[i]);
            }
        }

        private void DuplicateKeySlot(ChainRowUi row, KeySlotUi source)
        {
            RectTransform slotRt = Instantiate(m_KeySlotTemplate, row.KeysHost);
            slotRt.gameObject.SetActive(true);

            var slot = new KeySlotUi
            {
                Root = slotRt,
                Label = slotRt.GetComponentInChildren<TMP_Text>(true),
                Progress = ResolveProgressImage(slotRt),
                Remaining = source.Remaining,
                Window = source.Window
            };

            if (slot.Label != null && source.Label != null)
            {
                slot.Label.text = source.Label.text;
                slot.Label.transform.localEulerAngles = source.Label.transform.localEulerAngles;
            }

            SetFill(slot.Progress, slot.Remaining, slot.Window);
            row.Keys.Add(slot);
        }

        private int FindTriggeredRowIndex(int stuntId)
        {
            for (int i = 0; i < m_Rows.Count; i++)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Phase == ChainPhase.Triggered && row.StuntId == stuntId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void AppendKeySlot(ChainRowUi row, StuntStepInputEvent evt)
        {
            RectTransform slotRt = Instantiate(m_KeySlotTemplate, row.KeysHost);
            slotRt.gameObject.SetActive(true);

            var slot = new KeySlotUi
            {
                Root = slotRt,
                Label = slotRt.GetComponentInChildren<TMP_Text>(true),
                Progress = ResolveProgressImage(slotRt),
                Remaining = evt.RemainingTime > 0f ? evt.RemainingTime : evt.KeyTimeWindow,
                Window = evt.KeyTimeWindow > 0f ? evt.KeyTimeWindow : 0.01f
            };

            if (slot.Label != null)
            {
                ApplyKeySlotVisual(slot, evt);
            }

            SetFill(slot.Progress, slot.Remaining, slot.Window);
            row.Keys.Add(slot);
        }

        /// <returns>若本帧已销毁该行则为 true（调用方勿再对当前下标做 i--）</returns>
        private bool UpdateTriggeredRowProgress(ChainRowUi row, float elapseSeconds, int rowIndex)
        {
            if (row.ExecutionFinished)
            {
                row.LingerRemaining -= elapseSeconds;
                if (row.LingerRemaining < 0f)
                {
                    row.LingerRemaining = 0f;
                }

                if (row.LingerRemaining <= 0f)
                {
                    DestroyRowAt(rowIndex);
                    return true;
                }

                return false;
            }

            if (!row.ExecutionPhaseStarted)
            {
                row.TriggerWaitRemaining -= elapseSeconds;
                if (row.TriggerWaitRemaining < 0f)
                {
                    row.TriggerWaitRemaining = 0f;
                }

                SetFill(row.StuntProgress, row.TriggerWaitRemaining, row.TriggerWaitWindow);
                if (row.TriggerWaitRemaining <= 0f)
                {
                    DestroyRowAt(rowIndex);
                    return true;
                }
            }
            else
            {
                row.ExecutionRemaining -= elapseSeconds;
                if (row.ExecutionRemaining < 0f)
                {
                    row.ExecutionRemaining = 0f;
                }

                float window = row.StuntExecutionDuration > 0.0001f ? row.StuntExecutionDuration : 0.01f;
                SetFill(row.StuntProgress, row.ExecutionRemaining, window);
                // 若 Bike 完成事件未送达，进度走完后不应一直占着界面
                if (row.ExecutionRemaining <= 0f)
                {
                    DestroyRowAt(rowIndex);
                    return true;
                }
            }

            return false;
        }

        private void TransitionRowToTriggered(ChainRowUi row, int stuntId, string stuntName, float triggerWindow, float stuntDuration)
        {
            // 保留已输入的按键槽，仅在后方追加特技名称；按键进度条定格为满格
            for (int i = 0; i < row.Keys.Count; i++)
            {
                KeySlotUi slot = row.Keys[i];
                float w = slot.Window > 0.0001f ? slot.Window : 0.01f;
                SetFill(slot.Progress, w, w);
            }

            if (row.StuntDisplayRoot != null)
            {
                Destroy(row.StuntDisplayRoot.gameObject);
                row.StuntDisplayRoot = null;
            }

            RectTransform stuntRt = Instantiate(m_StuntDisplayTemplate, row.KeysHost);
            stuntRt.gameObject.SetActive(true);
            row.StuntDisplayRoot = stuntRt;
            row.Phase = ChainPhase.Triggered;
            row.StuntId = stuntId;
            row.StuntName = stuntName;
            row.CandidateStuntNames.Clear();

            TMP_Text nameText = stuntRt.GetComponentInChildren<TMP_Text>(true);
            if (nameText != null)
            {
                nameText.text = GameEntry.Localization.GetStuntTranslationString(stuntName);
            }

            row.StuntProgress = ResolveProgressImage(stuntRt);
            row.TriggerWaitWindow = triggerWindow > 0f ? triggerWindow : 0.01f;
            row.TriggerWaitRemaining = row.TriggerWaitWindow;
            row.StuntExecutionDuration = stuntDuration > 0f ? stuntDuration : 0f;
            row.ExecutionPhaseStarted = false;
            row.ExecutionRemaining = 0f;
            row.ExecutionFinished = false;
            row.LingerRemaining = 0f;
            SetFill(row.StuntProgress, row.TriggerWaitRemaining, row.TriggerWaitWindow);
        }

        private void DestroyRowAt(int index)
        {
            ChainRowUi row = m_Rows[index];
            m_Rows.RemoveAt(index);

            if (m_RowReorderSequence != null && m_RowReorderSequence.IsActive())
            {
                m_RowReorderSequence.Kill(false);
                m_RowReorderSequence = null;
            }

            if (row.Root != null)
            {
                row.Root.DOKill(false);
                Destroy(row.Root.gameObject);
            }

            StripRowReorderIgnorersFromAllRows();
            if (m_ChainsContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
            }
        }

        private void ClearAllRows()
        {
            if (m_RowReorderSequence != null && m_RowReorderSequence.IsActive())
            {
                m_RowReorderSequence.Kill(false);
                m_RowReorderSequence = null;
            }

            for (int i = m_Rows.Count - 1; i >= 0; i--)
            {
                ChainRowUi row = m_Rows[i];
                if (row.Root != null)
                {
                    row.Root.DOKill(false);
                    Destroy(row.Root.gameObject);
                }
            }

            m_Rows.Clear();
            if (m_ChainsContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
            }
        }

        /// <summary>
        /// 开始执行时将该行置顶；置顶行与其余行均用 anchoredPosition 缓动到布局重算后的目标位置（避免仅一行动、其余瞬移）。
        /// </summary>
        private void AnimateRowToTop(ChainRowUi row)
        {
            if (row.Root == null || m_ChainsContainer == null || row.Root.parent != m_ChainsContainer)
            {
                return;
            }

            CancelAllRowMoveToTopAnimations();

            if (m_RowMoveToTopDuration <= 0.0001f)
            {
                row.Root.SetAsFirstSibling();
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
                return;
            }

            const float positionEpsilonSqr = 0.25f;
            var startAnchored = new Dictionary<RectTransform, Vector2>(m_Rows.Count);
            for (int i = 0; i < m_Rows.Count; i++)
            {
                RectTransform rt = m_Rows[i].Root;
                if (rt == null || rt.parent != m_ChainsContainer)
                {
                    continue;
                }

                startAnchored[rt] = rt.anchoredPosition;
            }

            row.Root.SetAsFirstSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);

            var endAnchored = new Dictionary<RectTransform, Vector2>(m_Rows.Count);
            for (int i = 0; i < m_Rows.Count; i++)
            {
                RectTransform rt = m_Rows[i].Root;
                if (rt == null || rt.parent != m_ChainsContainer)
                {
                    continue;
                }

                endAnchored[rt] = rt.anchoredPosition;
            }

            m_RowReorderSequence = DOTween.Sequence();
            int joined = 0;
            foreach (KeyValuePair<RectTransform, Vector2> kv in startAnchored)
            {
                RectTransform rt = kv.Key;
                if (!endAnchored.TryGetValue(rt, out Vector2 endPos))
                {
                    continue;
                }

                Vector2 startPos = kv.Value;
                rt.anchoredPosition = startPos;
                if ((endPos - startPos).sqrMagnitude < positionEpsilonSqr)
                {
                    continue;
                }

                rt.gameObject.AddComponent<StuntRowLayoutIgnorer>();
                m_RowReorderSequence.Join(rt.DOAnchorPos(endPos, m_RowMoveToTopDuration).SetEase(m_RowMoveToTopEase));
                joined++;
            }

            if (joined == 0)
            {
                m_RowReorderSequence.Kill(false);
                m_RowReorderSequence = null;
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
                return;
            }

            m_RowReorderSequence.OnComplete(() =>
            {
                m_RowReorderSequence = null;
                FinalizeRowReorderLayoutMotion();
            });
        }

        private void CancelAllRowMoveToTopAnimations()
        {
            if (m_RowReorderSequence != null && m_RowReorderSequence.IsActive())
            {
                m_RowReorderSequence.Kill(false);
                m_RowReorderSequence = null;
            }

            for (int i = 0; i < m_Rows.Count; i++)
            {
                RectTransform rt = m_Rows[i].Root;
                if (rt == null)
                {
                    continue;
                }

                rt.DOKill(false);
            }

            StripRowReorderIgnorersFromAllRows();
            if (m_ChainsContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
            }
        }

        private void FinalizeRowReorderLayoutMotion()
        {
            StripRowReorderIgnorersFromAllRows();
            if (m_ChainsContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_ChainsContainer);
            }
        }

        private void StripRowReorderIgnorersFromAllRows()
        {
            for (int i = 0; i < m_Rows.Count; i++)
            {
                RectTransform rt = m_Rows[i].Root;
                if (rt == null)
                {
                    continue;
                }

                StuntRowLayoutIgnorer ignorer = rt.GetComponent<StuntRowLayoutIgnorer>();
                if (ignorer != null)
                {
                    Destroy(ignorer);
                }
            }
        }

        /// <summary>动画置顶期间不参与 VerticalLayoutGroup 布局，避免每帧覆盖 anchoredPosition。</summary>
        private sealed class StuntRowLayoutIgnorer : MonoBehaviour, ILayoutIgnorer
        {
            public bool ignoreLayout => true;
        }

        #endregion

        #region 辅助方法

        private static Transform ResolveKeysHost(RectTransform rowRoot)
        {
            HorizontalLayoutGroup layout = rowRoot.GetComponentInChildren<HorizontalLayoutGroup>(true);
            if (layout != null)
            {
                return layout.transform;
            }

            return rowRoot;
        }

        private static Image ResolveProgressImage(RectTransform root)
        {
            if (root == null)
            {
                return null;
            }

            // 特技显示模板可将 Filled Image 直接挂在根节点
            Image onRoot = root.GetComponent<Image>();
            if (onRoot != null && onRoot.type == Image.Type.Filled)
            {
                return onRoot;
            }

            Transform t = root.Find("Progress");
            if (t != null)
            {
                Image named = t.GetComponent<Image>();
                if (named != null)
                {
                    return named;
                }
            }

            if (onRoot != null)
            {
                return onRoot;
            }

            Image[] images = root.GetComponentsInChildren<Image>(true);
            TMP_Text label = root.GetComponentInChildren<TMP_Text>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == onRoot)
                {
                    continue;
                }

                if (label != null && images[i].transform == label.transform)
                {
                    continue;
                }

                return images[i];
            }

            return images.Length > 0 ? images[0] : null;
        }

        private static void SetFill(Image image, float remaining, float window)
        {
            if (image == null)
            {
                return;
            }

            if (window <= 0.0001f)
            {
                image.fillAmount = 0f;
                return;
            }

            image.fillAmount = Mathf.Clamp01(remaining / window);
        }

        /// <summary>
        /// 按键显示 A/B/X/Y；纯摇杆步骤为「&gt;」并按八方向旋转文字；摇杆+按键时保留字母并一并旋转以表示方向。
        /// </summary>
        private static void ApplyKeySlotVisual(KeySlotUi slot, StuntStepInputEvent evt)
        {
            Transform rotTarget = slot.Label.transform;
            bool hasDir = evt.JoystickDirection != StuntJoystickDirection.None;
            bool hasKey = evt.Key != KeyCode.None;

            if (hasDir && !hasKey)
            {
                slot.Label.text = ">";
            }
            else if (hasKey)
            {
                slot.Label.text = KeyCodeToLabel(evt.Key);
            }
            else
            {
                slot.Label.text = string.Empty;
            }

            if (hasDir)
            {
                float z = JoystickDirectionToLabelRotationZ(evt.JoystickDirection);
                Vector3 e = rotTarget.localEulerAngles;
                e.z = z;
                rotTarget.localEulerAngles = e;
            }
            else
            {
                Vector3 e = rotTarget.localEulerAngles;
                e.z = 0f;
                rotTarget.localEulerAngles = e;
            }
        }

        /// <summary>
        /// 默认「&gt;」尖端朝右（东），与特技摇杆「右」一致；逆时针为正。
        /// </summary>
        private static float JoystickDirectionToLabelRotationZ(StuntJoystickDirection dir)
        {
            switch (dir)
            {
                case StuntJoystickDirection.右:
                    return 0f;
                case StuntJoystickDirection.上右:
                    return 45f;
                case StuntJoystickDirection.上:
                    return 90f;
                case StuntJoystickDirection.上左:
                    return 135f;
                case StuntJoystickDirection.左:
                    return 180f;
                case StuntJoystickDirection.下左:
                    return -135f;
                case StuntJoystickDirection.下:
                    return -90f;
                case StuntJoystickDirection.下右:
                    return -45f;
                default:
                    return 0f;
            }
        }

        private static string KeyCodeToLabel(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.JoystickButton0:
                    return "A";
                case KeyCode.JoystickButton1:
                    return "B";
                case KeyCode.JoystickButton2:
                    return "X";
                case KeyCode.JoystickButton3:
                    return "Y";
                default:
                    return key.ToString();
            }
        }

        #endregion
    }
}