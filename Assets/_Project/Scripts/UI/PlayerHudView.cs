using System.Text;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Local player HUD: health, team XP and level, loadout, teammates, level-up cards,
    /// downed/dead overlay and damage flash. Reads replicated state only; card picks are sent to the
    /// server as requests.
    /// </summary>
    public sealed class PlayerHudView : MonoBehaviour
    {
        sealed class Card
        {
            public Button Button;
            public TextMeshProUGUI Kind;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Body;
        }

        sealed class TeamRow
        {
            public GameObject Root;
            public TextMeshProUGUI Name;
            public RectTransform Fill;
            public Image FillImage;
        }

        RectTransform m_HealthFill;
        TextMeshProUGUI m_HealthText;
        RectTransform m_XpFill;
        TextMeshProUGUI m_LevelText;
        TextMeshProUGUI m_LoadoutText;
        TextMeshProUGUI m_KillsText;
        GameObject m_CardsRoot;
        TextMeshProUGUI m_CardsHeader;
        readonly Card[] m_Cards = new Card[3];
        readonly TeamRow[] m_Team = new TeamRow[GameConstants.MaxPlayers];
        GameObject m_DownOverlay;
        TextMeshProUGUI m_DownText;
        Image m_DamageFlash;
        GameObject m_Root;

        PlayerIdentity m_Player;
        PlayerHealth m_Health;
        PlayerLoadout m_Loadout;
        PlayerStats m_Stats;
        readonly StringBuilder m_Builder = new();
        int m_ShownSerial = -1;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
        }

        void OnDestroy() => Unbind();

        void Update()
        {
            if (m_Root == null) return;
            if (m_Player != PlayerIdentity.Local) Bind(PlayerIdentity.Local);

            var flow = GameFlowController.Instance;
            m_Root.SetActive(m_Player != null && flow != null && flow.State != GameState.GameOver);
            UpdateTeam();
            if (m_Player == null) return;

            float ratio = m_Health.Health / (float)m_Health.MaxHealth;
            m_HealthFill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            m_HealthText.text = $"{m_Health.Health} / {m_Health.MaxHealth}";

            var team = TeamProgression.Instance;
            if (team != null)
            {
                m_XpFill.anchorMax = new Vector2(team.Progress01, 1f);
                m_LevelText.text = $"LV {team.Level}";
            }

            m_KillsText.text = $"KILLS  {m_Stats.Kills}";
            UpdateLoadout();
            UpdateCards();
            UpdateDownOverlay();

            if (m_DamageFlash.color.a > 0f)
            {
                var c = m_DamageFlash.color;
                c.a = Mathf.Max(0f, c.a - Time.deltaTime * 1.5f);
                m_DamageFlash.color = c;
            }
        }

        // ------------------------------------------------------------------ binding

        void Bind(PlayerIdentity player)
        {
            Unbind();
            m_Player = player;
            if (player == null) return;
            m_Health = player.GetComponent<PlayerHealth>();
            m_Loadout = player.GetComponent<PlayerLoadout>();
            m_Stats = player.GetComponent<PlayerStats>();
            m_Health.HealthChanged += HandleHealthChanged;
            m_ShownSerial = -1;
        }

        void Unbind()
        {
            if (m_Health != null) m_Health.HealthChanged -= HandleHealthChanged;
            m_Player = null;
            m_Health = null;
            m_Loadout = null;
            m_Stats = null;
        }

        void HandleHealthChanged(int previous, int current)
        {
            if (current >= previous) return;
            var c = m_DamageFlash.color;
            c.a = Mathf.Min(0.55f, c.a + 0.35f);
            m_DamageFlash.color = c;
            View.TopDownCamera.Instance?.Shake(0.35f);
        }

        // ------------------------------------------------------------------ sections

        void UpdateLoadout()
        {
            var db = GameDatabase.Instance;
            m_Builder.Clear();
            m_Builder.Append("<color=#FF7A1A>WEAPONS</color>   ");
            foreach (var w in m_Loadout.Weapons)
                m_Builder.Append(db.GetWeapon(w.Id).DisplayName).Append(" <color=#9A968F>").Append(w.Level).Append("</color>   ");
            m_Builder.Append("\n<color=#FF7A1A>ITEMS</color>        ");
            if (m_Loadout.Passives.Count == 0) m_Builder.Append("<color=#5A5752>none</color>");
            foreach (var p in m_Loadout.Passives)
                m_Builder.Append(db.GetPassive(p.Id).DisplayName).Append(" <color=#9A968F>").Append(p.Level).Append("</color>   ");
            m_LoadoutText.text = m_Builder.ToString();
        }

        void UpdateCards()
        {
            var offers = m_Loadout.ClientOffers;
            bool show = m_Loadout.PendingUpgrades > 0 && offers.Count > 0 && m_Health.Life != PlayerLifeState.Dead;
            m_CardsRoot.SetActive(show);
            if (!show) return;

            m_CardsHeader.text = m_Loadout.PendingUpgrades > 1
                ? $"LEVEL UP!  Choose an upgrade  <color=#9A968F>({m_Loadout.PendingUpgrades} pending)</color>"
                : "LEVEL UP!  Choose an upgrade";

            if (offers.Serial != m_ShownSerial)
            {
                m_ShownSerial = offers.Serial;
                var db = GameDatabase.Instance;
                for (int i = 0; i < m_Cards.Length; i++)
                {
                    var card = m_Cards[i];
                    bool active = i < offers.Count;
                    card.Button.gameObject.SetActive(active);
                    if (!active) continue;
                    var o = offers.Get(i);
                    switch (o.Kind)
                    {
                        case UpgradeKind.Weapon:
                            var w = db.GetWeapon((WeaponId)o.Id);
                            card.Kind.text = o.NextLevel == 1 ? $"[{i + 1}]  NEW WEAPON" : $"[{i + 1}]  WEAPON  LV {o.NextLevel}";
                            card.Title.text = w.DisplayName;
                            card.Body.text = w.UpgradeText(o.NextLevel);
                            break;
                        case UpgradeKind.Passive:
                            var p = db.GetPassive((PassiveId)o.Id);
                            card.Kind.text = o.NextLevel == 1 ? $"[{i + 1}]  NEW ITEM" : $"[{i + 1}]  ITEM  LV {o.NextLevel}";
                            card.Title.text = p.DisplayName;
                            card.Body.text = p.UpgradeText();
                            break;
                        default:
                            card.Kind.text = $"[{i + 1}]  SUPPLIES";
                            card.Title.text = "First Aid";
                            card.Body.text = "Restore 30 HP.";
                            break;
                    }
                    card.Button.interactable = true;
                }
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Choose(0);
            else if (kb.digit2Key.wasPressedThisFrame) Choose(1);
            else if (kb.digit3Key.wasPressedThisFrame) Choose(2);
        }

        void Choose(int index)
        {
            var offers = m_Loadout.ClientOffers;
            if (index >= offers.Count || !m_Cards[index].Button.interactable) return;
            foreach (var c in m_Cards) c.Button.interactable = false; // wait for the server's next offer
            m_Loadout.ChooseUpgradeRpc(offers.Serial, (byte)index);
        }

        void UpdateDownOverlay()
        {
            var life = m_Health.Life;
            m_DownOverlay.SetActive(life != PlayerLifeState.Alive);
            if (life == PlayerLifeState.Downed)
                m_DownText.text = $"DOWNED  <color=#EDE8E0>{Mathf.CeilToInt(m_Health.BleedOutRemaining)}s</color>\n<size=24>A teammate can revive you</size>";
            else if (life == PlayerLifeState.Dead)
                m_DownText.text = "YOU DIED\n<size=24>Your team can bring you back at the medical tent</size>";
        }

        void UpdateTeam()
        {
            int row = 0;
            foreach (var p in PlayerIdentity.All)
            {
                if (row >= m_Team.Length) break;
                if (p == m_Player) continue;
                var r = m_Team[row++];
                r.Root.SetActive(true);
                var health = p.GetComponent<PlayerHealth>();
                r.Name.text = health.Life == PlayerLifeState.Alive ? p.DisplayName.Value.ToString()
                    : $"{p.DisplayName.Value} <color=#E5413A>{(health.Life == PlayerLifeState.Downed ? "DOWNED" : "DEAD")}</color>";
                r.FillImage.color = GameColors.Player(p.ColorIndex.Value);
                r.Fill.anchorMax = new Vector2(Mathf.Clamp01(health.Health / (float)health.MaxHealth), 1f);
            }
            for (; row < m_Team.Length; row++) m_Team[row].Root.SetActive(false);
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("PlayerHudCanvas", 5).transform;

            m_DamageFlash = UIFactory.Panel(canvas, "DamageFlash", new Color(0.8f, 0f, 0f, 0f));
            UIFactory.Stretch(m_DamageFlash.rectTransform);
            m_DamageFlash.raycastTarget = false;

            m_Root = UIFactory.Rect("Hud", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            var root = m_Root.transform;

            // XP bar across the very top.
            var xpBg = UIFactory.Panel(root, "XpBar", new Color(0f, 0f, 0f, 0.6f));
            UIFactory.Place(xpBg.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1920f, 12f), new Vector2(0.5f, 1f));
            m_XpFill = UIFactory.Panel(xpBg.transform, "Fill", GameColors.Success).rectTransform;
            m_XpFill.anchorMin = Vector2.zero;
            m_XpFill.anchorMax = new Vector2(0f, 1f);
            m_XpFill.offsetMin = m_XpFill.offsetMax = Vector2.zero;
            m_LevelText = UIFactory.Text(root, "LV 1", 30, GameColors.Success, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Place(m_LevelText.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(200f, 40f), new Vector2(0f, 1f));

            m_KillsText = UIFactory.Text(root, "KILLS 0", 22, GameColors.Text, TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Place(m_KillsText.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -52f), new Vector2(300f, 30f), new Vector2(1f, 1f));

            // Health bar bottom centre.
            var hpBg = UIFactory.Panel(root, "HealthBar", new Color(0f, 0f, 0f, 0.65f));
            UIFactory.Place(hpBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(560f, 34f), new Vector2(0.5f, 0f));
            m_HealthFill = UIFactory.Panel(hpBg.transform, "Fill", GameColors.Danger).rectTransform;
            m_HealthFill.anchorMin = Vector2.zero;
            m_HealthFill.anchorMax = Vector2.one;
            m_HealthFill.offsetMin = new Vector2(3f, 3f);
            m_HealthFill.offsetMax = new Vector2(-3f, -3f);
            m_HealthText = UIFactory.Text(hpBg.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Stretch(m_HealthText.rectTransform);

            m_LoadoutText = UIFactory.Text(root, string.Empty, 20, GameColors.Text, TextAlignmentOptions.BottomLeft);
            if (PlatformInfo.IsMobile)
            {
                m_LoadoutText.alignment = TextAlignmentOptions.TopLeft;
                UIFactory.Place(m_LoadoutText.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -230f), new Vector2(620f, 64f), new Vector2(0f, 1f));
            }
            else UIFactory.Place(m_LoadoutText.rectTransform, new Vector2(0f, 0f), new Vector2(32f, 72f), new Vector2(620f, 64f), new Vector2(0f, 0f));

            // Teammates (top-left, under the level).
            for (int i = 0; i < m_Team.Length; i++)
            {
                var bg = UIFactory.Panel(root, "Teammate", new Color(0f, 0f, 0f, 0.45f));
                UIFactory.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -70f - i * 50f), new Vector2(280f, 42f), new Vector2(0f, 1f));
                var name = UIFactory.Text(bg.transform, string.Empty, 18, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
                UIFactory.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(10f, -2f), new Vector2(260f, 24f), new Vector2(0f, 1f));
                var barBg = UIFactory.Panel(bg.transform, "Bar", new Color(1f, 1f, 1f, 0.1f));
                UIFactory.Place(barBg.rectTransform, new Vector2(0f, 0f), new Vector2(10f, 6f), new Vector2(260f, 8f), new Vector2(0f, 0f));
                var fill = UIFactory.Panel(barBg.transform, "Fill", Color.white);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                m_Team[i] = new TeamRow { Root = bg.gameObject, Name = name, Fill = fill.rectTransform, FillImage = fill };
                bg.gameObject.SetActive(false);
            }

            BuildCards(root);

            m_DownOverlay = UIFactory.Panel(canvas, "DownOverlay", new Color(0.35f, 0f, 0f, 0.35f)).gameObject;
            UIFactory.Stretch((RectTransform)m_DownOverlay.transform);
            m_DownOverlay.GetComponent<Image>().raycastTarget = false;
            m_DownText = UIFactory.Text(m_DownOverlay.transform, string.Empty, 56, GameColors.Danger, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_DownText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1200f, 200f));
            m_DownOverlay.SetActive(false);
        }

        void BuildCards(Transform root)
        {
            var panel = UIFactory.Rect("UpgradeCards", root);
            m_CardsRoot = panel.gameObject;
            // Phones: narrower, so the cards sit between the joystick and the action buttons.
            float cardsWidth = PlatformInfo.IsMobile ? 780f : 1200f;
            UIFactory.Place(panel, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(cardsWidth, 300f), new Vector2(0.5f, 0f));

            m_CardsHeader = UIFactory.Text(panel, string.Empty, 30, GameColors.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_CardsHeader.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, 44f), new Vector2(0.5f, 1f));

            var row = UIFactory.Rect("Row", panel);
            UIFactory.Place(row, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(cardsWidth, 240f), new Vector2(0.5f, 0f));
            UIFactory.Horizontal(row, 24f).childForceExpandWidth = true;

            for (int i = 0; i < m_Cards.Length; i++)
            {
                int index = i;
                var button = UIFactory.Button(row, string.Empty, () => Choose(index), GameColors.Panel);
                DestroyImmediate(button.GetComponentInChildren<TMP_Text>().gameObject); // replaced by the layout below
                UIFactory.Size(button, 240f);
                UIFactory.Vertical(button, 6f, new RectOffset(22, 22, 18, 18));
                var kind = UIFactory.Text(button.transform, string.Empty, 18, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
                UIFactory.Size(kind, 26f);
                var title = UIFactory.Text(button.transform, string.Empty, 34, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
                UIFactory.Size(title, 46f);
                var body = UIFactory.Text(button.transform, string.Empty, 21, GameColors.TextDim);
                UIFactory.Size(body, 110f);
                m_Cards[i] = new Card { Button = button, Kind = kind, Title = title, Body = body };
            }
            m_CardsRoot.SetActive(false);
        }
    }
}
