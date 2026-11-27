using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Placeholder zombie look: tinted per type, shambling animation driven by local movement speed,
    /// and a white hit flash. Purely cosmetic, so it runs on clients only and costs no bandwidth.
    /// </summary>
    public sealed class ZombieVisual : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Transform m_Body;
        [SerializeField] Transform m_ArmLeft;
        [SerializeField] Transform m_ArmRight;
        [SerializeField] Renderer[] m_SkinRenderers;
        [SerializeField] Renderer[] m_ClothesRenderers;

        MaterialPropertyBlock m_Block;
        Vector3 m_LastPosition;
        float m_Phase;
        float m_Flash;
        Color m_Skin;
        Color m_Clothes;

        public void Apply(ZombieDefinition definition)
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Skin = definition.SkinColor;
            m_Clothes = definition.ClothesColor;
            transform.localScale = Vector3.one * definition.Scale;
            m_Phase = Random.value * 10f;
            m_Flash = 0f;
            m_LastPosition = transform.position;
            ApplyColors(0f);
        }

        public void Flash() => m_Flash = 1f;

        void ApplyColors(float flash)
        {
            if (m_Block == null) return;
            Color glow = Color.white * (flash * 1.5f);
            foreach (var r in m_SkinRenderers) Paint(r, Color.Lerp(m_Skin, Color.white, flash), glow);
            foreach (var r in m_ClothesRenderers) Paint(r, Color.Lerp(m_Clothes, Color.white, flash), glow);
        }

        void Paint(Renderer r, Color color, Color emission)
        {
            r.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_BaseColor, color);
            m_Block.SetColor(s_Emission, emission);
            r.SetPropertyBlock(m_Block);
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            float speed = new Vector2(p.x - m_LastPosition.x, p.z - m_LastPosition.z).magnitude / dt;
            m_LastPosition = p;

            m_Phase += dt * (2f + speed * 2.5f);
            float sway = Mathf.Sin(m_Phase);
            if (m_Body != null)
            {
                m_Body.localPosition = new Vector3(0f, Mathf.Abs(sway) * 0.08f, 0f);
                m_Body.localRotation = Quaternion.Euler(8f + speed * 2f, 0f, sway * 6f);
            }
            if (m_ArmLeft != null) m_ArmLeft.localRotation = Quaternion.Euler(-80f + sway * 12f, 0f, 0f);
            if (m_ArmRight != null) m_ArmRight.localRotation = Quaternion.Euler(-80f - sway * 12f, 0f, 0f);

            if (m_Flash > 0f)
            {
                m_Flash = Mathf.Max(0f, m_Flash - dt * 8f);
                ApplyColors(m_Flash);
            }
        }
    }
}
