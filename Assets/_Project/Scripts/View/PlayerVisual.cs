using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using TMPro;
using Unity.Collections;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Pure view: colours the placeholder body by player colour, shows the name tag and plays a
    /// procedural walk bob. Animation comes from local movement speed, so it costs no bandwidth.
    /// </summary>
    public sealed class PlayerVisual : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] PlayerIdentity m_Identity;
        [SerializeField] Transform m_BodyPivot;
        [SerializeField] Renderer m_BodyRenderer;
        [SerializeField] Renderer m_RingRenderer;
        [SerializeField] TMP_Text m_NameTag;

        MaterialPropertyBlock m_Block;
        Vector3 m_LastPosition;
        float m_Speed;
        float m_Phase;

        void Start()
        {
            m_Block = new MaterialPropertyBlock();
            m_LastPosition = transform.position;
            m_Identity.DisplayName.OnValueChanged += HandleNameChanged;
            m_Identity.ColorIndex.OnValueChanged += HandleColorChanged;
            Apply();
        }

        void OnDestroy()
        {
            if (m_Identity == null) return;
            m_Identity.DisplayName.OnValueChanged -= HandleNameChanged;
            m_Identity.ColorIndex.OnValueChanged -= HandleColorChanged;
        }

        void HandleNameChanged(FixedString64Bytes previous, FixedString64Bytes current) => Apply();
        void HandleColorChanged(byte previous, byte current) => Apply();

        void Apply()
        {
            Color color = GameColors.Player(m_Identity.ColorIndex.Value);

            if (m_BodyRenderer != null)
            {
                m_BodyRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_BaseColor, Color.Lerp(color, Color.white, 0.35f));
                m_BodyRenderer.SetPropertyBlock(m_Block);
            }

            if (m_RingRenderer != null)
            {
                m_RingRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_BaseColor, color);
                m_Block.SetColor(s_EmissionColor, color * 1.5f);
                m_RingRenderer.SetPropertyBlock(m_Block);
            }

            if (m_NameTag != null)
            {
                m_NameTag.text = m_Identity.DisplayName.Value.ToString();
                m_NameTag.color = color;
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            float instant = new Vector2(p.x - m_LastPosition.x, p.z - m_LastPosition.z).magnitude / dt;
            m_LastPosition = p;
            m_Speed = Mathf.Lerp(m_Speed, instant, 1f - Mathf.Exp(-15f * dt));

            if (m_BodyPivot == null) return;
            bool moving = m_Speed > 0.3f;
            m_Phase += dt * (moving ? 12f : 2f);
            float bob = moving ? Mathf.Abs(Mathf.Sin(m_Phase)) * 0.12f : Mathf.Sin(m_Phase) * 0.02f;
            float tilt = Mathf.Clamp(m_Speed * 1.5f, 0f, 10f);
            m_BodyPivot.localPosition = new Vector3(0f, bob, 0f);
            m_BodyPivot.localRotation = Quaternion.Euler(tilt, 0f, 0f);
        }
    }
}
