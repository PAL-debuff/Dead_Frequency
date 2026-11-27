using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Pooled XP pickup dropped by zombies. It never moves on the server, so it has no NetworkTransform:
    /// the spawn message carries its position, and its value is written once before spawn.
    /// The magnet "fly to player" effect is purely local; the server decides when it is collected.
    /// </summary>
    public sealed class XpOrb : NetworkBehaviour
    {
        public const int MaxActive = 150;

        public static readonly List<XpOrb> Active = new();

        [SerializeField] Transform m_Visual;
        [SerializeField] Renderer m_Renderer;

        readonly NetworkVariable<byte> m_Value = new(1);

        MaterialPropertyBlock m_Block;
        Vector3 m_VisualOffset;
        float m_SpinPhase;

        public int Value => m_Value.Value;

        public void ServerSetup(int value) => m_Value.Value = (byte)Mathf.Clamp(value, 1, 255);

        public void ServerAddValue(int value) => m_Value.Value = (byte)Mathf.Clamp(m_Value.Value + value, 1, 255);

        public override void OnNetworkSpawn()
        {
            Active.Add(this);
            m_Value.OnValueChanged += HandleValueChanged;
            m_VisualOffset = Vector3.zero;
            m_SpinPhase = Random.value * 6f;
            ApplyTier();
        }

        public override void OnNetworkDespawn()
        {
            Active.Remove(this);
            m_Value.OnValueChanged -= HandleValueChanged;
        }

        void HandleValueChanged(byte previous, byte current) => ApplyTier();

        void ApplyTier()
        {
            if (m_Renderer == null) return;
            m_Block ??= new MaterialPropertyBlock();
            int v = m_Value.Value;
            Color color = v >= 20 ? new Color(0.75f, 0.35f, 1f) : v >= 5 ? new Color(0.25f, 0.6f, 1f) : new Color(0.3f, 1f, 0.45f);
            float size = v >= 20 ? 0.55f : v >= 5 ? 0.42f : 0.3f;
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetColor("_BaseColor", color);
            m_Block.SetColor("_EmissionColor", color * 2.5f);
            m_Renderer.SetPropertyBlock(m_Block);
            if (m_Visual != null) m_Visual.localScale = Vector3.one * size;
        }

        void Update()
        {
            if (m_Visual == null || IsServer && !IsHost) return;

            m_SpinPhase += Time.deltaTime * 3f;
            var local = PlayerIdentity.Local;
            if (local != null && local.TryGetComponent(out PlayerLoadout loadout))
            {
                Vector3 toPlayer = local.transform.position - (transform.position + m_VisualOffset);
                toPlayer.y = 0f;
                if (toPlayer.magnitude < loadout.PickupRadius)
                    m_VisualOffset += toPlayer.normalized * Mathf.Min(toPlayer.magnitude, Time.deltaTime * 14f);
            }

            m_Visual.localPosition = m_VisualOffset + new Vector3(0f, 0.45f + Mathf.Sin(m_SpinPhase) * 0.1f, 0f);
            m_Visual.localRotation = Quaternion.Euler(0f, m_SpinPhase * 60f, 45f);
        }

        public static XpOrb FindNearest(Vector3 position)
        {
            XpOrb best = null;
            float bestSqr = float.MaxValue;
            foreach (var orb in Active)
            {
                float sqr = (orb.transform.position - position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = orb;
                }
            }
            return best;
        }
    }
}
