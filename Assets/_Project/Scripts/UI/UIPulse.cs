using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>Fades a graphic in and out (e.g. the "LIVE" broadcast dot) and optionally pops its scale.</summary>
    public sealed class UIPulse : MonoBehaviour
    {
        public float Speed = 2.5f;
        public float MinAlpha = 0.25f;
        public float ScaleAmount;

        Graphic m_Graphic;
        float m_BaseAlpha;

        void Awake()
        {
            m_Graphic = GetComponent<Graphic>();
            m_BaseAlpha = m_Graphic != null ? m_Graphic.color.a : 1f;
        }

        void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Speed);
            if (m_Graphic != null)
            {
                var c = m_Graphic.color;
                c.a = Mathf.Lerp(MinAlpha, 1f, k) * m_BaseAlpha;
                m_Graphic.color = c;
            }
            if (ScaleAmount > 0f) transform.localScale = Vector3.one * (1f + ScaleAmount * k);
        }
    }
}
