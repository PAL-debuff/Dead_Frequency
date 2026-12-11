using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Animates the main-menu backdrop: a slow camera drift, a flickering fire-barrel light, and
    /// zombies shambling toward the survivors (walk cycle in place, creeping forward and looping).
    /// Purely visual; the scene is unloaded when the player joins a lobby.
    /// </summary>
    public sealed class MenuDiorama : MonoBehaviour
    {
        static readonly int s_Speed = Animator.StringToHash("Speed");

        [SerializeField] Camera m_Camera;
        [SerializeField] Light m_Fire;
        [SerializeField] Animator[] m_Survivors;
        [SerializeField] Animator[] m_Walkers;
        [SerializeField] float m_WalkSpeed = 0.35f;

        Vector3 m_CameraBase;
        Quaternion m_CameraRotation;
        Vector3[] m_WalkerStart;
        float m_FireBase;

        void Start()
        {
            if (m_Camera != null)
            {
                m_CameraBase = m_Camera.transform.position;
                m_CameraRotation = m_Camera.transform.rotation;
            }
            if (m_Fire != null) m_FireBase = m_Fire.intensity;
            foreach (var a in m_Survivors) if (a != null) a.SetFloat(s_Speed, 0f);
            m_WalkerStart = new Vector3[m_Walkers.Length];
            for (int i = 0; i < m_Walkers.Length; i++)
            {
                if (m_Walkers[i] == null) continue;
                m_WalkerStart[i] = Mover(m_Walkers[i]).position;
                m_Walkers[i].SetFloat(s_Speed, 3f);
                m_Walkers[i].Play(0, 0, Random.value);
                m_Walkers[i].speed = Random.Range(0.8f, 1.1f);
            }
        }

        /// <summary>The holder carries the facing yaw, so move it rather than the model.</summary>
        static Transform Mover(Animator a) => a.transform.parent != null ? a.transform.parent : a.transform;

        void Update()
        {
            float t = Time.time;
            if (m_Camera != null)
            {
                var drift = new Vector3(Mathf.Sin(t * 0.13f) * 0.6f, Mathf.Sin(t * 0.21f) * 0.15f, Mathf.Sin(t * 0.09f) * 0.4f);
                m_Camera.transform.SetPositionAndRotation(m_CameraBase + drift, m_CameraRotation * Quaternion.Euler(0f, Mathf.Sin(t * 0.11f) * 1.5f, 0f));
            }
            if (m_Fire != null)
                m_Fire.intensity = m_FireBase * (0.8f + 0.25f * Mathf.PerlinNoise(t * 6f, 0.3f) + 0.1f * Mathf.Sin(t * 23f));

            // Creep toward the survivors and loop back once they get close.
            for (int i = 0; i < m_Walkers.Length; i++)
            {
                var w = m_Walkers[i];
                if (w == null) continue;
                var tr = Mover(w);
                tr.position += tr.forward * (m_WalkSpeed * w.speed * Time.deltaTime);
                if (Vector3.Distance(tr.position, m_WalkerStart[i]) > 4.5f) tr.position = m_WalkerStart[i];
            }
        }
    }
}
