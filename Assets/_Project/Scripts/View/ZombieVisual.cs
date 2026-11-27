using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Zombie look: one animated model per <see cref="ZombieType"/> (only the spawned type is active),
    /// walk speed driven by local movement, and a white hit flash (over-bright base colour).
    /// Purely cosmetic, so it runs on clients only and costs no bandwidth.
    /// </summary>
    public sealed class ZombieVisual : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_Speed = Animator.StringToHash("Speed");

        [Tooltip("One model per ZombieType, in enum order.")]
        [SerializeField] GameObject[] m_Models;
        [SerializeField] Animator[] m_Animators;

        MaterialPropertyBlock m_Block;
        Renderer[] m_ActiveRenderers = System.Array.Empty<Renderer>();
        Animator m_Animator;
        Vector3 m_LastPosition;
        float m_Speed;
        float m_Flash;

        public void Apply(ZombieDefinition definition)
        {
            m_Block ??= new MaterialPropertyBlock();
            transform.localScale = Vector3.one * definition.Scale;
            int index = Mathf.Clamp((int)definition.Type, 0, m_Models.Length - 1);
            for (int i = 0; i < m_Models.Length; i++) m_Models[i].SetActive(i == index);
            m_ActiveRenderers = m_Models[index].GetComponentsInChildren<Renderer>();
            m_Animator = m_Animators[index];
            if (m_Animator != null)
            {
                // Desynchronise the horde so they don't all step in unison.
                m_Animator.Play(0, 0, Random.value);
                m_Animator.speed = Random.Range(0.85f, 1.15f);
            }
            m_Flash = 0f;
            m_Speed = 0f;
            m_LastPosition = transform.position;
            ApplyFlash(0f);
        }

        public void Flash() => m_Flash = 1f;

        void ApplyFlash(float flash)
        {
            if (m_Block == null) return;
            // Over-bright base colour (HDR tint over the texture) reads as a white hit flash and,
            // unlike emission, needs no shader keyword that URP could strip from the shared material.
            Color tint = Color.Lerp(Color.white, new Color(4f, 3.8f, 3.6f), flash);
            foreach (var r in m_ActiveRenderers)
            {
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_BaseColor, tint);
                r.SetPropertyBlock(m_Block);
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            float instant = new Vector2(p.x - m_LastPosition.x, p.z - m_LastPosition.z).magnitude / dt;
            m_LastPosition = p;
            m_Speed = Mathf.Lerp(m_Speed, instant, 1f - Mathf.Exp(-10f * dt));
            if (m_Animator != null) m_Animator.SetFloat(s_Speed, m_Speed);

            if (m_Flash > 0f)
            {
                m_Flash = Mathf.Max(0f, m_Flash - dt * 8f);
                ApplyFlash(m_Flash);
            }
        }
    }
}
