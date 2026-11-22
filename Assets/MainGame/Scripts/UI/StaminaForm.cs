using System.Collections;
using System.Globalization;
using GameFramework.Event;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public enum StaminaFormDisplayMode
    {
        /// <summary>选关等场景打开时保持显示。</summary>
        Persistent,
        /// <summary>展示体力变化后延迟自动关闭。</summary>
        Transient,
    }

    /// <summary>
    /// 打开 <see cref="StaminaForm"/> 时传入的配置。
    /// </summary>
    public sealed class StaminaFormOpenData
    {
        public StaminaFormDisplayMode Mode = StaminaFormDisplayMode.Transient;
        public float AutoCloseSeconds = 2.5f;
        /// <summary>打开后立即显示的体力；-1 表示读取当前值。</summary>
        public int InitialDisplayStamina = -1;
    }

    /// <summary>
    /// 独立体力窗口：显示当前体力，并在数量变化时播放数字滚动动画。
    /// </summary>
    public sealed class StaminaForm : UGuiForm
    {
        private const float MinAnimateDuration = 0.6f;
        private const float MaxAnimateDuration = 1.2f;
        private const float AnimateSecondsPerUnit = 0.05f;
        private const float PersistentRefreshInterval = 1f;

        [SerializeField] private TMP_Text m_StaminaText;

        private StaminaFormDisplayMode m_Mode = StaminaFormDisplayMode.Transient;
        private float m_AutoCloseSeconds = 3f;
        private int m_DisplayedStamina;
        private float m_PersistentRefreshTick;
        private Coroutine m_AnimateCoroutine;
        private Coroutine m_AutoCloseCoroutine;

        public StaminaFormDisplayMode Mode => m_Mode;

        internal void ConfigureTransient(float autoCloseSeconds)
        {
            m_Mode = StaminaFormDisplayMode.Transient;
            m_AutoCloseSeconds = autoCloseSeconds;
            ScheduleAutoClose();
        }

        internal void PromoteToPersistent()
        {
            m_Mode = StaminaFormDisplayMode.Persistent;
            m_PersistentRefreshTick = 0f;
            StopAutoCloseCoroutine();
            RefreshDisplayText(m_DisplayedStamina, includeRecoveryHint: true);
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            if (userData is StaminaFormOpenData openData)
            {
                m_Mode = openData.Mode;
                m_AutoCloseSeconds = openData.AutoCloseSeconds;
            }

            BuiltinDataComponent builtinData = GameEntry.BuiltinData;
            int currentStamina = builtinData != null ? builtinData.GetCurrentStamina() : 0;
            int initialStamina = userData is StaminaFormOpenData data && data.InitialDisplayStamina >= 0
                ? data.InitialDisplayStamina
                : currentStamina;

            SetDisplayedStaminaImmediate(initialStamina);

            if (initialStamina != currentStamina)
            {
                AnimateStaminaTo(currentStamina, initialStamina);
            }

            if (m_Mode == StaminaFormDisplayMode.Transient)
            {
                ScheduleAutoClose();
            }
            else
            {
                StopAutoCloseCoroutine();
                RefreshDisplayText(m_DisplayedStamina, includeRecoveryHint: true);
            }

            m_PersistentRefreshTick = 0f;

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Subscribe(StaminaChangedEvent.EventId, OnStaminaChanged);
            }
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            if (GameEntry.Event != null)
            {
                GameEntry.Event.Unsubscribe(StaminaChangedEvent.EventId, OnStaminaChanged);
            }

            StopAnimateCoroutine();
            StopAutoCloseCoroutine();
            m_Mode = StaminaFormDisplayMode.Transient;
            m_PersistentRefreshTick = 0f;
            base.OnClose(isShutdown, userData);
        }

#if UNITY_2017_3_OR_NEWER
        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#else
        protected internal override void OnUpdate(float elapseSeconds, float realElapseSeconds)
