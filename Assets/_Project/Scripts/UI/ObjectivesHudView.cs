using System.Collections.Generic;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Objective HUD: the order board (one card per open request, with the parts it needs as icons that light
    /// up as they are delivered), radio-signal progress, the interaction prompt with key caps and hold
    /// progress, the carried item, and stacked toast banners from the server and from rejected interactions.
    /// </summary>
    public sealed class ObjectivesHudView : MonoBehaviour
    {
        const float ToastSeconds = 3.4f;
        const int MaxToasts = 3;
        const float BoardWidth = 400f;

        sealed class OrderCard
        {
            public RectTransform Root;
            public Image Border;
            public Image StationIcon;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Reward;
            public TextMeshProUGUI Timer;
            public RectTransform TimerFill;
            public Image TimerFillImage;
            public HudWidgets.Tile[] Slots;
            public StationType Station;
            public byte Recipe;
            public byte Mask;
            public bool Bound;
        }

        sealed class Toast
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Edge;
            public Image Icon;
            public TextMeshProUGUI Text;
            public float Until;
            public Vector2 Target;
        }

        // order board
        RectTransform m_Board;
        TextMeshProUGUI m_BoardTitle;
        TextMeshProUGUI m_BoardValue;
        Image[] m_SignalPips;
        RectTransform m_EvacTimerRoot;
        TextMeshProUGUI m_EvacTimer;
        readonly OrderCard[] m_Cards = new OrderCard[4];
        TextMeshProUGUI m_Turrets;
        int m_ShownSignals = -1;
        bool m_ShownEvac;
        // prompt + carry
        RectTransform m_PromptRow;
        RectTransform m_PromptE;
        TextMeshProUGUI m_PromptEText;
        RectTransform m_PromptF;
        TextMeshProUGUI m_PromptFText;
        Image m_HoldRadial;
        RectTransform m_CarryRoot;
        Image m_CarryIcon;
        TextMeshProUGUI m_CarryText;
        ItemId m_ShownCarry;
        // toasts
        RectTransform m_ToastArea;
        readonly List<Toast> m_Toasts = new();
        readonly Queue<(string text, Color color, string icon)> m_ToastQueue = new();

        GameObject m_Root;
        PlayerInteractor m_Bound;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
            OrderManager.ToastReceived += HandleToast;
        }

        void OnDestroy()
        {
            OrderManager.ToastReceived -= HandleToast;
            Bind(null);
        }

        void Bind(PlayerInteractor interactor)
        {
            if (m_Bound != null) m_Bound.InteractRejected -= HandleRejected;
            m_Bound = interactor;
            if (m_Bound != null) m_Bound.InteractRejected += HandleRejected;
        }

        void Update()
        {
            if (m_Root == null) return;
            var flow = GameFlowController.Instance;
            m_Root.SetActive(flow != null && flow.State != GameState.GameOver);

            var local = PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerInteractor>() : null;
            if (local != m_Bound) Bind(local);

            UpdateBoard(flow);
            UpdatePrompt(local);
            UpdateToasts();
        }

        // ------------------------------------------------------------------ order board

        void UpdateBoard(GameFlowController flow)
        {
            var orders = OrderManager.Instance;
            m_Board.gameObject.SetActive(orders != null);
            if (orders == null) return;

            bool evac = flow != null && flow.EvacCalled;
            if (evac != m_ShownEvac)
            {
                m_ShownEvac = evac;
                m_BoardTitle.text = evac ? "EVAC INBOUND" : "RADIO SIGNALS";
                m_BoardTitle.color = evac ? GameColors.Success : GameColors.Accent;
                m_EvacTimerRoot.gameObject.SetActive(evac);
                if (evac) UITween.Appear(m_EvacTimerRoot, m_EvacTimerRoot.anchoredPosition, new Vector2(40f, 0f), 0.4f);
            }
            if (evac)
            {
                int left = Mathf.CeilToInt(flow.SecondsRemaining);
                m_EvacTimer.text = $"{left}<size=55%>s</size>";
                m_EvacTimer.color = left <= 10 ? Color.Lerp(GameColors.Danger, GameColors.Text, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : GameColors.Text;
            }

            int signals = orders.Signals;
            if (signals != m_ShownSignals)
            {
                for (int i = 0; i < m_SignalPips.Length; i++)
                {
                    m_SignalPips[i].color = i < signals ? GameColors.Success : new Color(1f, 1f, 1f, 0.18f);
                    if (m_ShownSignals >= 0 && i == signals - 1) UITween.Punch(m_SignalPips[i].transform, 1.6f, 0.6f);
                }
                m_ShownSignals = signals;
                m_BoardValue.text = $"{signals} / {OrderManager.SignalsRequired}";
            }

            int count = 0;
            if (!evac)
            {
                // Phones: two cards at most, so the board stays clear of the action buttons.
                int maxCards = PlatformInfo.IsMobile ? 2 : m_Cards.Length;
                foreach (var order in orders.Orders)
                {
                    if (count >= maxCards) break;
                    BindCard(m_Cards[count++], order);
                }
            }
            for (int i = count; i < m_Cards.Length; i++)
            {
                m_Cards[i].Root.gameObject.SetActive(false);
                m_Cards[i].Bound = false;
            }

            // Stack visible cards under the header.
            float y = evac ? -86f - m_EvacTimerRoot.sizeDelta.y - 10f : -86f;
            foreach (var card in m_Cards)
            {
                if (!card.Root.gameObject.activeSelf) continue;
                var target = new Vector2(0f, y);
                card.Root.anchoredPosition = Vector2.Lerp(card.Root.anchoredPosition, target, Time.deltaTime * 14f);
                y -= card.Root.sizeDelta.y + 10f;
            }

            m_Turrets.gameObject.SetActive(orders.TurretsActive);
            if (orders.TurretsActive)
            {
                m_Turrets.text = $"CAMP TURRETS ONLINE  <color=#EDE8E0>{Mathf.CeilToInt(orders.TurretsRemaining)}s</color>";
                m_Turrets.rectTransform.anchoredPosition = new Vector2(0f, y - 4f);
            }
        }

        void BindCard(OrderCard card, OrderState order)
        {
            var db = GameDatabase.Instance;
            var recipe = db.GetRecipe(order.Recipe);
            bool fresh = !card.Bound || card.Station != order.Station || card.Recipe != order.Recipe;
            if (fresh)
            {
                card.Bound = true;
                card.Station = order.Station;
                card.Recipe = order.Recipe;
                card.Mask = 0;
                card.Root.gameObject.SetActive(true);
                card.StationIcon.sprite = UIIcons.Station(order.Station);
                card.Name.text = DeliveryStation.StationName(order.Station);
                card.Reward.text = recipe != null ? recipe.RewardText : string.Empty;
                for (int j = 0; j < card.Slots.Length; j++)
                {
                    bool used = recipe != null && j < recipe.Items.Length;
                    card.Slots[j].Root.gameObject.SetActive(used);
                    if (used) card.Slots[j].Icon.sprite = UIIcons.Item(recipe.Items[j]);
                }
                var home = new Vector2(0f, card.Root.anchoredPosition.y);
                UITween.Appear(card.Root, home, new Vector2(BoardWidth * 0.6f, 0f), 0.45f);
                UITween.Color(card.Border, GameColors.Accent, new Color(1f, 1f, 1f, 0.08f), 1.2f);
            }

            if (recipe != null)
            {
                for (int j = 0; j < recipe.Items.Length && j < card.Slots.Length; j++)
                {
                    bool filled = (order.FilledMask & (1 << j)) != 0;
                    bool wasFilled = (card.Mask & (1 << j)) != 0;
                    var slot = card.Slots[j];
                    var item = db.GetItem(recipe.Items[j]);
                    var itemColor = item != null ? item.Color : Color.white;
                    slot.Icon.color = filled ? GameColors.Success : itemColor;
                    slot.Border.color = filled ? GameColors.Success : new Color(itemColor.r, itemColor.g, itemColor.b, 0.45f);
                    slot.Back.color = filled ? GameColors.Hex(0x15301C) : HudWidgets.TileBack;
                    if (filled && !wasFilled && !fresh) UITween.Punch(slot.Root, 1.35f, 0.5f);
                }
            }
            card.Mask = order.FilledMask;

            bool timed = order.ExpiresAt > 0 && NetworkManager.Singleton != null;
            card.Timer.gameObject.SetActive(timed);
            card.TimerFill.parent.gameObject.SetActive(timed);
            if (timed)
            {
                float left = Mathf.Max(0f, (float)(order.ExpiresAt - NetworkManager.Singleton.ServerTime.Time));
                card.Timer.text = $"{Mathf.CeilToInt(left)}s";
                bool urgent = left <= 20f;
                card.Timer.color = urgent ? GameColors.Danger : GameColors.TextDim;
                card.TimerFill.anchorMax = new Vector2(Mathf.Clamp01(left / 120f), 1f);
                card.TimerFillImage.color = urgent ? Color.Lerp(GameColors.Danger, Color.white, 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 9f))) : GameColors.Accent;
            }
        }

        // ------------------------------------------------------------------ prompt + carry

        void UpdatePrompt(PlayerInteractor local)
        {
            var held = local != null ? local.DisplayHeld : ItemId.None;
            if (held != m_ShownCarry)
            {
                m_ShownCarry = held;
                m_CarryRoot.gameObject.SetActive(held != ItemId.None);
                if (held != ItemId.None)
                {
                    var def = GameDatabase.Instance.GetItem(held);
                    m_CarryIcon.sprite = UIIcons.Item(held);
                    m_CarryIcon.color = def != null ? def.Color : Color.white;
                    bool heavy = def != null && def.IsHeavy && local.Character != CharacterId.Firefighter;
                    FlyToCarry(local, m_CarryIcon.sprite, m_CarryIcon.color);
                    m_CarryText.text = $"<size=70%><color=#9A968F>CARRYING</color></size>\n{def?.DisplayName}{(heavy ? "  <size=70%><color=#E5413A>HEAVY</color></size>" : string.Empty)}";
                    UITween.Appear(m_CarryRoot, m_CarryRoot.anchoredPosition, new Vector2(0f, -24f), 0.3f);
                }
            }

            bool hasE = local != null && local.FocusPrompt != null;
            bool hasF = local != null && local.FocusHoldPrompt != null;
            m_PromptRow.gameObject.SetActive(hasE || hasF);
            m_PromptE.gameObject.SetActive(hasE);
            m_PromptF.gameObject.SetActive(hasF);
            if (hasE) m_PromptEText.text = local.FocusPrompt;
            if (hasF) m_PromptFText.text = local.FocusHoldPrompt.Replace("Hold F to ", "Hold to ");

            float progress = local != null && local.Focus != null ? local.Focus.HoldProgress : 0f;
            bool holding = hasF && (local.IsHolding || progress > 0f);
            m_HoldRadial.gameObject.SetActive(holding);
            if (holding) m_HoldRadial.fillAmount = progress;
        }

        /// <summary>A copy of the item icon jumps from the survivor on screen into the carry slot.</summary>
        void FlyToCarry(PlayerInteractor local, Sprite sprite, Color tint)
        {
            var cam = Camera.main;
            var root = (RectTransform)m_Root.transform;
            if (cam == null || sprite == null) return;
            Vector2 screenFrom = cam.WorldToScreenPoint(local.transform.position + Vector3.up * 1.4f);
            Vector2 screenTo = RectTransformUtility.WorldToScreenPoint(null, m_CarryIcon.transform.position);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenFrom, null, out var from)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenTo, null, out var to)) return;

            var fly = HudWidgets.Icon(root, sprite, tint, 56f);
            fly.raycastTarget = false;
            var rt = fly.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = from;
            UITween.Scale(rt, Vector3.one * 1.5f, Vector3.one * 0.65f, 0.4f, UITween.Ease.OutCubic);
            UITween.Move(rt, from, to, 0.4f, UITween.Ease.InOutCubic, 0f, () =>
            {
                Destroy(fly.gameObject);
                UITween.Punch(m_CarryIcon.transform, 1.45f, 0.4f);
            });
        }

        // ------------------------------------------------------------------ toasts

        void UpdateToasts()
        {
            float now = Time.time;
            for (int i = m_Toasts.Count - 1; i >= 0; i--)
            {
                var t = m_Toasts[i];
                if (now < t.Until) continue;
                m_Toasts.RemoveAt(i);
                var dead = t;
                UITween.Fade(dead.Group, dead.Group.alpha, 0f, 0.25f, UITween.Ease.OutCubic, 0f, () => Destroy(dead.Root.gameObject));
            }
            while (m_ToastQueue.Count > 0 && m_Toasts.Count < MaxToasts)
            {
                var (text, color, icon) = m_ToastQueue.Dequeue();
                m_Toasts.Insert(0, CreateToast(text, color, icon));
            }
            for (int i = 0; i < m_Toasts.Count; i++)
            {
                var t = m_Toasts[i];
                t.Target = new Vector2(0f, -i * 58f);
                t.Root.anchoredPosition = Vector2.Lerp(t.Root.anchoredPosition, t.Target, Time.deltaTime * 12f);
            }
        }

        Toast CreateToast(string text, Color color, string icon)
        {
            var back = UIFactory.Panel(m_ToastArea, "Toast", new Color(0.05f, 0.055f, 0.06f, 0.9f));
            back.raycastTarget = false;
            var rt = back.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            var toast = new Toast { Root = rt, Group = back.gameObject.AddComponent<CanvasGroup>(), Until = Time.time + ToastSeconds };

            var label = UIFactory.Text(back.transform, text, 24, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            float width = Mathf.Min(1100f, label.GetPreferredValues(text).x + 96f);
            rt.sizeDelta = new Vector2(width, 50f);
            UIFactory.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(66f, 0f);
            label.rectTransform.offsetMax = new Vector2(-20f, 0f);
            toast.Text = label;

            toast.Edge = UIFactory.Panel(back.transform, "Edge", color);
            toast.Edge.raycastTarget = false;
            UIFactory.Place(toast.Edge.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(6f, 34f), new Vector2(0f, 0.5f));
            toast.Icon = HudWidgets.Icon(back.transform, UIIcons.Get(icon), color, 30f);
            UIFactory.Place(toast.Icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(30f, 30f), new Vector2(0f, 0.5f));

            rt.anchoredPosition = new Vector2(0f, 50f);
            UITween.Fade(toast.Group, 0f, 1f, 0.25f);
            UITween.Scale(rt, new Vector3(0.9f, 0.9f, 1f), Vector3.one, 0.35f);
            return toast;
        }

        void Enqueue(string text, Color color, string icon)
        {
            if (m_ToastQueue.Count > 4) m_ToastQueue.Dequeue();
            m_ToastQueue.Enqueue((text, color, icon));
        }

        void HandleToast(ToastType type, byte argument)
        {
            var stationType = (StationType)argument;
            string station = DeliveryStation.StationName(stationType);
            string stationIcon = StationIconName(stationType);
            switch (type)
            {
                case ToastType.OrderComplete:
                    Enqueue($"{station} ORDER COMPLETE  <color=#9A968F>" + (stationType switch
                    {
                        StationType.Generator => "Turrets online",
                        StationType.MedTent => "Everyone patched up",
                        StationType.Armory => "Free upgrade for all",
                        _ => string.Empty,
                    }) + "</color>", GameColors.Success, stationIcon);
                    break;
                case ToastType.OrderFailed:
                    Enqueue($"{station} ORDER FAILED  <color=#9A968F>the noise drew a horde</color>", GameColors.Danger, stationIcon);
                    break;
                case ToastType.NewOrder:
                    Enqueue($"NEW REQUEST  <color=#9A968F>{station}</color>", GameColors.Accent, stationIcon);
                    break;
                case ToastType.SignalSent:
                    Enqueue($"SIGNAL SENT  {argument} / {OrderManager.SignalsRequired}", GameColors.Success, "item_antenna");
                    break;
                case ToastType.EvacCalled:
                    Enqueue("EVAC CALLED  <color=#9A968F>get to the helipad in 60s</color>", GameColors.Success, "hud_helipad");
                    break;
                case ToastType.PlayerRevived:
                    Enqueue($"{NameForColor(argument)} IS BACK UP", GameColors.Success, "hud_person");
                    break;
                case ToastType.PlayerDowned:
                    Enqueue($"{NameForColor(argument)} IS DOWN  <color=#9A968F>hold {ControlHints.Use} nearby to revive</color>", GameColors.Danger, "hud_person");
                    break;
            }
        }

        static string StationIconName(StationType type) => type switch
        {
            StationType.Radio => "station_radio",
            StationType.Generator => "station_generator",
            StationType.MedTent => "station_medtent",
            _ => "station_armory",
        };

        static string NameForColor(byte colorIndex)
        {
            foreach (var p in PlayerIdentity.All)
                if (p.ColorIndex.Value == colorIndex) return p.DisplayName.Value.ToString().ToUpperInvariant();
            return "A SURVIVOR";
        }

        void HandleRejected(InteractResult result)
        {
            string text = result switch
            {
                InteractResult.WrongItem => "That's not what this needs",
                InteractResult.HandsFull => $"Your hands are full  <color=#9A968F>[{ControlHints.Drop}] to drop</color>",
                InteractResult.TooFar => "Too far away",
                InteractResult.NotNeeded => "No request here right now",
                _ => "Too slow - someone else got it",
            };
            m_ToastQueue.Clear();
            foreach (var t in m_Toasts) t.Until = Mathf.Min(t.Until, Time.time); // clear the stack for the rejection
            Enqueue(text, GameColors.Danger, "hud_arrow");
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("ObjectivesCanvas", 6).transform;
            m_Root = UIFactory.Rect("Objectives", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            var root = m_Root.transform;

            BuildBoard(root);
            BuildPrompt(root);

            m_ToastArea = UIFactory.Rect("Toasts", root);
            UIFactory.Place(m_ToastArea, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1200f, 200f), new Vector2(0.5f, 1f));
        }

        void BuildBoard(Transform root)
        {
            m_Board = UIFactory.Rect("OrderBoard", root);
            UIFactory.Place(m_Board, new Vector2(1f, 1f), new Vector2(-28f, -118f), new Vector2(BoardWidth, 600f), new Vector2(1f, 1f));

            var header = UIFactory.Panel(m_Board, "Header", new Color(0.05f, 0.055f, 0.06f, 0.85f));
            header.raycastTarget = false;
            UIFactory.Place(header.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(BoardWidth, 74f), new Vector2(0f, 1f));
            var radio = HudWidgets.Icon(header.transform, UIIcons.Get("item_antenna"), GameColors.Accent, 34f);
            UIFactory.Place(radio.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(34f, 34f), new Vector2(0f, 0.5f));
            m_BoardTitle = UIFactory.Label(header.transform, "RADIO SIGNALS");
            m_BoardTitle.color = GameColors.Accent;
            UIFactory.Place(m_BoardTitle.rectTransform, new Vector2(0f, 1f), new Vector2(66f, -12f), new Vector2(240f, 22f), new Vector2(0f, 1f));
            m_BoardValue = UIFactory.Text(header.transform, string.Empty, 30, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold).AsDisplay();
            UIFactory.Place(m_BoardValue.rectTransform, new Vector2(0f, 1f), new Vector2(66f, -32f), new Vector2(120f, 36f), new Vector2(0f, 1f));

            var pips = UIFactory.Rect("SignalPips", header.transform);
            UIFactory.Place(pips, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(3 * 34f + 2 * 8f, 34f), new Vector2(1f, 0.5f));
            UIFactory.Horizontal(pips, 8f, null, TextAnchor.MiddleRight).childForceExpandHeight = false;
            m_SignalPips = new Image[OrderManager.SignalsRequired];
            for (int i = 0; i < m_SignalPips.Length; i++)
            {
                var pip = UIFactory.Panel(pips, "Signal", Color.white, false);
                pip.sprite = UIFactory.CircleSprite;
                pip.raycastTarget = false;
                UIFactory.Size(pip, 22f, 22f);
                m_SignalPips[i] = pip;
            }

            m_EvacTimerRoot = UIFactory.Rect("EvacTimer", m_Board);
            UIFactory.Place(m_EvacTimerRoot, new Vector2(0f, 1f), new Vector2(0f, -86f), new Vector2(BoardWidth, 110f), new Vector2(0f, 1f));
            var evacBack = UIFactory.Panel(m_EvacTimerRoot, "Back", GameColors.Hex(0x13261A));
            evacBack.raycastTarget = false;
            UIFactory.Stretch(evacBack.rectTransform);
            var heli = HudWidgets.Icon(evacBack.transform, UIIcons.Get("hud_helipad"), GameColors.Success, 62f);
            UIFactory.Place(heli.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(62f, 62f), new Vector2(0f, 0.5f));
            var evacLabel = UIFactory.Text(evacBack.transform, "Reach the helipad and hold out!", 19, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.Place(evacLabel.rectTransform, new Vector2(0f, 1f), new Vector2(102f, -16f), new Vector2(180f, 60f), new Vector2(0f, 1f));
            m_EvacTimer = UIFactory.Text(evacBack.transform, string.Empty, 64, GameColors.Text, TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Place(m_EvacTimer.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(120f, 80f), new Vector2(1f, 0.5f));
            m_EvacTimerRoot.gameObject.SetActive(false);

            for (int i = 0; i < m_Cards.Length; i++) m_Cards[i] = BuildOrderCard(m_Board);

            m_Turrets = UIFactory.Label(m_Board, string.Empty);
            m_Turrets.color = GameColors.Success;
            m_Turrets.rectTransform.anchorMin = m_Turrets.rectTransform.anchorMax = m_Turrets.rectTransform.pivot = new Vector2(0f, 1f);
            m_Turrets.rectTransform.sizeDelta = new Vector2(BoardWidth, 24f);
            m_Turrets.gameObject.SetActive(false);
        }

        OrderCard BuildOrderCard(Transform board)
        {
            var card = new OrderCard();
            var back = UIFactory.Panel(board, "Order", new Color(0.05f, 0.055f, 0.06f, 0.85f));
            back.raycastTarget = false;
            card.Root = back.rectTransform;
            UIFactory.Place(card.Root, new Vector2(0f, 1f), new Vector2(0f, -86f), new Vector2(BoardWidth, 118f), new Vector2(0f, 1f));
            card.Border = UIFactory.Panel(back.transform, "Glow", Color.clear);
            card.Border.raycastTarget = false;
            UIFactory.Stretch(card.Border.rectTransform, -2f);
            card.Border.transform.SetAsFirstSibling();

            var iconTile = HudWidgets.IconTile(back.transform, 56f, null, GameColors.Accent);
            UIFactory.Place(iconTile.Root, new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(56f, 56f), new Vector2(0f, 1f));
            card.StationIcon = iconTile.Icon;
            card.Name = UIFactory.Text(back.transform, string.Empty, 26, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold).AsDisplay();
            UIFactory.Place(card.Name.rectTransform, new Vector2(0f, 1f), new Vector2(82f, -10f), new Vector2(220f, 30f), new Vector2(0f, 1f));
            card.Reward = UIFactory.Text(back.transform, string.Empty, 16, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.Place(card.Reward.rectTransform, new Vector2(0f, 1f), new Vector2(82f, -42f), new Vector2(300f, 22f), new Vector2(0f, 1f));
            card.Timer = UIFactory.Text(back.transform, string.Empty, 24, GameColors.TextDim, TextAlignmentOptions.TopRight, FontStyles.Bold).AsDisplay();
            UIFactory.Place(card.Timer.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(80f, 30f), new Vector2(1f, 1f));

            var slots = UIFactory.Rect("Parts", back.transform);
            UIFactory.Place(slots, new Vector2(0f, 0f), new Vector2(82f, 12f), new Vector2(4 * 40f + 3 * 6f, 40f), new Vector2(0f, 0f));
            UIFactory.Horizontal(slots, 6f, null, TextAnchor.MiddleLeft).childForceExpandHeight = false;
            card.Slots = new HudWidgets.Tile[RecipeDefinition.MaxItems];
            for (int j = 0; j < card.Slots.Length; j++) card.Slots[j] = HudWidgets.IconTile(slots, 40f, null, Color.white);

            var timerBack = UIFactory.Panel(back.transform, "TimerBar", new Color(1f, 1f, 1f, 0.08f), false);
            timerBack.raycastTarget = false;
            timerBack.rectTransform.anchorMin = new Vector2(0f, 0f);
            timerBack.rectTransform.anchorMax = new Vector2(1f, 0f);
            timerBack.rectTransform.pivot = new Vector2(0.5f, 0f);
            timerBack.rectTransform.offsetMin = new Vector2(12f, 4f);
            timerBack.rectTransform.offsetMax = new Vector2(-12f, 7f);
            var fill = UIFactory.Panel(timerBack.transform, "Fill", GameColors.Accent, false);
            fill.raycastTarget = false;
            card.TimerFill = fill.rectTransform;
            card.TimerFillImage = fill;
            card.TimerFill.anchorMin = Vector2.zero;
            card.TimerFill.anchorMax = Vector2.one;
            card.TimerFill.offsetMin = card.TimerFill.offsetMax = Vector2.zero;

            back.gameObject.SetActive(false);
            return card;
        }

        void BuildPrompt(Transform root)
        {
            m_PromptRow = UIFactory.Rect("Prompt", root);
            UIFactory.Place(m_PromptRow, new Vector2(0.5f, 0f), new Vector2(-40f, 210f), new Vector2(1200f, 48f), new Vector2(0.5f, 0f));
            var row = UIFactory.Horizontal(m_PromptRow, 34f, null, TextAnchor.MiddleCenter);
            row.childForceExpandHeight = false;

            m_PromptE = PromptChunk(m_PromptRow, ControlHints.Interact, out m_PromptEText, out _);
            m_PromptF = PromptChunk(m_PromptRow, ControlHints.Use, out m_PromptFText, out var fKey);
            m_HoldRadial = HudWidgets.Radial(fKey, GameColors.Accent, 54f);
            m_HoldRadial.rectTransform.anchorMin = m_HoldRadial.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            m_HoldRadial.rectTransform.sizeDelta = new Vector2(54f, 54f);
            m_HoldRadial.transform.SetAsFirstSibling();
            m_PromptRow.gameObject.SetActive(false);

            m_CarryRoot = UIFactory.Rect("Carry", root);
            UIFactory.Place(m_CarryRoot, new Vector2(0.5f, 0f), new Vector2(-40f, 136f), new Vector2(330f, 60f), new Vector2(0.5f, 0f));
            var carryBack = UIFactory.Panel(m_CarryRoot, "Back", new Color(0.05f, 0.055f, 0.06f, 0.85f));
            carryBack.raycastTarget = false;
            UIFactory.Stretch(carryBack.rectTransform);
            var iconBack = UIFactory.Panel(carryBack.transform, "IconBack", new Color(1f, 1f, 1f, 0.06f));
            iconBack.raycastTarget = false;
            UIFactory.Place(iconBack.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(46f, 46f), new Vector2(0f, 0.5f));
            m_CarryIcon = HudWidgets.Icon(iconBack.transform, null, Color.white, 36f);
            UIFactory.Place(m_CarryIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
            m_CarryText = UIFactory.Text(carryBack.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            m_CarryText.lineSpacing = -18f;
            UIFactory.Place(m_CarryText.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(190f, 56f), new Vector2(0f, 0.5f));
            var drop = HudWidgets.KeyCap(carryBack.transform, ControlHints.Drop, 28f);
            drop.anchorMin = drop.anchorMax = drop.pivot = new Vector2(1f, 0.5f);
            drop.anchoredPosition = new Vector2(-62f, 0f);
            var dropText = UIFactory.Text(carryBack.transform, "DROP", 15, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            dropText.characterSpacing = 3f;
            dropText.gameObject.SetActive(!PlatformInfo.IsMobile); // the phone key cap already says DROP
            UIFactory.Place(dropText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(46f, 24f), new Vector2(1f, 0.5f));
            m_CarryRoot.gameObject.SetActive(false);
        }

        static RectTransform PromptChunk(Transform parent, string key, out TextMeshProUGUI text, out RectTransform keyCap)
        {
            var chunk = UIFactory.Panel(parent, "Prompt " + key, new Color(0.05f, 0.055f, 0.06f, 0.82f));
            chunk.raycastTarget = false;
            UIFactory.Horizontal(chunk, 12f, new RectOffset(10, 18, 7, 7), TextAnchor.MiddleLeft).childForceExpandHeight = false;
            var fit = chunk.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            UIFactory.Size(chunk, 48f);
            keyCap = HudWidgets.KeyCap(chunk.transform, key, 34f);
            text = UIFactory.Text(chunk.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return chunk.rectTransform;
        }
    }
}
