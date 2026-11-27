using DeadFrequency.Controller.Interaction;
using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Makes a downed player interactable: a teammate holds F nearby for 3 s (1.5 s as the Medic) to
    /// revive them. Progress is replicated through <see cref="PlayerHealth"/>, and bleed-out pauses
    /// while someone is reviving.
    /// </summary>
    public sealed class PlayerRevive : Interactable
    {
        const float ReviveSeconds = 3f;

        PlayerHealth m_Health;
        PlayerIdentity m_Identity;
        float m_Progress;
        int m_Revivers;

        public override float HoldProgress => m_Health.ReviveProgress;

        void Awake()
        {
            m_Health = GetComponent<PlayerHealth>();
            m_Identity = GetComponent<PlayerIdentity>();
        }

        public override string GetPrompt(PlayerInteractor player, ItemId held) => null;

        public override string GetHoldPrompt(PlayerInteractor player, ItemId held) =>
            m_Health.Life == PlayerLifeState.Downed ? $"Hold F to revive {m_Identity.DisplayName.Value}" : null;

        public override InteractResult ServerInteract(PlayerInteractor player) => InteractResult.Unavailable;

        public override bool ServerCanHold(PlayerInteractor player) => m_Health.Life == PlayerLifeState.Downed;

        public override void ServerHoldTick(PlayerInteractor player, float deltaTime)
        {
            float speed = player.Character == CharacterId.Medic ? 2f : 1f;
            m_Progress = Mathf.Min(1f, m_Progress + deltaTime * speed / ReviveSeconds);
            m_Health.ServerSetReviveProgress(m_Progress);
            if (m_Progress < 1f) return;

            m_Progress = 0f;
            m_Health.ServerSetReviveProgress(0f);
            m_Health.ServerRevive(0.4f);
            OrderManager.Instance?.BroadcastToast(ToastType.PlayerRevived, m_Identity.ColorIndex.Value);
        }

        public override void ServerHoldReleased(PlayerInteractor player)
        {
            m_Progress = 0f;
            m_Health.ServerSetReviveProgress(0f);
        }
    }
}
