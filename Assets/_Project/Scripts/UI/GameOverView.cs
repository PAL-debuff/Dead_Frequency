using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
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
    /// same result and stats for everyone. The host can return everyone to the lobby.
    /// </summary>
    public sealed class GameOverView : MonoBehaviour
    {
        GameObject m_Root;
        TextMeshProUGUI m_Title;
        TextMeshProUGUI m_Subtitle;
        TextMeshProUGUI m_Table;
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
            if (show && !m_Root.activeSelf) m_ShownAt = Time.time;
            m_Root.SetActive(show);
            if (!show) return;

            bool victory = flow.Result == MatchResult.Victory;
            m_Title.text = victory ? "EVACUATED" : "OVERRUN";
            m_Title.color = victory ? GameColors.Success : GameColors.Danger;
            int seconds = Mathf.RoundToInt(flow.SurvivedSeconds);
            int level = TeamProgression.Instance != null ? TeamProgression.Instance.Level : 1;
            string reason = flow.EndReason switch
            {
                MatchEndReason.Evacuated => "The helicopter got you out.",
                MatchEndReason.AllDown => "Every survivor went down.",
                MatchEndReason.NoSignal => "The radio never reached anyone. Nobody came.",
                MatchEndReason.MissedEvac => "Nobody made it to the helipad in time.",
                MatchEndReason.Abandoned => "Everyone left the match.",
                _ => string.Empty,
            };
            int signals = Controller.Interaction.OrderManager.Instance != null ? Controller.Interaction.OrderManager.Instance.Signals : 0;
            m_Subtitle.text = $"{reason}\nSurvived {seconds / 60:00}:{seconds % 60:00}   ·   Team level {level}   ·   Signals {signals}/3";

            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#9A968F><b>SURVIVOR</b><pos=46%><b>KILLS</b><pos=66%><b>DAMAGE</b><pos=86%><b>STATUS</b></color>\n");
            foreach (var p in PlayerIdentity.All)
            {
                var stats = p.GetComponent<PlayerStats>();
                var health = p.GetComponent<PlayerHealth>();
                string color = GameColors.ToHex(GameColors.Player(p.ColorIndex.Value));
                string status = health.Life == PlayerLifeState.Alive ? "<color=#5DD16B>ALIVE</color>" : "<color=#E5413A>DOWN</color>";
                sb.Append($"<color=#{color}>{p.DisplayName.Value}</color><pos=46%>{stats.Kills}<pos=66%>{stats.DamageDealt}<pos=86%>{status}\n");
            }
            m_Table.text = sb.ToString();

            var net = NetworkManager.Singleton;
            bool isHost = net != null && net.IsHost;
            m_ReturnButton.gameObject.SetActive(isHost);
            m_ReturnButton.interactable = Time.time - m_ShownAt > 1.5f; // avoid instant accidental clicks
            m_Footer.text = isHost ? string.Empty
                : net != null && net.IsServer ? $"Returning to lobby in {Mathf.CeilToInt(flow.SecondsRemaining)}s"
                : "Waiting for the host to return to the lobby...";
        }

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("GameOverCanvas", 20).transform;
            var card = UIFactory.Modal(canvas, "GameOver", new Vector2(1000f, 640f), out m_Root);
            UIFactory.Vertical(card, 14f, new RectOffset(56, 56, 48, 40), TextAnchor.UpperCenter);

            m_Title = UIFactory.Text(card, string.Empty, 96, GameColors.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Size(m_Title, 110f);
            m_Subtitle = UIFactory.Text(card, string.Empty, 26, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(m_Subtitle, 76f);
            m_Table = UIFactory.Text(card, string.Empty, 26, GameColors.Text);
            m_Table.richText = true;
            UIFactory.Size(m_Table, 200f);
            m_Footer = UIFactory.Text(card, string.Empty, 22, GameColors.TextDim, TextAlignmentOptions.Center);
            UIFactory.Size(m_Footer, 32f);

            var buttons = UIFactory.Rect("Buttons", card);
            UIFactory.Size(buttons, 64f);
            UIFactory.Horizontal(buttons, 16f).childForceExpandWidth = true;
            m_ReturnButton = UIFactory.Button(buttons, "RETURN TO LOBBY", () => GameFlowController.Instance?.RequestReturnToLobbyRpc(), GameColors.AccentDark);
            UIFactory.Button(buttons, "LEAVE", () => ConnectionManager.Instance.LeaveToMainMenu());
            m_Root.SetActive(false);
        }
    }
}
