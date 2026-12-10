using System.Collections.Generic;
using System.Text;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Order board (like Kitchen Chaos's recipe list), interaction prompt with hold progress, the carried
    /// item, and toast messages from the server and from rejected interactions.
    /// </summary>
    public sealed class ObjectivesHudView : MonoBehaviour
    {
        const float ToastSeconds = 3.2f;

        TextMeshProUGUI m_Orders;
        TextMeshProUGUI m_Prompt;
        RectTransform m_HoldFill;
        GameObject m_HoldBar;
        TextMeshProUGUI m_Carrying;
        TextMeshProUGUI m_Toast;
        GameObject m_Root;

        readonly StringBuilder m_Builder = new();
        readonly Queue<(string text, Color color)> m_ToastQueue = new();
        float m_ToastUntil;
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
            if (m_Bound != null)
            {
                m_Bound.InteractRejected -= HandleRejected;
            }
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

            UpdateOrders(flow);
            UpdatePrompt(local);
            UpdateToast();
        }

        void UpdateOrders(GameFlowController flow)
        {
            var orders = OrderManager.Instance;
            m_Builder.Clear();
            if (orders == null)
            {
                m_Orders.text = string.Empty;
                return;
            }

            if (flow != null && flow.EvacCalled)
            {
                m_Builder.Append("<color=#5DD16B><b>EVAC INBOUND</b>  ").Append(Mathf.CeilToInt(flow.SecondsRemaining)).Append("s</color>\n");
                m_Builder.Append("<size=80%>Get to the helipad and survive!</size>\n\n");
            }
            else
            {
                m_Builder.Append("<color=#FF7A1A><b>RADIO SIGNALS</b>  ").Append(orders.Signals).Append(" / ").Append(OrderManager.SignalsRequired).Append("</color>\n\n");
            }

            foreach (var order in orders.Orders)
            {
                var recipe = GameDatabase.Instance.GetRecipe(order.Recipe);
                m_Builder.Append("<b>").Append(DeliveryStation.StationName(order.Station)).Append("</b>  <size=80%><color=#9A968F>")
                    .Append(recipe != null ? recipe.RewardText : string.Empty).Append("</color></size>\n<size=85%>");
                OrderManager.AppendRecipe(m_Builder, order);
                m_Builder.Append("</size>\n\n");
            }

            if (orders.TurretsActive)
                m_Builder.Append("<color=#5DD16B>Camp turrets online  ").Append(Mathf.CeilToInt(orders.TurretsRemaining)).Append("s</color>\n");

            m_Orders.text = m_Builder.ToString();
        }

        void UpdatePrompt(PlayerInteractor local)
        {
            if (local == null)
            {
                m_Prompt.text = m_Carrying.text = string.Empty;
                m_HoldBar.SetActive(false);
                return;
            }

            var held = local.DisplayHeld;
            if (held != ItemId.None)
            {
                var def = GameDatabase.Instance.GetItem(held);
                string heavy = def != null && def.IsHeavy && local.Character != CharacterId.Firefighter ? "  <color=#E5413A>(heavy)</color>" : string.Empty;
                m_Carrying.text = $"CARRYING  <color=#{GameColors.ToHex(def != null ? def.Color : Color.white)}>{def?.DisplayName}</color>{heavy}   <color=#9A968F>[{ControlHints.Drop}] drop</color>";
            }
            else m_Carrying.text = string.Empty;

            m_Builder.Clear();
            if (local.FocusPrompt != null) m_Builder.Append("<color=#FF7A1A>[").Append(ControlHints.Interact).Append("]</color> ").Append(local.FocusPrompt);
            if (local.FocusHoldPrompt != null)
            {
                if (m_Builder.Length > 0) m_Builder.Append("     ");
                m_Builder.Append("<color=#FF7A1A>[").Append(ControlHints.Use).Append("]</color> ").Append(local.FocusHoldPrompt.Replace("Hold F to ", "Hold to "));
            }
            m_Prompt.text = m_Builder.ToString();

            float progress = local.Focus != null ? local.Focus.HoldProgress : 0f;
            bool showBar = local.Focus != null && (local.IsHolding || progress > 0f) && local.FocusHoldPrompt != null;
            m_HoldBar.SetActive(showBar);
            if (showBar) m_HoldFill.anchorMax = new Vector2(progress, 1f);
        }

        void UpdateToast()
        {
            if (Time.time < m_ToastUntil) return;
            if (m_ToastQueue.Count == 0)
            {
                m_Toast.text = string.Empty;
                return;
            }
            var (text, color) = m_ToastQueue.Dequeue();
            m_Toast.text = text;
            m_Toast.color = color;
            m_ToastUntil = Time.time + ToastSeconds;
        }

        void Enqueue(string text, Color color)
        {
            if (m_ToastQueue.Count > 4) m_ToastQueue.Dequeue();
            m_ToastQueue.Enqueue((text, color));
        }

        void HandleToast(ToastType type, byte argument)
        {
            string station = DeliveryStation.StationName((StationType)argument);
            switch (type)
            {
                case ToastType.OrderComplete:
                    Enqueue($"{station} ORDER COMPLETE! " + ((StationType)argument switch
                    {
                        StationType.Generator => "Turrets online.",
                        StationType.MedTent => "Everyone patched up.",
                        StationType.Armory => "Free upgrade for all!",
                        _ => string.Empty,
                    }), GameColors.Success);
                    break;
                case ToastType.OrderFailed:
                    Enqueue($"{station} ORDER FAILED - the noise drew a horde!", GameColors.Danger);
                    break;
                case ToastType.NewOrder:
                    Enqueue($"New request: {station}", GameColors.Accent);
                    break;
                case ToastType.SignalSent:
                    Enqueue($"SIGNAL SENT ({argument}/{OrderManager.SignalsRequired}). Keep it coming!", GameColors.Success);
                    break;
                case ToastType.EvacCalled:
                    Enqueue("EVAC CALLED! Helicopter lands in 60s - get to the helipad!", GameColors.Success);
                    break;
                case ToastType.PlayerRevived:
                    Enqueue($"{NameForColor(argument)} is back on their feet!", GameColors.Success);
                    break;
                case ToastType.PlayerDowned:
                    Enqueue($"{NameForColor(argument)} is DOWN! Hold {ControlHints.Use} nearby to revive.", GameColors.Danger);
                    break;
            }
        }

        static string NameForColor(byte colorIndex)
        {
            foreach (var p in PlayerIdentity.All)
                if (p.ColorIndex.Value == colorIndex) return p.DisplayName.Value.ToString();
            return "A survivor";
        }

        void HandleRejected(InteractResult result)
        {
            string text = result switch
            {
                InteractResult.WrongItem => "That's not what this needs.",
                InteractResult.HandsFull => $"Your hands are full. [{ControlHints.Drop}] to drop.",
                InteractResult.TooFar => "Too far away.",
                InteractResult.NotNeeded => "No request here right now.",
                _ => "Too slow - someone else got it!",
            };
            m_ToastQueue.Clear();
            m_ToastUntil = 0f;
            Enqueue(text, GameColors.Danger);
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("ObjectivesCanvas", 6).transform;
            m_Root = UIFactory.Rect("Objectives", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            var root = m_Root.transform;

            var panel = UIFactory.Panel(root, "OrderBoard", new Color(0f, 0f, 0f, 0.5f));
            UIFactory.Place(panel.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -90f), new Vector2(430f, PlatformInfo.IsMobile ? 300f : 380f), new Vector2(1f, 1f)); // phones: clear of the action buttons
            m_Orders = UIFactory.Text(panel.transform, string.Empty, 21, GameColors.Text, TextAlignmentOptions.TopLeft);
            UIFactory.Stretch(m_Orders.rectTransform, 16f);

            m_Toast = UIFactory.Text(root, string.Empty, 30, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(1200f, 44f), new Vector2(0.5f, 1f));

            m_Prompt = UIFactory.Text(root, string.Empty, 28, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 40f), new Vector2(0.5f, 0f));

            var holdBg = UIFactory.Panel(root, "HoldBar", new Color(0f, 0f, 0f, 0.6f));
            m_HoldBar = holdBg.gameObject;
            UIFactory.Place(holdBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(320f, 14f), new Vector2(0.5f, 0f));
            m_HoldFill = UIFactory.Panel(holdBg.transform, "Fill", GameColors.Accent).rectTransform;
            m_HoldFill.anchorMin = Vector2.zero;
            m_HoldFill.anchorMax = new Vector2(0f, 1f);
            m_HoldFill.offsetMin = m_HoldFill.offsetMax = Vector2.zero;
            m_HoldBar.SetActive(false);

            m_Carrying = UIFactory.Text(root, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Carrying.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(900f, 32f), new Vector2(0.5f, 0f));
        }
    }
}
