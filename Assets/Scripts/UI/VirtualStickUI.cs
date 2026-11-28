using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aerofield
{
    /// <summary>
    /// Mouse / touch analog stick UI widget.
    /// </summary>
    public class VirtualStickUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public event Action<Vector2> Moved;

        public Vector2 Value { get; private set; }
        public RectTransform Knob;
        public float MaxRadius = 46f;

        private RectTransform _rect;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void Release()
        {
            Value = Vector2.zero;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            Moved?.Invoke(Value);
        }

        public void OnPointerDown(PointerEventData eventData) => UpdateStick(eventData);
        public void OnDrag(PointerEventData eventData) => UpdateStick(eventData);
        public void OnPointerUp(PointerEventData eventData) => Release();

        private void UpdateStick(PointerEventData eventData)
        {
            if (_rect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                Vector2 clamped = Vector2.ClampMagnitude(local / MaxRadius, 1f);
                Value = clamped;
                if (Knob != null) Knob.anchoredPosition = clamped * MaxRadius;
                Moved?.Invoke(Value);
            }
        }
    }
}
