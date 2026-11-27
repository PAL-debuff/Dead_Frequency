using System;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller
{
    /// <summary>
    /// Server-authoritative match flow: spawns players, runs countdown -> playing -> game over.
    /// Only the state and the server time it ends at are replicated; every client computes the
    /// timer locally from <c>ServerTime</c>, so nothing is sent per frame.
    /// </summary>
    public sealed class GameFlowController : NetworkBehaviour
    {
        public static GameFlowController Instance { get; private set; }
        public event Action<GameState> StateChanged;

        [SerializeField] NetworkObject m_PlayerPrefab;
        [SerializeField] float m_CountdownSeconds = 3f;
        [SerializeField] float m_MatchSeconds = 600f;

        readonly NetworkVariable<GameState> m_State = new(GameState.WaitingToStart);
        readonly NetworkVariable<double> m_StateEndsAt = new(0);

        public GameState State => m_State.Value;
        public float MatchSeconds => m_MatchSeconds;

        public float SecondsRemaining =>
            IsSpawned ? Mathf.Max(0f, (float)(m_StateEndsAt.Value - NetworkManager.ServerTime.Time)) : 0f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            m_State.OnValueChanged += HandleStateChanged;

            if (IsServer)
            {
                var connection = ConnectionManager.Instance;
                connection.ServerPlayerJoined += HandlePlayerJoined;
                foreach (var session in connection.Sessions.All)
                    if (session.IsConnected) SpawnPlayer(session);
                SetState(GameState.Countdown, m_CountdownSeconds);
            }

            StateChanged?.Invoke(m_State.Value);
        }

        public override void OnNetworkDespawn()
        {
            m_State.OnValueChanged -= HandleStateChanged;
            if (IsServer && ConnectionManager.Instance != null)
                ConnectionManager.Instance.ServerPlayerJoined -= HandlePlayerJoined;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsServer) return;
            double now = NetworkManager.ServerTime.Time;

            switch (m_State.Value)
            {
                case GameState.Countdown when now >= m_StateEndsAt.Value:
                    SetState(GameState.Playing, m_MatchSeconds);
                    break;
                case GameState.Playing when now >= m_StateEndsAt.Value:
                    // Win/lose evaluation (radio signals, evac) is added with the objective system.
                    SetState(GameState.GameOver, 0f);
                    break;
            }
        }

        void SetState(GameState state, float duration)
        {
            m_StateEndsAt.Value = NetworkManager.ServerTime.Time + duration;
            m_State.Value = state;
        }

        void HandleStateChanged(GameState previous, GameState current) => StateChanged?.Invoke(current);

        // ------------------------------------------------------------------ player spawning

        void HandlePlayerJoined(ulong clientId, PlayerSession session) => SpawnPlayer(session);

        void SpawnPlayer(PlayerSession session)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(session.ClientId, out var client)) return;
            if (client.PlayerObject != null) return;

            Vector3 position = session.HasSpawnedInMatch
                ? session.LastPosition // reconnect: put them back where they left
                : PlayerSpawnPoints.Instance != null ? PlayerSpawnPoints.Instance.Get(session.ColorIndex) : Vector3.zero;

            var player = Instantiate(m_PlayerPrefab, position, Quaternion.identity);
            // Network variables written before Spawn() are sent as part of the spawn message.
            player.GetComponent<Player.PlayerIdentity>().ServerInitialize(session);
            player.SpawnAsPlayerObject(session.ClientId, destroyWithScene: true);
            session.HasSpawnedInMatch = true;
        }
    }
}
