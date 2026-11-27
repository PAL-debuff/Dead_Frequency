using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Draws the orbiting drones. Their positions come from the same formula the server uses for
    /// hit detection (<see cref="WeaponLogic.OrbitOffset"/>) evaluated at the synced server time,
    /// so drones need zero bandwidth.
    /// </summary>
    public sealed class DroneOrbitView : MonoBehaviour
    {
        [SerializeField] PlayerLoadout m_Loadout;
        [SerializeField] Transform[] m_Drones;

        void LateUpdate()
        {
            var net = NetworkManager.Singleton;
            if (m_Loadout == null || net == null || !net.IsListening) return;

            int level = m_Loadout.WeaponLevel(WeaponId.Drone);
            var weapon = level > 0 ? GameDatabase.Instance.GetWeapon(WeaponId.Drone) : null;
            int count = weapon != null ? weapon.CountAt(level) : 0;
            double time = net.ServerTime.Time;

            for (int i = 0; i < m_Drones.Length; i++)
            {
                bool active = i < count;
                if (m_Drones[i].gameObject.activeSelf != active) m_Drones[i].gameObject.SetActive(active);
                if (!active) continue;
                Vector3 offset = WeaponLogic.OrbitOffset(i, count, weapon.Range, time);
                m_Drones[i].SetPositionAndRotation(transform.position + offset,
                    Quaternion.Euler(0f, (float)(time * 720.0 % 360.0), 0f));
            }
        }
    }
}
