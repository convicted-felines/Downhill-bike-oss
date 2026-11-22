using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 单例信息列表窗体：竖向列表由预制体布局；行项由 <see cref="GlobalUIElementPool"/> 管理。
    /// 通过 <see cref="UIExtension.ShowInfoMessageList"/> 打开并追加；无消息时延迟一帧自动关闭。
    /// </summary>
    public sealed class InfoMessageListForm : UGuiForm
    {
        private const float NoAutoRemove = -1f;
        private const string GlobalPoolKeyLine = "InfoMessageListForm_Line";

        [SerializeField] private RectTransform m_ContentRoot;
        [SerializeField] private TextMeshProUGUI m_LineTemplate;
        [SerializeField] private int m_LinePoolCapacity = 32;

        private UGuiElementPool<TextMeshProUGUI> m_LinePool;
        private readonly List<MessageLine> m_Lines = new List<MessageLine>();
        private bool m_CloseNextFrame;

        private sealed class MessageLine
        {
            public long Id;
            public TextMeshProUGUI Text;
            /// <summary>剩余秒数，小于 0 表示不自动移除。</summary>
            public float Remaining;
        }

        /// <summary>
        /// 追加一条显示信息，返回消息 Id（供 <see cref="UIExtension.CloseInfoMessage"/> 关闭）。
        /// <paramref name="durationSeconds"/> 小于 0 时不自动消失。
        /// </summary>
        public void AddInfoMessage(long id, string message, float durationSeconds = NoAutoRemove)
        {
            if (id == 0 || string.IsNullOrEmpty(message))
            {
                return;
            }

            AddLine(id, message, durationSeconds);
        }

        /// <summary>按 Id 移除一条信息；不存在时无操作。</summary>
        public bool RemoveInfoMessage(long id)
        {
            if (id == 0)
            {
                return false;
            }

            for (int i = m_Lines.Count - 1; i >= 0; i--)
            {
                if (m_Lines[i].Id == id)
                {
                    RemoveLineAt(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>按 Id 更新已显示信息的文案；不存在时返回 false。</summary>
        public bool TryUpdateInfoMessage(long id, string message)
        {
            if (id == 0 || string.IsNullOrEmpty(message))
            {
                return false;
            }

            for (int i = 0; i < m_Lines.Count; i++)
            {
                if (m_Lines[i].Id != id)
                {
                    continue;
                }

                if (m_Lines[i].Text != null)
                {
                    m_Lines[i].Text.text = message;
                }

                return true;
            }

            return false;
        }

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            if (m_ContentRoot == null || m_LineTemplate == null)
            {
                Log.Error("InfoMessageListForm: 请在预制体上绑定 ContentRoot 与 LineTemplate（文本行模板）。");
                return;
            }

            m_LinePool = GlobalUIElementPool.GetOrCreate(
                GlobalPoolKeyLine,
                m_LineTemplate,
                m_ContentRoot,
                0,
                m_LinePoolCapacity);
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            m_CloseNextFrame = false;
            UIExtension.FlushPendingInfoMessages(this);

            if (userData is InfoMessageOpenData openData && !string.IsNullOrEmpty(openData.Message))
            {
                AddLine(UIExtension.AllocateInfoMessageId(), openData.Message, openData.DurationSeconds);
            }

            if (m_Lines.Count == 0)
            {
                ScheduleCloseIfEmpty();
            }
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            m_CloseNextFrame = false;
            ClearAllLines();
            if (isShutdown)
            {
                GlobalUIElementPool.DestroyPool(GlobalPoolKeyLine);
                m_LinePool = null;
            }

            base.OnClose(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (m_CloseNextFrame)
            {
                m_CloseNextFrame = false;
                Close(true);
                return;
            }

            for (int i = m_Lines.Count - 1; i >= 0; i--)
            {
                MessageLine line = m_Lines[i];
                if (line.Remaining < 0f)
                {
                    continue;
                }

                line.Remaining -= elapseSeconds;
                if (line.Remaining <= 0f)
                {
                    RemoveLineAt(i);
                }
            }
        }

        /// <summary>
        /// 通过 <c>OpenUIForm</c> 传入的首条数据（可选）。
        /// </summary>
        public sealed class InfoMessageOpenData
        {
            public string Message;
            public float DurationSeconds = NoAutoRemove;
        }

        private void AddLine(long id, string message, float durationSeconds)
        {
            if (m_LinePool == null)
            {
                return;
            }

            m_CloseNextFrame = false;

            TextMeshProUGUI tmp = m_LinePool.Spawn(m_ContentRoot);
            if (tmp == null)
            {
                return;
            }

            tmp.text = message;

            var line = new MessageLine
            {
                Id = id,
                Text = tmp,
                Remaining = durationSeconds < 0f ? -1f : durationSeconds
            };
            m_Lines.Add(line);
        }

        private void RemoveLineAt(int index)
        {
            MessageLine line = m_Lines[index];
            m_Lines.RemoveAt(index);
            if (m_LinePool != null && line.Text != null)
            {
                m_LinePool.Recycle(line.Text);
            }

            ScheduleCloseIfEmpty();
        }

        private void ScheduleCloseIfEmpty()
        {
            if (m_Lines.Count == 0)
            {
                m_CloseNextFrame = true;
            }
        }

        public void ClearAllLines()
        {
            if (m_LinePool != null)
            {
                for (int i = 0; i < m_Lines.Count; i++)
                {
                    if (m_Lines[i].Text != null)
                    {
                        m_LinePool.Recycle(m_Lines[i].Text);
                    }
                }
            }

            m_Lines.Clear();
            ScheduleCloseIfEmpty();
        }
    }
}
