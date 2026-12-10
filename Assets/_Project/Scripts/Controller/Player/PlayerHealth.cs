using System;
using System.Collections.Generic;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Server-authoritative health and life state (alive, downed, dead). At 0 HP a player is downed and
    /// bleeds out after <see cref="BleedOutSeconds"/> unless revived. Clients only read the replicated
    /// values; damage feedback (flash, shake) is derived locally from the health dropping.
    /// </summary>
    public sealed class PlayerHealth : NetworkBehaviour, IPersistentPlayerState
    {
        public const float BleedOutSeconds = 25f;
        const int BaseMaxHealth = 100;
        const float MedicAuraRadius = 4.5f;

        public static readonly List<PlayerHealth> All = new();

        public event Action<int, int> HealthChanged;
        public event Action<PlayerLifeState> LifeStateChanged;

        readonly NetworkVariable<short> m_Health = new();
        readonly NetworkVariable<short> m_MaxHealth = new();
        readonly NetworkVariable<PlayerLifeState> m_Life = new();
        readonly NetworkVariable<double> m_BleedOutAt = new();
        readonly NetworkVariable<byte> m_ReviveProgress = new();

        public float ReviveProgress => m_ReviveProgress.Value / 255f;

        PlayerLoadout m_Loadout;
        PlayerIdentity m_Identity;
        float m_InvulnerableUntil;
        float m_RegenBuffer;

        public int Health => m_Health.Value;
        public int MaxHealth => Mathf.Max(1, m_MaxHealth.Value);
        public PlayerLifeState Life => m_Life.Value;
        public bool IsAlive => m_Life.Value == PlayerLifeState.Alive;

        public float BleedOutRemaining =>
            m_Life.Value == PlayerLifeState.Downed && IsSpawned
                ? Mathf.Max(0f, (float)(m_BleedOutAt.Value - NetworkManager.ServerTime.Time))
                : 0f;

        void Awake()
        {
            m_Loadout = GetComponent<PlayerLoadout>();
            m_Identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) GameFlowController.ServerDeadlinesShifted += HandleDeadlinesShifted;
            All.Add(this);
            m_Health.OnValueChanged += HandleHealthChanged;
            m_Life.OnValueChanged += HandleLifeChanged;

            if (IsServer && m_MaxHealth.Value == 0)
            {
                int max = BaseMaxHealth + (m_Identity.Character.Value == CharacterId.Firefighter ? 20 : 0);
                m_MaxHealth.Value = (short)max;
                m_Health.Value = (short)max;
                m_Life.Value = PlayerLifeState.Alive;
            }
        }

        /// <summary>After a solo pause, a downed player's bleed-out timer resumes where it stopped.</summary>
        void HandleDeadlinesShifted(double delta)
        {
            if (m_Life.Value == PlayerLifeState.Downed) m_BleedOutAt.Value += delta;
        }

        public override void OnNetworkDespawn()
        {
            GameFlowController.ServerDeadlinesShifted -= HandleDeadlinesShifted;
            All.Remove(this);
            m_Health.OnValueChanged -= HandleHealthChanged;
            m_Life.OnValueChanged -= HandleLifeChanged;
        }

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing) return; // nothing ticks after the match ends

            if (m_Life.Value == PlayerLifeState.Downed)
            {
                // Bleed-out pauses while a teammate is reviving.
                if (m_ReviveProgress.Value > 0) m_BleedOutAt.Value += Time.deltaTime;
                else if (NetworkManager.ServerTime.Time >= m_BleedOutAt.Value) m_Life.Value = PlayerLifeState.Dead;
                return;
            }

            if (!IsAlive || m_Health.Value >= MaxHealth) return;

            float regen = m_Loadout != null ? m_Loadout.RegenPerSecond : 0f;
            if (IsNearAliveMedic()) regen += 1f;
            if (regen <= 0f) return;

            m_RegenBuffer += regen * Time.deltaTime;
            if (m_RegenBuffer >= 1f)
            {
                int amount = (int)m_RegenBuffer;
                m_RegenBuffer -= amount;
                ServerHeal(amount);
            }
        }

        // ------------------------------------------------------------------ server API

        public void ServerTakeDamage(float amount)
        {
            if (!IsAlive || Time.time < m_InvulnerableUntil || Network.NetDebug.GodMode) return;
            if (m_Loadout != null) amount *= m_Loadout.DamageTakenMultiplier;

            int next = m_Health.Value - Mathf.Max(1, Mathf.RoundToInt(amount));
            if (next > 0)
            {
                m_Health.Value = (short)next;
                return;
            }

            m_Health.Value = 0;
            m_BleedOutAt.Value = NetworkManager.ServerTime.Time + BleedOutSeconds;
            m_Life.Value = PlayerLifeState.Downed;
            Interaction.OrderManager.Instance?.BroadcastToast(ToastType.PlayerDowned, m_Identity.ColorIndex.Value);
        }

        public void ServerSetReviveProgress(float progress) =>
            m_ReviveProgress.Value = (byte)Mathf.RoundToInt(Mathf.Clamp01(progress) * 255f);

        public void ServerHeal(int amount)
        {
            if (!IsAlive) return;
            m_Health.Value = (short)Mathf.Min(MaxHealth, m_Health.Value + amount);
        }

        public void ServerAddMaxHealth(int amount)
        {
            m_MaxHealth.Value = (short)(m_MaxHealth.Value + amount);
            ServerHeal(amount);
        }

        /// <summary>Brings a downed or dead player back with part of their health.</summary>
        public void ServerRevive(float healthFraction)
        {
            if (IsAlive) return;
            m_Health.Value = (short)Mathf.Max(1, Mathf.RoundToInt(MaxHealth * healthFraction));
            m_Life.Value = PlayerLifeState.Alive;
            ServerSetInvulnerable(2f);
        }

        public void ServerSetInvulnerable(float seconds) =>
            m_InvulnerableUntil = Mathf.Max(m_InvulnerableUntil, Time.time + seconds);

        public static PlayerHealth FindNearestAlive(Vector3 position, out float distance)
        {
            PlayerHealth best = null;
            float bestSqr = float.MaxValue;
            foreach (var p in All)
            {
                if (!p.IsAlive) continue;
                Vector3 d = p.transform.position - position;
                float sqr = d.x * d.x + d.z * d.z;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = p;
                }
            }
            distance = best != null ? Mathf.Sqrt(bestSqr) : float.MaxValue;
            return best;
        }

        bool IsNearAliveMedic()
        {
            foreach (var p in All)
            {
                if (p == this || !p.IsAlive || p.m_Identity.Character.Value != CharacterId.Medic) continue;
                if ((p.transform.position - transform.position).sqrMagnitude < MedicAuraRadius * MedicAuraRadius) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ persistence

        public void SaveTo(PlayerSession session)
        {
            session.Health = m_Health.Value;
            session.MaxHealth = m_MaxHealth.Value;
            session.LifeState = m_Life.Value;
        }

        public void RestoreFrom(PlayerSession session)
        {
            if (session.MaxHealth <= 0) return;
            m_MaxHealth.Value = (short)session.MaxHealth;
            m_Health.Value = (short)session.Health;
            m_Life.Value = session.LifeState;
            if (session.LifeState == PlayerLifeState.Downed)
                m_BleedOutAt.Value = NetworkManager.ServerTime.Time + BleedOutSeconds;
        }

        void HandleHealthChanged(short previous, short current) => HealthChanged?.Invoke(previous, current);
        void HandleLifeChanged(PlayerLifeState previous, PlayerLifeState current) => LifeStateChanged?.Invoke(current);
    }
}
