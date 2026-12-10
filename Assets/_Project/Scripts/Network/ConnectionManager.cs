using System;
using System.Collections;
using DeadFrequency.Core;
using DeadFrequency.Model;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadFrequency.Network
{
    public enum ConnectionStatus { Offline, Connecting, Connected }
    public enum NetworkRole { None, Host, Client, Server }

    /// <summary>
    /// Owns the whole connection lifecycle: starting host/client/server, connection approval,
    /// player sessions (for reconnection), disconnect handling and returning to the main menu.
    /// Lives on the NetworkManager GameObject in the MainMenu scene and persists across scenes.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed class ConnectionManager : MonoBehaviour
    {
        public static ConnectionManager Instance { get; private set; }

        /// <summary>Message the main menu shows after we return to it (disconnect reason, rejection...).</summary>
        public static string PendingMenuMessage;
        public static bool PendingCanReconnect;
        /// <summary>The phone came back from the background and found itself disconnected: rejoin without asking.</summary>
        public static bool PendingAutoReconnect;

        /// <summary>Identifies this game instance across reconnects. Unique per process.</summary>
        public static string LocalPlayerToken { get; } = Guid.NewGuid().ToString("N");

        // Remembered between menu visits so "Reconnect" knows where to go.
        static string s_LastName = "Survivor";
        static string s_LastAddress = GameConstants.DefaultAddress;
        static ushort s_LastPort = GameConstants.DefaultPort;
        static string s_LastJoinCode;

        public event Action<ConnectionStatus> StatusChanged;
        /// <summary>Server only. Raised when a player joins or reconnects.</summary>
        public event Action<ulong, PlayerSession> ServerPlayerJoined;
        /// <summary>Server only. Raised when a player disconnects (their session is kept for a while).</summary>
        public event Action<ulong, PlayerSession> ServerPlayerLeft;
        /// <summary>Server only. Raised when a disconnected player's reconnect window runs out.</summary>
        public event Action<PlayerSession> ServerSessionExpired;

        public ConnectionStatus Status { get; private set; } = ConnectionStatus.Offline;
        public NetworkRole Role { get; private set; } = NetworkRole.None;
        public PlayerSessionRegistry Sessions { get; } = new PlayerSessionRegistry();
        public NetworkManager Net { get; private set; }
        public bool MatchInProgress { get; set; }
        public string LocalPlayerName => s_LastName;
        public string LastAddress => s_LastAddress;
        public ushort LastPort => s_LastPort;
        /// <summary>Relay join code of the current online room (host and clients), or null for IP sessions.</summary>
        public string JoinCode { get; private set; }
        /// <summary>Offline single-player game: only this device can join.</summary>
        public bool SoloMode { get; private set; }

        float m_ResumedAt = -100f;

        void OnApplicationPause(bool paused)
        {
            if (!paused) m_ResumedAt = Time.realtimeSinceStartup;
        }

        /// <summary>Offline single player: hosts on this device only (no internet needed, nobody else can join).</summary>
        public bool StartSolo(string playerName)
        {
            Prepare(playerName, GameConstants.DefaultAddress, GameConstants.SoloPort);
            SoloMode = true;
            m_Transport.SetConnectionData(GameConstants.DefaultAddress, GameConstants.SoloPort, GameConstants.DefaultAddress);
            if (!Net.StartHost())
            {
                FailToMenu("Could not start a solo game.");
                return false;
            }
            Role = NetworkRole.Host;
            SetStatus(ConnectionStatus.Connected);
            LoadNetworkScene(GameConstants.Scenes.Lobby);
            return true;
        }

        UnityTransport m_Transport;
        bool m_LeavingIntentionally;
        bool m_WasConnected;
        float m_NextExpiryCheck;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            Net = GetComponent<NetworkManager>();
            m_Transport = GetComponent<UnityTransport>();

            // Fail fast instead of hanging: 10 attempts x 1 s = 10 s connect timeout.
            m_Transport.ConnectTimeoutMS = 1000;
            m_Transport.MaxConnectAttempts = 10;
            m_Transport.DisconnectTimeoutMS = 10000;
            m_Transport.HeartbeatTimeoutMS = 500;

            AttachNetworkSimulator();

            Net.ConnectionApprovalCallback = ApprovalCheck;
            Net.OnConnectionEvent += HandleConnectionEvent;
            Net.OnClientStopped += HandleClientStopped;
            Net.OnServerStopped += HandleServerStopped;
            Net.OnTransportFailure += HandleTransportFailure;
        }

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer)
            {
                // Headless: no vsync to pace the loop, so cap it ourselves (default 2x the network tick).
                QualitySettings.vSyncCount = 0;
                int fps = int.TryParse(CommandLineArgs.Get("-fps", null), out var f) ? f : (int)GameConstants.TickRate * 2;
                Application.targetFrameRate = fps > 0 ? fps : -1;
                // The server never draws or plays anything: switch off cameras and listeners in every scene.
                SceneManager.sceneLoaded += (_, _) => DisablePresentation();
                DisablePresentation();
                ushort port = CommandLineArgs.GetPort(GameConstants.DefaultPort);
                Debug.Log($"[Server] Dedicated server starting on port {port} (v{GameConstants.GameVersion})");
                if (!StartServer(port)) Application.Quit(1);
            }
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (Net == null) return;
            Net.ConnectionApprovalCallback = null;
            Net.OnConnectionEvent -= HandleConnectionEvent;
            Net.OnClientStopped -= HandleClientStopped;
            Net.OnServerStopped -= HandleServerStopped;
            Net.OnTransportFailure -= HandleTransportFailure;
        }

        void Update()
        {
            if (Net.IsServer && !Net.IsHost && Time.unscaledTime >= m_NextStatusLog) LogServerStatus();
            if (!Net.IsServer || Time.unscaledTime < m_NextExpiryCheck) return;
            m_NextExpiryCheck = Time.unscaledTime + 1f;
            foreach (var expired in Sessions.RemoveExpired(Time.unscaledTime, GameConstants.ReconnectGraceSeconds))
            {
                Debug.Log($"[Server] Reconnect window expired for {expired.PlayerName}");
                ServerSessionExpired?.Invoke(expired);
            }
        }

        float m_NextStatusLog;

        /// <summary>
        /// Dev builds only: <c>-lag 75 -jitter 10 -loss 2</c> adds that much one-way delay (ms), jitter (ms) and
        /// packet loss (%) to this peer's traffic through the Multiplayer Tools Network Simulator, to test
        /// client-side prediction and reconciliation under real-world conditions.
        /// </summary>
        void AttachNetworkSimulator()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            int lag = int.TryParse(CommandLineArgs.Get("-lag", null), out var l) ? l : 0;
            int jitter = int.TryParse(CommandLineArgs.Get("-jitter", null), out var j) ? j : 0;
            int loss = int.TryParse(CommandLineArgs.Get("-loss", null), out var p) ? p : 0;
            if (lag <= 0 && jitter <= 0 && loss <= 0) return;
            var simulator = gameObject.AddComponent<Unity.Multiplayer.Tools.NetworkSimulator.Runtime.NetworkSimulator>();
            simulator.ConnectionPreset = Unity.Multiplayer.Tools.NetworkSimulator.Runtime.NetworkSimulatorPreset.Create(
                "CommandLine", $"{lag} ms, {jitter} ms jitter, {loss}% loss", lag, jitter, 0, loss);
            NetDebug.SimulatedConditions = $"{lag} ms +/-{jitter}, {loss}% loss";
            Debug.Log($"[Net] Network simulator: {NetDebug.SimulatedConditions}");
