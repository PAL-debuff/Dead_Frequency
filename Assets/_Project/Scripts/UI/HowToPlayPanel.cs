using DeadFrequency.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Four-page guide to the loop (survive, scavenge, deliver, escape), worded for the current platform's
    /// controls. Opens by itself on a player's very first launch and from the main menu any time after.
    /// </summary>
    public sealed class HowToPlayPanel : MonoBehaviour
    {
        const string SeenKey = "df_seen_guide";

        GameObject m_Root;
        TextMeshProUGUI m_Step;
        TextMeshProUGUI m_Title;
        TextMeshProUGUI m_Body;
        Image[] m_Dots;
        Button m_Back;
        Button m_Next;
        int m_Page;

        static string Move => PlatformInfo.IsMobile ? "your left thumb (drag anywhere on the left)" : "WASD";
        static string Key(string control) => PlatformInfo.IsMobile ? $"the <color=#FF7A1A>{control}</color> button" : $"<color=#FF7A1A>{control}</color>";

        static readonly (string title, System.Func<string> body)[] s_Pages =
        {
            ("SURVIVE", () =>
                $"Your weapons fire on their own at the nearest zombie, so focus on moving. Move with {Move}, and press {Key(ControlHints.Dash)} to dash through a gap.\n\n" +
                "Zombies drop <color=#5DD16B>green XP orbs</color>. Every team level-up lets each survivor pick an upgrade card: new weapons, stronger guns or perks."),
            ("SCAVENGE", () =>
                "Supplies appear around Halden Crossing: fuel at the gas station, car parts in the wrecks, medicine and electronics in the stores, ammo in the military crate.\n\n" +
                $"Walk up to an item and press {Key(ControlHints.Interact)} to carry it. You can hold one item at a time. Heavy items slow you down; press {Key(ControlHints.Drop)} to drop it."),
            ("DELIVER & CRAFT", () =>
                "The order board at the top right shows what each camp station needs.\n\n" +
                $"Bring the parts to the station and press {Key(ControlHints.Interact)}. Some parts must be crafted first: put them on the workbench, then hold {Key(ControlHints.Use)}.\n\n" +
                "Side orders give rewards (turrets, healing, a free upgrade for everyone) but fail if you take too long."),
            ("SIGNAL & ESCAPE", () =>
                "Complete <color=#FF7A1A>3 radio orders</color> to call the evac helicopter. Then everyone heads to the helipad and survives until it lands.\n\n" +
                $"If a teammate goes down, stand next to them and hold {Key(ControlHints.Use)} to revive them before they bleed out.\n\n" +
                "Play SOLO, host online and share the join code, or join a friend's code."),
        };

        public static HowToPlayPanel Create(Transform canvas)
        {
            var host = UIFactory.Rect("HowToPlay", canvas);
            UIFactory.Stretch(host);
            var panel = host.gameObject.AddComponent<HowToPlayPanel>();
            panel.Build(host);
            return panel;
        }

        /// <summary>True until the player has closed the guide once on this device.</summary>
        public static bool FirstLaunch
        {
            get { try { return PlayerPrefs.GetInt(SeenKey, 0) == 0; } catch { return false; } }
        }

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        public void Open()
        {
            m_Page = 0;
            Show();
            m_Root.SetActive(true);
            m_Root.transform.SetAsLastSibling();
        }

        void Close()
        {
            m_Root.SetActive(false);
            try { PlayerPrefs.SetInt(SeenKey, 1); PlayerPrefs.Save(); } catch { /* convenience only */ }
        }

        void Show()
        {
            var page = s_Pages[m_Page];
            m_Step.text = $"{m_Page + 1:00} / {s_Pages.Length:00}";
            m_Title.text = page.title;
            m_Body.text = page.body();
            for (int i = 0; i < m_Dots.Length; i++) m_Dots[i].color = i == m_Page ? GameColors.Accent : new Color(1f, 1f, 1f, 0.2f);
            m_Back.interactable = m_Page > 0;
            UIFactory.SetButtonLabel(m_Next, m_Page == s_Pages.Length - 1 ? "LET'S GO" : "NEXT");
        }

        void Build(Transform host)
        {
            var card = UIFactory.Modal(host, "GuideModal", new Vector2(860f, 640f), out m_Root);
            UIFactory.Vertical(card, 10f, new RectOffset(60, 60, 54, 40));

            m_Step = UIFactory.Label(card, string.Empty);
            m_Step.color = GameColors.Accent;
            UIFactory.Size(m_Step, 26f);
            m_Title = UIFactory.Text(card, string.Empty, 50, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            m_Title.characterSpacing = 8f;
            UIFactory.Size(m_Title, 66f);
            m_Body = UIFactory.Text(card, string.Empty, 24, GameColors.Text);
            m_Body.lineSpacing = 8f;
            UIFactory.Size(m_Body, 330f);

            var dots = UIFactory.Rect("Dots", card);
            UIFactory.Size(dots, 16f);
            UIFactory.Horizontal(dots, 10f, null, TextAnchor.MiddleCenter);
            m_Dots = new Image[s_Pages.Length];
            for (int i = 0; i < m_Dots.Length; i++)
            {
                m_Dots[i] = UIFactory.Panel(dots, "Dot", Color.white, false);
                m_Dots[i].sprite = UIFactory.CircleSprite;
                UIFactory.Size(m_Dots[i], 12f, 12f);
            }
            UIFactory.Size(UIFactory.Rect("Spacer", card), 10f);

            var buttons = UIFactory.Rect("Buttons", card);
            UIFactory.Size(buttons, 62f);
            UIFactory.Horizontal(buttons, 14f).childForceExpandWidth = true;
            UIFactory.Button(buttons, "SKIP", Close, null, 22);
            m_Back = UIFactory.Button(buttons, "BACK", () => { m_Page = Mathf.Max(0, m_Page - 1); Show(); }, null, 22);
            m_Next = UIFactory.Button(buttons, "NEXT", () =>
            {
                if (m_Page == s_Pages.Length - 1) Close();
                else { m_Page++; Show(); }
            }, GameColors.AccentDark, 22);
            m_Root.SetActive(false);
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (m_Root.activeSelf && kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }
    }
}
