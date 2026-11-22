using System.Collections;
using System.Globalization;
using GameFramework.Event;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public enum GoldFormDisplayMode
    {
        /// <summary>由外部持有引用，关闭商店等场景时再关闭。</summary>
        Persistent,
        /// <summary>展示金币变化后延迟自动关闭。</summary>
        Transient,
    }

    /// <summary>
    /// 打开 <see cref="GoldForm"/> 时传入的配置。
    /// </summary>
    public sealed class GoldFormOpenData
    {
        public GoldFormDisplayMode Mode = GoldFormDisplayMode.Transient;
        public float AutoCloseSeconds = 2.5f;
        /// <summary>打开后立即显示的金币数；-1 表示读取当前持久化值。</summary>
        public int InitialDisplayGold = -1;
    }

    /// <summary>
    /// 独立金币窗口：显示当前金币，并在数量变化时播放数字滚动动画。
    /// </summary>
    public sealed class GoldForm : UGuiForm
    {
        private const float MinAnimateDuration = 0.35f;
        private const float MaxAnimateDuration = 1.2f;
        private const float AnimateSecondsPerUnit = 0.04f;

        [SerializeField] private TMP_Text m_GoldAmountText;

        private GoldFormDisplayMode m_Mode = GoldFormDisplayMode.Transient;
        private float m_AutoCloseSeconds = 2.5f;
        private int m_DisplayedGold;
        private Coroutine m_AnimateCoroutine;
        private Coroutine m_AutoCloseCoroutine;

        public GoldFormDisplayMode Mode => m_Mode;

        internal void ConfigureTransient(float autoCloseSeconds)
        {
            m_Mode = GoldFormDisplayMode.Transient;
            m_AutoCloseSeconds = autoCloseSeconds;
            ScheduleAutoClose();
        }

        internal void PromoteToPersistent()
        {
            m_Mode = GoldFormDisplayMode.Persistent;
            StopAutoCloseCoroutine();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);

            if (userData is GoldFormOpenData openData)
            {
                m_Mode = openData.Mode;
                m_AutoCloseSeconds = openData.AutoCloseSeconds;
            }

            int currentGold = GameEntry.Setting.GetGameGold();
            int initialGold = userData is GoldFormOpenData data && data.InitialDisplayGold >= 0
                ? data.InitialDisplayGold
                : currentGold;

            SetDisplayedGoldImmediate(initialGold);

            if (initialGold != currentGold)
            {
                AnimateGoldTo(currentGold, initialGold);
            }

            if (m_Mode == GoldFormDisplayMode.Transient)
            {
                ScheduleAutoClose();
            }
            else
            {
                StopAutoCloseCoroutine();
            }

            if (GameEntry.Event != null)
            {
                GameEntry.Event.Subscribe(GameGoldChangedEvent.EventId, OnGameGoldChanged);
            }
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            if (GameEntry.Event != null)
            {
                GameEntry.Event.Unsubscribe(GameGoldChangedEvent.EventId, OnGameGoldChanged);
            }
            StopAnimateCoroutine();
            StopAutoCloseCoroutine();
            m_Mode = GoldFormDisplayMode.Transient;
            base.OnClose(isShutdown, userData);
        }

        private void OnGameGoldChanged(object sender, GameEventArgs e)
        {
            GameGoldChangedEvent ne = e as GameGoldChangedEvent;
            if (ne == null)
            {
                return;
            }

            AnimateGoldTo(ne.CurrentGold, m_DisplayedGold);
            if (m_Mode == GoldFormDisplayMode.Transient)
            {
                ScheduleAutoClose();
            }
        }

        private void SetDisplayedGoldImmediate(int value)
        {
            StopAnimateCoroutine();
            m_DisplayedGold = Mathf.Max(0, value);
            UpdateGoldText(m_DisplayedGold);
        }

        private void AnimateGoldTo(int targetGold, int fromGold)
        {
            targetGold = Mathf.Max(0, targetGold);
            fromGold = Mathf.Max(0, fromGold);
            if (targetGold == fromGold)
            {
                SetDisplayedGoldImmediate(targetGold);
                return;
            }

            StopAnimateCoroutine();
            m_AnimateCoroutine = StartCoroutine(CoAnimateGold(fromGold, targetGold));
        }

        private IEnumerator CoAnimateGold(int fromGold, int toGold)
        {
            float duration = Mathf.Clamp(Mathf.Abs(toGold - fromGold) * AnimateSecondsPerUnit, MinAnimateDuration, MaxAnimateDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                int value = Mathf.RoundToInt(Mathf.Lerp(fromGold, toGold, t));
                m_DisplayedGold = value;
                UpdateGoldText(value);
                yield return null;
            }

            m_DisplayedGold = toGold;
            UpdateGoldText(toGold);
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
            if (m_Mode == GoldFormDisplayMode.Transient)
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

        private void UpdateGoldText(int gold)
        {
            if (m_GoldAmountText == null)
            {
                return;
            }

            m_GoldAmountText.text = gold.ToString(CultureInfo.InvariantCulture);
        }
    }
}
