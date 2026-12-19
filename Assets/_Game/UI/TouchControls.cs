using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace VakaOdasi.UI
{
    public sealed class VirtualThumbstick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private float maxRadius = 64f;

        private int activePointerId = -1;
        public Vector2 Value { get; private set; }
        public event Action<Vector2> OnValueChanged;

        public void Configure(RectTransform bg, RectTransform knob, float radius = 64f)
        {
            background = bg;
            handle = knob;
            maxRadius = radius;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != -1) return;
            activePointerId = eventData.pointerId;
            UpdateHandle(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            UpdateHandle(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            ResetStick();
        }

        private void OnDisable()
        {
            ResetStick();
        }

        public void ResetStick()
        {
            activePointerId = -1;
            Value = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
            OnValueChanged?.Invoke(Value);
        }

        private void UpdateHandle(PointerEventData eventData)
        {
            if (background == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out Vector2 localPos))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPos, maxRadius);
                Value = maxRadius > 0.001f ? clamped / maxRadius : Vector2.zero;
                if (handle != null)
                {
                    handle.anchoredPosition = clamped;
                }
                OnValueChanged?.Invoke(Value);
            }
        }
    }

    public sealed class LookTouchPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int activePointerId = -1;
        private Vector2 lastPosition;
        private float pointerDownTime;
        private float totalDragDistance;

        public event Action<Vector2> OnLookDelta;
        public event Action OnQuickTap;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != -1) return;
            activePointerId = eventData.pointerId;
            lastPosition = eventData.position;
            pointerDownTime = Time.unscaledTime;
            totalDragDistance = 0f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            Vector2 delta = eventData.position - lastPosition;
            lastPosition = eventData.position;
            totalDragDistance += delta.magnitude;
            OnLookDelta?.Invoke(delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            activePointerId = -1;

            if (totalDragDistance < 14f && (Time.unscaledTime - pointerDownTime) < 0.28f)
            {
                OnQuickTap?.Invoke();
            }
        }

        private void OnDisable()
        {
            activePointerId = -1;
        }
    }

    public sealed class PreviewTurntableDragArea : MonoBehaviour, IDragHandler
    {
        public event Action<float> OnHorizontalDrag;

        public void OnDrag(PointerEventData eventData)
        {
            OnHorizontalDrag?.Invoke(eventData.delta.x);
        }
    }
}
