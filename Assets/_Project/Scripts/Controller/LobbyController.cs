using System;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller
{
    /// <summary>
    /// Server-authoritative lobby. Clients only send requests (ready, character); the server validates
    /// them and updates a NetworkList that every client renders. Only the host can start a match; a
    /// dedicated server starts automatically 3 seconds after everyone is ready.
    /// </summary>
    public sealed class LobbyController : NetworkBehaviour
    {
        const double AutoStartDelay = 3.0;

        public static LobbyController Instance { get; private set; }
        public event Action Changed;

        NetworkList<LobbyPlayerState> m_Players;
        readonly NetworkVariable<double> m_AutoStartAt = new(-1);

        public NetworkList<LobbyPlayerState> Players => m_Players;

        /// <summary>Server time at which a dedicated server will start the match, or -1.</summary>
        public double AutoStartAt => m_AutoStartAt.Value;

        void Awake()
        {
            m_Players = new NetworkList<LobbyPlayerState>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            m_Players.OnListChanged += HandleListChanged;
            m_AutoStartAt.OnValueChanged += HandleAutoStartChanged;

            if (IsServer)
            {
                var connection = ConnectionManager.Instance;
                foreach (var session in connection.Sessions.All)
                {
                    session.ResetMatchProgress();
                    if (session.IsConnected) AddOrUpdate(session);
                }
                connection.ServerPlayerJoined += HandlePlayerJoined;
                connection.ServerPlayerLeft += HandlePlayerLeft;
            }

            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            m_Players.OnListChanged -= HandleListChanged;
            m_AutoStartAt.OnValueChanged -= HandleAutoStartChanged;
            if (IsServer && ConnectionManager.Instance != null)
            {
                ConnectionManager.Instance.ServerPlayerJoined -= HandlePlayerJoined;
                ConnectionManager.Instance.ServerPlayerLeft -= HandlePlayerLeft;
            }
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsServer || IsHost) return;

            // Dedicated server: start automatically once everyone is ready.
            if (!AllReady)
            {
                if (m_AutoStartAt.Value >= 0) m_AutoStartAt.Value = -1;
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            if (m_AutoStartAt.Value < 0) m_AutoStartAt.Value = now + AutoStartDelay;
            else if (now >= m_AutoStartAt.Value) StartMatch();
        }

        // ------------------------------------------------------------------ queries

        public bool AllReady
        {
            get
            {
                if (m_Players.Count == 0) return false;
                foreach (var p in m_Players)
                    if (!p.IsReady) return false;
                return true;
            }
        }

        public bool TryGetPlayer(ulong clientId, out LobbyPlayerState state)
        {
            int i = IndexOf(clientId);
            state = i >= 0 ? m_Players[i] : default;
            return i >= 0;
        }

        // ------------------------------------------------------------------ client requests

        [Rpc(SendTo.Server)]
        public void SetReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            int i = IndexOf(rpcParams.Receive.SenderClientId);
            if (i < 0) return;
            var p = m_Players[i];
            p.IsReady = ready;
            m_Players[i] = p;
        }

        [Rpc(SendTo.Server)]
        public void CycleCharacterRpc(int direction, RpcParams rpcParams = default)
        {
            int i = IndexOf(rpcParams.Receive.SenderClientId);
            if (i < 0) return;
            var p = m_Players[i];
            if (p.IsReady) return; // character is locked while ready
            p.Character = CharacterCatalog.Cycle(p.Character, Math.Sign(direction));
            m_Players[i] = p;

            var session = ConnectionManager.Instance.Sessions.GetByClient(p.ClientId);
            if (session != null) session.Character = p.Character;
        }

        [Rpc(SendTo.Server)]
        public void RequestStartRpc(RpcParams rpcParams = default)
        {
            // Only the host may start; everyone must be ready.
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (AllReady) StartMatch();
        }

        // ------------------------------------------------------------------ server

        void StartMatch()
        {
            var connection = ConnectionManager.Instance;
            foreach (var p in m_Players)
            {
                var session = connection.Sessions.GetByClient(p.ClientId);
                if (session != null) session.Character = p.Character;
            }
            m_AutoStartAt.Value = -1;
            enabled = false; // prevent double start while the scene loads
            connection.LoadNetworkScene(GameConstants.Scenes.Game);
        }

        void HandlePlayerJoined(ulong clientId, PlayerSession session) => AddOrUpdate(session);

        void HandlePlayerLeft(ulong clientId, PlayerSession session)
        {
            int i = IndexOf(clientId);
            if (i >= 0) m_Players.RemoveAt(i);
            // Nothing to restore in the lobby, so free the slot immediately.
            ConnectionManager.Instance.Sessions.Remove(session);
        }

        void AddOrUpdate(PlayerSession session)
        {
            var state = new LobbyPlayerState
            {
                ClientId = session.ClientId,
                Name = session.PlayerName,
                ColorIndex = (byte)session.ColorIndex,
                Character = session.Character,
                IsReady = false,
            };
            int i = IndexOf(session.ClientId);
            if (i >= 0) m_Players[i] = state;
            else m_Players.Add(state);
        }

        int IndexOf(ulong clientId)
        {
            for (int i = 0; i < m_Players.Count; i++)
                if (m_Players[i].ClientId == clientId) return i;
            return -1;
        }

        void HandleListChanged(NetworkListEvent<LobbyPlayerState> change) => Changed?.Invoke();
        void HandleAutoStartChanged(double previous, double current) => Changed?.Invoke();

        public override void OnDestroy()
        {
            m_Players?.Dispose();
            base.OnDestroy();
        }
    }
}
