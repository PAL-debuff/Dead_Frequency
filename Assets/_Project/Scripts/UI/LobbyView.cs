using DeadFrequency.Controller;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Renders the replicated lobby state and turns button presses into requests to the server.
    /// It never changes lobby state itself.
    /// </summary>
    public sealed class LobbyView : MonoBehaviour
    {
        sealed class Row
        {
            public GameObject Root;
            public Image Back;
            public Image Dashed;
            public Image Portrait;
            public Image PortraitIcon;
            public Image Swatch;
            public GameObject StatusChip;
            public Image StatusBack;
            public bool Filled;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Character;
            public TextMeshProUGUI Status;
        }

        readonly Row[] m_Rows = new Row[GameConstants.MaxPlayers];
        TextMeshProUGUI m_Info;
        GameObject m_CodeCard;
        GameObject m_LeaveConfirm;
        TextMeshProUGUI m_CodeText;
        Button m_CopyButton;
        TextMeshProUGUI m_StatusLine;
        TextMeshProUGUI m_CharName;
        TextMeshProUGUI m_CharRole;
        TextMeshProUGUI m_CharWeapon;
        TextMeshProUGUI m_CharPerk;
        GameObject m_CharacterCard;
        Button m_ReadyButton;
        Button m_StartButton;
        Button m_PrevButton;
        Button m_NextButton;
        RawImage m_Preview;
        CharacterTurntable m_Turntable;
        LobbyController m_Lobby;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
            Refresh();
        }

        void OnDestroy()
        {
            if (m_Lobby != null) m_Lobby.Changed -= Refresh;
        }

        void Update()
        {
            // Esc / Android Back: ask before leaving the lobby.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (m_LeaveConfirm != null && kb != null && kb.escapeKey.wasPressedThisFrame && SettingsPanel.ClosedFrame != Time.frameCount)
                m_LeaveConfirm.SetActive(!m_LeaveConfirm.activeSelf);
            // The controller is spawned by the server after the scene loads, so it may appear later.
            if (m_Lobby == null && LobbyController.Instance != null)
            {
                m_Lobby = LobbyController.Instance;
                m_Lobby.Changed += Refresh;
                Refresh();
            }

            if (m_Lobby != null && m_Lobby.AutoStartAt >= 0) Refresh(); // live countdown

            // Dev/test flags: -character N picks a survivor, -autoready marks ready once per lobby visit.
            if (!m_AutoReadySent && CommandLineArgs.Has("-autoready") && TryGetLocal(out var me) && !me.IsReady)
            {
                if (int.TryParse(CommandLineArgs.Get("-character", ""), out int wanted) && (int)me.Character != wanted)
                {
                    if (Time.time >= m_NextCycle)
                    {
                        m_NextCycle = Time.time + 0.4f;
                        m_Lobby.CycleCharacterRpc(1);
                    }
                    return;
                }
                m_AutoReadySent = true;
                m_Lobby.SetReadyRpc(true);
            }
        }

        bool m_AutoReadySent;
        float m_NextCycle;

        // ------------------------------------------------------------------ actions

        void ToggleReady()
        {
            if (m_Lobby == null || !TryGetLocal(out var me)) return;
            m_Lobby.SetReadyRpc(!me.IsReady);
        }

        void Cycle(int direction)
        {
            if (m_Lobby != null) m_Lobby.CycleCharacterRpc(direction);
        }

        void StartMatch()
        {
            if (m_Lobby != null) m_Lobby.RequestStartRpc();
        }

        static void Leave() => ConnectionManager.Instance.LeaveToMainMenu();

        bool TryGetLocal(out LobbyPlayerState state)
        {
            state = default;
            var net = NetworkManager.Singleton;
            return m_Lobby != null && net != null && net.IsClient && m_Lobby.TryGetPlayer(net.LocalClientId, out state);
        }

        // ------------------------------------------------------------------ refresh

        void Refresh()
        {
            if (m_Info == null) return;
            var net = NetworkManager.Singleton;
            var connection = ConnectionManager.Instance;
            bool isDedicatedView = net != null && net.IsServer && !net.IsHost;

            string code = connection != null ? connection.JoinCode : null;
            bool online = !string.IsNullOrEmpty(code);
            m_CodeCard.SetActive(online);
            if (online) m_CodeText.text = code;
            m_Info.text = connection == null ? string.Empty : connection.SoloMode ? "SOLO GAME  ·  Pick a survivor and start when ready" : online
                ? (connection.Role == NetworkRole.Host ? "ONLINE ROOM  ·  Share the join code with your friends" : "ONLINE ROOM  ·  Invite more friends with the same code")
                : connection.Role switch
                {
                    NetworkRole.Host => $"HOSTING ON PORT {connection.LastPort}  ·  Friends join with your IP address",
                    NetworkRole.Server => $"DEDICATED SERVER ON PORT {connection.LastPort}",
                    _ => $"CONNECTED TO {connection.LastAddress}:{connection.LastPort}",
                };

            int count = m_Lobby != null ? m_Lobby.Players.Count : 0;
            for (int i = 0; i < m_Rows.Length; i++)
            {
                var row = m_Rows[i];
                bool filled = i < count;
                if (filled != row.Filled)
                {
                    row.Filled = filled;
                    row.Back.color = filled ? GameColors.PanelLight : new Color(1f, 1f, 1f, 0.015f);
                    row.Dashed.gameObject.SetActive(!filled);
                    row.Portrait.gameObject.SetActive(filled);
                    row.Swatch.gameObject.SetActive(filled);
                    row.StatusChip.SetActive(filled);
                    if (filled) UITween.Appear((RectTransform)row.Root.transform.GetChild(0), Vector2.zero, new Vector2(-60f, 0f), 0.4f);
                }
                if (filled)
                {
                    var p = m_Lobby.Players[i];
                    bool isMe = net != null && p.ClientId == net.LocalClientId && net.IsClient;
                    var color = GameColors.Player(p.ColorIndex);
                    row.Swatch.color = color;
                    row.Portrait.color = color;
                    row.Name.text = isMe ? $"{p.Name} <color=#9A968F>(you)</color>" : p.Name.ToString();
                    var info = CharacterCatalog.Get(p.Character);
                    row.Character.text = $"{info.Name.ToUpperInvariant()}  <color=#5A5752>·</color>  {info.Role}";
                    bool wasReady = row.Status.text == "READY";
                    row.Status.text = p.IsReady ? "READY" : "NOT READY";
                    row.Status.color = p.IsReady ? GameColors.Background : GameColors.TextDim;
                    row.StatusBack.color = p.IsReady ? GameColors.Success : new Color(1f, 1f, 1f, 0.06f);
                    if (p.IsReady && !wasReady) UITween.Punch(row.StatusChip.transform, 1.15f, 0.35f);
                }
                else
                {
                    row.Name.text = "<color=#5A5752>Waiting for survivor...</color>";
                    row.Character.text = "<color=#3F3D3A>Open slot</color>";
                    row.Status.text = string.Empty;
                }
            }

            bool hasLocal = TryGetLocal(out var me);
            m_CharacterCard.SetActive(hasLocal);
            m_ReadyButton.gameObject.SetActive(hasLocal);
            if (hasLocal)
            {
                var info = CharacterCatalog.Get(me.Character);
                m_CharName.text = info.Name.ToUpperInvariant();
                m_CharRole.text = info.Role.ToUpperInvariant();
                if (m_Turntable != null) m_Turntable.Show((int)me.Character);
                m_CharWeapon.text = $"STARTING WEAPON  <color=#EDE8E0>{info.StartingWeapon}</color>";
                m_CharPerk.text = info.Perk;
                m_PrevButton.interactable = m_NextButton.interactable = !me.IsReady;
                UIFactory.SetButtonLabel(m_ReadyButton, me.IsReady ? "CANCEL READY" : "READY");
                m_ReadyButton.image.color = me.IsReady ? GameColors.Button : GameColors.AccentDark;
            }

            bool isHost = net != null && net.IsHost;
            bool allReady = m_Lobby != null && m_Lobby.AllReady;
            m_StartButton.gameObject.SetActive(isHost);
            m_StartButton.interactable = allReady;

            if (m_Lobby == null) m_StatusLine.text = "Syncing lobby...";
            else if (m_Lobby.AutoStartAt >= 0)
                m_StatusLine.text = $"All survivors ready. Deploying in {Mathf.CeilToInt((float)(m_Lobby.AutoStartAt - net.ServerTime.Time))}...";
            else if (allReady) m_StatusLine.text = isHost ? "Everyone is ready. Start the match!" : "Everyone is ready. Waiting for the host...";
            else m_StatusLine.text = isDedicatedView
                ? $"Server running. {count}/{GameConstants.MaxPlayers} players connected."
                : "Pick a survivor and press READY.";
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("LobbyCanvas").transform;
            UIFactory.Stretch(UIFactory.Panel(canvas, "Background", GameColors.Background).rectTransform);

            var title = UIFactory.Text(canvas, "SAFEHOUSE", 84, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            title.characterSpacing = 6f;
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(140f, -70f), new Vector2(900f, 90f), new Vector2(0f, 1f));
            m_Info = UIFactory.Text(canvas, string.Empty, 22, GameColors.TextDim);
            UIFactory.Place(m_Info.rectTransform, new Vector2(0f, 1f), new Vector2(144f, -160f), new Vector2(1200f, 36f), new Vector2(0f, 1f));

            // Online rooms: the join code, big and copyable (paste it into a chat).
            var codeCard = UIFactory.Panel(canvas, "JoinCode", new Color(0.08f, 0.085f, 0.095f, 0.95f));
            m_CodeCard = codeCard.gameObject;
            UIFactory.Place(codeCard.rectTransform, new Vector2(1f, 1f), new Vector2(-144f, -48f), new Vector2(470f, 140f), new Vector2(1f, 1f));
            var label = UIFactory.Label(codeCard.transform, "JOIN CODE");
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(300f, 26f), new Vector2(0f, 1f));
            m_CodeText = UIFactory.Text(codeCard.transform, string.Empty, 60, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            m_CodeText.characterSpacing = 12f;
            UIFactory.Place(m_CodeText.rectTransform, new Vector2(0f, 0f), new Vector2(26f, 14f), new Vector2(300f, 80f), new Vector2(0f, 0f));
            m_CopyButton = UIFactory.Button(codeCard.transform, "COPY", () =>
            {
                GUIUtility.systemCopyBuffer = m_CodeText.text;
                UIFactory.SetButtonLabel(m_CopyButton, "COPIED");
            }, null, 20);
            UIFactory.Place((RectTransform)m_CopyButton.transform, new Vector2(1f, 0.5f), new Vector2(-22f, -8f), new Vector2(120f, 56f), new Vector2(1f, 0.5f));
            m_CodeCard.SetActive(false);

            // Player list.
            var list = UIFactory.Panel(canvas, "PlayerList", GameColors.Panel);
            // Phones use a 1600x900 canvas, so both panels shrink to fit side by side.
            bool phone = PlatformInfo.IsMobile;
            float listWidth = phone ? 780f : 940f, cardWidth = phone ? 560f : 620f;
            UIFactory.Place(list.rectTransform, new Vector2(0f, 0.5f), new Vector2(phone ? 100f : 140f, phone ? -20f : -10f), new Vector2(listWidth, 520f), new Vector2(0f, 0.5f));
            UIFactory.Shadow(list.rectTransform, 10f, 0.3f);
            UIFactory.Vertical(list, 12f, new RectOffset(28, 28, 28, 28));
            var listTitle = UIFactory.Label(list.transform, "SURVIVORS");
            UIFactory.Size(listTitle, 30f);
            for (int i = 0; i < m_Rows.Length; i++) m_Rows[i] = BuildRow(list.transform);

            // Character card: turntable preview with arrows either side, then name, role and kit.
            var card = UIFactory.Panel(canvas, "CharacterCard", GameColors.Panel);
            m_CharacterCard = card.gameObject;
            UIFactory.Place(card.rectTransform, new Vector2(1f, 0.5f), new Vector2(phone ? -100f : -140f, phone ? -20f : -10f), new Vector2(cardWidth, phone ? 540f : 700f), new Vector2(1f, 0.5f));
            UIFactory.Shadow(card.rectTransform, 10f, 0.3f);
            UIFactory.Vertical(card, 8f, new RectOffset(32, 32, 24, 24));
            UIFactory.Size(UIFactory.Label(card.transform, "YOUR SURVIVOR"), 26f);

            var stage = UIFactory.Rect("Stage", card.transform);
            float stageHeight = phone ? 210f : 340f;
            UIFactory.Size(stage, stageHeight);
            var glow = UIFactory.Gradient(stage, "Glow", new Color(1f, 0.48f, 0.1f, 0.07f), false);
            UIFactory.Stretch(glow.rectTransform);
            glow.transform.localScale = new Vector3(1f, -1f, 1f);
            var previewGo = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            previewGo.transform.SetParent(stage, false);
            m_Preview = previewGo.GetComponent<RawImage>();
            m_Preview.raycastTarget = false;
            UIFactory.Place(m_Preview.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(stageHeight * 0.88f, stageHeight));
            m_Turntable = CharacterTurntable.Create(m_Preview, 600, 680);
            if (m_Turntable == null) previewGo.SetActive(false);
            m_PrevButton = UIFactory.Button(stage, "<", () => Cycle(-1), null, 40);
            UIFactory.Place((RectTransform)m_PrevButton.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(80f, 80f), new Vector2(0f, 0.5f));
            m_NextButton = UIFactory.Button(stage, ">", () => Cycle(1), null, 40);
            UIFactory.Place((RectTransform)m_NextButton.transform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(80f, 80f), new Vector2(1f, 0.5f));

            m_CharName = UIFactory.Text(card.transform, string.Empty, phone ? 50 : 60, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            m_CharName.characterSpacing = 4f;
            UIFactory.Size(m_CharName, phone ? 54f : 64f);
            m_CharRole = UIFactory.Text(card.transform, string.Empty, 22, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            m_CharRole.characterSpacing = 8f;
            UIFactory.Size(m_CharRole, 30f);
            HudWidgets.Rule(card.transform);
            m_CharWeapon = UIFactory.Text(card.transform, string.Empty, 20, GameColors.TextDim);
            UIFactory.Size(m_CharWeapon, 32f);
            m_CharPerk = UIFactory.Text(card.transform, string.Empty, 22, GameColors.Text);
            UIFactory.Size(m_CharPerk, phone ? 70f : 90f);

            // Bottom bar.
            m_StatusLine = UIFactory.Text(canvas, string.Empty, 26, GameColors.Text);
            UIFactory.Place(m_StatusLine.rectTransform, new Vector2(0f, 0f), new Vector2(144f, 150f), new Vector2(1000f, 40f), new Vector2(0f, 0f));

            var bar = UIFactory.Rect("Buttons", canvas);
            UIFactory.Place(bar, new Vector2(1f, 0f), new Vector2(-140f, 70f), new Vector2(980f, 70f), new Vector2(1f, 0f));
            UIFactory.Horizontal(bar, 16f, null, TextAnchor.MiddleRight).childForceExpandWidth = true;
            UIFactory.Button(bar, "LEAVE", Leave);
            m_ReadyButton = UIFactory.Button(bar, "READY", ToggleReady, GameColors.AccentDark);
            m_StartButton = UIFactory.Button(bar, "START MATCH", StartMatch, GameColors.Accent);

            var leaveCard = UIFactory.Modal(canvas, "LeaveConfirm", new Vector2(640f, 260f), out m_LeaveConfirm);
            UIFactory.Vertical(leaveCard, 18f, new RectOffset(40, 40, 44, 36), TextAnchor.MiddleCenter);
            var leaveTitle = UIFactory.Text(leaveCard, "LEAVE THE LOBBY?", 40, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(leaveTitle, 50f);
            var leaveButtons = UIFactory.Rect("Buttons", leaveCard);
            UIFactory.Size(leaveButtons, 64f);
            UIFactory.Horizontal(leaveButtons, 16f).childForceExpandWidth = true;
            UIFactory.Button(leaveButtons, "LEAVE", Leave);
            UIFactory.Button(leaveButtons, "STAY", () => m_LeaveConfirm.SetActive(false), GameColors.AccentDark);
            m_LeaveConfirm.SetActive(false);
        }

        static Row BuildRow(Transform parent)
        {
            // Slot (layout-driven) > Content (animated) so the entry slide doesn't fight the layout group.
            var slot = UIFactory.Rect("Slot", parent);
            UIFactory.Size(slot, 92f);
            var row = new Row { Root = slot.gameObject, Filled = false };

            var content = UIFactory.Rect("Content", slot);
            UIFactory.Stretch(content);
            row.Back = UIFactory.Panel(content, "Back", GameColors.PanelLight);
            UIFactory.Stretch(row.Back.rectTransform);
            row.Dashed = UIFactory.Panel(content, "Dashed", new Color(1f, 1f, 1f, 0.14f), false);
            row.Dashed.sprite = HudWidgets.DashedSprite;
            row.Dashed.type = Image.Type.Tiled;
            row.Dashed.raycastTarget = false;
            UIFactory.Stretch(row.Dashed.rectTransform);

            row.Swatch = UIFactory.Panel(content, "Swatch", GameColors.PanelLight, false);
            UIFactory.Place(row.Swatch.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 92f), new Vector2(0f, 0.5f));

            row.Portrait = UIFactory.Panel(content, "Portrait", Color.white, false);
            row.Portrait.sprite = UIFactory.CircleSprite;
            row.Portrait.raycastTarget = false;
            UIFactory.Place(row.Portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(58f, 58f), new Vector2(0f, 0.5f));
            var inner = UIFactory.Panel(row.Portrait.transform, "Inner", GameColors.Panel, false);
            inner.sprite = UIFactory.CircleSprite;
            UIFactory.Stretch(inner.rectTransform, 3f);
            row.PortraitIcon = HudWidgets.Icon(inner.transform, UIIcons.Get("hud_person"), GameColors.Text, 34f);
            UIFactory.Place(row.PortraitIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));

            row.Name = UIFactory.Text(content, string.Empty, 30, GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            UIFactory.Place(row.Name.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, 2f), new Vector2(560f, 40f), new Vector2(0f, 0f));
            row.Character = UIFactory.Text(content, string.Empty, 19, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            row.Character.characterSpacing = 2f;
            UIFactory.Place(row.Character.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, -2f), new Vector2(560f, 28f), new Vector2(0f, 1f));

            row.StatusBack = UIFactory.Panel(content, "StatusChip", new Color(1f, 1f, 1f, 0.06f));
            row.StatusBack.raycastTarget = false;
            row.StatusChip = row.StatusBack.gameObject;
            UIFactory.Place(row.StatusBack.rectTransform, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(150f, 40f), new Vector2(1f, 0.5f));
            row.Status = UIFactory.Text(row.StatusBack.transform, string.Empty, 18, GameColors.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
            row.Status.characterSpacing = 4f;
            UIFactory.Stretch(row.Status.rectTransform);

            // Start in the empty state; Refresh fills (and animates in) occupied slots.
            row.Back.color = new Color(1f, 1f, 1f, 0.015f);
            row.Portrait.gameObject.SetActive(false);
            row.Swatch.gameObject.SetActive(false);
            row.StatusChip.SetActive(false);
            return row;
        }
    }
}
