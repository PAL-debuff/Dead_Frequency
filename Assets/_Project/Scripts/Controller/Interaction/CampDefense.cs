using System.Collections.Generic;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// Server: while the generator is powered, camp turrets shoot the nearest zombie in range.
    /// Shots go through the normal combat event batch, so clients see tracers with no extra messages.
    /// </summary>
    public sealed class CampDefense : NetworkBehaviour
    {
        const float Range = 15f;
        const float Interval = 0.3f;
        const float Damage = 16f;

        float m_NextShot;

        void Update()
        {
            var orders = OrderManager.Instance;
            if (orders == null || !orders.TurretsActive) return;

            // Everyone turns their turret heads toward the nearest zombie for the visual.
            foreach (var turret in CampTurret.All)
            {
                var nearest = ZombieController.Active.Count > 0 ? ZombieController.FindNearest(turret.Muzzle, Range) : null;
                if (nearest != null) turret.Aim(nearest.transform.position);
            }

            if (!IsServer || Time.time < m_NextShot || CombatSystem.Instance == null) return;
            m_NextShot = Time.time + Interval;
            foreach (var turret in CampTurret.All)
            {
                var target = ZombieController.FindNearest(turret.Muzzle, Range);
                if (target == null) continue;
                var to = target.transform.position + Vector3.up;
                CombatSystem.Instance.ServerReportShot(WeaponId.Pistol, 255, turret.Muzzle, to);
                CombatSystem.Instance.ServerDamage(target, Damage, false, null, to - turret.Muzzle, 0.2f);
            }
        }
    }
}
