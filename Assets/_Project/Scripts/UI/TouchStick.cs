using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Floating virtual joystick: touch anywhere in its area and the base appears under the thumb; dragging
    /// moves the knob and feeds a virtual gamepad stick, so gameplay code reads it exactly like a real
    /// gamepad (no touch-specific code paths in the player controller).
    /// </summary>
    public sealed class TouchStick : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [InputControl(layout = "Vector2")]
        [SerializeField] string m_ControlPath = "<Gamepad>/leftStick";

        public RectTransform Base;
        public RectTransform Knob;
        public Graphic BaseGraphic;
        public float Range = 105f;

        RectTransform m_Area;
        Vector2 m_Home;
        int m_PointerId = int.MinValue;

        protected override string controlPathInternal
        {
            get => m_ControlPath;
            set => m_ControlPath = value;
        }

        void Start()
        {
            m_Area = (RectTransform)transform;
            m_Home = Base.anchoredPosition;
            SetIdle(true);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_PointerId != int.MinValue) return; // already steering with another finger
            m_PointerId = eventData.pointerId;
            Base.anchoredPosition = Local(eventData);
            Knob.anchoredPosition = Vector2.zero;
            SetIdle(false);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != m_PointerId) return;
            Vector2 delta = Vector2.ClampMagnitude(Local(eventData) - Base.anchoredPosition, Range);
            Knob.anchoredPosition = delta;
            SendValueToControl(delta / Range);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != m_PointerId) return;
            m_PointerId = int.MinValue;
            Base.anchoredPosition = m_Home;
            Knob.anchoredPosition = Vector2.zero;
            SendValueToControl(Vector2.zero);
            SetIdle(true);
        }

        protected override void OnDisable()
        {
            m_PointerId = int.MinValue;
            if (Base != null) Base.anchoredPosition = m_Home;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            base.OnDisable();
        }

        Vector2 Local(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Area, eventData.position, eventData.pressEventCamera, out var p);
            return p;
        }

        void SetIdle(bool idle)
        {
            if (BaseGraphic == null) return;
            var c = BaseGraphic.color;
            c.a = idle ? 0.25f : 0.45f;
            BaseGraphic.color = c;
        }
    }
}
