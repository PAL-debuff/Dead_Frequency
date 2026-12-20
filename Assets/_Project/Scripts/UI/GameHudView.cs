using System.Text;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using DeadFrequency.View.Audio;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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
        Image m_TimerBorder;
        int m_LastSecond = -1;
        TextMeshProUGUI m_DebugText;
        GameObject m_DebugPanel;
        GameObject m_PauseMenu;
        SettingsPanel m_Settings;
        TextMeshProUGUI m_PauseNote;
        TextMeshProUGUI m_WaitingBanner;
        GameObject m_ServerPanel;
        TextMeshProUGUI m_ServerText;
        readonly StringBuilder m_Builder = new();
        Image m_HurtVignette;
        float m_HurtAlpha;
        int m_LastHealth = -1;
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
                        UITween.Scale(m_Countdown.transform, Vector3.one * 1.8f, Vector3.one, 0.45f);
                    }
                    m_Timer.text = FormatTime(flow.MatchSeconds);
                    m_Banner.text = "GET READY";
                    break;
                case GameState.Playing:
                    m_Countdown.gameObject.SetActive(false);
                    m_Timer.text = FormatTime(remaining);
                    var tone = flow.EvacCalled ? GameColors.Success : remaining < 60f ? GameColors.Danger : GameColors.Text;
                    m_Timer.color = tone;
                    m_TimerBorder.color = flow.EvacCalled ? new Color(tone.r, tone.g, tone.b, 0.7f)
                        : remaining < 60f ? new Color(tone.r, tone.g, tone.b, 0.4f + 0.3f * Mathf.Sin(Time.time * 6f)) : new Color(1f, 1f, 1f, 0.08f);
                    m_Banner.text = flow.EvacCalled ? "HELICOPTER INBOUND" : "SEND 3 RADIO SIGNALS";
                    int second = Mathf.CeilToInt(remaining);
                    if (second != m_LastSecond)
                    {
                        // The last ten seconds of anything tick visibly.
                        if (m_LastSecond >= 0 && second <= 10) UITween.Punch(m_Timer.transform, 1.15f, 0.3f);
                        m_LastSecond = second;
                    }
                    break;
                case GameState.GameOver:
                    m_Countdown.gameObject.SetActive(false);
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

            m_ServerPanel.SetActive(net.IsServer && !net.IsHost);
            if (m_ServerPanel.activeSelf)
                m_ServerText.text = $"DEDICATED SERVER  ·  {net.ConnectedClientsIds.Count} player(s)  ·  {flow.State}";

            UpdateHurtVignette(local);
            UpdatePause(flow);
            UpdateWaitingBanner(flow, net);
            if (m_DebugPanel.activeSelf) UpdateDebug(net);
        }

        /// <summary>Red screen edges when the local player takes damage; a steady glow while low or downed.</summary>
        void UpdateHurtVignette(PlayerIdentity local)
        {
            float floor = 0f;
            if (local != null && local.TryGetComponent(out PlayerHealth health))
            {
                if (m_LastHealth >= 0 && health.Health < m_LastHealth)
                    m_HurtAlpha = Mathf.Max(m_HurtAlpha, 0.35f + 0.5f * (m_LastHealth - health.Health) / (float)health.MaxHealth * 4f);
                m_LastHealth = health.Health;
                float hp = health.Health / (float)health.MaxHealth;
                floor = !health.IsAlive ? 0.55f : hp < 0.3f ? 0.25f + 0.1f * Mathf.Sin(Time.time * 6f) : 0f;
            }
            else m_LastHealth = -1;

            m_HurtAlpha = Mathf.MoveTowards(m_HurtAlpha, 0f, Time.deltaTime * 1.6f);
            var c = m_HurtVignette.color;
            c.a = Mathf.Clamp01(Mathf.Max(m_HurtAlpha, floor));
            m_HurtVignette.color = c;
            m_HurtVignette.enabled = c.a > 0.01f;
        }

        static Sprite s_VignetteSprite;

        static Sprite VignetteSprite()
        {
            if (s_VignetteSprite != null) return s_VignetteSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                byte a = (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, r)) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            s_VignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return s_VignetteSprite;
        }

        /// <summary>Opens or closes the pause menu (the pause button, Esc, the app going to the background, tests).</summary>
        public void SetPauseMenu(bool open)
        {
            if (m_PauseMenu != null) m_PauseMenu.SetActive(open);
        }

        /// <summary>Solo: the pause menu (or Settings opened from it) really pauses the game.</summary>
        void UpdatePause(GameFlowController flow)
        {
            bool menuOpen = m_PauseMenu.activeSelf || m_Settings.IsOpen;
            bool solo = GameFlowController.CanSoloPause;
            m_PauseNote.text = solo ? "Game paused." : "The match keeps running while this is open.";
            if (!solo) return;
            if (menuOpen && !flow.IsPaused) flow.ServerSetSoloPause(true);
            else if (!menuOpen && flow.IsPaused) flow.ServerSetSoloPause(false);
        }

        /// <summary>Clients: if the host goes quiet (e.g. their phone switched apps), say so instead of freezing silently.</summary>
        void UpdateWaitingBanner(GameFlowController flow, NetworkManager net)
        {
            bool client = net.IsClient && !net.IsServer;
            bool stalled = client && flow.State == GameState.Playing && NetDebug.LastServerStateTime > 0f
                           && Time.realtimeSinceStartup - NetDebug.LastServerStateTime > 2.5f;
            m_WaitingBanner.gameObject.SetActive(stalled);
            if (stalled)
                m_WaitingBanner.text = $"WAITING FOR HOST...  <size=70%><color=#9A968F>{Time.realtimeSinceStartup - NetDebug.LastServerStateTime:0}s</color></size>";
        }

        /// <summary>Phone switching apps: open the menu, and pause right away in solo (before Android suspends us).</summary>
        void OnApplicationPause(bool paused)
        {
            if (!paused || m_PauseMenu == null) return;
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State == GameState.GameOver) return;
            m_PauseMenu.SetActive(true);
            if (GameFlowController.CanSoloPause) flow.ServerSetSoloPause(true);
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            // Esc: closes Settings first (handled by the panel), otherwise toggles the menu.
            if (kb.escapeKey.wasPressedThisFrame && !m_Settings.IsOpen && SettingsPanel.ClosedFrame != Time.frameCount)
                m_PauseMenu.SetActive(!m_PauseMenu.activeSelf);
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
            if (NetDebug.SimulatedConditions != null) m_Builder.Append("Simulated: <color=#FF7A1A>").Append(NetDebug.SimulatedConditions).Append("</color>\n");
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

            m_HurtVignette = UIFactory.Panel(canvas, "HurtVignette", new Color(0.85f, 0.05f, 0.05f, 0f));
            m_HurtVignette.sprite = VignetteSprite();
            m_HurtVignette.raycastTarget = false;
            UIFactory.Stretch(m_HurtVignette.rectTransform);
            m_HurtVignette.enabled = false;

            m_TimerBorder = UIFactory.Panel(canvas, "TimerPill", new Color(1f, 1f, 1f, 0.08f));
            m_TimerBorder.raycastTarget = false;
            UIFactory.Place(m_TimerBorder.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(264f, 100f), new Vector2(0.5f, 1f));
            UIFactory.Shadow(m_TimerBorder.rectTransform, 6f, 0.2f);
            var timerBg = UIFactory.Panel(m_TimerBorder.transform, "Back", new Color(0.05f, 0.055f, 0.06f, 0.9f));
            timerBg.raycastTarget = false;
            UIFactory.Stretch(timerBg.rectTransform, 2f);
            m_Timer = UIFactory.Text(timerBg.transform, "10:00", 62, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            m_Timer.characterSpacing = 4f;
            UIFactory.Place(m_Timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(260f, 68f), new Vector2(0.5f, 1f));
            m_Banner = UIFactory.Text(timerBg.transform, string.Empty, 15, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            m_Banner.characterSpacing = 5f;
            UIFactory.Place(m_Banner.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(260f, 22f), new Vector2(0.5f, 0f));

            m_Countdown = UIFactory.Text(canvas, string.Empty, 220, GameColors.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            m_Countdown.outlineWidth = 0.12f;
            m_Countdown.outlineColor = new Color32(0, 0, 0, 200);
            UIFactory.Place(m_Countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1200f, 260f));

            m_Ping = UIFactory.Text(canvas, string.Empty, 20, GameColors.TextDim, TextAlignmentOptions.TopRight, FontStyles.Bold);
            UIFactory.Place(m_Ping.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(300f, 30f), new Vector2(1f, 1f));

            m_WaitingBanner = UIFactory.Text(canvas, string.Empty, 34, GameColors.Danger, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_WaitingBanner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1000f, 60f));
            m_WaitingBanner.gameObject.SetActive(false);

            var hint = UIFactory.Text(canvas, "ESC menu  ·  F1 network stats", 16, GameColors.TextDim, TextAlignmentOptions.BottomRight);
            hint.gameObject.SetActive(!PlatformInfo.IsMobile);
            UIFactory.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(500f, 24f), new Vector2(1f, 0f));

            // Debug overlay.
            var debug = UIFactory.Panel(canvas, "NetDebug", new Color(0f, 0f, 0f, 0.7f));
            m_DebugPanel = debug.gameObject;
            UIFactory.Place(debug.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(380f, 280f), new Vector2(1f, 0.5f));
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
            var card = UIFactory.Modal(canvas, "PauseMenu", new Vector2(560f, 470f), out m_PauseMenu);
            UIFactory.Vertical(card, 16f, new RectOffset(48, 48, 50, 40), TextAnchor.MiddleCenter);
            var title = UIFactory.Text(card, "PAUSED", 44, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 10f;
            UIFactory.Size(title, 56f);
            m_PauseNote = UIFactory.Text(card, "The match keeps running while this is open.", 19, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(m_PauseNote, 34f);
            UIFactory.Button(card, "RESUME", () => m_PauseMenu.SetActive(false), GameColors.AccentDark);
            UIFactory.Button(card, "SETTINGS", () =>
            {
                m_PauseMenu.SetActive(false);
                m_Settings.Open();
            });
            UIFactory.Button(card, "LEAVE MATCH", Leave, GameColors.Danger);
            m_PauseMenu.SetActive(false);

            // Settings returns to the pause menu when closed.
            m_Settings = SettingsPanel.Create(canvas, () => m_PauseMenu.SetActive(true));

            if (PlatformInfo.IsMobile)
            {
                // No Esc key on a phone (Android's back button still maps to it): a pause button by the timer.
                var pause = UIFactory.Button(canvas, "II", () => m_PauseMenu.SetActive(!m_PauseMenu.activeSelf), new Color(0.09f, 0.1f, 0.11f, 0.85f), 30);
                UIFactory.Place((RectTransform)pause.transform, new Vector2(0.5f, 1f), new Vector2(-200f, -30f), new Vector2(84f, 84f), new Vector2(0.5f, 1f));
                pause.transform.SetSiblingIndex(m_PauseMenu.transform.GetSiblingIndex()); // stays under the menu itself
                TouchControlsView.Create(m_PauseMenu);
            }
            TutorialCoach.TryCreate(); // first match on this device: step-by-step coaching
        }
    }
}
