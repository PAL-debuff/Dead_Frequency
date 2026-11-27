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
            if (!show) return;

            float t = landed ? 1f : 1f - remaining / DescentSeconds;
            float height = Mathf.Lerp(45f, 3.5f, Mathf.SmoothStep(0f, 1f, t));
            m_Helicopter.position = transform.position + new Vector3(0f, height, 0f);
            if (m_Rotor != null) m_Rotor.Rotate(0f, 1440f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
