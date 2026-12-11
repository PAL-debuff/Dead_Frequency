using System.Collections.Generic;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>Marks a camp turret position in the scene. The turret head turns toward its target (view only).</summary>
    public sealed class CampTurret : MonoBehaviour
    {
        public static readonly List<CampTurret> All = new();

        [SerializeField] Transform m_Head;
        [SerializeField] Renderer m_Lamp;

        public Vector3 Muzzle => (m_Head != null ? m_Head.position : transform.position) + Vector3.up * 0.2f;
        MaterialPropertyBlock m_Block;
        bool m_ShownActive = true;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Aim(Vector3 target)
        {
            if (m_Head == null) return;
            Vector3 d = target - m_Head.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) m_Head.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>Clients: point the turret that fired this replicated shot at its target.</summary>
        public static void AimFromShot(Vector3 from, Vector3 to)
        {
            CampTurret best = null;
            float bestDistance = 1f;
            foreach (var t in All)
            {
                float d = (t.Muzzle - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = t; }
            }
            if (best != null) best.Aim(to);
        }

        void Update()
        {
            bool active = OrderManager.Instance != null && OrderManager.Instance.TurretsActive;
            if (active == m_ShownActive || m_Lamp == null) return;
            m_ShownActive = active;
            m_Block ??= new MaterialPropertyBlock();
            m_Lamp.GetPropertyBlock(m_Block);
            Color c = active ? new Color(0.4f, 1f, 0.5f) : new Color(0.2f, 0.2f, 0.2f);
            m_Block.SetColor("_BaseColor", c);
            m_Block.SetColor("_EmissionColor", active ? c * 2.5f : Color.black);
            m_Lamp.SetPropertyBlock(m_Block);
        }
    }
}
