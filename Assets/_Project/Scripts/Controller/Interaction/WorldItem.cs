using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// A supply lying on a shelf or on the ground. Pooled network object; the item type is written once
    /// before spawn and the position comes with the spawn message (no transform sync).
    /// Picking it up despawns it, and the item continues as the carrier's replicated held-item byte.
    /// </summary>
    public sealed class WorldItem : Interactable
    {
        [SerializeField] Transform m_Visual;
        [SerializeField] Renderer m_Renderer;
        [SerializeField] TMP_Text m_Label;

        readonly NetworkVariable<ItemId> m_Item = new();

        ItemSpawner m_Spawner; // server
        int m_SpawnerSlot;
        float m_DespawnAt;
        float m_Phase;
        MaterialPropertyBlock m_Block;

        public ItemId Item => m_Item.Value;

        public void ServerSetup(ItemId item, ItemSpawner spawner, int slot, float lifetime)
        {
            m_Item.Value = item;
            m_Spawner = spawner;
            m_SpawnerSlot = slot;
            m_DespawnAt = lifetime > 0f ? Time.time + lifetime : 0f;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            m_Phase = Random.value * 6f;
            SetLocallyHidden(false);
            ApplyVisual();
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            m_Spawner = null;
            SetLocallyHidden(false);
        }

        void ApplyVisual()
        {
            var def = GameDatabase.Instance.GetItem(m_Item.Value);
            if (def == null) return;
            m_Block ??= new MaterialPropertyBlock();
            if (m_Renderer != null)
            {
                m_Renderer.GetPropertyBlock(m_Block);
                m_Block.SetColor("_BaseColor", def.Color);
                m_Block.SetColor("_EmissionColor", def.Color * 0.35f);
                m_Renderer.SetPropertyBlock(m_Block);
                m_Renderer.transform.localScale = def.Size;
            }
            if (m_Label != null) m_Label.text = def.DisplayName;
        }

        void Update()
        {
            if (IsServer && m_DespawnAt > 0f && Time.time >= m_DespawnAt && IsSpawned)
            {
                NetworkObject.Despawn(true);
                return;
            }

            if (m_Visual == null) return;
            m_Phase += Time.deltaTime * 2f;
            m_Visual.localPosition = new Vector3(0f, 0.35f + Mathf.Sin(m_Phase) * 0.06f, 0f);
            m_Visual.localRotation = Quaternion.Euler(0f, m_Phase * 30f, 0f);
        }

        // ------------------------------------------------------------------ interaction

        public override string GetPrompt(PlayerInteractor player, ItemId held) =>
            held == ItemId.None ? $"Pick up {GameDatabase.Instance.ItemName(m_Item.Value)}" : null;

        public override ItemId PredictPickup(ItemId held) => held == ItemId.None ? m_Item.Value : ItemId.None;

        public override void SetLocallyHidden(bool hidden)
        {
            if (m_Visual != null) m_Visual.gameObject.SetActive(!hidden);
            if (m_Label != null) m_Label.gameObject.SetActive(!hidden);
        }

        public override InteractResult ServerInteract(PlayerInteractor player)
        {
            if (player.Held != ItemId.None) return InteractResult.HandsFull;
            player.ServerSetHeld(m_Item.Value);
            if (m_Spawner != null) m_Spawner.ServerOnTaken(m_SpawnerSlot);
            NetworkObject.Despawn(true); // back to the pool on every peer
            return InteractResult.Ok;
        }
    }
}
