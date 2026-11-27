using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>Server helper that spawns pooled <see cref="WorldItem"/>s (on shelves or dropped on the ground).</summary>
    public sealed class ItemService : MonoBehaviour
    {
        public const float LooseItemLifetime = 45f;

        public static ItemService Instance { get; private set; }

        [SerializeField] NetworkObject m_WorldItemPrefab;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public WorldItem ServerSpawn(ItemId item, Vector3 position, ItemSpawner spawner, int slot, float lifetime)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || m_WorldItemPrefab == null || item == ItemId.None) return null;
            var instance = pool.Get(m_WorldItemPrefab.gameObject, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var worldItem = instance.GetComponent<WorldItem>();
            worldItem.ServerSetup(item, spawner, slot, lifetime);
            instance.Spawn(true);
            return worldItem;
        }

        public WorldItem ServerSpawnLoose(ItemId item, Vector3 position)
        {
            position.y = 0f;
            return ServerSpawn(item, position, null, -1, LooseItemLifetime);
        }
    }
}
