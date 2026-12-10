using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Server only. Spawns zombies from the pool off-screen around the survivors. Spawn rate, cap,
    /// zombie mix and health all scale with match progress and player count.
    /// </summary>
    public sealed class WaveDirector : NetworkBehaviour
    {
        const float MapHalfExtent = 57f;

        [SerializeField] NetworkObject m_ZombiePrefab;
        [SerializeField] float m_MinSpawnDistance = 22f;
        [SerializeField] float m_MaxSpawnDistance = 30f;
        [SerializeField] int m_HardCap = 160;

        float m_SpawnBudget;
        float m_NextPackTime;

        public static WaveDirector Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                enabled = false;
                return;
            }
            Instance = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Server: a burst of zombies converging on a point (e.g. a failed order made noise).</summary>
        public void ServerSpawnHorde(Vector3 target, int count)
        {
            var flow = GameFlowController.Instance;
            if (flow == null || NetworkObjectPool.Instance == null) return;
            int players = Mathf.Max(1, PlayerHealth.All.Count);
            for (int i = 0; i < count && ZombieController.Active.Count < m_HardCap; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var candidate = target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(14f, 20f);
                if (NavMesh.SamplePosition(candidate, out var hit, 4f, NavMesh.AllAreas))
                    Spawn(i % 3 == 0 ? ZombieType.Runner : ZombieType.Walker, hit.position, flow.Progress01, players);
            }
        }

        void Update()
        {
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing || NetworkObjectPool.Instance == null) return;

            float progress = flow.Progress01;
            int players = Mathf.Max(1, PlayerHealth.All.Count);
            float playerScale = 1f + 0.5f * (players - 1);

            // Gentle start, steep finish: survivor games ramp up as the player's build gets stronger.
            float curve = Mathf.Pow(progress, 1.4f);
            // A phone hosting the match runs every zombie's AI and physics: keep the horde smaller there.
            float deviceScale = Core.PlatformInfo.IsMobileDevice ? 0.7f : 1f;
            int maxAlive = Mathf.Min(m_HardCap, Mathf.RoundToInt(Mathf.Lerp(12f, 130f, curve) * Mathf.Min(playerScale, 1.8f) * deviceScale));
            float perSecond = Mathf.Lerp(0.5f, 5.5f, curve) * playerScale;

            m_SpawnBudget = Mathf.Min(m_SpawnBudget + perSecond * Time.deltaTime, 6f);
            while (m_SpawnBudget >= 1f && ZombieController.Active.Count < maxAlive)
            {
                m_SpawnBudget -= 1f;
                if (TryFindSpawnPoint(out var point)) Spawn(PickType(progress), point, progress, players);
            }

            // Crawler packs flank the players from one direction.
            if (progress > 0.3f && Time.time >= m_NextPackTime)
            {
                m_NextPackTime = Time.time + Mathf.Lerp(25f, 12f, progress);
                if (TryFindSpawnPoint(out var center))
                    for (int i = 0; i < 6 && ZombieController.Active.Count < m_HardCap; i++)
                        if (NavMesh.SamplePosition(center + Random.insideUnitSphere * 2.5f, out var hit, 2f, NavMesh.AllAreas))
                            Spawn(ZombieType.Crawler, hit.position, progress, players);
            }
        }

        static ZombieType PickType(float progress)
        {
            float walker = 1f;
            float runner = progress > 0.15f ? 0.3f + progress * 0.4f : 0f;
            float brute = progress > 0.5f ? 0.04f + progress * 0.06f : 0f;
            float roll = Random.value * (walker + runner + brute);
            if (roll < brute) return ZombieType.Brute;
            if (roll < brute + runner) return ZombieType.Runner;
            return ZombieType.Walker;
        }

        void Spawn(ZombieType type, Vector3 position, float progress, int players)
        {
            // More players already means more zombies; only scale health a little per extra player.
            float health = (1f + 0.25f * (players - 1)) * (1f + progress * 2f);
            var instance = NetworkObjectPool.Instance.Get(m_ZombiePrefab.gameObject, position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            instance.GetComponent<ZombieController>().ServerSetup(type, health);
            instance.Spawn(true);
        }

        bool TryFindSpawnPoint(out Vector3 point)
        {
            point = default;
            var all = PlayerHealth.All;
            if (all.Count == 0) return false;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                var anchor = all[Random.Range(0, all.Count)];
                if (!anchor.IsAlive) continue;

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(m_MinSpawnDistance, m_MaxSpawnDistance);
                var candidate = anchor.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                candidate.x = Mathf.Clamp(candidate.x, -MapHalfExtent, MapHalfExtent);
                candidate.z = Mathf.Clamp(candidate.z, -MapHalfExtent, MapHalfExtent);

                if (!NavMesh.SamplePosition(candidate, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (IsTooCloseToAnyPlayer(hit.position)) continue;
                point = hit.position;
                return true;
            }
            return false;
        }

        bool IsTooCloseToAnyPlayer(Vector3 position)
        {
            float minSqr = (m_MinSpawnDistance - 4f) * (m_MinSpawnDistance - 4f);
            foreach (var p in PlayerHealth.All)
                if (ZombieController.FlatSqr(p.transform.position - position) < minSqr) return true;
            return false;
        }
    }
}
