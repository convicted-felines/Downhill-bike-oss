using System.Collections.Generic;
using GameFramework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 轻量虚拟摇杆：挂在 UIForm 预制体上，受 UI 组件生命周期管理。
    /// 摇杆指针事件只挂在拖拽区域上，避免父节点 IDragHandler 在虚拟按键上滑动时触发 PointerUp 取消按住。
    /// </summary>
    public class GameControlForm : UGuiForm
    {
        [SerializeField] private RectTransform m_background;
        [SerializeField] private RectTransform m_handle;
        [SerializeField] private RectTransform m_dragArea;
        [SerializeField] private float m_radius = 120f;
        [Header("Look Input")]
        [SerializeField] private RectTransform m_lookDragArea;
        [Tooltip("这些区域内的触摸不会启动视角滑动，例如右侧 A/B/X/Y 按钮组。")]
        [SerializeField] private RectTransform[] m_lookIgnoreAreas;
        [SerializeField] private float m_lookSensitivityX = 2f;
        [SerializeField] private float m_lookSensitivityY = 2f;
        [SerializeField] private float m_lookMaxSwipeSpeed = 1500f;
        [Range(0f, 1f)]
        [SerializeField] private float m_lookMinTurnSpeed = 0.1f;

        [SerializeField] private TMP_Text m_speedText;
        [Header("Sprint Charge")]
        [SerializeField] private Image m_sprintChargeFillImage;

        private int m_activePointerId = int.MinValue;
        private Vector2 m_axis;
        private Vector2 m_backgroundOrigin;
        private RectTransform m_handleParent;
        private int m_lookPointerId = int.MinValue;
        private Vector2 m_lookLastPos;
        private Vector2 m_lookLastDirection;
        private Vector2 m_lookAxis;
        private Camera m_eventCamera;
        private PointerEventData m_lookPointerEventData;
        private readonly List<RaycastResult> m_lookRaycastResults = new List<RaycastResult>(16);
        private bool m_rightTriggerHeld;
        private bool m_leftTriggerHeld;

        public float GetHorizontalAxis()
        {
            return m_axis.x;
        }

        public float GetVerticalAxis()
        {
            return m_axis.y;
        }

        public float GetLookHorizontalAxis()
        {
            return m_lookAxis.x;
        }

        public float GetLookVerticalAxis()
        {
            return m_lookAxis.y;
        }

        public float GetRightTriggerAxis()
        {
            return m_rightTriggerHeld ? 1f : 0f;
        }

        public float GetLeftTriggerAxis()
        {
            return m_leftTriggerHeld ? 1f : 0f;
        }

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            // EnsureReferences();
            // CacheEventCamera();
            // ResetState();
        }

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            EnsureReferences();
            CacheEventCamera();
            ResetState();
            GameEntry.Control.gameControlForm = this;

            Log.Info("GameControlForm.控制窗口打开");
        }

        protected override void OnClose(bool isShutdown, object userData)
        {
            if (GameEntry.Control != null && ReferenceEquals(GameEntry.Control.gameControlForm, this))
            {
                GameEntry.Control.gameControlForm = null;
            }

            ResetLookState();
            ReleaseVirtualControlKeys();
            base.OnClose(isShutdown, userData);
        }

        protected override void OnPause()
        {
            ReleaseVirtualControlKeys();
            base.OnPause();
        }

        private void EnsureReferences()
        {
            if (m_dragArea == null)
            {
                m_dragArea = transform as RectTransform;
            }

            if (m_lookDragArea == null)
            {
                m_lookDragArea = m_dragArea;
            }

            m_handleParent = m_handle != null ? m_handle.parent as RectTransform : null;

            if (m_background != null && m_dragArea != null)
            {
                Vector3 backgroundWorldPosition = m_background.position;
                m_backgroundOrigin = m_dragArea.InverseTransformPoint(backgroundWorldPosition);
            }

            EnsureJoystickDragArea();
        }

        /// <summary>
        /// 将摇杆指针事件绑到拖拽区域，而不是整窗体，避免 A/B/X/Y 等按键滑动时被父级拖拽取消。
        /// </summary>
        private void EnsureJoystickDragArea()
        {
            if (m_dragArea == null)
            {
                return;
            }

            if (m_dragArea.GetComponent<Graphic>() == null)
            {
                Image hitArea = m_dragArea.gameObject.AddComponent<Image>();
                hitArea.color = new Color(1f, 1f, 1f, 0f);
                hitArea.raycastTarget = true;
            }
            else
            {
                Graphic graphic = m_dragArea.GetComponent<Graphic>();
                graphic.raycastTarget = true;
            }

            JoystickPointerRelay relay = m_dragArea.GetComponent<JoystickPointerRelay>();
            if (relay == null)
            {
                relay = m_dragArea.gameObject.AddComponent<JoystickPointerRelay>();
            }

            relay.Bind(this);
        }

        private void HandleJoystickPointerDown(PointerEventData eventData)
        {
            if (m_activePointerId != int.MinValue)
            {
                return;
            }

            m_activePointerId = eventData.pointerId;
            UpdateFromPointer(eventData.position);
        }

        private void HandleJoystickDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != m_activePointerId)
            {
                return;
            }

            UpdateFromPointer(eventData.position);
        }

        private void HandleJoystickPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != m_activePointerId)
            {
                return;
            }

            ResetState();
        }

        /// <summary>
        /// 仅挂在摇杆拖拽区域上的指针中继，避免 GameControlForm 根节点成为 IDragHandler。
        /// </summary>
        private sealed class JoystickPointerRelay : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            private GameControlForm m_owner;

            public void Bind(GameControlForm owner)
            {
                m_owner = owner;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                m_owner?.HandleJoystickPointerDown(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                m_owner?.HandleJoystickDrag(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                m_owner?.HandleJoystickPointerUp(eventData);
            }
        }

        private void OnDisable()
        {
            ResetState();
            ResetLookState();
            m_rightTriggerHeld = false;
            m_leftTriggerHeld = false;
        }

        private void Update()
        {
            UpdateLookInput();
            UpdateSpeedDisplay();
            UpdateSprintChargeDisplay();
        }

        private void UpdateSpeedDisplay()
        {
            if (m_speedText == null)
            {
                return;
            }

            if (GameEntry.Control?.MainBikeEntity is BikeController bike
                && bike.IsRiding
                && bike._BikeControllerPrefabData != null)
            {
                float speedKmh = bike._BikeControllerPrefabData.speed * 3.6f;
                m_speedText.text = Utility.Text.Format("{0} km/h", speedKmh.ToString("F1"));
                return;
            }

            m_speedText.text = string.Empty;
        }

        private void UpdateSprintChargeDisplay()
        {
            if (m_sprintChargeFillImage == null)
            {
                return;
            }

            if (GameEntry.Control?.MainBikeEntity is BikeController bike
                && bike.IsRiding)
            {
                m_sprintChargeFillImage.fillAmount = bike.SprintChargeNormalized;
                return;
            }

            m_sprintChargeFillImage.fillAmount = 0f;
        }

        private void CacheEventCamera()
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            m_eventCamera = parentCanvas != null ? parentCanvas.worldCamera : null;
        }

        private void UpdateFromPointer(Vector2 screenPosition)
        {
            if (m_dragArea == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_dragArea, screenPosition, m_eventCamera, out Vector2 localPoint))
            {
                return;
            }

            Vector2 delta = localPoint - m_backgroundOrigin;
            Vector2 clampedDelta = Vector2.ClampMagnitude(delta, m_radius);
            m_axis = clampedDelta / m_radius;

            SetHandlePositionInDragArea(m_backgroundOrigin + clampedDelta);
        }

        private void ResetState()
        {
            m_activePointerId = int.MinValue;
            m_axis = Vector2.zero;
            SetHandlePositionInDragArea(m_backgroundOrigin);
        }

        private void ResetLookState()
        {
            m_lookPointerId = int.MinValue;
            m_lookAxis = Vector2.zero;
            m_lookLastDirection = Vector2.zero;
        }

        private void UpdateLookInput()
        {
            if (m_lookDragArea == null)
            {
                m_lookAxis = Vector2.zero;
                return;
            }

            bool hasInput = false;
            int touchCount = PointerInputUtility.TouchCount;

            for (int i = 0; i < touchCount; i++)
            {
                if (!PointerInputUtility.TryGetTouch(i, out int fingerId, out Vector2 touchPos, out TouchPhase touchPhase))
                {
                    continue;
                }

                bool isTargetPointer = m_lookPointerId == fingerId;
                bool isInsideLookArea = RectTransformUtility.RectangleContainsScreenPoint(m_lookDragArea, touchPos, m_eventCamera);

                if (touchPhase == TouchPhase.Began)
                {
                    if (m_lookPointerId == int.MinValue && isInsideLookArea && !IsLookBlockedAt(touchPos))
                    {
                        m_lookPointerId = fingerId;
                        m_lookLastPos = touchPos;
                        m_lookLastDirection = Vector2.zero;
                        m_lookAxis = Vector2.zero;
                    }

                    continue;
                }

                if (!isTargetPointer)
                {
                    continue;
                }

                if (touchPhase == TouchPhase.Moved || touchPhase == TouchPhase.Stationary)
                {
                    hasInput = true;
                    UpdateLookAxis(touchPos);
                }
                else if (touchPhase == TouchPhase.Ended || touchPhase == TouchPhase.Canceled)
                {
                    ResetLookState();
                }

                break;
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (touchCount == 0)
            {
                Vector2 mousePos = PointerInputUtility.MousePosition;
                bool mouseInsideLookArea = RectTransformUtility.RectangleContainsScreenPoint(m_lookDragArea, mousePos, m_eventCamera);

                if (PointerInputUtility.GetMouseButtonDown(0) && mouseInsideLookArea && !IsLookBlockedAt(mousePos))
                {
                    m_lookPointerId = -1;
                    m_lookLastPos = mousePos;
                    m_lookLastDirection = Vector2.zero;
                    m_lookAxis = Vector2.zero;
                }
                else if (PointerInputUtility.GetMouseButton(0) && m_lookPointerId == -1)
                {
                    hasInput = true;
                    UpdateLookAxis(mousePos);
                }
                else if (PointerInputUtility.GetMouseButtonUp(0) && m_lookPointerId == -1)
                {
                    ResetLookState();
                }
            }
#endif

            if (!hasInput && m_lookPointerId == int.MinValue)
            {
                m_lookAxis = Vector2.zero;
            }
        }

        /// <summary>
        /// 按钮等可点击 UI 上的触摸不启动视角滑动。视角区走指针工具读取，不会被 EventSystem 自动拦截。
        /// </summary>
        private bool IsLookBlockedAt(Vector2 screenPosition)
        {
            if (m_lookIgnoreAreas != null)
            {
                for (int i = 0; i < m_lookIgnoreAreas.Length; i++)
                {
                    RectTransform ignoreArea = m_lookIgnoreAreas[i];
                    if (ignoreArea != null
                        && ignoreArea.gameObject.activeInHierarchy
                        && RectTransformUtility.RectangleContainsScreenPoint(ignoreArea, screenPosition, m_eventCamera))
                    {
                        return true;
                    }
                }
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (m_lookPointerEventData == null)
            {
                m_lookPointerEventData = new PointerEventData(eventSystem);
            }
            else
            {
                m_lookPointerEventData.Reset();
            }

            m_lookPointerEventData.position = screenPosition;
            m_lookRaycastResults.Clear();
            eventSystem.RaycastAll(m_lookPointerEventData, m_lookRaycastResults);

            for (int i = 0; i < m_lookRaycastResults.Count; i++)
            {
                GameObject hit = m_lookRaycastResults[i].gameObject;
                if (hit == null || IsLookAreaTransform(hit.transform))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private bool IsLookAreaTransform(Transform hitTransform)
        {
            return m_lookDragArea != null
                && hitTransform != null
                && (hitTransform == m_lookDragArea || hitTransform.IsChildOf(m_lookDragArea));
        }

        private void UpdateLookAxis(Vector2 currentPosition)
        {
            Vector2 delta = currentPosition - m_lookLastPos;
            m_lookLastPos = currentPosition;

            if (delta.sqrMagnitude > 0.0001f)
            {
                m_lookLastDirection = delta.normalized;
            }

            if (m_lookLastDirection == Vector2.zero)
            {
                m_lookAxis = Vector2.zero;
                return;
            }

            float deltaTime = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float swipeSpeed = delta.magnitude / deltaTime;
            float speedRate = Mathf.Clamp01(swipeSpeed / Mathf.Max(m_lookMaxSwipeSpeed, 1f));
            float turnSpeed = Mathf.Lerp(m_lookMinTurnSpeed, 1f, speedRate);

            float horizontal = m_lookLastDirection.x * turnSpeed * m_lookSensitivityX;
            float vertical = m_lookLastDirection.y * turnSpeed * m_lookSensitivityY;
            m_lookAxis = Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);
        }

        private void SetHandlePositionInDragArea(Vector2 dragAreaLocalPoint)
        {
            if (m_handle == null || m_handleParent == null || m_dragArea == null)
            {
                return;
            }

            Vector3 targetWorldPosition = m_dragArea.TransformPoint(dragAreaLocalPoint);
            Vector2 targetScreenPoint = RectTransformUtility.WorldToScreenPoint(m_eventCamera, targetWorldPosition);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_handleParent, targetScreenPoint, m_eventCamera, out Vector2 localPointInHandleParent))
            {
                return;
            }

            m_handle.anchoredPosition = localPointInHandleParent;
        }


        public void OnVirtualXDown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.X, true);
        }

        public void OnVirtualXUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.X, false);
        }

        public void OnVirtualYDown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.Y, true);
        }

        public void OnVirtualYUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.Y, false);
        }

        public void OnVirtualADown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.A, true);
        }

        public void OnVirtualAUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.A, false);
        }

        public void OnVirtualBDown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.B, true);
        }

        public void OnVirtualBUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.B, false);
        }

        public void OnVirtualLDown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.L, true);
        }

        public void OnVirtualLUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.L, false);
        }

        public void OnVirtualRDown()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.R, true);
        }

        public void OnVirtualRUp()
        {
            GameEntry.Control.SetVirtualTouchKeyHeld(KeyCode.R, false);
        }

        public void OnVirtualRTDown()
        {
            m_rightTriggerHeld = true;
        }

        public void OnVirtualRTUp()
        {
            m_rightTriggerHeld = false;
        }

        public void OnVirtualLTDown()
        {
            m_leftTriggerHeld = true;
        }

        public void OnVirtualLTUp()
        {
            m_leftTriggerHeld = false;
        }

        private void ReleaseVirtualControlKeys()
        {
            m_rightTriggerHeld = false;
            m_leftTriggerHeld = false;
            if (GameEntry.Control != null)
            {
                GameEntry.Control.ClearVirtualTouchKeys();
            }
        }

    }
}
