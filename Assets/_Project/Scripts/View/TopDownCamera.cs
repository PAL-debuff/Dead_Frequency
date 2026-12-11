using DeadFrequency.Controller.Player;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Follows the local player from a fixed top-down angle, with optional screen shake.
    /// With no local player (dedicated server window) it shows an overview of the map.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TopDownCamera : MonoBehaviour
    {
        public static TopDownCamera Instance { get; private set; }

        [SerializeField] float m_Pitch = 55f;
        [SerializeField] float m_Yaw;
        [SerializeField] float m_Distance = 24f;
        [SerializeField] float m_OverviewDistance = 95f;
        [SerializeField] float m_FollowSharpness = 8f;

        Transform m_Target;
        Vector3 m_Focus;
        float m_Shake;

        void Awake() => Instance = this;

        void OnEnable()
        {
            PlayerIdentity.LocalPlayerSpawned += HandleLocalPlayerSpawned;
            if (PlayerIdentity.Local != null) HandleLocalPlayerSpawned(PlayerIdentity.Local);
        }

        void OnDisable() => PlayerIdentity.LocalPlayerSpawned -= HandleLocalPlayerSpawned;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void HandleLocalPlayerSpawned(PlayerIdentity player)
        {
            m_Target = player.CameraTarget;
            m_Focus = m_Target.position;
        }

        public void Shake(float amount)
        {
            if (Core.GameSettings.ScreenShake) m_Shake = Mathf.Min(m_Shake + amount, 1.5f);
        }

        void LateUpdate()
        {
            float distance = m_Target != null ? m_Distance : m_OverviewDistance;
            if (m_Target != null)
                m_Focus = Vector3.Lerp(m_Focus, m_Target.position, 1f - Mathf.Exp(-m_FollowSharpness * Time.deltaTime));

            Quaternion rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            Vector3 position = m_Focus - rotation * Vector3.forward * distance;

            if (m_Shake > 0f)
            {
                position += Random.insideUnitSphere * (m_Shake * 0.3f);
                m_Shake = Mathf.Max(0f, m_Shake - Time.deltaTime * 3f);
            }

            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
