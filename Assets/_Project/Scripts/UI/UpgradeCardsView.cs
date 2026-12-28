using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Level-up choice: three cards rise in over a darkened lower screen. Each shows the upgrade's icon, type,
    /// level change and level pips. Picks go to the server as a request (keys 1-3 or click); the cards lock
    /// until the server sends the next offer or clears the pending count.
    /// </summary>
    public sealed class UpgradeCardsView : MonoBehaviour
    {
        const float CardWidth = 330f, CardHeight = 372f, Gap = 30f;

        sealed class Card
        {
            public RectTransform Root;
            public Button Button;
            public CanvasGroup Group;
            public Image Border;
            public Image Band;
            public Image IconRing;
            public Image Icon;
            public TextMeshProUGUI Tag;
            public Image TagBack;
            public TextMeshProUGUI Kind;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Body;
            public Image[] Pips;
            public int NextLevel;
            public Color Tint;
            public Vector2 Home;
        }

        readonly Card[] m_Cards = new Card[3];
        GameObject m_Root;
        CanvasGroup m_Group;
        RectTransform m_Header;
        TextMeshProUGUI m_Subtitle;
        int m_ShownSerial = -1;
        bool m_Visible;
        bool m_Locked;
        PlayerLoadout m_Loadout;
        PlayerHealth m_Health;

        /// <summary>True while the player is choosing an upgrade (the tutorial card makes room).</summary>
        public static bool IsOpen { get; private set; }

        void Start() => Build();

        void OnDestroy() => IsOpen = false;

        void Update()
        {
            var local = PlayerIdentity.Local;
            if (local == null) { SetVisible(false); return; }
            if (m_Loadout == null || m_Loadout.gameObject != local.gameObject)
            {
                m_Loadout = local.GetComponent<PlayerLoadout>();
                m_Health = local.GetComponent<PlayerHealth>();
                m_ShownSerial = -1;
            }

            var offers = m_Loadout.ClientOffers;
            var flow = Controller.GameFlowController.Instance;
            bool show = m_Loadout.PendingUpgrades > 0 && offers.Count > 0 && m_Health.Life != PlayerLifeState.Dead
                        && flow != null && flow.State != GameState.GameOver;
            SetVisible(show);
            if (!show) return;

            m_Subtitle.text = m_Loadout.PendingUpgrades > 1
                ? $"Choose an upgrade  <color=#5DD16B>·  {m_Loadout.PendingUpgrades - 1} more after this</color>"
                : "Choose an upgrade";

            if (offers.Serial != m_ShownSerial)
            {
                m_ShownSerial = offers.Serial;
                Fill(offers);
            }
            PulseNextPips();

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Choose(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Choose(1);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Choose(2);
        }

        void SetVisible(bool visible)
        {
            if (visible == m_Visible) return;
            m_Visible = visible;
            IsOpen = visible;
            if (visible)
            {
                m_Root.SetActive(true);
                UITween.Fade(m_Group, 0f, 1f, 0.2f);
                UITween.Scale(m_Header, Vector3.one * 1.5f, Vector3.one, 0.45f);
                View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.6f, 0f);
            }
            else
            {
                m_ShownSerial = -1;
                UITween.Fade(m_Group, m_Group.alpha, 0f, 0.18f, UITween.Ease.OutCubic, 0f, () => { if (!m_Visible) m_Root.SetActive(false); });
            }
        }

        void Fill(UpgradeOfferSet offers)
        {
            var db = GameDatabase.Instance;
            m_Locked = false;
            for (int i = 0; i < m_Cards.Length; i++)
            {
                var card = m_Cards[i];
                bool active = i < offers.Count;
                card.Root.gameObject.SetActive(active);
                if (!active) continue;
                var o = offers.Get(i);
                string kind, title, body;
                Sprite icon;
                int max;
                Color tint;
                switch (o.Kind)
                {
                    case UpgradeKind.Weapon:
                        var w = db.GetWeapon((WeaponId)o.Id);
                        kind = "WEAPON"; title = w.DisplayName; body = w.UpgradeText(o.NextLevel);
                        icon = UIIcons.Weapon((WeaponId)o.Id); max = WeaponDefinition.MaxLevel; tint = GameColors.Accent;
                        break;
                    case UpgradeKind.Passive:
                        var p = db.GetPassive((PassiveId)o.Id);
                        kind = "ITEM"; title = p.DisplayName; body = p.UpgradeText();
                        icon = UIIcons.Passive((PassiveId)o.Id); max = PassiveDefinition.MaxLevel; tint = PlayerHudView.PerkColor;
                        break;
                    default:
                        kind = "SUPPLIES"; title = "First Aid"; body = "Restore 30 HP.";
                        icon = UIIcons.Get("passive_firstaid"); max = 0; tint = GameColors.Success;
                        break;
                }

                card.Tint = tint;
                card.NextLevel = o.NextLevel;
                card.Kind.text = kind;
                card.Kind.color = tint;
                card.Title.text = title;
                card.Body.text = body;
                card.Icon.sprite = icon;
                card.Icon.color = tint;
                card.IconRing.color = new Color(tint.r, tint.g, tint.b, 0.9f);
                card.Border.color = new Color(tint.r, tint.g, tint.b, 0.55f);
                card.Band.color = new Color(tint.r, tint.g, tint.b, 0.32f);
                bool isNew = o.Kind != UpgradeKind.Heal && o.NextLevel == 1;
                card.TagBack.gameObject.SetActive(o.Kind != UpgradeKind.Heal);
                card.TagBack.color = isNew ? GameColors.Accent : new Color(1f, 1f, 1f, 0.12f);
                card.Tag.color = isNew ? GameColors.Background : GameColors.Text;
                card.Tag.text = isNew ? "NEW" : $"LV {o.NextLevel - 1}  →  {o.NextLevel}";
                for (int k = 0; k < card.Pips.Length; k++)
                {
                    card.Pips[k].gameObject.SetActive(k < max);
                    card.Pips[k].color = k < o.NextLevel - 1 ? tint : new Color(1f, 1f, 1f, 0.14f);
                }

                card.Button.interactable = true;
                card.Group.alpha = 1f;
                card.Root.localScale = Vector3.one;
                float delay = 0.06f + i * 0.07f;
                UITween.Appear(card.Root, card.Home, new Vector2(0f, -90f), 0.42f, delay);
                UITween.Scale(card.Root, Vector3.one * 0.88f, Vector3.one, 0.5f, UITween.Ease.OutBack, delay);
            }
        }

        void PulseNextPips()
        {
            float t = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
            foreach (var card in m_Cards)
            {
                int next = card.NextLevel - 1;
                if (next >= 0 && next < card.Pips.Length && card.Pips[next].gameObject.activeSelf)
                    card.Pips[next].color = Color.Lerp(card.Tint, Color.white, t);
            }
        }

        void Choose(int index)
        {
            var offers = m_Loadout.ClientOffers;
            if (m_Locked || index >= offers.Count || !m_Cards[index].Root.gameObject.activeSelf) return;
            m_Locked = true;
            for (int i = 0; i < m_Cards.Length; i++)
            {
                var card = m_Cards[i];
                card.Button.interactable = false;
                if (i == index)
                {
                    UITween.Punch(card.Root, 1.12f, 0.4f);
                    UITween.Color(card.Border, Color.white, new Color(card.Tint.r, card.Tint.g, card.Tint.b, 0.9f), 0.4f);
                }
                else UITween.Fade(card.Group, card.Group.alpha, 0.25f, 0.2f);
            }
            View.Audio.AudioService.Play(View.Audio.Sfx.Click, 1f, 0f);
            m_Loadout.ChooseUpgradeRpc(offers.Serial, (byte)index);
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("UpgradeCanvas", 7).transform;
            m_Root = UIFactory.Rect("Upgrades", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            m_Group = m_Root.AddComponent<CanvasGroup>();
            var root = m_Root.transform;

            var dim = UIFactory.Gradient(root, "Dim", new Color(0.01f, 0.01f, 0.02f, 0.88f), false);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = new Vector2(1f, 0f);
            dim.rectTransform.pivot = new Vector2(0.5f, 0f);
            dim.rectTransform.sizeDelta = new Vector2(0f, 660f);
            dim.rectTransform.anchoredPosition = Vector2.zero;

            if (PlatformInfo.IsMobile)
            {
                // Phone canvas is 900 units tall and the touch controls sit at the sides: shrink the cards.
                var content = UIFactory.Rect("Content", root);
                UIFactory.Stretch(content);
                content.pivot = new Vector2(0.5f, 0f);
                content.localScale = Vector3.one * 0.8f;
                root = content;
            }

            m_Header = UIFactory.Rect("Header", root);
            UIFactory.Place(m_Header, new Vector2(0.5f, 0f), new Vector2(0f, 500f), new Vector2(900f, 80f), new Vector2(0.5f, 0.5f));
            var title = UIFactory.Text(m_Header, "LEVEL UP", 76, GameColors.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 12f;
            title.outlineWidth = 0.15f;
            title.outlineColor = new Color32(0, 0, 0, 200);
            UIFactory.Stretch(title.rectTransform);
            m_Subtitle = UIFactory.Text(root, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Subtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 448f), new Vector2(900f, 30f), new Vector2(0.5f, 0.5f));

            float total = 3 * CardWidth + 2 * Gap;
            for (int i = 0; i < m_Cards.Length; i++)
            {
                var home = new Vector2(-total / 2f + CardWidth / 2f + i * (CardWidth + Gap), 54f);
                m_Cards[i] = BuildCard(root, i, home);
            }
            m_Root.SetActive(false);
        }

        Card BuildCard(Transform parent, int index, Vector2 home)
        {
            var card = new Card { Home = home };
            // Container (entry/choose tweens, clicks) > Border (hover lift) > Back (content).
            var container = UIFactory.Panel(parent, $"Card {index + 1}", Color.clear, false);
            card.Root = container.rectTransform;
            UIFactory.Place(card.Root, new Vector2(0.5f, 0f), home, new Vector2(CardWidth, CardHeight), new Vector2(0.5f, 0f));
            card.Group = container.gameObject.AddComponent<CanvasGroup>();
            card.Button = container.gameObject.AddComponent<Button>();
            card.Button.transition = Selectable.Transition.None;
            card.Button.onClick.AddListener(() => Choose(index));
            var hover = container.gameObject.AddComponent<CardHover>();
            var border = UIFactory.Panel(container.transform, "Border", Color.white);
            border.raycastTarget = false;
            UIFactory.Stretch(border.rectTransform);
            card.Border = border;

            var back = UIFactory.Panel(border.transform, "Back", GameColors.Hex(0x121518));
            back.raycastTarget = false;
            UIFactory.Stretch(back.rectTransform, 2f);
            card.Band = UIFactory.Gradient(back.transform, "Band", Color.white, false);
            card.Band.rectTransform.anchorMin = new Vector2(0f, 1f);
            card.Band.rectTransform.anchorMax = new Vector2(1f, 1f);
            // Centre pivot so the vertical flip (bright at the top) happens in place, inside the card.
            card.Band.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            card.Band.rectTransform.sizeDelta = new Vector2(0f, 170f);
            card.Band.rectTransform.anchoredPosition = new Vector2(0f, -85f);
            card.Band.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            card.IconRing = UIFactory.Panel(back.transform, "IconRing", Color.white, false);
            card.IconRing.sprite = UIFactory.CircleSprite;
            card.IconRing.raycastTarget = false;
            UIFactory.Place(card.IconRing.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(116f, 116f), new Vector2(0.5f, 1f));
            var iconBack = UIFactory.Panel(card.IconRing.transform, "IconBack", GameColors.Hex(0x0C0E10), false);
            iconBack.sprite = UIFactory.CircleSprite;
            iconBack.raycastTarget = false;
            UIFactory.Stretch(iconBack.rectTransform, 4f);
            card.Icon = HudWidgets.Icon(iconBack.transform, null, Color.white, 70f);
            UIFactory.Place(card.Icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));

            card.TagBack = UIFactory.Panel(back.transform, "Tag", GameColors.Accent);
            card.TagBack.raycastTarget = false;
            UIFactory.Place(card.TagBack.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(104f, 28f), new Vector2(0f, 1f));
            card.Tag = UIFactory.Text(card.TagBack.transform, string.Empty, 17, GameColors.Background, TextAlignmentOptions.Center, FontStyles.Bold).AsDisplay();
            card.Tag.characterSpacing = 3f;
            UIFactory.Stretch(card.Tag.rectTransform);

            var key = HudWidgets.KeyCap(back.transform, (index + 1).ToString(), 32f);
            key.anchorMin = key.anchorMax = key.pivot = new Vector2(1f, 1f);
            key.anchoredPosition = new Vector2(-14f, -14f);

            card.Kind = UIFactory.Label(back.transform, string.Empty);
            card.Kind.alignment = TextAlignmentOptions.Center;
            UIFactory.Place(card.Kind.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(CardWidth - 40f, 24f), new Vector2(0.5f, 1f));
            card.Title = UIFactory.Text(back.transform, string.Empty, 38, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            card.Title.textWrappingMode = TextWrappingModes.NoWrap;
            card.Title.enableAutoSizing = true;
            card.Title.fontSizeMin = 26f;
            card.Title.fontSizeMax = 38f;
            UIFactory.Place(card.Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(CardWidth - 40f, 46f), new Vector2(0.5f, 1f));
            var rule = HudWidgets.Rule(back.transform);
            UIFactory.Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(CardWidth - 80f, 1f), new Vector2(0.5f, 1f));
            card.Body = UIFactory.Text(back.transform, string.Empty, 20, GameColors.TextDim, TextAlignmentOptions.Top);
            UIFactory.Place(card.Body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(CardWidth - 50f, 74f), new Vector2(0.5f, 1f));

            var pipRow = UIFactory.Rect("Pips", back.transform);
            UIFactory.Place(pipRow, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(CardWidth - 80f, 8f), new Vector2(0.5f, 0f));
            UIFactory.Horizontal(pipRow, 6f, null, TextAnchor.MiddleCenter).childForceExpandWidth = false;
            card.Pips = new Image[Mathf.Max(WeaponDefinition.MaxLevel, PassiveDefinition.MaxLevel)];
            for (int k = 0; k < card.Pips.Length; k++)
            {
                var pip = UIFactory.Panel(pipRow, "Pip", Color.white);
                pip.raycastTarget = false;
                UIFactory.Size(pip, 8f, 34f);
                card.Pips[k] = pip;
            }

            hover.Visual = border.rectTransform;
            hover.Button = card.Button;
            return card;
        }
    }

    /// <summary>Hover lift for the level-up cards (moves the inner visual so it never fights the container tweens).</summary>
    public sealed class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RectTransform Visual;
        public Button Button;
        bool m_Hover;
        float m_T;

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_Hover = true;
            if (Button != null && Button.interactable) View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.35f, 0f);
        }

        public void OnPointerExit(PointerEventData eventData) => m_Hover = false;

        void OnDisable()
        {
            m_Hover = false;
            m_T = 0f;
        }

        void LateUpdate()
        {
            float target = m_Hover && Button != null && Button.interactable ? 1f : 0f;
            m_T = Mathf.MoveTowards(m_T, target, Time.unscaledDeltaTime * 7f);
            if (Visual == null) return;
            Visual.localScale = Vector3.one * (1f + 0.05f * m_T);
            Visual.anchoredPosition = new Vector2(0f, 12f * m_T);
        }
    }
}
