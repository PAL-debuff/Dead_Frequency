using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using DeadFrequency.View;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Server-simulated zombie. Pathfinding (NavMeshAgent), health and attacks run only on the server;
    /// clients just receive the compressed transform (NetworkTransform: half precision, X/Z position and
    /// yaw only) and the zombie type, which is written once before spawn. Pooled, so all state is reset
    /// in <see cref="ServerSetup"/> / <see cref="OnNetworkSpawn"/>.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class ZombieController : NetworkBehaviour
    {
        /// <summary>Server: all living zombies. Weapons query this instead of physics.</summary>
        public static readonly List<ZombieController> Active = new();
        /// <summary>Every spawned zombie on this peer (clients too), for cosmetic systems such as audio.</summary>
        public static readonly List<ZombieController> Spawned = new();

        [SerializeField] ZombieVisual m_Visual;

        readonly NetworkVariable<ZombieType> m_Type = new();

        NavMeshAgent m_Agent;
        float m_Health;
        float m_AttackReadyAt;
        float m_RepathAt;
        float m_HealthMultiplier = 1f;

        public ZombieDefinition Definition { get; private set; }
        public bool IsAlive => m_Health > 0f;
        public float Radius => Definition != null ? Definition.Radius : 0.4f;
        public ZombieVisual Visual => m_Visual;

        void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_Agent.enabled = false;
        }

        /// <summary>Server, before Spawn(): choose the type and scale health for player count / time.</summary>
        public void ServerSetup(ZombieType type, float healthMultiplier)
        {
            m_Type.Value = type;
            m_HealthMultiplier = healthMultiplier;
        }

        public override void OnNetworkSpawn()
        {
            Definition = GameDatabase.Instance.GetZombie(m_Type.Value);
            if (m_Visual != null) m_Visual.Apply(Definition);
            Spawned.Add(this);

            if (!IsServer) return;

            m_Health = Definition.MaxHealth * m_HealthMultiplier;
            m_AttackReadyAt = 0f;
            m_RepathAt = 0f;
            m_Agent.enabled = true;
            m_Agent.Warp(transform.position);
            m_Agent.speed = Definition.MoveSpeed * Random.Range(0.9f, 1.1f);
            m_Agent.radius = Definition.Radius;
            m_Agent.acceleration = 24f;
            m_Agent.angularSpeed = 720f;
            m_Agent.stoppingDistance = 0f;
            m_Agent.autoBraking = false;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            m_Agent.avoidancePriority = Random.Range(30, 70);
            Active.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            Active.Remove(this);
            Spawned.Remove(this);
            if (m_Agent.enabled) m_Agent.enabled = false;
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || !IsAlive) return;

            var flow = GameFlowController.Instance;
            bool hunting = flow != null && flow.State == GameState.Playing;
            float distance = float.MaxValue;
            var target = hunting ? PlayerHealth.FindNearestAlive(transform.position, out distance) : null;

            if (target == null)
            {
                if (m_Agent.isOnNavMesh) m_Agent.isStopped = true;
                return;
            }

            if (m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = false;
                if (Time.time >= m_RepathAt)
                {
                    m_Agent.SetDestination(target.transform.position);
                    // Far zombies repath rarely; close ones often. Spreads the cost over frames.
                    m_RepathAt = Time.time + (distance > 15f ? Random.Range(0.6f, 1f) : 0.2f);
                }
            }

            if (distance < Definition.Radius + 0.6f && Time.time >= m_AttackReadyAt)
            {
                m_AttackReadyAt = Time.time + Definition.AttackCooldown;
                target.ServerTakeDamage(Definition.ContactDamage);
            }
        }

        /// <summary>Server: apply damage and knockback. Returns true if this killed the zombie.</summary>
        public bool ServerApplyDamage(float amount, Vector3 knockDirection, float knockback)
        {
            if (!IsAlive) return false;
            m_Health -= amount;

            float push = knockback * (1f - Definition.KnockbackResist);
            if (push > 0f && m_Agent.isOnNavMesh)
            {
                knockDirection.y = 0f;
                m_Agent.Move(knockDirection.normalized * push);
            }

            if (m_Health > 0f) return false;
            if (m_Agent.isOnNavMesh) m_Agent.isStopped = true;
            return true;
        }

        /// <summary>Server: nearest living zombie within range, or null.</summary>
        public static ZombieController FindNearest(Vector3 position, float range, ZombieController exclude = null)
        {
            ZombieController best = null;
            float bestSqr = range * range;
            foreach (var z in Active)
            {
                if (!z.IsAlive || z == exclude) continue;
                float sqr = FlatSqr(z.transform.position - position);
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = z;
                }
            }
            return best;
        }

        public static float FlatSqr(Vector3 v) => v.x * v.x + v.z * v.z;
    }
}
