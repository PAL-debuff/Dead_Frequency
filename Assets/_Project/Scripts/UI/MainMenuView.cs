using DeadFrequency.Core;
using DeadFrequency.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Start menu with Host / Join (client) / Server buttons, name, IP and port fields, a connecting
    /// overlay with Cancel, and a popup for disconnect reasons with an optional Reconnect button.
    /// </summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        const string PrefName = "df.name";
        const string PrefAddress = "df.address";
        const string PrefPort = "df.port";

        TMP_InputField m_Name;
        TMP_InputField m_Address;
        TMP_InputField m_Port;
        TextMeshProUGUI m_Status;
        GameObject m_ConnectingOverlay;
        TextMeshProUGUI m_ConnectingText;
        GameObject m_Popup;
        TextMeshProUGUI m_PopupText;
        Button m_ReconnectButton;
        ConnectionManager m_Connection;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return; // headless server: no menu

            m_Connection = ConnectionManager.Instance;
            Build();
            m_Connection.StatusChanged += HandleStatusChanged;

            if (!string.IsNullOrEmpty(ConnectionManager.PendingMenuMessage))
            {
                ShowPopup(ConnectionManager.PendingMenuMessage, ConnectionManager.PendingCanReconnect);
                ConnectionManager.PendingMenuMessage = null;
                ConnectionManager.PendingCanReconnect = false;
            }

            AutoConnectFromCommandLine();
        }

        static bool s_AutoConnectDone;

        /// <summary>Dev/test launch flags: -name X, -host, -join 127.0.0.1 (only on first visit to the menu).</summary>
        void AutoConnectFromCommandLine()
        {
            if (s_AutoConnectDone) return;
            s_AutoConnectDone = true;

            string name = CommandLineArgs.Get("-name", null);
            if (!string.IsNullOrEmpty(name)) m_Name.text = name;

            string joinAddress = CommandLineArgs.Get("-join", null);
            if (CommandLineArgs.Has("-host")) Host();
            else if (!string.IsNullOrEmpty(joinAddress))
            {
                m_Address.text = joinAddress;
                Join();
            }
        }

        void OnDestroy()
        {
            if (m_Connection != null) m_Connection.StatusChanged -= HandleStatusChanged;
        }

        // ------------------------------------------------------------------ actions

        void Host()
        {
            if (!TryReadPort(out ushort port)) return;
            SavePrefs();
            m_Connection.StartHost(m_Name.text, port);
        }

        void Join()
        {
            if (!TryReadPort(out ushort port)) return;
            string address = m_Address.text.Trim();
            if (address == "localhost") address = GameConstants.DefaultAddress;
            if (!System.Net.IPAddress.TryParse(address, out _))
            {
                SetStatus("Enter a valid IPv4 address, e.g. 192.168.1.20", true);
                return;
            }
            SavePrefs();
            ShowConnecting($"CONNECTING TO {address}:{port}...");
            m_Connection.StartClient(m_Name.text, address, port);
        }

        void Server()
        {
            if (!TryReadPort(out ushort port)) return;
            SavePrefs();
            m_Connection.StartServer(port);
        }

        void Reconnect()
        {
            m_Popup.SetActive(false);
            ShowConnecting($"RECONNECTING TO {m_Connection.LastAddress}:{m_Connection.LastPort}...");
            m_Connection.Reconnect();
        }

        void CancelConnecting() => m_Connection.LeaveToMainMenu();

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void HandleStatusChanged(ConnectionStatus status)
        {
            if (status == ConnectionStatus.Connected && m_ConnectingOverlay.activeSelf)
                m_ConnectingText.text = "CONNECTED. LOADING SAFEHOUSE...";
        }

        bool TryReadPort(out ushort port)
        {
            if (ushort.TryParse(m_Port.text, out port) && port > 0) return true;
            SetStatus("Port must be a number between 1 and 65535.", true);
            return false;
        }

        void SavePrefs()
        {
            PlayerPrefs.SetString(PrefName, m_Name.text);
            PlayerPrefs.SetString(PrefAddress, m_Address.text);
            PlayerPrefs.SetString(PrefPort, m_Port.text);
            PlayerPrefs.Save();
        }

        void SetStatus(string message, bool error)
        {
            m_Status.text = message;
            m_Status.color = error ? GameColors.Danger : GameColors.TextDim;
        }

        void ShowConnecting(string message)
        {
            m_ConnectingText.text = message;
            m_ConnectingOverlay.SetActive(true);
        }

        void ShowPopup(string message, bool canReconnect)
        {
            m_PopupText.text = message;
            m_ReconnectButton.gameObject.SetActive(canReconnect);
            m_Popup.SetActive(true);
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("MainMenuCanvas").transform;

            var background = UIFactory.Panel(canvas, "Background", GameColors.Background);
            UIFactory.Stretch(background.rectTransform);

            // Diagonal hazard stripe for a bit of character.
            var stripe = UIFactory.Panel(canvas, "Stripe", new Color(GameColors.Accent.r, GameColors.Accent.g, GameColors.Accent.b, 0.08f));
            UIFactory.Place(stripe.rectTransform, new Vector2(0.72f, 0.5f), Vector2.zero, new Vector2(260f, 2200f));
            stripe.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -28f);

            // Left column: title + form.
            var column = UIFactory.Rect("Column", canvas);
            UIFactory.Place(column, new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(640f, 900f), new Vector2(0f, 0.5f));
            UIFactory.Vertical(column, 14f, null, TextAnchor.MiddleLeft);

            var title = UIFactory.Text(column, GameConstants.GameTitle, 92, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Size(title, 110f);
            var subtitle = UIFactory.Text(column, "CO-OP ZOMBIE SURVIVAL  ·  HALDEN CROSSING", 24, GameColors.TextDim);
            UIFactory.Size(subtitle, 40f);
            UIFactory.Size(UIFactory.Rect("Spacer", column), 24f);

            UIFactory.Label(column, "SURVIVOR NAME");
            m_Name = UIFactory.InputField(column, "Enter your name", PlayerPrefs.GetString(PrefName, "Survivor"),
                TMP_InputField.ContentType.Standard, GameConstants.MaxPlayerNameLength);

            var row = UIFactory.Rect("AddressRow", column);
            UIFactory.Size(row, 86f);
            UIFactory.Horizontal(row, 14f).childForceExpandWidth = true;
            var ipColumn = UIFactory.Rect("IP", row);
            UIFactory.Vertical(ipColumn, 6f);
            UIFactory.Size(ipColumn, -1f, -1f, 3f);
            UIFactory.Label(ipColumn, "SERVER IP");
            m_Address = UIFactory.InputField(ipColumn, GameConstants.DefaultAddress, PlayerPrefs.GetString(PrefAddress, GameConstants.DefaultAddress));
            var portColumn = UIFactory.Rect("Port", row);
            UIFactory.Vertical(portColumn, 6f);
            UIFactory.Size(portColumn, -1f, -1f, 1f);
            UIFactory.Label(portColumn, "PORT");
            m_Port = UIFactory.InputField(portColumn, GameConstants.DefaultPort.ToString(),
                PlayerPrefs.GetString(PrefPort, GameConstants.DefaultPort.ToString()), TMP_InputField.ContentType.IntegerNumber, 5);

            UIFactory.Size(UIFactory.Rect("Spacer", column), 12f);
            UIFactory.Button(column, "HOST GAME", Host, GameColors.AccentDark);
            UIFactory.Button(column, "JOIN GAME", Join);
            UIFactory.Button(column, "DEDICATED SERVER", Server);
            var audioRow = UIFactory.Rect("AudioRow", column);
            UIFactory.Size(audioRow, 64f);
            UIFactory.Horizontal(audioRow, 14f).childForceExpandWidth = true;
            GameHudView.AddVolumeButtons(audioRow);
            UIFactory.Button(column, "QUIT", Quit);

            m_Status = UIFactory.Text(column, "Host to play on this PC, or Join a host's IP address.", 20, GameColors.TextDim);
            UIFactory.Size(m_Status, 56f);

            var version = UIFactory.Text(canvas, $"v{GameConstants.GameVersion}  ·  Netcode for GameObjects", 18, GameColors.TextDim, TextAlignmentOptions.BottomRight);
            UIFactory.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-32f, 24f), new Vector2(600f, 30f));

            BuildBriefing(canvas);
            BuildConnectingOverlay(canvas);
            BuildPopup(canvas);
        }

        static void BuildBriefing(Transform canvas)
        {
            var card = UIFactory.Panel(canvas, "Briefing", GameColors.Panel);
            UIFactory.Place(card.rectTransform, new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(620f, 520f), new Vector2(1f, 0.5f));
            UIFactory.Vertical(card, 14f, new RectOffset(36, 36, 32, 32));

            var heading = UIFactory.Text(card.transform, "// INCOMING TRANSMISSION", 22, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Size(heading, 32f);
            var body = UIFactory.Text(card.transform,
                "Port Halden has fallen. The military will only answer a working radio signal.\n\n" +
                "<color=#EDE8E0>•</color> Your weapons fire automatically. Keep moving.\n" +
                "<color=#EDE8E0>•</color> Scavenge parts from the gas station, pharmacy and stores.\n" +
                "<color=#EDE8E0>•</color> Deliver the right combinations to the stations in camp.\n" +
                "<color=#EDE8E0>•</color> Send 3 signals, then survive until the helicopter lands.",
                22, GameColors.TextDim);
            UIFactory.Size(body, 300f);
            var controls = UIFactory.Text(card.transform, "WASD move · MOUSE aim · SPACE dash · E interact · F craft · Q drop", 18, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Italic);
            UIFactory.Size(controls, 50f);
        }

        void BuildConnectingOverlay(Transform canvas)
        {
            var card = UIFactory.Modal(canvas, "ConnectingOverlay", new Vector2(720f, 260f), out m_ConnectingOverlay);
            UIFactory.Vertical(card, 24f, new RectOffset(40, 40, 50, 40), TextAnchor.MiddleCenter);
            m_ConnectingText = UIFactory.Text(card, "CONNECTING...", 30, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(m_ConnectingText, 80f);
            UIFactory.Button(card, "CANCEL", CancelConnecting);
            m_ConnectingOverlay.SetActive(false);
        }

        void BuildPopup(Transform canvas)
        {
            var card = UIFactory.Modal(canvas, "MessagePopup", new Vector2(760f, 340f), out m_Popup);
            UIFactory.Vertical(card, 18f, new RectOffset(40, 40, 40, 36), TextAnchor.MiddleCenter);
            var title = UIFactory.Text(card, "CONNECTION", 34, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(title, 44f);
            m_PopupText = UIFactory.Text(card, string.Empty, 24, GameColors.Text, TextAlignmentOptions.Center);
            UIFactory.Size(m_PopupText, 96f);
            var buttons = UIFactory.Rect("Buttons", card);
            UIFactory.Size(buttons, 64f);
            UIFactory.Horizontal(buttons, 16f).childForceExpandWidth = true;
            m_ReconnectButton = UIFactory.Button(buttons, "RECONNECT", Reconnect, GameColors.AccentDark);
            UIFactory.Button(buttons, "OK", () => m_Popup.SetActive(false));
            m_Popup.SetActive(false);
        }
    }
}
