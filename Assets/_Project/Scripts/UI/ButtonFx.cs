using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>Hover and press feedback for code-built buttons: a slight grow, an accent bar on the left, brighter label, a press dip.</summary>
    public sealed class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public Graphic AccentBar;
        public TMP_Text Label;
        public Color LabelNormal = Color.white;
        public Color LabelHover = Color.white;

        Selectable m_Selectable;
        bool m_Hover;
        bool m_Pressed;
        float m_T;
        float m_Press;

        void Awake() => m_Selectable = GetComponent<Selectable>();

        void OnDisable()
        {
            m_Hover = false;
            m_Pressed = false;
            m_T = 0f;
            m_Press = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => m_Hover = true;
        public void OnPointerExit(PointerEventData eventData) => m_Hover = false;
        public void OnSelect(BaseEventData eventData) => m_Hover = true;
        public void OnDeselect(BaseEventData eventData) => m_Hover = false;
        public void OnPointerDown(PointerEventData eventData) => m_Pressed = true;
        public void OnPointerUp(PointerEventData eventData) => m_Pressed = false;

        void Update()
        {
            bool active = m_Hover && (m_Selectable == null || m_Selectable.IsInteractable());
            float target = active ? 1f : 0f;
            float press = m_Pressed && active ? 1f : 0f;
            if (Mathf.Approximately(m_T, target) && Mathf.Approximately(m_Press, press)) return;
            m_T = Mathf.MoveTowards(m_T, target, Time.unscaledDeltaTime * 8f);
            m_Press = Mathf.MoveTowards(m_Press, press, Time.unscaledDeltaTime * 20f);
            Apply();
        }

        void Apply()
        {
            // Grow a little on hover, sink on press.
            transform.localScale = Vector3.one * (1f + 0.025f * m_T - 0.05f * m_Press);
            if (AccentBar != null)
            {
                var rt = AccentBar.rectTransform;
                rt.sizeDelta = new Vector2(6f * m_T, rt.sizeDelta.y);
                var c = AccentBar.color;
                c.a = m_T;
                AccentBar.color = c;
            }
            if (Label != null) Label.color = Color.Lerp(LabelNormal, LabelHover, m_T);
        }
    }
}