#endif
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (m_Mode != StaminaFormDisplayMode.Persistent || m_AnimateCoroutine != null)
            {
                return;
            }

            m_PersistentRefreshTick += realElapseSeconds;
            if (m_PersistentRefreshTick < PersistentRefreshInterval)
            {
                return;
            }

            m_PersistentRefreshTick = 0f;
            SyncDisplayedStaminaWithRuntime(includeRecoveryHint: true);
        }

        private void OnStaminaChanged(object sender, GameEventArgs e)
        {
            StaminaChangedEvent ne = e as StaminaChangedEvent;
            if (ne == null)
            {
                return;
            }

            AnimateStaminaTo(ne.CurrentStamina, m_DisplayedStamina);
            if (m_Mode == StaminaFormDisplayMode.Transient)
            {
                ScheduleAutoClose();
            }
        }

        private void SyncDisplayedStaminaWithRuntime(bool includeRecoveryHint)
        {
            BuiltinDataComponent builtinData = GameEntry.BuiltinData;
            if (builtinData == null)
            {
                return;
            }

            int current = builtinData.GetCurrentStamina();
            if (current == m_DisplayedStamina)
            {
                RefreshDisplayText(m_DisplayedStamina, includeRecoveryHint);
                return;
            }

            AnimateStaminaTo(current, m_DisplayedStamina);
        }

        private void SetDisplayedStaminaImmediate(int value)
        {
            StopAnimateCoroutine();
            m_DisplayedStamina = Mathf.Max(0, value);
            RefreshDisplayText(m_DisplayedStamina, m_Mode == StaminaFormDisplayMode.Persistent);
        }

        private void AnimateStaminaTo(int targetStamina, int fromStamina)
        {
            targetStamina = Mathf.Max(0, targetStamina);
            fromStamina = Mathf.Max(0, fromStamina);
            if (targetStamina == fromStamina)
            {
                SetDisplayedStaminaImmediate(targetStamina);
                return;
            }

            StopAnimateCoroutine();
            m_AnimateCoroutine = StartCoroutine(CoAnimateStamina(fromStamina, targetStamina));
        }

        private IEnumerator CoAnimateStamina(int fromStamina, int toStamina)
        {
            bool includeRecoveryHint = m_Mode == StaminaFormDisplayMode.Persistent;
            float duration = Mathf.Clamp(Mathf.Abs(toStamina - fromStamina) * AnimateSecondsPerUnit, MinAnimateDuration, MaxAnimateDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                int value = Mathf.RoundToInt(Mathf.Lerp(fromStamina, toStamina, t));
                m_DisplayedStamina = value;
                RefreshDisplayText(value, includeRecoveryHint);
                yield return null;
            }

            m_DisplayedStamina = toStamina;
            RefreshDisplayText(toStamina, includeRecoveryHint);
            m_AnimateCoroutine = null;
        }

        private void ScheduleAutoClose()
        {
            StopAutoCloseCoroutine();
            if (m_AutoCloseSeconds <= 0f)
            {
                return;
            }

            m_AutoCloseCoroutine = StartCoroutine(CoAutoClose(m_AutoCloseSeconds));
        }

        private IEnumerator CoAutoClose(float delaySeconds)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
            m_AutoCloseCoroutine = null;
            if (m_Mode == StaminaFormDisplayMode.Transient)
            {
                Close(true);
            }
        }

        private void StopAnimateCoroutine()
        {
            if (m_AnimateCoroutine != null)
            {
                StopCoroutine(m_AnimateCoroutine);
                m_AnimateCoroutine = null;
            }
        }

        private void StopAutoCloseCoroutine()
        {
            if (m_AutoCloseCoroutine != null)
            {
                StopCoroutine(m_AutoCloseCoroutine);
                m_AutoCloseCoroutine = null;
            }
        }

        private void RefreshDisplayText(int currentStamina, bool includeRecoveryHint)
        {
            if (m_StaminaText == null)
            {
                return;
            }

            BuiltinDataComponent builtinData = GameEntry.BuiltinData;
            int maxStamina = builtinData != null ? builtinData.GetStaminaMax() : Mathf.Max(1, currentStamina);
            currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);

            if (includeRecoveryHint && builtinData != null)
            {
                float nextSec = builtinData.GetSecondsUntilNextStaminaPoint();
                if (nextSec > 0.5f && currentStamina < maxStamina)
                {
                    int minutes = Mathf.FloorToInt(nextSec / 60f);
                    int seconds = Mathf.FloorToInt(nextSec % 60f);
                    m_StaminaText.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}/{1}\n{2:00}:{3:00}",
                        currentStamina,
                        maxStamina,
                        minutes,
                        seconds);
                    return;
                }
            }

            m_StaminaText.text = string.Format(
                CultureInfo.InvariantCulture,
                "{0}/{1}",
                currentStamina,
                maxStamina);
        }
    }
}
