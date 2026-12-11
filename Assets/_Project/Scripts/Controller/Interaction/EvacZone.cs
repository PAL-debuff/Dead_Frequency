using DeadFrequency.Controller.Player;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// The helipad. When the evac is called, a light beam marks it and the helicopter descends during
    /// the last seconds (driven only by replicated match state). The server checks who is inside.
    /// </summary>
    public sealed class EvacZone : MonoBehaviour
    {
        const float DescentSeconds = 14f;

        public static EvacZone Instance { get; private set; }

        [SerializeField] float m_Radius = 4.5f;
        [SerializeField] GameObject m_Beam;
        [SerializeField] Transform m_Helicopter;
        [SerializeField] Transform m_Rotor;

        public float Radius => m_Radius;

        /// <summary>0..1, how loud the rotor should be for audio (0 while the helicopter is away).</summary>
        public float HelicopterLoudness { get; private set; }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsInside(Vector3 position) => Interactable.FlatDistance(position, transform.position) <= m_Radius;

        public bool AnySurvivorInside()
        {
            foreach (var p in PlayerHealth.All)
                if (p.IsAlive && IsInside(p.transform.position)) return true;
            return false;
        }

        void Update()
        {
            var flow = GameFlowController.Instance;
            bool evac = flow != null && flow.EvacCalled && flow.State != Model.GameState.WaitingToStart;
            if (m_Beam != null && m_Beam.activeSelf != evac) m_Beam.SetActive(evac);
            if (m_Helicopter == null) return;

            float remaining = flow != null ? flow.SecondsRemaining : 999f;
            bool landed = flow != null && flow.State == Model.GameState.GameOver && flow.Result == Model.MatchResult.Victory;
            bool show = evac && (remaining < DescentSeconds || landed);
            if (m_Helicopter.gameObject.activeSelf != show) m_Helicopter.gameObject.SetActive(show);
            // Audible a little before it appears on screen, loudest on the pad, fading after the match.
            bool approaching = evac && flow.State == Model.GameState.Playing && remaining < DescentSeconds + 6f;
            float target = approaching ? Mathf.Clamp01(1.2f - remaining / (DescentSeconds + 6f)) : landed ? 0.6f : 0f;
            HelicopterLoudness = Mathf.MoveTowards(HelicopterLoudness, target, Time.deltaTime * 0.5f);
            if (!show) return;

            float t = landed ? 1f : 1f - remaining / DescentSeconds;
            float height = Mathf.Lerp(45f, 3.5f, Mathf.SmoothStep(0f, 1f, t));
            m_Helicopter.position = transform.position + new Vector3(0f, height, 0f);
            if (m_Rotor != null) m_Rotor.Rotate(0f, 1440f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
