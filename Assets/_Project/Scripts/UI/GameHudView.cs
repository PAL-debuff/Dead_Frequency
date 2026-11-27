using System.Text;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadFrequency.UI
{
    /// <summary>
    /// In-match HUD: countdown, match timer, pause menu (the game keeps running: it's online),
    /// a dedicated-server status panel, and the network debug overlay (F1 stats, F2 prediction).
    /// </summary>
    public sealed class GameHudView : MonoBehaviour
    {
        TextMeshProUGUI m_Timer;
        TextMeshProUGUI m_Countdown;
        TextMeshProUGUI m_Banner;
        TextMeshProUGUI m_Ping;
        TextMeshProUGUI m_DashText;
        TextMeshProUGUI m_DebugText;
        GameObject m_DebugPanel;
        GameObject m_PauseMenu;
        GameObject m_ServerPanel;
        TextMeshProUGUI m_ServerText;
        readonly StringBuilder m_Builder = new();
        int m_LastCountdown = -1;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
        }

        void Update()
        {
            if (m_Timer == null) return;
            HandleKeys();

            var flow = GameFlowController.Instance;
            var net = NetworkManager.Singleton;
            if (flow == null || net == null) return;

            float remaining = flow.SecondsRemaining;
            switch (flow.State)
            {
                case GameState.Countdown:
                    int n = Mathf.CeilToInt(remaining);
                    m_Countdown.gameObject.SetActive(true);
                    m_Countdown.text = n > 0 ? n.ToString() : "GO!";
                    if (n != m_LastCountdown)
                    {
                        m_LastCountdown = n;
                        m_Countdown.transform.localScale = Vector3.one * 1.4f;
                    }
                    m_Countdown.transform.localScale = Vector3.Lerp(m_Countdown.transform.localScale, Vector3.one, Time.deltaTime * 8f);
                    m_Timer.text = FormatTime(flow.MatchSeconds);
                    m_Banner.text = "GET READY";
                    break;
                case GameState.Playing:
                    m_Countdown.gameObject.SetActive(false);
                    m_Timer.text = FormatTime(remaining);
                    m_Timer.color = remaining < 60f ? GameColors.Danger : GameColors.Text;
                    m_Banner.text = "SURVIVE UNTIL EVAC";
                    break;
                case GameState.GameOver:
                    m_Countdown.gameObject.SetActive(true);
                    m_Countdown.text = "TIME UP";
                    m_Countdown.transform.localScale = Vector3.one;
                    m_Timer.text = "00:00";
                    m_Banner.text = "MATCH OVER";
                    break;
                default:
                    m_Countdown.gameObject.SetActive(false);
                    m_Banner.text = "WAITING";
                    break;
            }

            bool isClient = net.IsClient && !net.IsServer;
            m_Ping.text = isClient ? $"PING {NetDebug.RttMs} ms" : net.IsHost ? "HOST" : "SERVER";

            var local = PlayerIdentity.Local;
            if (local != null && local.TryGetComponent(out PlayerMovementController movement))
            {
                float cd = movement.DashCooldownRemaining;
                m_DashText.text = cd > 0.05f ? $"DASH  <color=#9A968F>{cd:0.0}s</color>" : "DASH  <color=#5DD16B>READY</color>";
            }
            else m_DashText.text = string.Empty;

            m_ServerPanel.SetActive(net.IsServer && !net.IsHost);
            if (m_ServerPanel.activeSelf)
                m_ServerText.text = $"DEDICATED SERVER  ·  {net.ConnectedClientsIds.Count} player(s)  ·  {flow.State}";

            if (m_DebugPanel.activeSelf) UpdateDebug(net);
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) m_PauseMenu.SetActive(!m_PauseMenu.activeSelf);
            if (kb.f1Key.wasPressedThisFrame)
            {
                NetDebug.OverlayVisible = !NetDebug.OverlayVisible;
                m_DebugPanel.SetActive(NetDebug.OverlayVisible);
            }
            if (kb.f2Key.wasPressedThisFrame) NetDebug.PredictionEnabled = !NetDebug.PredictionEnabled;
        }

        void UpdateDebug(NetworkManager net)
        {
            m_Builder.Clear();
            m_Builder.Append("<b>NETWORK</b>\n");
            m_Builder.Append("Role: ").Append(net.IsHost ? "Host" : net.IsServer ? "Server" : "Client").Append('\n');
            m_Builder.Append("Tick rate: ").Append(net.NetworkConfig.TickRate).Append(" Hz\n");
            m_Builder.Append("RTT: ").Append(NetDebug.RttMs).Append(" ms\n");
            m_Builder.Append("Players: ").Append(PlayerIdentity.All.Count).Append('\n');
            m_Builder.Append("Prediction (F2): ").Append(NetDebug.PredictionEnabled ? "<color=#5DD16B>ON</color>" : "<color=#E5413A>OFF</color>").Append('\n');
            m_Builder.Append("Corrections: ").Append(NetDebug.Corrections).Append('\n');
            m_Builder.Append("Last error: ").Append(NetDebug.LastCorrectionDistance.ToString("0.000")).Append(" m");
            m_DebugText.text = m_Builder.ToString();
        }

        static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        static void Leave() => ConnectionManager.Instance.LeaveToMainMenu();

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("HudCanvas", 10).transform;

            var timerBg = UIFactory.Panel(canvas, "TimerPill", GameColors.Panel);
            UIFactory.Place(timerBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(260f, 96f), new Vector2(0.5f, 1f));
            m_Timer = UIFactory.Text(timerBg.transform, "10:00", 52, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(260f, 64f), new Vector2(0.5f, 1f));
            m_Banner = UIFactory.Text(timerBg.transform, string.Empty, 16, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Banner.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(260f, 24f), new Vector2(0.5f, 0f));

            m_Countdown = UIFactory.Text(canvas, string.Empty, 200, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_Countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1200f, 260f));

            m_Ping = UIFactory.Text(canvas, string.Empty, 20, GameColors.TextDim, TextAlignmentOptions.TopRight, FontStyles.Bold);
            UIFactory.Place(m_Ping.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(300f, 30f), new Vector2(1f, 1f));

            m_DashText = UIFactory.Text(canvas, string.Empty, 24, GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            UIFactory.Place(m_DashText.rectTransform, new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(400f, 36f), new Vector2(0f, 0f));

            var hint = UIFactory.Text(canvas, "ESC menu  ·  F1 network stats", 16, GameColors.TextDim, TextAlignmentOptions.BottomRight);
            UIFactory.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(500f, 24f), new Vector2(1f, 0f));

            // Debug overlay.
            var debug = UIFactory.Panel(canvas, "NetDebug", new Color(0f, 0f, 0f, 0.7f));
            m_DebugPanel = debug.gameObject;
            UIFactory.Place(debug.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(340f, 250f), new Vector2(0f, 1f));
            m_DebugText = UIFactory.Text(debug.transform, string.Empty, 18, GameColors.Text);
            UIFactory.Stretch(m_DebugText.rectTransform, 14f);
            m_DebugPanel.SetActive(NetDebug.OverlayVisible);

            // Dedicated server status.
            var server = UIFactory.Panel(canvas, "ServerPanel", GameColors.Panel);
            m_ServerPanel = server.gameObject;
            UIFactory.Place(server.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(900f, 80f), new Vector2(0.5f, 0f));
            UIFactory.Horizontal(server, 20f, new RectOffset(24, 12, 8, 8));
            m_ServerText = UIFactory.Text(server.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Size(m_ServerText, -1f, -1f, 1f);
            var stop = UIFactory.Button(server.transform, "STOP SERVER", Leave, GameColors.Danger, 22);
            UIFactory.Size(stop, -1f, 220f);
            m_ServerPanel.SetActive(false);

            // Pause menu (doesn't pause the game; the match keeps running for everyone).
            var card = UIFactory.Modal(canvas, "PauseMenu", new Vector2(560f, 340f), out m_PauseMenu);
            UIFactory.Vertical(card, 18f, new RectOffset(40, 40, 40, 40), TextAnchor.MiddleCenter);
            var title = UIFactory.Text(card, "MENU", 40, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(title, 50f);
            var note = UIFactory.Text(card, "The match keeps running while this is open.", 20, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(note, 30f);
            UIFactory.Button(card, "RESUME", () => m_PauseMenu.SetActive(false));
            UIFactory.Button(card, "LEAVE MATCH", Leave, GameColors.Danger);
            m_PauseMenu.SetActive(false);
        }
    }
}
