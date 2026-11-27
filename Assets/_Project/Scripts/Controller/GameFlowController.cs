using System;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller
{
    /// <summary>
    /// Server-authoritative match flow: spawns players, runs countdown -> playing -> game over and
    /// decides the result. Only the state, its end time and the result are replicated; every client
    /// computes the timer locally from <c>ServerTime</c>, so nothing is sent per frame.
    /// </summary>
    public sealed class GameFlowController : NetworkBehaviour
    {
        const float DedicatedReturnToLobbyDelay = 20f;

        public static GameFlowController Instance { get; private set; }
        public event Action<GameState> StateChanged;

        [SerializeField] NetworkObject m_PlayerPrefab;
        [SerializeField] float m_CountdownSeconds = 3f;
        [SerializeField] float m_MatchSeconds = 600f;

        readonly NetworkVariable<GameState> m_State = new(GameState.WaitingToStart);
        readonly NetworkVariable<double> m_StateEndsAt = new();
        readonly NetworkVariable<float> m_MatchLength = new(600f);
        readonly NetworkVariable<MatchResult> m_Result = new();
        readonly NetworkVariable<float> m_SurvivedSeconds = new();

        public GameState State => m_State.Value;
        public MatchResult Result => m_Result.Value;
        public float MatchSeconds => m_MatchLength.Value;
        public float SurvivedSeconds => m_SurvivedSeconds.Value;

        public float SecondsRemaining =>
            IsSpawned ? Mathf.Max(0f, (float)(m_StateEndsAt.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>0 at the start of play, 1 when the timer runs out. Drives difficulty.</summary>
        public float Progress01 => m_State.Value == GameState.Playing ? 1f - SecondsRemaining / MatchSeconds : 0f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            m_State.OnValueChanged += HandleStateChanged;

            if (IsServer)
            {
                // -matchtime S shortens the match (demo mode / automated tests).
                m_MatchLength.Value = float.TryParse(CommandLineArgs.Get("-matchtime", ""), out var t) ? t : m_MatchSeconds;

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
                    SetState(GameState.Playing, MatchSeconds);
                    break;

                case GameState.Playing:
                    if (PlayerHealth.All.Count == 0)
                    {
                        // Everyone disconnected: nothing to play for.
                        if (ConnectionManager.Instance.Sessions.ConnectedCount == 0) EndMatch(MatchResult.Defeat);
                    }
                    else if (AllSurvivorsDown()) EndMatch(MatchResult.Defeat);
                    else if (now >= m_StateEndsAt.Value) EndMatch(MatchResult.Victory); // evac objective added later
                    break;

                case GameState.GameOver when !IsHost && now >= m_StateEndsAt.Value:
                    ReturnToLobby(); // dedicated server cycles back automatically
                    break;
            }
        }

        static bool AllSurvivorsDown()
        {
            foreach (var p in PlayerHealth.All)
                if (p.IsAlive) return false;
            return true;
        }

        void EndMatch(MatchResult result)
        {
            m_SurvivedSeconds.Value = MatchSeconds - SecondsRemaining;
            m_Result.Value = result;
            SetState(GameState.GameOver, DedicatedReturnToLobbyDelay);
            Debug.Log($"[Server] Match over: {result} after {m_SurvivedSeconds.Value:0}s");
        }

        void SetState(GameState state, float duration)
        {
            m_StateEndsAt.Value = NetworkManager.ServerTime.Time + duration;
            m_State.Value = state;
        }

        void HandleStateChanged(GameState previous, GameState current) => StateChanged?.Invoke(current);

        /// <summary>Host's "Return to lobby" button on the results screen.</summary>
        [Rpc(SendTo.Server)]
        public void RequestReturnToLobbyRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (m_State.Value == GameState.GameOver) ReturnToLobby();
        }

        void ReturnToLobby()
        {
            enabled = false;
            ConnectionManager.Instance.LoadNetworkScene(GameConstants.Scenes.Lobby);
        }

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
            player.GetComponent<PlayerIdentity>().ServerInitialize(session);
            player.SpawnAsPlayerObject(session.ClientId, destroyWithScene: true);
            session.HasSpawnedInMatch = true;
        }
    }
}
