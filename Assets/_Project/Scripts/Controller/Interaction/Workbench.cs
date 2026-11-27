using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// Processing station (like a cutting counter): place a raw item with E, hold F to craft it, then
    /// take the result with E. Contents and progress are server-owned NetworkVariables. Progress is
    /// quantised to a byte and only changes while someone is crafting.
    /// </summary>
    public sealed class Workbench : Interactable
    {
        [SerializeField] Renderer m_ContentsRenderer;

        readonly NetworkVariable<ItemId> m_Contents = new();
        readonly NetworkVariable<byte> m_Progress = new();

        float m_ServerProgress;
        MaterialPropertyBlock m_Block;
        ItemId m_ShownContents = (ItemId)255;
        bool m_LocallyHidden;

        public ItemId Contents => m_Contents.Value;
        public override float HoldProgress => m_Progress.Value / 255f;

        ItemDefinition ContentsDef => GameDatabase.Instance.GetItem(m_Contents.Value);

        void Update()
        {
            // View: show what is on the bench.
            var shown = m_LocallyHidden ? ItemId.None : m_Contents.Value;
            if (shown == m_ShownContents || m_ContentsRenderer == null) return;
            m_ShownContents = shown;
            var def = GameDatabase.Instance.GetItem(shown);
            m_ContentsRenderer.gameObject.SetActive(def != null);
            if (def == null) return;
            m_Block ??= new MaterialPropertyBlock();
            m_ContentsRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor("_BaseColor", def.Color);
            m_ContentsRenderer.SetPropertyBlock(m_Block);
            m_ContentsRenderer.transform.localScale = def.Size;
        }

        public override string GetPrompt(PlayerInteractor player, ItemId held)
        {
            var db = GameDatabase.Instance;
            if (m_Contents.Value == ItemId.None)
            {
                var def = db.GetItem(held);
                return def != null && def.CanProcess ? $"Place {def.DisplayName} on workbench" : null;
            }
            return held == ItemId.None ? $"Take {db.ItemName(m_Contents.Value)}" : null;
        }

        public override string GetHoldPrompt(PlayerInteractor player, ItemId held)
        {
            var def = ContentsDef;
            return def != null && def.CanProcess ? $"Hold F to craft {GameDatabase.Instance.ItemName(def.ProcessesInto)}" : null;
        }

        public override ItemId PredictPickup(ItemId held) => held == ItemId.None ? m_Contents.Value : ItemId.None;

        public override void SetLocallyHidden(bool hidden) => m_LocallyHidden = hidden;

        public override string GetWorldLabel()
        {
            var def = ContentsDef;
            if (def == null) return "<b>WORKBENCH</b>\n<size=70%>Scrap Metal > Antenna   Gunpowder > Ammo Box</size>";
            return def.CanProcess
                ? $"<b>WORKBENCH</b>\n<size=70%>{def.DisplayName}  {Mathf.RoundToInt(HoldProgress * 100f)}%</size>"
                : $"<b>WORKBENCH</b>\n<size=70%><color=#5DD16B>{def.DisplayName} ready</color></size>";
        }

        // ------------------------------------------------------------------ server

        public override InteractResult ServerInteract(PlayerInteractor player)
        {
            if (m_Contents.Value == ItemId.None)
            {
                var def = GameDatabase.Instance.GetItem(player.Held);
                if (def == null) return InteractResult.Unavailable;
                if (!def.CanProcess) return InteractResult.WrongItem;
                m_Contents.Value = player.Held;
                player.ServerSetHeld(ItemId.None);
                SetProgress(0f);
                return InteractResult.Ok;
            }

            if (player.Held != ItemId.None) return InteractResult.HandsFull;
            player.ServerSetHeld(m_Contents.Value);
            m_Contents.Value = ItemId.None;
            SetProgress(0f);
            return InteractResult.Ok;
        }

        public override bool ServerCanHold(PlayerInteractor player)
        {
            var def = ContentsDef;
            return def != null && def.CanProcess;
        }

        public override void ServerHoldTick(PlayerInteractor player, float deltaTime)
        {
            var def = ContentsDef;
            float speed = player.Character == CharacterId.Engineer ? 2f : 1f;
            SetProgress(m_ServerProgress + deltaTime * speed / Mathf.Max(0.1f, def.ProcessSeconds));
            if (m_ServerProgress < 1f) return;
            m_Contents.Value = def.ProcessesInto;
            SetProgress(0f);
        }

        void SetProgress(float value)
        {
            m_ServerProgress = Mathf.Clamp01(value);
            m_Progress.Value = (byte)Mathf.RoundToInt(m_ServerProgress * 255f);
        }
    }
}
