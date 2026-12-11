using System;
using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Server-side damage resolution plus the client event relay.
    /// The server applies damage immediately, queues cosmetic events (shots, hits) and once per tick
    /// sends them to clients in one unreliable <see cref="CombatBatch"/>. Losing a batch only loses
    /// some tracers or damage numbers; the real state (zombie despawns, XP, stats) is synced reliably.
    /// Kills are processed at the end of the tick so weapons can iterate the zombie list safely.
    /// </summary>
    public sealed class CombatSystem : NetworkBehaviour
    {
        public static CombatSystem Instance { get; private set; }

        /// <summary>Client (and host): a batch of cosmetic combat events arrived.</summary>
        public static event Action<CombatBatch> BatchReceived;

        [SerializeField] NetworkObject m_XpOrbPrefab;

        readonly List<ShotEvent> m_Shots = new();
        readonly List<HitEvent> m_Hits = new();
        readonly List<ZombieController> m_Dead = new();

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer) NetworkManager.NetworkTickSystem.Tick += ServerFlush;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null && NetworkManager.NetworkTickSystem != null)
                NetworkManager.NetworkTickSystem.Tick -= ServerFlush;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ server API

        public void ServerReportShot(WeaponId weapon, int shooterColor, Vector3 from, Vector3 to)
        {
            m_Shots.Add(new ShotEvent { Weapon = weapon, Shooter = (byte)shooterColor, From = from, To = to });
        }

        /// <summary>Applies damage to a zombie, credits the attacker and queues the hit event.</summary>
        public void ServerDamage(ZombieController zombie, float damage, bool crit, PlayerStats attacker,
            Vector3 knockDirection, float knockback)
        {
            if (zombie == null || !zombie.IsAlive) return;

            bool killed = zombie.ServerApplyDamage(damage, knockDirection, knockback);
            if (attacker != null) attacker.ServerRecordDamage(damage, killed);

            var p = zombie.transform.position;
            m_Hits.Add(new HitEvent
            {
                Target = zombie.NetworkObjectId,
                X = p.x,
                Z = p.z,
                Damage = (ushort)Mathf.Clamp(Mathf.RoundToInt(damage), 1, ushort.MaxValue),
                Flags = (byte)((crit ? HitEvent.CritFlag : 0) | (killed ? HitEvent.KillFlag : 0)),
            });

            if (killed) m_Dead.Add(zombie);
        }

        // ------------------------------------------------------------------ tick

        void ServerFlush()
        {
            foreach (var zombie in m_Dead)
            {
                if (zombie == null || !zombie.IsSpawned) continue;
                SpawnXpOrb(zombie.transform.position, zombie.Definition.Xp);
                zombie.NetworkObject.Despawn(true); // returns to the pool on every peer
            }
            m_Dead.Clear();

            // Split into packet-sized batches.
            int shotIndex = 0, hitIndex = 0;
            while (shotIndex < m_Shots.Count || hitIndex < m_Hits.Count)
            {
                int shots = Mathf.Min(CombatBatch.MaxShots, m_Shots.Count - shotIndex);
                int hits = Mathf.Min(CombatBatch.MaxHits, m_Hits.Count - hitIndex);
                var batch = new CombatBatch
                {
                    ShotCount = (byte)shots,
                    HitCount = (byte)hits,
                    Shots = m_Shots.GetRange(shotIndex, shots).ToArray(),
                    Hits = m_Hits.GetRange(hitIndex, hits).ToArray(),
                };
                shotIndex += shots;
                hitIndex += hits;
                CombatBatchRpc(batch);
            }
            m_Shots.Clear();
            m_Hits.Clear();
        }

        void SpawnXpOrb(Vector3 position, int value)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || m_XpOrbPrefab == null) return;

            // Cap orbs in the world: beyond the cap, merge the XP into the nearest existing orb.
            if (XpOrb.Active.Count >= XpOrb.MaxActive)
            {
                var nearest = XpOrb.FindNearest(position);
                if (nearest != null)
                {
                    nearest.ServerAddValue(value);
                    return;
                }
            }

            position.y = 0f;
            var orb = pool.Get(m_XpOrbPrefab.gameObject, position, Quaternion.identity);
            orb.GetComponent<XpOrb>().ServerSetup(value);
            orb.Spawn(true);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        void CombatBatchRpc(CombatBatch batch) => BatchReceived?.Invoke(batch);
    }
}
