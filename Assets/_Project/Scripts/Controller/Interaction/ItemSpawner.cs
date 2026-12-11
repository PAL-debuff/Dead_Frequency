using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// Server-side item generator (gas pump, pharmacy shelf, car wreck...). Keeps each shelf slot
    /// stocked with a pooled <see cref="WorldItem"/>, restocking a random delay after it is taken.
    /// </summary>
    public sealed class ItemSpawner : NetworkBehaviour
    {
        [SerializeField] string m_DisplayName = "Supplies";
        [SerializeField] ItemId[] m_Items = { ItemId.Battery };
        [SerializeField] Transform[] m_Slots;
        [SerializeField] Vector2 m_RestockSeconds = new Vector2(8f, 14f);

        WorldItem[] m_Occupants;
        float[] m_NextSpawn;

        public string DisplayName => m_DisplayName;

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                enabled = false;
                return;
            }
            m_Occupants = new WorldItem[m_Slots.Length];
            m_NextSpawn = new float[m_Slots.Length];
            for (int i = 0; i < m_Slots.Length; i++) m_NextSpawn[i] = Time.time + Random.Range(0.5f, 3f);
        }

        void Update()
        {
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing || ItemService.Instance == null) return;

            for (int i = 0; i < m_Slots.Length; i++)
            {
                if (m_Occupants[i] != null && m_Occupants[i].IsSpawned) continue;
                m_Occupants[i] = null;
                if (Time.time < m_NextSpawn[i]) continue;
                var item = m_Items[Random.Range(0, m_Items.Length)];
                m_Occupants[i] = ItemService.Instance.ServerSpawn(item, m_Slots[i].position, this, i, 0f);
            }
        }

        public void ServerOnTaken(int slot)
        {
            if (slot < 0 || slot >= m_Occupants.Length) return;
            m_Occupants[slot] = null;
            m_NextSpawn[slot] = Time.time + Random.Range(m_RestockSeconds.x, m_RestockSeconds.y);
        }
    }
}
