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
        readonly NetworkVariable<bool> m_EvacCalled = new();
        readonly NetworkVariable<MatchEndReason> m_EndReason = new();

        /// <summary>Seconds from the third radio signal until the helicopter lands.</summary>
        public const float EvacSeconds = 60f;

        public GameState State => m_State.Value;
        public MatchResult Result => m_Result.Value;
        public MatchEndReason EndReason => m_EndReason.Value;
        public bool EvacCalled => m_EvacCalled.Value;
        public float MatchSeconds => m_MatchLength.Value;
        public float SurvivedSeconds => m_SurvivedSeconds.Value;

        public float SecondsRemaining =>
            IsSpawned ? Mathf.Max(0f, (float)(m_StateEndsAt.Value - (IsPaused ? m_PausedAt : NetworkManager.ServerTime.Time))) : 0f; // frozen while solo-paused

        /// <summary>
        /// Server: difficulty 0..1 from elapsed play time over the full match length, plus a bump during
        /// the evac. Based on elapsed time (not the remaining time), so calling the evac early, which
        /// shortens the timer, doesn't jump straight to end-game difficulty.
        /// </summary>
        public float Progress01
        {
            get
            {
                if (m_State.Value != GameState.Playing || !IsServer) return 0f;
                float elapsed = (float)(NetworkManager.ServerTime.Time - m_PlayStartedAt);
                return Mathf.Clamp01(elapsed / MatchSeconds + (m_EvacCalled.Value ? 0.2f : 0f));
            }
        }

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
            m_PausedAt = -1;
            Time.timeScale = 1f;
            m_State.OnValueChanged -= HandleStateChanged;
            if (IsServer && ConnectionManager.Instance != null)
                ConnectionManager.Instance.ServerPlayerJoined -= HandlePlayerJoined;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsServer) return;
            if (IsPaused)
            {
                if (!CanSoloPause) ServerSetSoloPause(false); // someone joined: the game can't stay paused
                return;
            }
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
                        if (ConnectionManager.Instance.Sessions.ConnectedCount == 0) EndMatch(MatchResult.Defeat, MatchEndReason.Abandoned);
                    }
                    else if (AllSurvivorsDown()) EndMatch(MatchResult.Defeat, MatchEndReason.AllDown);
                    else if (now >= m_StateEndsAt.Value)
                    {
                        // Time's up. Without three signals nobody is coming; with them, you must be on the pad.
                        if (!m_EvacCalled.Value) EndMatch(MatchResult.Defeat, MatchEndReason.NoSignal);
                        else if (Interaction.EvacZone.Instance != null && Interaction.EvacZone.Instance.AnySurvivorInside())
                            EndMatch(MatchResult.Victory, MatchEndReason.Evacuated);
                        else EndMatch(MatchResult.Defeat, MatchEndReason.MissedEvac);
                    }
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

        /// <summary>Server: the third radio signal was sent. The helicopter arrives in <see cref="EvacSeconds"/>.</summary>
        public void ServerCallEvac()
        {
            if (m_EvacCalled.Value || m_State.Value != GameState.Playing) return;
            m_EvacCalled.Value = true;
            double landing = NetworkManager.ServerTime.Time + EvacSeconds;
            if (landing < m_StateEndsAt.Value) m_StateEndsAt.Value = landing;
        }

        double m_PlayStartedAt;
        double m_PausedAt = -1;

        /// <summary>Server: deadlines kept in server time must move later by this many seconds after a pause.</summary>
        public static event Action<double> ServerDeadlinesShifted;

        /// <summary>A real pause is only possible when nobody else is playing (the host alone).</summary>
        public static bool CanSoloPause
        {
            get
            {
                var net = NetworkManager.Singleton;
                return net != null && net.IsHost && net.ConnectedClientsIds.Count == 1;
            }
        }

        public bool IsPaused => m_PausedAt >= 0;

        /// <summary>
        /// Server, solo only: freezes the game (time scale 0 stops zombies, spawns, weapons and timers that use
        /// frame time) and, on resume, shifts every server-time deadline by the paused duration.
        /// </summary>
        public void ServerSetSoloPause(bool pause)
        {
            if (!IsServer) return;
            if (pause)
            {
                if (IsPaused || m_State.Value == GameState.GameOver || !CanSoloPause) return;
                m_PausedAt = NetworkManager.ServerTime.Time;
                Time.timeScale = 0f;
            }
            else
            {
                if (!IsPaused) return;
                double delta = NetworkManager.ServerTime.Time - m_PausedAt;
                m_PausedAt = -1;
                Time.timeScale = 1f;
                m_StateEndsAt.Value += delta;
                m_PlayStartedAt += delta;
                ServerDeadlinesShifted?.Invoke(delta);
            }
        }

        void EndMatch(MatchResult result, MatchEndReason reason)
        {
            m_SurvivedSeconds.Value = (float)(NetworkManager.ServerTime.Time - m_PlayStartedAt);
            m_EndReason.Value = reason;
            m_Result.Value = result;
            SetState(GameState.GameOver, DedicatedReturnToLobbyDelay);
            Debug.Log($"[Server] Match over: {result} after {m_SurvivedSeconds.Value:0}s");
        }

        void SetState(GameState state, float duration)
        {
            if (state == GameState.Playing) m_PlayStartedAt = NetworkManager.ServerTime.Time;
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
