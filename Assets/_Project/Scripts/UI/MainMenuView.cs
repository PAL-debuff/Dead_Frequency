using System;
using DeadFrequency.Core;
using DeadFrequency.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        Button m_SoloButton;
        GameObject m_QuitConfirm;
        ConnectionManager m_Connection;
        SettingsPanel m_Settings;

        // menu structure
        RectTransform m_Menu;
        CanvasGroup m_MenuGroup;
        Button m_FirstRow;
        RectTransform m_ActivePanel;
        HowToPlayPanel m_Guide;
        Vector2 m_PanelHome;
        int m_GuideOpenFrame = -1;
        RectTransform m_PendingExtra;
        TextMeshProUGUI m_ChipName;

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

        void Update()
        {
            if (m_Menu == null) return;
            bool modal = m_ConnectingOverlay.activeSelf || m_Popup.activeSelf || m_QuitConfirm.activeSelf || (m_Settings != null && m_Settings.IsOpen) || m_Guide.IsOpen;
            var kb = Keyboard.current;
            // Esc on PC is the Back button on Android: close what's on top, and at the top level ask before quitting.
            if (kb != null && kb.escapeKey.wasPressedThisFrame && SettingsPanel.ClosedFrame != Time.frameCount && m_GuideOpenFrame < Time.frameCount - 1)
            {
                if (m_QuitConfirm.activeSelf) CloseQuitConfirm();
                else if (m_Popup.activeSelf) ClosePopup();
                else if (!modal && m_ActivePanel != null) ClosePanel();
                else if (!modal) AskQuit();
            }
            if (m_Guide.IsOpen) m_GuideOpenFrame = Time.frameCount; // its own Esc closes it this frame; don't also quit
            // Keyboard/gamepad users always have something selected; clicking empty space shouldn't lose it.
            var es = EventSystem.current;
            if (!modal && es != null && es.currentSelectedGameObject == null && m_ActivePanel == null && m_MenuGroup.interactable)
                es.SetSelectedGameObject(m_FirstRow.gameObject);
        }

        void OnDestroy()
        {
            if (m_Connection != null) m_Connection.StatusChanged -= HandleStatusChanged;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Online room through Unity Relay (works anywhere with internet; friends use the join code).</summary>
        static bool Offline => Application.internetReachability == NetworkReachability.NotReachable;
        const string OfflineMessage = "No internet connection.\nConnect to Wi-Fi or mobile data, or PLAY SOLO offline.";

        void Host()
        {
            if (Offline) { ShowPopup(OfflineMessage, false); return; }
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
                if (Offline) { ShowPopup(OfflineMessage, false); return; }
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
                SetStatus("Enter a join code, or a valid IPv4 address such as 192.168.1.20", true);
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
            if (string.IsNullOrWhiteSpace(m_Name.text)) m_Name.text = "Survivor";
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
            m_SoloButton.gameObject.SetActive(!canReconnect); // online failed: offer the offline game instead
            m_Popup.SetActive(true);
            m_Popup.transform.SetAsLastSibling();
            UITween.Scale(m_Popup.transform.GetChild(0), Vector3.one * 0.94f, Vector3.one, 0.25f);
            Select(canReconnect ? m_ReconnectButton : m_SoloButton);
        }

        void ClosePopup()
        {
            m_Popup.SetActive(false);
            Select(m_ActivePanel != null ? m_ActivePanel.GetComponentInChildren<Selectable>() : m_FirstRow);
        }

        void AskQuit()
        {
            m_QuitConfirm.SetActive(true);
            m_QuitConfirm.transform.SetAsLastSibling();
            UITween.Scale(m_QuitConfirm.transform.GetChild(0), Vector3.one * 0.94f, Vector3.one, 0.25f);
            Select(m_QuitConfirm.GetComponentsInChildren<Button>()[1]); // default to staying in the game
        }

        void CloseQuitConfirm()
        {
            m_QuitConfirm.SetActive(false);
            Select(m_FirstRow);
        }

        static void Select(Selectable s)
        {
            if (s != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        // ------------------------------------------------------------------ menu navigation

        void OpenPanel(RectTransform panel)
        {
            if (m_ActivePanel != null) return;
            m_ActivePanel = panel;
            SetStatus(string.Empty, false);
            // Panels keep their own field copies: refresh them from the shared values.
            foreach (var f in panel.GetComponentsInChildren<TMP_InputField>(true))
                if (f != m_Code) f.SetTextWithoutNotify(f.contentType == TMP_InputField.ContentType.IntegerNumber ? m_Port.text : m_Address.text);
            m_MenuGroup.interactable = false;
            UITween.Fade(m_MenuGroup, m_MenuGroup.alpha, 0f, 0.2f);
            UITween.Move(m_Menu, m_Menu.anchoredPosition, m_PanelHome + new Vector2(-60f, 0f), 0.25f);
            panel.gameObject.SetActive(true);
            var group = panel.GetComponent<CanvasGroup>();
            UITween.Fade(group, 0f, 1f, 0.3f, UITween.Ease.OutCubic, 0.08f);
            UITween.Appear(panel, m_PanelHome, new Vector2(80f, 0f), 0.4f, 0.08f);
            var first = panel.GetComponentInChildren<Selectable>();
            if (first != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void ClosePanel()
        {
            if (m_ActivePanel == null) return;
            var panel = m_ActivePanel;
            m_ActivePanel = null;
            SetStatus(string.Empty, false);
            UITween.Fade(panel.GetComponent<CanvasGroup>(), 1f, 0f, 0.18f, UITween.Ease.OutCubic, 0f, () => panel.gameObject.SetActive(false));
            m_MenuGroup.interactable = true;
            UITween.Fade(m_MenuGroup, m_MenuGroup.alpha, 1f, 0.3f, UITween.Ease.OutCubic, 0.1f);
            UITween.Move(m_Menu, m_Menu.anchoredPosition, m_PanelHome, 0.35f, UITween.Ease.OutCubic, 0.1f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(m_FirstRow.gameObject);
        }

        void OpenGuide() => m_Guide.Open();

        // ------------------------------------------------------------------ layout

        static readonly string[] Transmissions =
        {
            "Halden Crossing has fallen. The military will only answer a working radio.",
            "Weapons fire on their own. Keep moving and stay together.",
            "Scavenge parts from the gas station and the stores along Main Street.",
            "Deliver the right parts to the camp stations to send a signal.",
            "Three signals bring the helicopter. Hold the helipad until it lands.",
            "No signal out there? PLAY SOLO works offline. Online rooms only need the 6-letter code.",
        };

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("MainMenuCanvas").transform;
            bool mobile = PlatformInfo.IsMobile;
            // Phones use a 900-unit-tall canvas: a smaller logo and a higher list keep everything on screen.
            float logoScale = mobile ? 0.6f : 1f;
            float top = mobile ? -24f : 0f;

            // The 3D street scene (MenuDiorama) shows through: a soft fade keeps the menu side readable.
            var fade = UIFactory.Gradient(canvas, "LeftFade", new Color(0.03f, 0.035f, 0.045f, 0.96f), true);
            fade.rectTransform.anchorMin = Vector2.zero;
            fade.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
            var bottom = UIFactory.Gradient(canvas, "BottomFade", new Color(0f, 0f, 0f, 0.8f), false);
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.2f);
            bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;
            MenuAtmosphere.Create(canvas);

            // Broadcast tag, top left.
            var tag = UIFactory.Rect("BroadcastTag", canvas);
            UIFactory.Place(tag, new Vector2(0f, 1f), new Vector2(140f, -52f - top * 0.5f), new Vector2(700f, 30f), new Vector2(0f, 1f));
            UIFactory.Horizontal(tag, 12f, null, TextAnchor.MiddleLeft).childForceExpandHeight = false;
            var dot = UIFactory.Panel(tag, "LiveDot", GameColors.Danger, false);
            dot.sprite = UIFactory.CircleSprite;
            UIFactory.Size(dot, 12f, 12f);
            dot.gameObject.AddComponent<UIPulse>().Speed = 4f;
            var tagText = UIFactory.Text(tag, "LIVE  ·  EMERGENCY BROADCAST  ·  104.7 MHz", 17, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            tagText.characterSpacing = 6f;
            UIFactory.Size(tagText, 30f, 640f);

            // Logo.
            var logo = UIFactory.Rect("Logo", canvas);
            UIFactory.Place(logo, new Vector2(0f, 1f), new Vector2(140f, mobile ? -84f : -120f), new Vector2(760f, 300f), new Vector2(0f, 1f));
            logo.localScale = new Vector3(logoScale, logoScale, 1f);
            var waves = HudWidgets.Icon(logo, UIIcons.Get("menu_waves"), GameColors.Accent, 46f);
            UIFactory.Place(waves.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -14f), new Vector2(46f, 46f), new Vector2(0f, 1f));
            waves.gameObject.AddComponent<UIPulse>().Speed = 1.6f;
            var dead = UIFactory.Text(logo, "DEAD", 118, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            dead.characterSpacing = 6f;
            UIFactory.Place(dead.rectTransform, new Vector2(0f, 1f), new Vector2(60f, 8f), new Vector2(700f, 130f), new Vector2(0f, 1f));
            var frequency = UIFactory.Text(logo, "FREQUENCY", 118, GameColors.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            frequency.characterSpacing = 2f;
            UIFactory.Place(frequency.rectTransform, new Vector2(0f, 1f), new Vector2(-4f, -94f), new Vector2(760f, 130f), new Vector2(0f, 1f));
            LogoGlitch.Attach(frequency);
            var wave = SignalWave.Create(logo, 64, 470f, 26f, new Color(1f, 0.48f, 0.1f, 0.8f));
            UIFactory.Place((RectTransform)wave.transform, new Vector2(0f, 1f), new Vector2(0f, -238f), new Vector2(470f, 26f), new Vector2(0f, 0.5f));
            var subtitle = UIFactory.Text(logo, "CO-OP ZOMBIE SURVIVAL  ·  1-4 PLAYERS", 19, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            subtitle.characterSpacing = 6f;
            UIFactory.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -266f), new Vector2(700f, 30f), new Vector2(0f, 1f));

            // Main list.
            m_Menu = UIFactory.Rect("Menu", canvas);
            m_PanelHome = new Vector2(124f, mobile ? -272f : -440f);
            UIFactory.Place(m_Menu, new Vector2(0f, 1f), m_PanelHome, new Vector2(620f, 6 * MenuWidgets.RowHeight + 5 * 2f), new Vector2(0f, 1f));
            UIFactory.Vertical(m_Menu, 2f, null, TextAnchor.UpperLeft);
            m_MenuGroup = m_Menu.gameObject.AddComponent<CanvasGroup>();

            BuildFields();
            var hostPanel = BuildPanel(canvas, "HOST GAME", "Online rooms work anywhere with internet: share the 6-letter code. LAN uses this device's IP on the same Wi-Fi.",
                "HOST ONLINE", Host, panel =>
                {
                    PortRow(panel, false);
                    // Secondary ways to host sit under the main button.
                    var extra = UIFactory.Rect("More", panel);
                    UIFactory.Size(extra, 58f);
                    UIFactory.Horizontal(extra, 12f).childForceExpandWidth = true;
                    m_PendingExtra = extra;
                });
            UIFactory.Button(m_PendingExtra, "LAN HOST", HostLan, null, 20);
            if (!mobile) UIFactory.Button(m_PendingExtra, "DEDICATED SERVER", Server, null, 20); // a phone can't host a dedicated server
            m_PendingExtra.SetAsLastSibling();
            var joinPanel = BuildPanel(canvas, "JOIN GAME", "Type the host's 6-letter room code. On the same Wi-Fi you can leave it empty and use their IP.",
                "JOIN", Join, panel =>
                {
                    var codeBox = UIFactory.Rect("Code", panel);
                    UIFactory.Vertical(codeBox, 6f);
                    UIFactory.Size(codeBox, 86f);
                    UIFactory.Label(codeBox, "JOIN CODE");
                    m_Code = UIFactory.InputField(codeBox, "ABC123", string.Empty, TMP_InputField.ContentType.Alphanumeric, 6);
                    m_Code.onValueChanged.AddListener(v =>
                    {
                        string upper = v.ToUpperInvariant();
                        if (upper != v) m_Code.SetTextWithoutNotify(upper);
                    });
                    PortRow(panel, true);
                });

            m_FirstRow = MenuWidgets.Row(m_Menu, "PLAY SOLO", "Offline on this device, no internet needed", "menu_solo", Solo, true);
            MenuWidgets.Row(m_Menu, "HOST GAME", "Open an online room or host on your network", "menu_host", () => OpenPanel(hostPanel));
            MenuWidgets.Row(m_Menu, "JOIN GAME", "Join a friend with a room code or IP", "menu_join", () => OpenPanel(joinPanel));
            MenuWidgets.Row(m_Menu, "HOW TO PLAY", "The goal of a run and the controls", "menu_guide", OpenGuide);
            MenuWidgets.Row(m_Menu, "SETTINGS", "Audio, display and graphics", "menu_settings", () => m_Settings.Open());
            MenuWidgets.Row(m_Menu, "QUIT", mobile ? "Close the game" : "Back to the desktop", "menu_quit", AskQuit);

            m_Status = UIFactory.Text(canvas, string.Empty, 19, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.Place(m_Status.rectTransform, new Vector2(0f, 1f), new Vector2(144f, mobile ? -800f : -930f), new Vector2(620f, 30f), new Vector2(0f, 1f));

            BuildProfileChip(canvas);
            BuildBottomBar(canvas);
            BuildConnectingOverlay(canvas);
            BuildPopup(canvas);
            BuildQuitConfirm(canvas);
            m_Guide = HowToPlayPanel.Create(canvas);
            m_Settings = SettingsPanel.Create(canvas, () =>
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(m_FirstRow.gameObject);
            });

            // Entrance.
            Enter(tag, new Vector2(0f, 30f), 0.05f);
            Enter(logo, new Vector2(-70f, 0f), 0.1f);
            Enter(m_Menu, new Vector2(-70f, 0f), 0.25f);
            UITween.Scale(dead.transform, new Vector3(1.06f, 1.06f, 1f), Vector3.one, 0.8f, UITween.Ease.OutCubic, 0.1f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(m_FirstRow.gameObject);
        }

        static void Enter(RectTransform target, Vector2 offset, float delay)
        {
            if (!target.TryGetComponent(out CanvasGroup group)) group = target.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            UITween.Fade(group, 0f, 1f, 0.5f, UITween.Ease.OutCubic, delay);
            UITween.Appear(target, target.anchoredPosition, offset, 0.6f, delay);
        }

        /// <summary>The address and port fields live once and move into whichever panel is open.</summary>
        void BuildFields()
        {
            var holder = UIFactory.Rect("Fields", transform);
            m_Address = UIFactory.InputField(holder, GameConstants.DefaultAddress, PlayerPrefs.GetString(PrefAddress, GameConstants.DefaultAddress));
            m_Port = UIFactory.InputField(holder, GameConstants.DefaultPort.ToString(),
                PlayerPrefs.GetString(PrefPort, GameConstants.DefaultPort.ToString()), TMP_InputField.ContentType.IntegerNumber, 5);
            holder.gameObject.SetActive(false); // values only; each panel shows its own copy
        }

        void PortRow(RectTransform panel, bool withAddress)
        {
            var row = UIFactory.Rect("Fields", panel);
            UIFactory.Size(row, 86f);
            UIFactory.Horizontal(row, 14f).childForceExpandWidth = true;
            if (withAddress)
            {
                var ip = UIFactory.Rect("IP", row);
                UIFactory.Vertical(ip, 6f);
                UIFactory.Size(ip, -1f, -1f, 3f);
                UIFactory.Label(ip, "SERVER IP");
                // Each panel gets its own field object but they share text through the master fields.
                var field = UIFactory.InputField(ip, GameConstants.DefaultAddress, m_Address.text);
                field.onValueChanged.AddListener(v => m_Address.text = v);
            }
            var port = UIFactory.Rect("Port", row);
            UIFactory.Vertical(port, 6f);
            UIFactory.Size(port, -1f, -1f, withAddress ? 1f : 4f);
            UIFactory.Label(port, withAddress ? "PORT" : "PORT  ·  ADVANCED");
            var portField = UIFactory.InputField(port, GameConstants.DefaultPort.ToString(), m_Port.text, TMP_InputField.ContentType.IntegerNumber, 5);
            portField.onValueChanged.AddListener(v => m_Port.text = v);
        }

        RectTransform BuildPanel(Transform canvas, string title, string description, string action, Action onAction, Action<RectTransform> fields)
        {
            var panel = UIFactory.Rect("Panel " + title, canvas);
            UIFactory.Place(panel, new Vector2(0f, 1f), m_PanelHome, new Vector2(600f, 430f), new Vector2(0f, 1f));
            UIFactory.Vertical(panel, 14f, new RectOffset(20, 0, 4, 0), TextAnchor.UpperLeft);
            panel.gameObject.AddComponent<CanvasGroup>();

            var back = UIFactory.Rect("Back", panel);
            UIFactory.Size(back, 34f);
            var backButton = back.gameObject.AddComponent<Button>();
            var backHit = back.gameObject.AddComponent<Image>();
            backHit.color = Color.clear;
            backButton.targetGraphic = backHit;
            var backText = UIFactory.Text(back, "<  BACK", 18, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            backText.characterSpacing = 5f;
            UIFactory.Stretch(backText.rectTransform);
            backButton.onClick.AddListener(() => { View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.6f, 0f); ClosePanel(); });
            var backFx = back.gameObject.AddComponent<ButtonFx>();
            backFx.Label = backText;
            backFx.LabelNormal = GameColors.TextDim;
            backFx.LabelHover = GameColors.Accent;

            var heading = UIFactory.Text(panel, title, 52, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            heading.characterSpacing = 3f;
            UIFactory.Size(heading, 58f);
            var desc = UIFactory.Text(panel, description, 20, GameColors.TextDim, TextAlignmentOptions.TopLeft);
            UIFactory.Size(desc, 56f);
            fields(panel);
            UIFactory.Size(UIFactory.Rect("Spacer", panel), 6f);
            var go = UIFactory.Button(panel, action, onAction, GameColors.AccentDark, 26);
            UIFactory.Size(go, 66f);

            panel.gameObject.SetActive(false);
            return panel;
        }

        void BuildProfileChip(Transform canvas)
        {
            var chip = UIFactory.Panel(canvas, "Profile", new Color(0.05f, 0.055f, 0.065f, 0.82f));
            UIFactory.Place(chip.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -40f), new Vector2(380f, 76f), new Vector2(1f, 1f));
            UIFactory.Shadow(chip.rectTransform, 8f, 0.3f);

            var ring = UIFactory.Panel(chip.transform, "Avatar", GameColors.Accent, false);
            ring.sprite = UIFactory.CircleSprite;
            ring.raycastTarget = false;
            UIFactory.Place(ring.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f), new Vector2(0f, 0.5f));
            var inner = UIFactory.Panel(ring.transform, "Inner", GameColors.Panel, false);
            inner.sprite = UIFactory.CircleSprite;
            inner.raycastTarget = false;
            UIFactory.Stretch(inner.rectTransform, 3f);
            var person = HudWidgets.Icon(inner.transform, UIIcons.Get("hud_person"), GameColors.Text, 30f);
            UIFactory.Place(person.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

            var label = UIFactory.Label(chip.transform, "SURVIVOR");
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(80f, -10f), new Vector2(200f, 22f), new Vector2(0f, 1f));

            // The name is an input field styled as plain text: click (or select it) to rename.
            m_Name = UIFactory.InputField(chip.transform, "Enter your name", PlayerPrefs.GetString(PrefName, "Survivor"),
                TMP_InputField.ContentType.Standard, GameConstants.MaxPlayerNameLength);
            var nameRt = (RectTransform)m_Name.transform;
            nameRt.anchorMin = nameRt.anchorMax = new Vector2(0f, 0f);
            nameRt.pivot = new Vector2(0f, 0f);
            nameRt.anchoredPosition = new Vector2(62f, 4f);
            nameRt.sizeDelta = new Vector2(260f, 42f);
            m_Name.image.color = new Color(1f, 1f, 1f, 0f);
            if (m_Name.TryGetComponent(out Outline outline)) outline.enabled = false;
            m_Name.textComponent.fontSize = 26;
            m_Name.textComponent.fontStyle = FontStyles.Bold;
            m_Name.onEndEdit.AddListener(_ => SavePrefs());
            m_Name.onSelect.AddListener(_ => m_Name.image.color = new Color(1f, 1f, 1f, 0.06f));
            m_Name.onDeselect.AddListener(_ => m_Name.image.color = new Color(1f, 1f, 1f, 0f));

            var edit = HudWidgets.Icon(chip.transform, UIIcons.Get("menu_edit"), GameColors.TextDim, 20f);
            UIFactory.Place(edit.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, -6f), new Vector2(20f, 20f), new Vector2(1f, 0.5f));
            Enter(chip.rectTransform, new Vector2(40f, 0f), 0.35f);
        }

        void BuildBottomBar(Transform canvas)
        {
            var rule = UIFactory.Panel(canvas, "BottomRule", new Color(1f, 1f, 1f, 0.07f), false);
            rule.raycastTarget = false;
            rule.rectTransform.anchorMin = new Vector2(0f, 0f);
            rule.rectTransform.anchorMax = new Vector2(1f, 0f);
            rule.rectTransform.pivot = new Vector2(0.5f, 0f);
            rule.rectTransform.offsetMin = new Vector2(140f, 86f);
            rule.rectTransform.offsetMax = new Vector2(-48f, 87f);

            var ticker = RadioTicker.Create(canvas, Transmissions);
            UIFactory.Place((RectTransform)ticker.transform, new Vector2(0f, 0f), new Vector2(140f, 44f), new Vector2(1100f, 32f), new Vector2(0f, 0.5f));

            if (PlatformInfo.IsMobile) { BuildVersion(canvas, 28f); return; } // no keyboard on a phone
            var hints = UIFactory.Rect("KeyHints", canvas);
            UIFactory.Place(hints, new Vector2(1f, 0f), new Vector2(-48f, 44f), new Vector2(620f, 32f), new Vector2(1f, 0.5f));
            var h = UIFactory.Horizontal(hints, 26f, null, TextAnchor.MiddleRight);
            h.childForceExpandWidth = false;
            h.childControlWidth = true;
            MenuWidgets.KeyHint(hints, "↑↓", "SELECT");
            MenuWidgets.KeyHint(hints, "ENTER", "CONFIRM");
            MenuWidgets.KeyHint(hints, "ESC", "BACK");

            BuildVersion(canvas, 98f);
        }

        static void BuildVersion(Transform canvas, float y)
        {
            var version = UIFactory.Text(canvas, $"v{GameConstants.GameVersion}  ·  NETCODE FOR GAMEOBJECTS", 14, new Color(1f, 1f, 1f, 0.3f), TextAlignmentOptions.BottomRight, FontStyles.Bold);
            version.characterSpacing = 3f;
            UIFactory.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-48f, y), new Vector2(600f, 22f), new Vector2(1f, 0f));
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
            m_SoloButton = UIFactory.Button(buttons, "PLAY SOLO", () => { m_Popup.SetActive(false); Solo(); }, GameColors.AccentDark);
            UIFactory.Button(buttons, "OK", ClosePopup);
            m_Popup.SetActive(false);
        }

        void BuildQuitConfirm(Transform canvas)
        {
            var card = UIFactory.Modal(canvas, "QuitConfirm", new Vector2(640f, 280f), out m_QuitConfirm);
            UIFactory.Vertical(card, 18f, new RectOffset(40, 40, 44, 36), TextAnchor.MiddleCenter);
            var title = UIFactory.Text(card, "LEAVE THE GAME?", 40, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(title, 50f);
            var body = UIFactory.Text(card, "The broadcast will keep running without you.", 21, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(body, 34f);
            var buttons = UIFactory.Rect("Buttons", card);
            UIFactory.Size(buttons, 64f);
            UIFactory.Horizontal(buttons, 16f).childForceExpandWidth = true;
            UIFactory.Button(buttons, "QUIT", Quit);
            UIFactory.Button(buttons, "STAY", CloseQuitConfirm, GameColors.AccentDark);
            m_QuitConfirm.SetActive(false);
        }
    }
}
