using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Combat
{
    /// <summary>
    /// Shared team XP and level. The server collects orbs when any living survivor is within their
    /// pickup radius. Each level-up gives every player in the match one upgrade choice.
    /// </summary>
    public sealed class TeamProgression : NetworkBehaviour
    {
        public static TeamProgression Instance { get; private set; }

        readonly NetworkVariable<int> m_Xp = new();
        readonly NetworkVariable<int> m_Level = new(1);
        readonly List<XpOrb> m_Collected = new();

        public int Xp => m_Xp.Value;
        public int Level => m_Level.Value;
        public int XpToNext => XpForLevel(m_Level.Value);
        public float Progress01 => Mathf.Clamp01(m_Xp.Value / (float)XpToNext);

        public static int XpForLevel(int level) => Mathf.RoundToInt(3f + level * 3f + level * level * 0.5f);

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer) NetworkManager.NetworkTickSystem.Tick += ServerTick;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null && NetworkManager.NetworkTickSystem != null)
                NetworkManager.NetworkTickSystem.Tick -= ServerTick;
            if (Instance == this) Instance = null;
        }

        void ServerTick()
        {
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing) return;

            m_Collected.Clear();
            foreach (var orb in XpOrb.Active)
            {
                foreach (var player in PlayerHealth.All)
                {
                    if (!player.IsAlive || !player.TryGetComponent(out PlayerLoadout loadout)) continue;
                    float radius = loadout.PickupRadius;
                    if (ZombieController.FlatSqr(player.transform.position - orb.transform.position) > radius * radius) continue;
                    m_Collected.Add(orb);
                    break;
                }
            }

            int gained = 0;
            foreach (var orb in m_Collected)
            {
                gained += orb.Value;
                orb.NetworkObject.Despawn(true);
            }
            if (gained > 0) ServerAddXp(gained);
        }

        public void ServerAddXp(int amount)
        {
            int xp = m_Xp.Value + amount;
            int level = m_Level.Value;
            int levelUps = 0;
            while (xp >= XpForLevel(level))
            {
                xp -= XpForLevel(level);
                level++;
                levelUps++;
            }

            m_Xp.Value = xp;
            if (levelUps == 0) return;
            m_Level.Value = level;

            foreach (var player in PlayerHealth.All)
            {
                if (player.Life == PlayerLifeState.Dead || !player.TryGetComponent(out PlayerLoadout loadout)) continue;
                for (int i = 0; i < levelUps; i++) loadout.ServerGrantUpgrade();
            }
        }
    }
}
