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
        TMP_InputField m_Code;
        TMP_InputField m_Port;
        TextMeshProUGUI m_Status;
        GameObject m_ConnectingOverlay;
        TextMeshProUGUI m_ConnectingText;
        GameObject m_Popup;
        TextMeshProUGUI m_PopupText;
        Button m_ReconnectButton;
        ConnectionManager m_Connection;
        SettingsPanel m_Settings;
        HowToPlayPanel m_Guide;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return; // headless server: no menu

            m_Connection = ConnectionManager.Instance;
            Build();
            m_Connection.StatusChanged += HandleStatusChanged;

            if (!string.IsNullOrEmpty(ConnectionManager.PendingMenuMessage))
            {
                bool autoRejoin = ConnectionManager.PendingAutoReconnect && ConnectionManager.PendingCanReconnect;
                if (!autoRejoin) ShowPopup(ConnectionManager.PendingMenuMessage, ConnectionManager.PendingCanReconnect);
                ConnectionManager.PendingMenuMessage = null;
                ConnectionManager.PendingCanReconnect = false;
                ConnectionManager.PendingAutoReconnect = false;
                if (autoRejoin) Reconnect(); // back from the background: rejoin straight away
            }

            AutoConnectFromCommandLine();

            // First launch on this device (and not an automated test run): show the guide.
            bool scripted = CommandLineArgs.Has("-menushot") || CommandLineArgs.Has("-solo") || Network.NetDebug.BotInput || CommandLineArgs.Has("-host") || CommandLineArgs.Has("-hostonline")
                            || !string.IsNullOrEmpty(CommandLineArgs.Get("-join", null)) || !string.IsNullOrEmpty(CommandLineArgs.Get("-joincode", null));
            if (!scripted && HowToPlayPanel.FirstLaunch) m_Guide.Open();
        }

        static bool s_AutoConnectDone;

        /// <summary>Dev/test launch flags: -name X, -host, -join 127.0.0.1 (only on first visit to the menu).</summary>
        void AutoConnectFromCommandLine()
        {
            if (s_AutoConnectDone) return;
            s_AutoConnectDone = true;

            string name = CommandLineArgs.Get("-name", null);
            if (!string.IsNullOrEmpty(name)) m_Name.text = name;
            string portArg = CommandLineArgs.Get("-port", null); // scripted launches pick the port
            if (!string.IsNullOrEmpty(portArg)) m_Port.text = portArg;

            string joinAddress = CommandLineArgs.Get("-join", null);
            string joinCode = CommandLineArgs.Get("-joincode", null);
            if (CommandLineArgs.Has("-solo")) Solo();
            else if (CommandLineArgs.Has("-hostonline")) Host();
            else if (!string.IsNullOrEmpty(joinCode))
            {
                m_Code.text = joinCode;
                Join();
            }
            else if (CommandLineArgs.Has("-host")) HostLan();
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

        /// <summary>Online room through Unity Relay (works anywhere with internet; friends use the join code).</summary>
        void Host()
        {
            SavePrefs();
            ShowConnecting("CREATING ONLINE ROOM...");
            m_Connection.StartHostOnline(m_Name.text);
        }

        /// <summary>Classic host on this machine's IP and port (same network, or a forwarded port).</summary>
        void HostLan()
        {
            if (!TryReadPort(out ushort port)) return;
            SavePrefs();
            m_Connection.StartHost(m_Name.text, port);
        }

        void Join()
        {
            string code = Network.RelayConnector.NormalizeCode(m_Code.text);
            if (code.Length > 0)
            {
                if (code.Length != 6)
                {
                    SetStatus("Join codes are 6 letters and numbers, e.g. K7Q2ZP.", true);
                    return;
                }
                SavePrefs();
                ShowConnecting($"JOINING ROOM {code}...");
                m_Connection.StartClientOnline(m_Name.text, code);
                return;
            }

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

        /// <summary>Offline single player on this device (no internet needed).</summary>
        void Solo()
        {
            SavePrefs();
            m_Connection.StartSolo(m_Name.text);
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
            ShowConnecting($"RECONNECTING TO {m_Connection.LastDestination.ToUpperInvariant()}...");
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

            // The 3D street scene (MenuDiorama) shows through; fades keep the menu side readable.
            var fade = UIFactory.Gradient(canvas, "LeftFade", new Color(0.04f, 0.045f, 0.055f, 0.97f), true);
            fade.rectTransform.anchorMin = Vector2.zero;
            fade.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
            var solid = UIFactory.Panel(canvas, "LeftSolid", new Color(0.04f, 0.045f, 0.055f, 0.6f), false);
            solid.rectTransform.anchorMin = Vector2.zero;
            solid.rectTransform.anchorMax = new Vector2(0.22f, 1f);
            solid.rectTransform.offsetMin = solid.rectTransform.offsetMax = Vector2.zero;
            solid.raycastTarget = false;
            var bottom = UIFactory.Gradient(canvas, "BottomFade", new Color(0f, 0f, 0f, 0.75f), false);
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.25f);
            bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;

            // Broadcast tag, top left.
            var tag = UIFactory.Rect("BroadcastTag", canvas);
            UIFactory.Place(tag, new Vector2(0f, 1f), new Vector2(140f, -48f), new Vector2(700f, 30f), new Vector2(0f, 1f));
            UIFactory.Horizontal(tag, 12f, null, TextAnchor.MiddleLeft);
            var dot = UIFactory.Panel(tag, "LiveDot", GameColors.Danger, false);
            dot.sprite = UIFactory.CircleSprite;
            UIFactory.Size(dot, 14f, 14f);
            dot.gameObject.AddComponent<UIPulse>().Speed = 4f;
            var tagText = UIFactory.Text(tag, "LIVE  ·  EMERGENCY BROADCAST  ·  104.7 MHz", 18, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            tagText.characterSpacing = 6f;
            UIFactory.Size(tagText, 30f, 640f);

            // Left column: title, form, actions.
            var column = UIFactory.Rect("Column", canvas);
            UIFactory.Place(column, new Vector2(0f, 0.5f), new Vector2(140f, -40f), new Vector2(560f, 900f), new Vector2(0f, 0.5f));
            UIFactory.Vertical(column, 12f, null, TextAnchor.MiddleLeft);

            var title = UIFactory.Text(column, "DEAD\n<color=#FF7A1A>FREQUENCY</color>", 100, GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.lineSpacing = -22f;
            title.characterSpacing = 2f;
            UIFactory.Size(title, 206f);
            var ruleRow = UIFactory.Rect("RuleRow", column);
            UIFactory.Size(ruleRow, 4f);
            var rule = UIFactory.Panel(ruleRow, "Rule", GameColors.Accent, false);
            UIFactory.Place(rule.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(120f, 4f), new Vector2(0f, 0.5f));
            var subtitle = UIFactory.Text(column, "CO-OP ZOMBIE SURVIVAL  ·  1-4 PLAYERS", 21, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            subtitle.characterSpacing = 6f;
            UIFactory.Size(subtitle, 36f);
            UIFactory.Size(UIFactory.Rect("Spacer", column), 10f);

            UIFactory.Label(column, "SURVIVOR NAME");
            m_Name = UIFactory.InputField(column, "Enter your name", PlayerPrefs.GetString(PrefName, "Survivor"),
                TMP_InputField.ContentType.Standard, GameConstants.MaxPlayerNameLength);

            var row = UIFactory.Rect("AddressRow", column);
            UIFactory.Size(row, 86f);
            UIFactory.Horizontal(row, 14f).childForceExpandWidth = true;
            var codeColumn = UIFactory.Rect("Code", row);
            UIFactory.Vertical(codeColumn, 6f);
            UIFactory.Size(codeColumn, -1f, -1f, 2f);
            UIFactory.Label(codeColumn, "JOIN CODE");
            m_Code = UIFactory.InputField(codeColumn, "ABC123", string.Empty, TMP_InputField.ContentType.Alphanumeric, 6);
            m_Code.onValueChanged.AddListener(v =>
            {
                string upper = v.ToUpperInvariant();
                if (upper != v) m_Code.SetTextWithoutNotify(upper);
            });
            var ipColumn = UIFactory.Rect("IP", row);
            UIFactory.Vertical(ipColumn, 6f);
            UIFactory.Size(ipColumn, -1f, -1f, 2.4f);
            UIFactory.Label(ipColumn, "SERVER IP");
            m_Address = UIFactory.InputField(ipColumn, GameConstants.DefaultAddress, PlayerPrefs.GetString(PrefAddress, GameConstants.DefaultAddress));
            var portColumn = UIFactory.Rect("Port", row);
            UIFactory.Vertical(portColumn, 6f);
            UIFactory.Size(portColumn, -1f, -1f, 1f);
            UIFactory.Label(portColumn, "PORT");
            m_Port = UIFactory.InputField(portColumn, GameConstants.DefaultPort.ToString(),
                PlayerPrefs.GetString(PrefPort, GameConstants.DefaultPort.ToString()), TMP_InputField.ContentType.IntegerNumber, 5);

            UIFactory.Size(UIFactory.Rect("Spacer", column), 10f);
            UIFactory.Button(column, "HOST ONLINE", Host, GameColors.AccentDark);
            var playRow = UIFactory.Rect("PlayRow", column);
            UIFactory.Size(playRow, 62f);
            UIFactory.Horizontal(playRow, 12f).childForceExpandWidth = true;
            UIFactory.Button(playRow, "JOIN GAME", Join);
            UIFactory.Button(playRow, "SOLO", Solo);
            var small = UIFactory.Rect("SmallRow", column);
            UIFactory.Size(small, 54f);
            UIFactory.Horizontal(small, 12f).childForceExpandWidth = true;
            UIFactory.Button(small, "LAN HOST", HostLan, null, 19);
            if (!PlatformInfo.IsMobile) UIFactory.Button(small, "SERVER", Server, null, 19); // a phone can't host a dedicated server
            UIFactory.Button(small, "QUIT", Quit, null, 19);

            // Help and settings: always reachable in the top-right corner.
            var guideButton = UIFactory.Button(canvas, "HOW TO PLAY", () => m_Guide.Open(), new Color(0.09f, 0.1f, 0.11f, 0.85f), 19);
            UIFactory.Place((RectTransform)guideButton.transform, new Vector2(1f, 1f), new Vector2(-270f, -40f), new Vector2(220f, 54f), new Vector2(1f, 1f));
            var settingsButton = UIFactory.Button(canvas, "SETTINGS", () => m_Settings.Open(), new Color(0.09f, 0.1f, 0.11f, 0.85f), 19);
            UIFactory.Place((RectTransform)settingsButton.transform, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(210f, 54f), new Vector2(1f, 1f));

            m_Status = UIFactory.Text(column, "Host online and share the code, type a friend's code to join, or play SOLO offline.", 19, GameColors.TextDim);
            UIFactory.Size(m_Status, 52f);

            var version = UIFactory.Text(canvas, $"v{GameConstants.GameVersion}  ·  Unity Netcode for GameObjects", 17, GameColors.TextDim, TextAlignmentOptions.BottomRight);
            UIFactory.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(600f, 30f));

            var briefing = BuildBriefing(canvas);
            BuildConnectingOverlay(canvas);
            BuildPopup(canvas);
            m_Settings = SettingsPanel.Create(canvas);
            m_Guide = HowToPlayPanel.Create(canvas);

            // Entrance: the menu column slides in from the left, the briefing from the right.
            Enter(column, new Vector2(-90f, 0f), 0.05f);
            Enter(tag, new Vector2(0f, 30f), 0.2f);
            if (briefing != null) Enter(briefing, new Vector2(90f, 0f), 0.3f);
            UITween.Scale(title.transform, new Vector3(1.08f, 1.08f, 1f), Vector3.one, 0.8f, UITween.Ease.OutCubic, 0.05f);
        }

        static void Enter(RectTransform target, Vector2 offset, float delay)
        {
            if (!target.TryGetComponent(out CanvasGroup group)) group = target.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            UITween.Fade(group, 0f, 1f, 0.5f, UITween.Ease.OutCubic, delay);
            UITween.Appear(target, target.anchoredPosition, offset, 0.6f, delay);
        }

        static RectTransform BuildBriefing(Transform canvas)
        {
            var card = UIFactory.Panel(canvas, "Briefing", new Color(0.05f, 0.055f, 0.065f, 0.82f));
            UIFactory.Place(card.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 80f), new Vector2(560f, 330f), new Vector2(1f, 0f));
            UIFactory.Shadow(card.rectTransform, 14f, 0.35f);
            UIFactory.Vertical(card, 10f, new RectOffset(32, 32, 26, 24));

            var heading = UIFactory.Text(card.transform, "// INCOMING TRANSMISSION", 19, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            heading.characterSpacing = 4f;
            UIFactory.Size(heading, 28f);
            var body = UIFactory.Text(card.transform,
                "Halden Crossing has fallen. The military will only answer a working radio.\n\n" +
                "<color=#FF7A1A>01</color>  Weapons fire on their own. Keep moving.\n" +
                "<color=#FF7A1A>02</color>  Scavenge parts from the gas station and stores.\n" +
                "<color=#FF7A1A>03</color>  Deliver the right parts to the camp stations.\n" +
                "<color=#FF7A1A>04</color>  Send 3 signals, then hold the helipad.",
                19, GameColors.Text);
            UIFactory.Size(body, 200f);
            var controls = UIFactory.Text(card.transform, PlatformInfo.IsMobile
                ? "Left thumb: move  ·  DASH  ·  GRAB pick up / deliver  ·  HOLD craft / revive  ·  DROP"
                : "WASD move  ·  SPACE dash  ·  E interact  ·  F craft  ·  Q drop", 16, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Italic);
            UIFactory.Size(controls, 30f);
            return card.rectTransform;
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
