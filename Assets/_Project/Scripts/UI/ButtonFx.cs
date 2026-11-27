using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>Hover feedback for code-built buttons: a slight grow, an accent bar on the left, brighter label.</summary>
    public sealed class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Graphic AccentBar;
        public TMP_Text Label;
        public Color LabelNormal = Color.white;
        public Color LabelHover = Color.white;

        Selectable m_Selectable;
        bool m_Hover;
        float m_T;

        void Awake() => m_Selectable = GetComponent<Selectable>();

        void OnDisable()
        {
            m_Hover = false;
            m_T = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => m_Hover = true;
        public void OnPointerExit(PointerEventData eventData) => m_Hover = false;
        public void OnSelect(BaseEventData eventData) => m_Hover = true;
        public void OnDeselect(BaseEventData eventData) => m_Hover = false;

        void Update()
        {
            bool active = m_Hover && (m_Selectable == null || m_Selectable.IsInteractable());
            float target = active ? 1f : 0f;
            if (Mathf.Approximately(m_T, target)) return;
            m_T = Mathf.MoveTowards(m_T, target, Time.unscaledDeltaTime * 8f);
            Apply();
        }

        void Apply()
        {
            transform.localScale = Vector3.one * (1f + 0.025f * m_T);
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