#endif
        }

        static void DisablePresentation()
        {
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.enabled = false;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) listener.enabled = false;
            AudioListener.pause = true;
        }

        /// <summary>Periodic one-line status for the dedicated server console.</summary>
        void LogServerStatus()
        {
            m_NextStatusLog = Time.unscaledTime + 15f;
            var scene = SceneManager.GetActiveScene().name;
            var flow = Controller.GameFlowController.Instance;
            string match = flow != null ? $" state={flow.State} remaining={flow.SecondsRemaining:0}s" : string.Empty;
            Debug.Log($"[Server] players={Net.ConnectedClientsIds.Count}/{GameConstants.MaxPlayers} scene={scene}{match} " +
                      $"zombies={Controller.Combat.ZombieController.Active.Count} fps={1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):0}");
        }

        // ------------------------------------------------------------------ start / stop

        public bool StartHost(string playerName, ushort port)
        {
            Prepare(playerName, GameConstants.DefaultAddress, port);
            m_Transport.SetConnectionData(GameConstants.DefaultAddress, port, "0.0.0.0");
            if (!Net.StartHost())
            {
                FailToMenu($"Could not host on port {port}. Is it already in use?");
                return false;
            }
            Role = NetworkRole.Host;
            SetStatus(ConnectionStatus.Connected);
            LoadNetworkScene(GameConstants.Scenes.Lobby);
            return true;
        }

        public bool StartClient(string playerName, string address, ushort port)
        {
            Prepare(playerName, address, port);
            m_Transport.SetConnectionData(address, port);
            if (!Net.StartClient())
            {
                FailToMenu($"Could not start a connection to {address}:{port}.");
                return false;
            }
            Role = NetworkRole.Client;
            SetStatus(ConnectionStatus.Connecting);
            return true;
        }

        public bool StartServer(ushort port)
        {
            Prepare("Server", "0.0.0.0", port);
            m_Transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            if (!Net.StartServer())
            {
                FailToMenu($"Could not start a server on port {port}. Is it already in use?");
                return false;
            }
            Role = NetworkRole.Server;
            SetStatus(ConnectionStatus.Connected);
            LoadNetworkScene(GameConstants.Scenes.Lobby);
            return true;
        }

        public void Reconnect()
        {
            if (!string.IsNullOrEmpty(s_LastJoinCode)) StartClientOnline(s_LastName, s_LastJoinCode);
            else StartClient(s_LastName, s_LastAddress, s_LastPort);
        }

        /// <summary>Where the last session was, for "Reconnecting to ..." messages.</summary>
        public string LastDestination => !string.IsNullOrEmpty(s_LastJoinCode) ? $"room {s_LastJoinCode}" : $"{s_LastAddress}:{s_LastPort}";

        // ------------------------------------------------------------------ online (Unity Relay)

        /// <summary>Hosts through Unity Relay: works over mobile data and home routers; friends join with the code.</summary>
        public async void StartHostOnline(string playerName)
        {
            Prepare(playerName, "relay", 0);
            SetStatus(ConnectionStatus.Connecting);
            try
            {
                JoinCode = await RelayConnector.CreateRoomAsync(m_Transport, GameConstants.MaxPlayers - 1);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Relay] Create failed: {e.Message}");
                FailToMenu(RelayConnector.Explain(e));
                return;
            }
            if (this == null || m_LeavingIntentionally) return; // cancelled while waiting
            if (!Net.StartHost())
            {
                FailToMenu("Could not start hosting the online room.");
                return;
            }
            Role = NetworkRole.Host;
            SetStatus(ConnectionStatus.Connected);
            LoadNetworkScene(GameConstants.Scenes.Lobby);
        }

        /// <summary>Joins an online room by its Relay join code.</summary>
        public async void StartClientOnline(string playerName, string joinCode)
        {
            string code = RelayConnector.NormalizeCode(joinCode);
            Prepare(playerName, "relay", 0);
            s_LastJoinCode = code;
            SetStatus(ConnectionStatus.Connecting);
            try
            {
                await RelayConnector.JoinRoomAsync(m_Transport, code);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Relay] Join failed: {e.Message}");
                FailToMenu(RelayConnector.Explain(e));
                return;
            }
            if (this == null || m_LeavingIntentionally) return;
            JoinCode = code;
            if (!Net.StartClient())
            {
                FailToMenu("Could not connect to the online room.");
                return;
            }
            Role = NetworkRole.Client;
        }

        /// <summary>Leave the session on purpose (Leave button, Cancel while connecting, Stop server).</summary>
        public void LeaveToMainMenu(string message = null, bool canReconnect = false)
        {
            m_LeavingIntentionally = true;
            PendingMenuMessage = message;
            PendingCanReconnect = canReconnect;
            StartCoroutine(ShutdownThenReturn());
        }

        /// <summary>Server only. Loads a scene on the server and all clients.</summary>
        public void LoadNetworkScene(string sceneName)
        {
            if (!Net.IsServer) return;
            var status = Net.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                Debug.LogWarning($"[Server] Failed to load {sceneName}: {status}");
        }

        void Prepare(string playerName, string address, ushort port)
        {
            s_LastName = SanitizeName(playerName);
            s_LastAddress = address;
            s_LastPort = port;
            s_LastJoinCode = null; // set again by StartClientOnline
            JoinCode = null;
            SoloMode = false;
            m_LeavingIntentionally = false;
            m_WasConnected = false;
            MatchInProgress = false;
            Sessions.Clear();

            Net.NetworkConfig.ConnectionData = new ConnectionPayload
            {
                GameVersion = GameConstants.GameVersion,
                PlayerName = s_LastName,
                PlayerToken = LocalPlayerToken,
            }.ToBytes();
        }

        IEnumerator ShutdownThenReturn()
        {
            if (Net.IsListening || Net.ShutdownInProgress)
            {
                Net.Shutdown();
                while (Net.ShutdownInProgress) yield return null;
            }
            ReturnToMenu();
        }

        IEnumerator ReturnNextFrame()
        {
            yield return null;
            ReturnToMenu();
        }

        void ReturnToMenu()
        {
            Time.timeScale = 1f; // never leave a solo pause behind
            SetStatus(ConnectionStatus.Offline);
            Role = NetworkRole.None;
            // The MainMenu scene contains a fresh NetworkManager; destroy this one so there is only ever one.
            Instance = null;
            Destroy(gameObject);
            SceneManager.LoadScene(GameConstants.Scenes.MainMenu);
        }

        void FailToMenu(string message)
        {
            Debug.LogWarning($"[Connection] {message}");
            m_LeavingIntentionally = true;
            PendingMenuMessage = message;
            PendingCanReconnect = false;
            if (Net.IsListening) Net.Shutdown();
            StartCoroutine(ReturnNextFrame());
        }

        void SetStatus(ConnectionStatus status)
        {
            if (Status == status) return;
            Status = status;
            StatusChanged?.Invoke(status);
        }

        // ------------------------------------------------------------------ approval

        void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false; // players are spawned by GameFlowController in the Game scene
            response.Pending = false;

            if (SoloMode && request.ClientNetworkId != NetworkManager.ServerClientId)
            {
                Reject(response, "This is a solo game.");
                return;
            }

            if (!ConnectionPayload.TryParse(request.Payload, out var payload))
            {
                Reject(response, "Invalid connection data.");
                return;
            }

            if (payload.GameVersion != GameConstants.GameVersion)
            {
                Reject(response, $"Version mismatch. Server is v{GameConstants.GameVersion}, you have v{payload.GameVersion}.");
                return;
            }

            var existing = Sessions.GetByToken(payload.PlayerToken);
            if (existing != null && existing.IsConnected)
            {
                Reject(response, "This player is already connected.");
                return;
            }

            bool isReconnect = existing != null;
            if (MatchInProgress && !isReconnect)
            {
                Reject(response, "A match is already in progress. Try again when it ends.");
                return;
            }

            if (!isReconnect && Sessions.ConnectedCount >= GameConstants.MaxPlayers)
            {
                Reject(response, $"Server is full ({GameConstants.MaxPlayers}/{GameConstants.MaxPlayers}).");
                return;
            }

            var session = Sessions.Bind(payload.PlayerToken, request.ClientNetworkId, SanitizeName(payload.PlayerName));
            Debug.Log($"[Server] Approved {session.PlayerName} (client {request.ClientNetworkId}){(isReconnect ? " - reconnect" : "")}");
            response.Approved = true;
        }

        static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            Debug.Log($"[Server] Rejected connection: {reason}");
            response.Approved = false;
            response.Reason = reason;
        }

        static string SanitizeName(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Survivor" : name.Trim();
            if (name.Length > GameConstants.MaxPlayerNameLength) name = name.Substring(0, GameConstants.MaxPlayerNameLength);
            return NameFilter.Clean(name); // names are shown to other players
        }

        // ------------------------------------------------------------------ connection events

        void HandleConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            switch (data.EventType)
            {
                case ConnectionEvent.ClientConnected:
                    if (Net.IsServer)
                    {
                        var session = Sessions.GetByClient(data.ClientId);
                        if (session != null) ServerPlayerJoined?.Invoke(data.ClientId, session);
                    }
                    if (data.ClientId == Net.LocalClientId)
                    {
                        m_WasConnected = true;
                        SetStatus(ConnectionStatus.Connected);
                    }
                    break;

                case ConnectionEvent.ClientDisconnected:
                    if (Net.IsServer && data.ClientId != Net.LocalClientId)
                    {
                        var session = Sessions.MarkDisconnected(data.ClientId, Time.unscaledTime);
                        if (session != null)
                        {
                            Debug.Log($"[Server] {session.PlayerName} disconnected (client {data.ClientId})");
                            ServerPlayerLeft?.Invoke(data.ClientId, session);
                        }
                    }
                    break;
            }
        }

        void HandleClientStopped(bool wasHost)
        {
            if (m_LeavingIntentionally) return;

            // Unexpected stop: rejected, kicked, host shut down, or timed out.
            string reason = Net.DisconnectReason;
            if (string.IsNullOrEmpty(reason))
                reason = m_WasConnected
                    ? "Lost connection to the host."
                    : $"Could not reach {s_LastAddress}:{s_LastPort} (connection timed out).";

            bool canReconnect = m_WasConnected && Role == NetworkRole.Client;
            // Disconnected because the phone was in the background: rejoin as soon as the menu loads.
            PendingAutoReconnect = canReconnect && Time.realtimeSinceStartup - m_ResumedAt < 15f;
            m_LeavingIntentionally = true;
            PendingMenuMessage = reason;
            PendingCanReconnect = canReconnect;
            Debug.Log($"[Connection] Client stopped: {reason}");
            StartCoroutine(ReturnNextFrame()); // don't destroy NetworkManager inside its own callback
        }

        void HandleServerStopped(bool wasHost)
        {
            if (m_LeavingIntentionally) return;
            if (CommandLineArgs.IsDedicatedServer)
            {
                Debug.Log("[Server] Server stopped. Exiting.");
                Application.Quit();
                return;
            }
            m_LeavingIntentionally = true;
            PendingMenuMessage = "The server stopped.";
            StartCoroutine(ReturnNextFrame());
        }

        void HandleTransportFailure()
        {
            Debug.LogError("[Connection] Transport failure.");
            m_LeavingIntentionally = true;
            PendingMenuMessage = "Network transport failure.";
            PendingCanReconnect = Role == NetworkRole.Client && m_WasConnected;
            StartCoroutine(ReturnNextFrame());
        }
    }
}
