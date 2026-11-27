using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Server-side weapon behaviours. Targeting uses the zombie registry with flat (XZ) maths instead
    /// of physics queries: cheaper, deterministic, and zombies don't need colliders at all.
    /// </summary>
    public static class WeaponLogic
    {
        const float MuzzleHeight = 1f;
        const float BulletWidth = 0.35f;

        static readonly List<ZombieController> s_Candidates = new();
        static readonly List<ZombieController> s_Hit = new();

        public static void Fire(PlayerLoadout owner, WeaponDefinition weapon, int level)
        {
            var combat = CombatSystem.Instance;
            if (combat == null) return;

            Vector3 origin = owner.transform.position + Vector3.up * MuzzleHeight;
            switch (weapon.Kind)
            {
                case WeaponKind.Hitscan: FireHitscan(owner, weapon, level, origin, combat); break;
                case WeaponKind.Spread: FireSpread(owner, weapon, level, origin, combat); break;
                case WeaponKind.MeleeArc: FireMelee(owner, weapon, level, origin, combat); break;
                case WeaponKind.Chain: FireChain(owner, weapon, level, origin, combat); break;
            }
        }

        static void FireHitscan(PlayerLoadout owner, WeaponDefinition weapon, int level, Vector3 origin, CombatSystem combat)
        {
            // Each extra shot aims at the next-nearest zombie.
            NearestTargets(origin, weapon.Range, weapon.CountAt(level), s_Candidates);
            var targets = new List<ZombieController>(s_Candidates);
            foreach (var target in targets)
            {
                Vector3 dir = Flat(target.transform.position - origin).normalized;
                Ray(owner, weapon, level, origin, dir, weapon.Pierce, combat);
            }
        }

        static void FireSpread(PlayerLoadout owner, WeaponDefinition weapon, int level, Vector3 origin, CombatSystem combat)
        {
            var target = ZombieController.FindNearest(origin, weapon.Range);
            if (target == null) return;
            Vector3 baseDir = Flat(target.transform.position - origin).normalized;
            int pellets = weapon.CountAt(level);
            for (int i = 0; i < pellets; i++)
            {
                float t = pellets == 1 ? 0.5f : i / (float)(pellets - 1);
                float angle = Mathf.Lerp(-weapon.ArcDegrees * 0.5f, weapon.ArcDegrees * 0.5f, t) + Random.Range(-3f, 3f);
                Ray(owner, weapon, level, origin, Quaternion.Euler(0f, angle, 0f) * baseDir, weapon.Pierce, combat);
            }
        }

        static void FireMelee(PlayerLoadout owner, WeaponDefinition weapon, int level, Vector3 origin, CombatSystem combat)
        {
            var target = ZombieController.FindNearest(origin, weapon.Range + 0.5f);
            if (target == null) return;
            Vector3 dir = Flat(target.transform.position - origin).normalized;
            float halfArc = weapon.ArcDegrees * 0.5f;

            s_Hit.Clear();
            foreach (var z in ZombieController.Active)
            {
                if (!z.IsAlive) continue;
                Vector3 to = Flat(z.transform.position - origin);
                if (to.magnitude > weapon.Range + z.Radius) continue;
                if (Vector3.Angle(dir, to) > halfArc) continue;
                s_Hit.Add(z);
            }
            foreach (var z in s_Hit) Damage(owner, weapon, level, z, dir, combat);
            combat.ServerReportShot(weapon.Id, owner.ColorIndex, origin, origin + dir * weapon.Range);
        }

        static void FireChain(PlayerLoadout owner, WeaponDefinition weapon, int level, Vector3 origin, CombatSystem combat)
        {
            var current = ZombieController.FindNearest(origin, weapon.Range);
            if (current == null) return;

            s_Hit.Clear();
            Vector3 from = origin;
            int jumps = weapon.CountAt(level);
            for (int i = 0; i < jumps && current != null; i++)
            {
                s_Hit.Add(current);
                Vector3 to = current.transform.position + Vector3.up;
                combat.ServerReportShot(weapon.Id, owner.ColorIndex, from, to);
                Damage(owner, weapon, level, current, Flat(to - from).normalized, combat);
                from = to;
                current = NearestNotHit(current.transform.position, 5f);
            }
        }

        /// <summary>Called every tick for orbiting drones. Positions come from server time (see DroneOrbitView).</summary>
        public static void TickOrbit(PlayerLoadout owner, WeaponDefinition weapon, int level, double serverTime,
            Dictionary<ZombieController, float> hitCooldowns)
        {
            var combat = CombatSystem.Instance;
            if (combat == null) return;

            s_Hit.Clear();
            int drones = weapon.CountAt(level);
            Vector3 center = owner.transform.position;
            float now = Time.time;
            for (int i = 0; i < drones; i++)
            {
                Vector3 blade = center + OrbitOffset(i, drones, weapon.Range, serverTime);
                foreach (var z in ZombieController.Active)
                {
                    if (!z.IsAlive) continue;
                    float reach = 0.55f + z.Radius;
                    if (ZombieController.FlatSqr(z.transform.position - blade) > reach * reach) continue;
                    if (hitCooldowns.TryGetValue(z, out float ready) && now < ready) continue;
                    hitCooldowns[z] = now + 0.45f;
                    s_Hit.Add(z);
                }
            }
            foreach (var z in s_Hit) Damage(owner, weapon, level, z, Flat(z.transform.position - center).normalized, combat);
            s_Hit.Clear();
        }

        /// <summary>Shared by server logic and the client view, so both agree on where drones are.</summary>
        public static Vector3 OrbitOffset(int index, int count, float radius, double serverTime)
        {
            double angle = serverTime * 3.2 + index * (Mathf.PI * 2.0 / count);
            return new Vector3((float)System.Math.Cos(angle) * radius, 1f, (float)System.Math.Sin(angle) * radius);
        }

        // ------------------------------------------------------------------ helpers

        static void Ray(PlayerLoadout owner, WeaponDefinition weapon, int level, Vector3 origin, Vector3 dir, int pierce, CombatSystem combat)
        {
            // Collect zombies within the bullet's width along the ray, nearest first.
            s_Candidates.Clear();
            foreach (var z in ZombieController.Active)
            {
                if (!z.IsAlive) continue;
                Vector3 to = Flat(z.transform.position - origin);
                float along = Vector3.Dot(to, dir);
                if (along < 0f || along > weapon.Range) continue;
                float side = (to - dir * along).magnitude;
                if (side <= BulletWidth + z.Radius) s_Candidates.Add(z);
            }
            s_Candidates.Sort((a, b) => FlatDistance(a, origin).CompareTo(FlatDistance(b, origin)));

            int hits = Mathf.Min(pierce + 1, s_Candidates.Count);
            Vector3 end = origin + dir * weapon.Range;
            for (int i = 0; i < hits; i++)
            {
                var z = s_Candidates[i];
                if (i == hits - 1 && hits == pierce + 1)
                    end = new Vector3(z.transform.position.x, origin.y, z.transform.position.z);
                Damage(owner, weapon, level, z, dir, combat);
            }
            combat.ServerReportShot(weapon.Id, owner.ColorIndex, origin, end);
        }

        static void Damage(PlayerLoadout owner, WeaponDefinition weapon, int level, ZombieController zombie, Vector3 dir, CombatSystem combat)
        {
            bool crit = Random.value < owner.CritChance;
            float damage = weapon.DamageAt(level) * (crit ? 2f : 1f);
            combat.ServerDamage(zombie, damage, crit, owner.Stats, dir, weapon.Knockback);
        }

        static void NearestTargets(Vector3 origin, float range, int count, List<ZombieController> result)
        {
            result.Clear();
            foreach (var z in ZombieController.Active)
                if (z.IsAlive && FlatDistance(z, origin) <= range) result.Add(z);
            result.Sort((a, b) => FlatDistance(a, origin).CompareTo(FlatDistance(b, origin)));
            if (result.Count > count) result.RemoveRange(count, result.Count - count);
        }

        static ZombieController NearestNotHit(Vector3 position, float range)
        {
            ZombieController best = null;
            float bestSqr = range * range;
            foreach (var z in ZombieController.Active)
            {
                if (!z.IsAlive || s_Hit.Contains(z)) continue;
                float sqr = ZombieController.FlatSqr(z.transform.position - position);
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = z;
                }
            }
            return best;
        }

        static float FlatDistance(ZombieController z, Vector3 origin) => Mathf.Sqrt(ZombieController.FlatSqr(z.transform.position - origin));
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
