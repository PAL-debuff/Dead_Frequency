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
            public Image Swatch;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Character;
            public TextMeshProUGUI Status;
        }

        readonly Row[] m_Rows = new Row[GameConstants.MaxPlayers];
        TextMeshProUGUI m_Info;
        GameObject m_CodeCard;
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
                if (i < count)
                {
                    var p = m_Lobby.Players[i];
                    bool isMe = net != null && p.ClientId == net.LocalClientId && net.IsClient;
                    row.Swatch.color = GameColors.Player(p.ColorIndex);
                    row.Name.text = isMe ? $"{p.Name} <color=#9A968F>(you)</color>" : p.Name.ToString();
                    var info = CharacterCatalog.Get(p.Character);
                    row.Character.text = $"{info.Name} · {info.Role}";
                    row.Status.text = p.IsReady ? "READY" : "NOT READY";
                    row.Status.color = p.IsReady ? GameColors.Success : GameColors.TextDim;
                }
                else
                {
                    row.Swatch.color = GameColors.PanelLight;
                    row.Name.text = "<color=#5A5752>Waiting for survivor...</color>";
                    row.Character.text = string.Empty;
                    row.Status.text = string.Empty;
                }
            }

            bool hasLocal = TryGetLocal(out var me);
            m_CharacterCard.SetActive(hasLocal);
            m_ReadyButton.gameObject.SetActive(hasLocal);
            if (hasLocal)
            {
                var info = CharacterCatalog.Get(me.Character);
                m_CharName.text = info.Name;
                m_CharRole.text = info.Role.ToUpperInvariant();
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

            var title = UIFactory.Text(canvas, "SAFEHOUSE", 72, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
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
            // Phones use a 1600-wide canvas (16:9), so both panels shrink to fit side by side.
            bool phone = PlatformInfo.IsMobile;
            float listWidth = phone ? 780f : 900f, cardWidth = phone ? 560f : 620f;
            UIFactory.Place(list.rectTransform, new Vector2(0f, 0.5f), new Vector2(phone ? 100f : 140f, 0f), new Vector2(listWidth, 520f), new Vector2(0f, 0.5f));
            UIFactory.Vertical(list, 12f, new RectOffset(28, 28, 28, 28));
            var listTitle = UIFactory.Label(list.transform, "SURVIVORS");
            UIFactory.Size(listTitle, 30f);
            for (int i = 0; i < m_Rows.Length; i++) m_Rows[i] = BuildRow(list.transform);

            // Character card.
            var card = UIFactory.Panel(canvas, "CharacterCard", GameColors.Panel);
            m_CharacterCard = card.gameObject;
            UIFactory.Place(card.rectTransform, new Vector2(1f, 0.5f), new Vector2(phone ? -100f : -140f, 0f), new Vector2(cardWidth, 520f), new Vector2(1f, 0.5f));
            UIFactory.Vertical(card, 12f, new RectOffset(32, 32, 28, 28));
            UIFactory.Size(UIFactory.Label(card.transform, "YOUR SURVIVOR"), 30f);

            var picker = UIFactory.Rect("Picker", card.transform);
            UIFactory.Size(picker, 90f);
            UIFactory.Horizontal(picker, 12f);
            m_PrevButton = UIFactory.Button(picker, "<", () => Cycle(-1), null, 40);
            UIFactory.Size(m_PrevButton, 90f, 80f);
            m_CharName = UIFactory.Text(picker, string.Empty, 56, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(m_CharName, 90f, -1f, 1f);
            m_NextButton = UIFactory.Button(picker, ">", () => Cycle(1), null, 40);
            UIFactory.Size(m_NextButton, 90f, 80f);

            m_CharRole = UIFactory.Text(card.transform, string.Empty, 26, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(m_CharRole, 40f);
            m_CharWeapon = UIFactory.Text(card.transform, string.Empty, 22, GameColors.TextDim);
            UIFactory.Size(m_CharWeapon, 40f);
            m_CharPerk = UIFactory.Text(card.transform, string.Empty, 24, GameColors.Text);
            UIFactory.Size(m_CharPerk, 120f);

            // Bottom bar.
            m_StatusLine = UIFactory.Text(canvas, string.Empty, 26, GameColors.Text);
            UIFactory.Place(m_StatusLine.rectTransform, new Vector2(0f, 0f), new Vector2(144f, 150f), new Vector2(1000f, 40f), new Vector2(0f, 0f));

            var bar = UIFactory.Rect("Buttons", canvas);
            UIFactory.Place(bar, new Vector2(1f, 0f), new Vector2(-140f, 70f), new Vector2(980f, 70f), new Vector2(1f, 0f));
            UIFactory.Horizontal(bar, 16f, null, TextAnchor.MiddleRight).childForceExpandWidth = true;
            UIFactory.Button(bar, "LEAVE", Leave);
            m_ReadyButton = UIFactory.Button(bar, "READY", ToggleReady, GameColors.AccentDark);
            m_StartButton = UIFactory.Button(bar, "START MATCH", StartMatch, GameColors.Accent);
        }

        static Row BuildRow(Transform parent)
        {
            var bg = UIFactory.Panel(parent, "Row", GameColors.PanelLight);
            UIFactory.Size(bg, 92f);
            UIFactory.Horizontal(bg, 20f, new RectOffset(0, 24, 0, 0));

            var row = new Row { Root = bg.gameObject };
            row.Swatch = UIFactory.Panel(bg.transform, "Swatch", GameColors.PanelLight);
            UIFactory.Size(row.Swatch, 92f, 12f);

            var texts = UIFactory.Rect("Texts", bg.transform);
            UIFactory.Size(texts, -1f, -1f, 1f);
            UIFactory.Vertical(texts, 2f, new RectOffset(0, 0, 14, 10), TextAnchor.MiddleLeft);
            row.Name = UIFactory.Text(texts, string.Empty, 30, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Size(row.Name, 38f);
            row.Character = UIFactory.Text(texts, string.Empty, 20, GameColors.TextDim);
            UIFactory.Size(row.Character, 26f);

            row.Status = UIFactory.Text(bg.transform, string.Empty, 22, GameColors.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Size(row.Status, -1f, 180f);
            return row;
        }
    }
}
