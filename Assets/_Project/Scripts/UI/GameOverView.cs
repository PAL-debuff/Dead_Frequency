using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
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
    /// Results screen, shown on every client the moment the replicated state becomes GameOver, with the
    /// same result and stats for everyone: headline, four stat cards, and a row per survivor (MVP marked).
    /// The host can return everyone to the lobby.
    /// </summary>
    public sealed class GameOverView : MonoBehaviour
    {
        const int MaxRows = 4;

        sealed class Row
        {
            public GameObject Root;
            public Image Strip;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Role;
            public TextMeshProUGUI Kills;
            public TextMeshProUGUI Damage;
            public TextMeshProUGUI Status;
            public Image StatusPill;
            public GameObject Mvp;
            public CanvasGroup Group;
        }

        GameObject m_Root;
        CanvasGroup m_Group;
        Image m_Wash;
        TextMeshProUGUI m_Kicker;
        TextMeshProUGUI m_Title;
        TextMeshProUGUI m_Reason;
        readonly TextMeshProUGUI[] m_StatValues = new TextMeshProUGUI[4];
        readonly CanvasGroup[] m_StatCards = new CanvasGroup[4];
        readonly Row[] m_Rows = new Row[MaxRows];
        TextMeshProUGUI m_Footer;
        Button m_ReturnButton;
        float m_ShownAt;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
        }

        void Update()
        {
            if (m_Root == null) return;
            var flow = GameFlowController.Instance;
            bool show = flow != null && flow.State == GameState.GameOver;
            if (show && !m_Root.activeSelf) m_ShownAt = Time.unscaledTime;
            m_Root.SetActive(show);
            if (!show) return;

            // Entrance: fade in, title settles from slightly larger.
            float t = Mathf.Clamp01((Time.unscaledTime - m_ShownAt) / 0.5f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            m_Group.alpha = ease;
            m_Title.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, ease);
            float elapsed = Time.unscaledTime - m_ShownAt;

            // Stat cards rise in one after another, then their numbers count up.
            for (int c = 0; c < m_StatCards.Length; c++)
                Reveal(m_StatCards[c], elapsed - (0.3f + 0.08f * c));
            float count = UITween.Evaluate(UITween.Ease.OutCubic, Mathf.Clamp01((elapsed - 0.45f) / 1.2f));

            bool victory = flow.Result == MatchResult.Victory;
            Color tone = victory ? GameColors.Success : GameColors.Danger;
            m_Wash.color = new Color(tone.r, tone.g, tone.b, 0.32f);
            m_Kicker.text = victory ? "MATCH COMPLETE  ·  SURVIVORS EXTRACTED" : "SIGNAL LOST  ·  NO SURVIVORS EXTRACTED";
            m_Kicker.color = tone;
            m_Title.text = victory ? "EVACUATED" : "OVERRUN";
            m_Title.color = tone;
            m_Reason.text = flow.EndReason switch
            {
                MatchEndReason.Evacuated => "The helicopter got you out of Halden Crossing.",
                MatchEndReason.AllDown => "Every survivor went down.",
                MatchEndReason.NoSignal => "The radio never reached anyone. Nobody came.",
                MatchEndReason.MissedEvac => "Nobody made it to the helipad in time.",
                MatchEndReason.Abandoned => "Everyone left the match.",
                _ => string.Empty,
            };

            int seconds = Mathf.RoundToInt(flow.SurvivedSeconds);
            int totalKills = 0, bestKills = -1;
            PlayerIdentity mvp = null;
            foreach (var p in PlayerIdentity.All)
            {
                int k = p.GetComponent<PlayerStats>().Kills;
                totalKills += k;
                if (k > bestKills) { bestKills = k; mvp = p; }
            }
            int shownSeconds = Mathf.RoundToInt(seconds * count);
            m_StatValues[0].text = $"{shownSeconds / 60:00}:{shownSeconds % 60:00}";
            m_StatValues[1].text = Mathf.Max(1, Mathf.RoundToInt((TeamProgression.Instance != null ? TeamProgression.Instance.Level : 1) * count)).ToString();
            m_StatValues[2].text = $"{Mathf.RoundToInt((OrderManager.Instance != null ? OrderManager.Instance.Signals : 0) * count)}<size=60%><color=#9A968F> / {OrderManager.SignalsRequired}</color></size>";
            m_StatValues[3].text = Mathf.RoundToInt(totalKills * count).ToString();

            int i = 0;
            int rows = Mathf.Min(MaxRows, PlayerIdentity.All.Count);
            float mvpAt = 0.75f + 0.1f * rows + 0.35f;
            foreach (var p in PlayerIdentity.All)
            {
                if (i >= MaxRows) break;
                var row = m_Rows[i];
                float rowAt = 0.75f + 0.1f * i;
                Reveal(row.Group, elapsed - rowAt);
                float rowCount = UITween.Evaluate(UITween.Ease.OutCubic, Mathf.Clamp01((elapsed - rowAt - 0.1f) / 1f));
                FillRow(row, p, p == mvp && bestKills > 0 && PlayerIdentity.All.Count > 1, rowCount);
                if (row.Mvp.activeSelf)
                {
                    float m = Mathf.Clamp01((elapsed - mvpAt) / 0.45f);
                    row.Mvp.transform.localScale = Vector3.one * UITween.Evaluate(UITween.Ease.OutBack, m);
                    row.Mvp.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-25f, -6f, m));
                }
                i++;
            }
            for (; i < MaxRows; i++) m_Rows[i].Root.SetActive(false);

            var net = NetworkManager.Singleton;
            bool isHost = net != null && net.IsHost;
            m_ReturnButton.gameObject.SetActive(isHost);
            m_ReturnButton.interactable = Time.unscaledTime - m_ShownAt > 1.5f; // avoid instant accidental clicks
            m_Footer.text = isHost ? "You're the host: take everyone back to the lobby for another run."
                : net != null && net.IsServer ? $"Returning to lobby in {Mathf.CeilToInt(flow.SecondsRemaining)}s"
                : "Waiting for the host to return to the lobby...";
        }

        /// <summary>Fade and settle an element in once its delay has passed (t = seconds since its start).</summary>
        static void Reveal(CanvasGroup group, float t)
        {
            float k = Mathf.Clamp01(t / 0.35f);
            group.alpha = k;
            group.transform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, UITween.Evaluate(UITween.Ease.OutBack, k));
        }

        static void FillRow(Row row, PlayerIdentity p, bool mvp, float count)
        {
            row.Root.SetActive(true);
            var stats = p.GetComponent<PlayerStats>();
            var health = p.GetComponent<PlayerHealth>();
            Color color = GameColors.Player(p.ColorIndex.Value);
            row.Strip.color = color;
            row.Name.text = p.DisplayName.Value.ToString();
            row.Name.color = color;
            row.Role.text = CharacterCatalog.Get(p.Character.Value).Name.ToUpperInvariant();
            row.Kills.text = Mathf.RoundToInt(stats.Kills * count).ToString();
            row.Damage.text = Mathf.RoundToInt(stats.DamageDealt * count).ToString("N0");
            bool alive = health.Life == PlayerLifeState.Alive;
            row.Status.text = alive ? "ALIVE" : "DOWN";
            row.StatusPill.color = alive ? new Color(0.36f, 0.82f, 0.42f, 0.22f) : new Color(0.9f, 0.25f, 0.23f, 0.22f);
            row.Status.color = alive ? GameColors.Success : GameColors.Danger;
            row.Mvp.SetActive(mvp);
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("GameOverCanvas", 20).transform;
            var dim = UIFactory.Panel(canvas, "GameOver", new Color(0.03f, 0.035f, 0.045f, 0.96f), false);
            UIFactory.Stretch(dim.rectTransform);
            m_Root = dim.gameObject;
            m_Group = m_Root.AddComponent<CanvasGroup>();

            m_Wash = UIFactory.Gradient(dim.transform, "Wash", Color.clear, false);
            m_Wash.rectTransform.anchorMin = Vector2.zero;
            m_Wash.rectTransform.anchorMax = Vector2.one;
            m_Wash.rectTransform.offsetMin = m_Wash.rectTransform.offsetMax = Vector2.zero;
            m_Wash.rectTransform.localScale = new Vector3(1f, -1f, 1f); // strongest at the top

            var column = UIFactory.Rect("Column", dim.transform);
            UIFactory.Place(column, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1180f, 960f));
            if (PlatformInfo.IsMobile) column.localScale = Vector3.one * 0.88f; // phone canvas is 900 units tall
            UIFactory.Vertical(column, 14f, null, TextAnchor.UpperCenter);

            m_Kicker = UIFactory.Text(column, string.Empty, 20, GameColors.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            m_Kicker.characterSpacing = 8f;
            UIFactory.Size(m_Kicker, 30f);
            m_Title = UIFactory.Text(column, string.Empty, 132, GameColors.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            m_Title.characterSpacing = 10f;
            UIFactory.Size(m_Title, 140f);
            m_Reason = UIFactory.Text(column, string.Empty, 25, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(m_Reason, 40f);
            UIFactory.Size(UIFactory.Rect("Spacer", column), 12f);

            // Stat cards.
            var stats = UIFactory.Rect("Stats", column);
            UIFactory.Size(stats, 128f);
            UIFactory.Horizontal(stats, 18f).childForceExpandWidth = true;
            string[] labels = { "TIME SURVIVED", "TEAM LEVEL", "RADIO SIGNALS", "ZOMBIES KILLED" };
            for (int i = 0; i < labels.Length; i++)
            {
                var card = UIFactory.Panel(stats, labels[i], new Color(0.12f, 0.13f, 0.15f, 1f));
                m_StatCards[i] = card.gameObject.AddComponent<CanvasGroup>();
                UIFactory.Vertical(card, 2f, new RectOffset(24, 24, 20, 18), TextAnchor.MiddleLeft);
                var label = UIFactory.Label(card.transform, labels[i]);
                UIFactory.Size(label, 24f);
                m_StatValues[i] = UIFactory.Text(card.transform, "0", 56, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
                UIFactory.Size(m_StatValues[i], 62f);
            }
            UIFactory.Size(UIFactory.Rect("Spacer", column), 8f);

            // Survivor table.
            var header = UIFactory.Rect("Header", column);
            UIFactory.Size(header, 30f);
            HeaderCell(header, "SURVIVOR", 0.04f, 0.5f, TextAlignmentOptions.Left);
            HeaderCell(header, "KILLS", 0.5f, 0.64f, TextAlignmentOptions.Center);
            HeaderCell(header, "DAMAGE", 0.64f, 0.8f, TextAlignmentOptions.Center);
            HeaderCell(header, "STATUS", 0.8f, 0.97f, TextAlignmentOptions.Center);
            for (int i = 0; i < MaxRows; i++) m_Rows[i] = BuildRow(column);

            UIFactory.Size(UIFactory.Rect("Spacer", column), 10f);
            m_Footer = UIFactory.Text(column, string.Empty, 20, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(m_Footer, 30f);
            var buttons = UIFactory.Rect("Buttons", column);
            UIFactory.Size(buttons, 62f);
            var h = UIFactory.Horizontal(buttons, 16f, null, TextAnchor.MiddleCenter);
            h.childForceExpandWidth = false;
            m_ReturnButton = UIFactory.Button(buttons, "RETURN TO LOBBY", () => GameFlowController.Instance?.RequestReturnToLobbyRpc(), GameColors.AccentDark);
            UIFactory.Size(m_ReturnButton, -1f, 340f);
            var leave = UIFactory.Button(buttons, "LEAVE", () => ConnectionManager.Instance.LeaveToMainMenu());
            UIFactory.Size(leave, -1f, 220f);
            m_Root.SetActive(false);
        }

        static void HeaderCell(Transform parent, string text, float from, float to, TextAlignmentOptions align)
        {
            var label = UIFactory.Label(parent, text);
            label.alignment = align;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(from, 0f);
            rt.anchorMax = new Vector2(to, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static TextMeshProUGUI Cell(Transform parent, float from, float to, float size, TextAlignmentOptions align, FontStyles style = FontStyles.Bold)
        {
            var text = UIFactory.Text(parent, string.Empty, size, GameColors.Text, align, style);
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(from, 0f);
            rt.anchorMax = new Vector2(to, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return text;
        }

        static Row BuildRow(Transform column)
        {
            var bg = UIFactory.Panel(column, "Row", new Color(0.12f, 0.13f, 0.15f, 1f));
            UIFactory.Size(bg, 70f);
            var row = new Row { Root = bg.gameObject, Group = bg.gameObject.AddComponent<CanvasGroup>() };

            row.Strip = UIFactory.Panel(bg.transform, "Strip", Color.white);
            var strip = row.Strip.rectTransform;
            strip.anchorMin = new Vector2(0f, 0.15f);
            strip.anchorMax = new Vector2(0f, 0.85f);
            strip.pivot = new Vector2(0f, 0.5f);
            strip.anchoredPosition = new Vector2(14f, 0f);
            strip.sizeDelta = new Vector2(6f, 0f);

            // Name on the upper line, class on the lower line.
            row.Name = Cell(bg.transform, 0.04f, 0.5f, 26f, TextAlignmentOptions.BottomLeft);
            row.Name.rectTransform.anchorMin = new Vector2(0.04f, 0.42f);
            row.Role = Cell(bg.transform, 0.04f, 0.5f, 14f, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            row.Role.rectTransform.anchorMax = new Vector2(0.5f, 0.4f);
            row.Role.color = GameColors.TextDim;
            row.Role.characterSpacing = 4f;
            row.Kills = Cell(bg.transform, 0.5f, 0.64f, 30f, TextAlignmentOptions.Center);
            row.Damage = Cell(bg.transform, 0.64f, 0.8f, 30f, TextAlignmentOptions.Center);

            row.StatusPill = UIFactory.Panel(bg.transform, "StatusPill", Color.clear);
            var pill = row.StatusPill.rectTransform;
            pill.anchorMin = new Vector2(0.835f, 0.25f);
            pill.anchorMax = new Vector2(0.935f, 0.75f);
            pill.offsetMin = pill.offsetMax = Vector2.zero;
            row.Status = Cell(row.StatusPill.transform, 0f, 1f, 18f, TextAlignmentOptions.Center);

            var mvp = UIFactory.Panel(bg.transform, "Mvp", GameColors.Accent);
            UIFactory.Place(mvp.rectTransform, new Vector2(0.42f, 0.5f), Vector2.zero, new Vector2(84f, 34f));
            var mvpText = UIFactory.Text(mvp.transform, "MVP", 20, GameColors.Background, TextAlignmentOptions.Center, FontStyles.Bold);
            mvpText.characterSpacing = 4f;
            UIFactory.Stretch(mvpText.rectTransform);
            row.Mvp = mvp.gameObject;
            return row;
        }
    }
}
