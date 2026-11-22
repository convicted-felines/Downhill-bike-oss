using System;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 通用计时显示窗体。
    /// 支持正计时、倒计时和手动刷新显示；文本位置与字号由预制体配置。
    /// </summary>
    public class TimerForm : UGuiForm
    {
        /// <summary>
        /// 计时运行模式。
        /// </summary>
        public enum TimerMode
        {
            /// <summary>
            /// 仅显示外部传入的时间值，不在窗体内部自动推进。
            /// </summary>
            Manual,
            /// <summary>
            /// 从起始值开始持续累加。
            /// </summary>
            CountUp,
            /// <summary>
            /// 从起始值或总时长开始持续递减，直到归零。
            /// </summary>
            CountDown
        }

        /// <summary>
        /// 时间字符串显示格式。
        /// </summary>
        public enum TimerDisplayFormat
        {
            /// <summary>
            /// 自动根据时长决定显示格式。
            /// </summary>
            Auto,
            /// <summary>
            /// 仅显示总秒数。
            /// </summary>
            SecondsOnly,
            /// <summary>
            /// 显示为 分:秒。
            /// </summary>
            MinutesSeconds,
            /// <summary>
            /// 显示为 时:分:秒。
            /// </summary>
            HoursMinutesSeconds
        }

        /// <summary>
        /// 计时器初始化参数。
        /// 外部在打开窗体或重新配置时传入，用于控制计时模式和文本格式。
        /// </summary>
        [Serializable]
        public sealed class TimerParams
        {
            public TimerMode Mode = TimerMode.CountDown;
            public float StartSeconds = 0f;
            public float CountdownDuration = 60f;
            public bool AutoStart = true;
            public string Prefix = string.Empty;
            public string Suffix = string.Empty;
            public bool ShowMilliseconds = false;
            public bool ForceShowHours = false;
            public TimerDisplayFormat DisplayFormat = TimerDisplayFormat.Auto;
            public bool AutoHideWhenFinished = false;

            /// <summary>
            /// 复制一份参数，避免外部继续修改原对象时影响窗体内部状态。
            /// </summary>
            public TimerParams Clone()
            {
                return new TimerParams
                {
                    Mode = Mode,
                    StartSeconds = StartSeconds,
                    CountdownDuration = CountdownDuration,
                    AutoStart = AutoStart,
                    Prefix = Prefix,
                    Suffix = Suffix,
                    ShowMilliseconds = ShowMilliseconds,
                    ForceShowHours = ForceShowHours,
                    DisplayFormat = DisplayFormat,
                    AutoHideWhenFinished = AutoHideWhenFinished
                };
            }
        }

        [Header("计时文本")]
        [SerializeField] private TextMeshProUGUI m_TimerText;

        private const TimerMode DefaultMode = TimerMode.CountDown;
        private const float DefaultStartSeconds = 10f;
        private const float DefaultCountdownDuration = 10f;
        private const bool DefaultAutoStart = true;
        private const TimerDisplayFormat DefaultDisplayFormat = TimerDisplayFormat.MinutesSeconds;
        private const bool DefaultShowMilliseconds = false;
        private const bool DefaultForceShowHours = false;
        private const string DefaultPrefix = "";
        private const string DefaultSuffix = "";

        private TimerParams m_CurrentParams;
        private float m_CurrentSeconds;
        private bool m_IsRunning;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            EnsureTimerText();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            EnsureTimerText();

            TimerParams timerParams = userData as TimerParams;
            if (timerParams == null)
            {
                timerParams = CreateDefaultParams();
            }

            Configure(timerParams, true);
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            m_IsRunning = false;
            base.OnClose(isShutdown, userData);
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (!m_IsRunning || m_CurrentParams == null)
            {
                return;
            }

            switch (m_CurrentParams.Mode)
            {
                case TimerMode.CountUp:
                    m_CurrentSeconds += elapseSeconds;
                    break;

                case TimerMode.CountDown:
                    m_CurrentSeconds = Mathf.Max(0f, m_CurrentSeconds - elapseSeconds);
                    if (m_CurrentSeconds <= 0f)
                    {
                        m_IsRunning = false;
                        if (m_CurrentParams.AutoHideWhenFinished && m_TimerText != null)
                        {
                            m_TimerText.gameObject.SetActive(false);
                        }
                    }
                    break;
            }

            RefreshDisplay();
        }

        /// <summary>
        /// 使用新的计时参数重新配置显示。
        /// </summary>
        /// <param name="timerParams">新的计时参数；传 null 时使用默认参数。</param>
        /// <param name="restart">是否按参数初始值重置当前时间并重新进入对应运行状态。</param>
        public void Configure(TimerParams timerParams, bool restart)
        {
            m_CurrentParams = timerParams != null ? timerParams.Clone() : CreateDefaultParams();
            EnsureTimerText();

            if (m_TimerText != null)
            {
                m_TimerText.gameObject.SetActive(true);
            }

            if (restart)
            {
                m_CurrentSeconds = ResolveInitialSeconds(m_CurrentParams);
                m_IsRunning = m_CurrentParams.AutoStart && m_CurrentParams.Mode != TimerMode.Manual;
            }
            else
            {
                m_CurrentSeconds = ResolveInitialSeconds(m_CurrentParams);
                m_IsRunning = false;
            }

            RefreshDisplay();
        }

        /// <summary>
        /// 手动刷新当前显示秒数。
        /// 适合外部自行维护剩余时间或当前时间的场景。
        /// </summary>
        /// <param name="seconds">要显示的秒数，小于 0 时会按 0 处理。</param>
        public void UpdateDisplay(float seconds)
        {
            m_CurrentSeconds = Mathf.Max(0f, seconds);
            if (m_CurrentParams != null && m_TimerText != null && !m_TimerText.gameObject.activeSelf)
            {
                m_TimerText.gameObject.SetActive(true);
            }

            RefreshDisplay();
        }

        /// <summary>
        /// 更新时间文本后缀（不重置当前计时）。
        /// </summary>
        public void SetSuffix(string suffix)
        {
            if (m_CurrentParams == null)
            {
                return;
            }

            m_CurrentParams.Suffix = suffix ?? string.Empty;
            RefreshDisplay();
        }

        /// <summary>
        /// 控制自动计时模式是否继续运行。
        /// 对 Manual 模式无效。
        /// </summary>
        /// <param name="isRunning">true 为继续计时，false 为暂停计时。</param>
        public void SetRunning(bool isRunning)
        {
            if (m_CurrentParams != null && m_CurrentParams.Mode != TimerMode.Manual)
            {
                m_IsRunning = isRunning;
            }
        }

        /// <summary>
        /// 重置当前计时值。
        /// 可选在重置后立刻继续自动计时。
        /// </summary>
        /// <param name="seconds">重置后的秒数。</param>
        /// <param name="autoRun">是否在重置后自动开始运行；仅对非 Manual 模式有效。</param>
        public void ResetTimer(float seconds, bool autoRun = false)
        {
            m_CurrentSeconds = Mathf.Max(0f, seconds);
            m_IsRunning = autoRun && m_CurrentParams != null && m_CurrentParams.Mode != TimerMode.Manual;
            RefreshDisplay();
        }

        /// <summary>
        /// 当前计时器内部保存的秒数。
        /// </summary>
        public float CurrentSeconds => m_CurrentSeconds;

        private TimerParams CreateDefaultParams()
        {
            return new TimerParams
            {
                Mode = DefaultMode,
                StartSeconds = DefaultStartSeconds,
                CountdownDuration = DefaultCountdownDuration,
                AutoStart = DefaultAutoStart,
                Prefix = DefaultPrefix,
                Suffix = DefaultSuffix,
                ShowMilliseconds = DefaultShowMilliseconds,
                ForceShowHours = DefaultForceShowHours,
                DisplayFormat = DefaultDisplayFormat
            };
        }

        private void EnsureTimerText()
        {
            if (m_TimerText != null)
            {
                return;
            }

            Transform existing = transform.Find("TimerText");
            if (existing != null)
            {
                m_TimerText = existing.GetComponent<TextMeshProUGUI>();
            }

            if (m_TimerText == null)
            {
                Log.Warning("TimerForm: TimerText is missing on prefab.");
            }
        }

        private void RefreshDisplay()
        {
            if (m_TimerText == null || m_CurrentParams == null)
            {
                return;
            }

            string body = FormatTime(m_CurrentSeconds, m_CurrentParams);
            m_TimerText.text = string.Concat(
                m_CurrentParams.Prefix ?? string.Empty,
                body,
                m_CurrentParams.Suffix ?? string.Empty);
        }

        private static float ResolveInitialSeconds(TimerParams timerParams)
        {
            if (timerParams == null)
            {
                return 0f;
            }

            switch (timerParams.Mode)
            {
                case TimerMode.CountDown:
                    return Mathf.Max(0f, timerParams.StartSeconds > 0f ? timerParams.StartSeconds : timerParams.CountdownDuration);

                case TimerMode.CountUp:
                case TimerMode.Manual:
                default:
                    return Mathf.Max(0f, timerParams.StartSeconds);
            }
        }

        private static string FormatTime(float seconds, TimerParams timerParams)
        {
            float safeSeconds = Mathf.Max(0f, seconds);
            TimerDisplayFormat format = timerParams.DisplayFormat;
            if (format == TimerDisplayFormat.Auto)
            {
                format = timerParams.ForceShowHours || safeSeconds >= 3600f
                    ? TimerDisplayFormat.HoursMinutesSeconds
                    : TimerDisplayFormat.MinutesSeconds;
            }

            if (timerParams.ShowMilliseconds)
            {
                int totalMilliseconds = Mathf.FloorToInt(safeSeconds * 1000f);
                int totalSeconds = totalMilliseconds / 1000;
                int milliseconds = totalMilliseconds % 1000;
                int hours = totalSeconds / 3600;
                int minutes = (totalSeconds % 3600) / 60;
                int wholeSeconds = totalSeconds % 60;

                switch (format)
                {
                    case TimerDisplayFormat.SecondsOnly:
                        return string.Format("{0}.{1:000}", totalSeconds, milliseconds);

                    case TimerDisplayFormat.HoursMinutesSeconds:
                        return string.Format("{0:00}:{1:00}:{2:00}.{3:000}", hours, minutes, wholeSeconds, milliseconds);

                    case TimerDisplayFormat.MinutesSeconds:
                    default:
                        return string.Format("{0:00}:{1:00}.{2:000}", totalSeconds / 60, wholeSeconds, milliseconds);
                }
            }

            int displaySeconds = timerParams.Mode == TimerMode.CountDown
                ? Mathf.CeilToInt(safeSeconds)
                : Mathf.FloorToInt(safeSeconds);
            int displayHours = displaySeconds / 3600;
            int displayMinutes = (displaySeconds % 3600) / 60;
            int displayWholeSeconds = displaySeconds % 60;

            switch (format)
            {
                case TimerDisplayFormat.SecondsOnly:
                    return displaySeconds.ToString();

                case TimerDisplayFormat.HoursMinutesSeconds:
                    return string.Format("{0:00}:{1:00}:{2:00}", displayHours, displayMinutes, displayWholeSeconds);

                case TimerDisplayFormat.MinutesSeconds:
                default:
                    return string.Format("{0:00}:{1:00}", displaySeconds / 60, displayWholeSeconds);
            }
        }
    }
}
