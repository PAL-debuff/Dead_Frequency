using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using Unity.Collections;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Pure view: shows the chosen survivor model, drives its animator (run speed from local movement,
    /// downed pose from replicated life state), colours the ring, name tag and health bar by player colour.
    /// Everything comes from state that is already replicated, so it costs no extra bandwidth.
    /// </summary>
    public sealed class PlayerVisual : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int s_Speed = Animator.StringToHash("Speed");
        static readonly int s_Down = Animator.StringToHash("Down");

        [SerializeField] PlayerIdentity m_Identity;
        [SerializeField] PlayerHealth m_Health;
        [SerializeField] Transform m_BodyPivot;
        [SerializeField] Renderer m_BodyRenderer;
        [SerializeField] Renderer m_RingRenderer;
        [SerializeField] TMP_Text m_NameTag;
        [SerializeField] Transform m_HealthFill;
        [SerializeField] Renderer m_HealthFillRenderer;
        [Tooltip("One model per CharacterId; only the chosen one is active.")]
        [SerializeField] GameObject[] m_CharacterModels;
        [SerializeField] Animator[] m_Animators;
        [Tooltip("The weapon mesh each survivor holds, used as the muzzle for shot tracers.")]
        [SerializeField] Renderer[] m_Weapons;

        static readonly List<PlayerVisual> s_All = new();

        Animator m_Animator;
        Renderer m_Weapon;

        MaterialPropertyBlock m_Block;
        Vector3 m_LastPosition;
        float m_Speed;
        float m_Phase;
        float m_DownBlend;
        bool m_WasDown;

        void Start()
        {
            m_Block = new MaterialPropertyBlock();
            m_LastPosition = transform.position;
            m_Identity.DisplayName.OnValueChanged += HandleNameChanged;
            m_Identity.ColorIndex.OnValueChanged += HandleColorChanged;
            m_Identity.Character.OnValueChanged += HandleCharacterChanged;
            Apply();
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>
        /// Where a shot from this player's colour should visually start: the tip of the held weapon.
        /// Only used when the server's origin is at the shooter's body (not for chain-lightning hops).
        /// </summary>
        public static bool TryGetMuzzle(byte colorIndex, Vector3 serverOrigin, out Vector3 muzzle)
        {
            muzzle = serverOrigin;
            foreach (var v in s_All)
            {
                if (v.m_Identity == null || !v.m_Identity.IsSpawned || v.m_Identity.ColorIndex.Value != colorIndex) continue;
                Vector3 body = v.transform.position;
                if (new Vector2(body.x - serverOrigin.x, body.z - serverOrigin.z).sqrMagnitude > 2.5f * 2.5f) return false;
                if (v.m_Weapon == null || !v.m_Weapon.gameObject.activeInHierarchy) return false;
                var b = v.m_Weapon.bounds;
                Vector3 forward = v.transform.forward;
                muzzle = b.center + forward * Mathf.Max(b.extents.x, b.extents.z) * 0.9f;
                return true;
            }
            return false;
        }

        void OnDestroy()
        {
            if (m_Identity == null) return;
            m_Identity.DisplayName.OnValueChanged -= HandleNameChanged;
            m_Identity.ColorIndex.OnValueChanged -= HandleColorChanged;
            m_Identity.Character.OnValueChanged -= HandleCharacterChanged;
        }

        void HandleCharacterChanged(CharacterId previous, CharacterId current) => Apply();

        void HandleNameChanged(FixedString64Bytes previous, FixedString64Bytes current) => Apply();
        void HandleColorChanged(byte previous, byte current) => Apply();

        Color PlayerColor => GameColors.Player(m_Identity.ColorIndex.Value);

        void Apply()
        {
            Color color = PlayerColor;
            if (m_CharacterModels != null && m_CharacterModels.Length > 0)
            {
                int index = Mathf.Clamp((int)m_Identity.Character.Value, 0, m_CharacterModels.Length - 1);
                for (int i = 0; i < m_CharacterModels.Length; i++)
                    if (m_CharacterModels[i] != null) m_CharacterModels[i].SetActive(i == index);
                m_Animator = m_Animators != null && index < m_Animators.Length ? m_Animators[index] : null;
                m_Weapon = m_Weapons != null && index < m_Weapons.Length ? m_Weapons[index] : null;
            }
            if (m_BodyRenderer != null)
            {
                m_BodyRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_BaseColor, Color.Lerp(color, Color.white, 0.35f));
                m_BodyRenderer.SetPropertyBlock(m_Block);
            }
            if (m_HealthFillRenderer != null)
            {
                m_HealthFillRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_BaseColor, color);
                m_Block.SetColor(s_EmissionColor, color * 0.8f);
                m_HealthFillRenderer.SetPropertyBlock(m_Block);
            }
            if (m_NameTag != null)
            {
                m_NameTag.text = m_Identity.DisplayName.Value.ToString();
                m_NameTag.color = color;
            }
            SetRing(color);
        }

        void SetRing(Color color)
        {
            if (m_RingRenderer == null) return;
            m_RingRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_BaseColor, color);
            m_Block.SetColor(s_EmissionColor, color * 1.5f);
            m_RingRenderer.SetPropertyBlock(m_Block);
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            float instant = new Vector2(p.x - m_LastPosition.x, p.z - m_LastPosition.z).magnitude / dt;
            m_LastPosition = p;
            m_Speed = Mathf.Lerp(m_Speed, instant, 1f - Mathf.Exp(-15f * dt));

            bool down = m_Health != null && m_Health.Life != PlayerLifeState.Alive;
            m_DownBlend = Mathf.MoveTowards(m_DownBlend, down ? 1f : 0f, dt * 4f);

            if (m_Animator != null)
            {
                m_Animator.SetFloat(s_Speed, down ? 0f : m_Speed);
                m_Animator.SetBool(s_Down, down);
            }
            else if (m_BodyPivot != null)
            {
                bool moving = m_Speed > 0.3f && !down;
                m_Phase += dt * (moving ? 12f : 2f);
                float bob = moving ? Mathf.Abs(Mathf.Sin(m_Phase)) * 0.12f : Mathf.Sin(m_Phase) * 0.02f;
                float tilt = Mathf.Clamp(m_Speed * 1.5f, 0f, 10f);
                m_BodyPivot.localPosition = Vector3.Lerp(new Vector3(0f, bob, 0f), new Vector3(0f, 0.25f, -0.6f), m_DownBlend);
                m_BodyPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(tilt, 0f, 0f), Quaternion.Euler(-80f, 0f, 0f), m_DownBlend);
            }

            if (down)
            {
                // Pulse the ring red while downed so teammates notice.
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                SetRing(Color.Lerp(GameColors.Danger, Color.white, pulse * 0.4f));
            }
            else if (m_WasDown) SetRing(PlayerColor);
            m_WasDown = down;

            if (m_HealthFill != null && m_Health != null)
            {
                float ratio = Mathf.Clamp01(m_Health.Health / (float)m_Health.MaxHealth);
                m_HealthFill.localScale = new Vector3(Mathf.Max(0.001f, ratio), 1f, 1f);
                m_HealthFill.localPosition = new Vector3((ratio - 1f) * 0.5f, 0f, -0.01f);
            }
        }
    }
}
