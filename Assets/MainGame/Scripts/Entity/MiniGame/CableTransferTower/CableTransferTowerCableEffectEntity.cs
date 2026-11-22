using System;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 出发塔就绪时由 <see cref="CableTransferTowerLinkUtility"/> 创建，用 LineRenderer 连接出发塔与目标 Spot 传送点。
    /// 对应 <see cref="MiniGameLogicIds.CableTransferLinkEffect"/>。
    /// </summary>
    public sealed class CableTransferTowerCableEffectEntity : Entity
    {
        private CableTransferTowerCableEffectEntityData m_Data;
        private LineRenderer m_LineRenderer;
        private float m_RevealElapsed;
        private bool m_RevealComplete;
        private Action m_OnRevealComplete;

        /// <summary>线缆延长动画是否已完成（无动画时创建后即为 true）。</summary>
        public bool IsRevealComplete => m_RevealComplete;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_Data = userData as CableTransferTowerCableEffectEntityData;
            if (m_Data == null)
            {
                Log.Error("{0}: userData is not {1}.", nameof(CableTransferTowerCableEffectEntity), nameof(CableTransferTowerCableEffectEntityData));
                return;
            }

            m_LineRenderer = GetComponent<LineRenderer>();
            if (m_LineRenderer == null)
            {
                Log.Warning("{0}: missing LineRenderer.", nameof(CableTransferTowerCableEffectEntity));
                return;
            }

            m_LineRenderer.useWorldSpace = true;
            m_LineRenderer.positionCount = 2;
            m_RevealElapsed = 0f;
            m_RevealComplete = m_Data.RevealDuration <= 0f || m_Data.RevealSourceSpotId <= 0;
            m_OnRevealComplete = null;
            RefreshLineEndpoints();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);

            if (!m_RevealComplete && m_Data != null && m_Data.RevealDuration > 0f)
            {
                m_RevealElapsed += elapseSeconds;
                if (m_RevealElapsed >= m_Data.RevealDuration)
                {
                    m_RevealElapsed = m_Data.RevealDuration;
                    CompleteReveal();
                }
            }

            RefreshLineEndpoints();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            Action callback = m_OnRevealComplete;
            m_OnRevealComplete = null;
            m_Data = null;
            m_LineRenderer = null;
            m_RevealElapsed = 0f;
            m_RevealComplete = false;
            base.OnHide(isShutdown, userData);
            callback?.Invoke();
        }

        /// <summary>
        /// 注册线缆延长完成回调；若已完成则立即调用。
        /// </summary>
        public void SetRevealCompleteCallback(Action onRevealComplete)
        {
            if (m_RevealComplete)
            {
                onRevealComplete?.Invoke();
                return;
            }

            m_OnRevealComplete = onRevealComplete;
        }

        private void CompleteReveal()
        {
            if (m_RevealComplete)
            {
                return;
            }

            m_RevealComplete = true;
            Action callback = m_OnRevealComplete;
            m_OnRevealComplete = null;
            callback?.Invoke();
        }

        private void RefreshLineEndpoints()
        {
            if (m_Data == null || m_LineRenderer == null)
            {
                return;
            }

            if (!CableTransferTowerLinkUtility.TryGetCableLinkEndpoints(m_Data.SpotIdA, m_Data.SpotIdB, out Vector3 pointA, out Vector3 pointB))
            {
                return;
            }

            Vector3 start;
            Vector3 end;
            if (m_Data.RevealSourceSpotId > 0 && m_Data.RevealSourceSpotId == m_Data.SpotIdB)
            {
                start = pointB;
                end = pointA;
            }
            else
            {
                start = pointA;
                end = pointB;
            }

            float t = 1f;
            if (!m_RevealComplete && m_Data.RevealDuration > 0f)
            {
                t = Mathf.Clamp01(m_RevealElapsed / m_Data.RevealDuration);
            }

            m_LineRenderer.SetPosition(0, start);
            m_LineRenderer.SetPosition(1, Vector3.Lerp(start, end, t));
        }
    }
}
