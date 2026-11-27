using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Network
{
    /// <summary>
    /// Network object pooling. Registers an <see cref="INetworkPrefabInstanceHandler"/> per prefab so that
    /// Netcode reuses inactive instances instead of Instantiate/Destroy, on the server (Get + Spawn,
    /// Despawn returns to the pool) and on every client (spawn/despawn messages go through the handler).
    /// Lives in the Game scene, so handlers are registered before any pooled object is spawned.
    /// </summary>
    public sealed class NetworkObjectPool : MonoBehaviour
    {
        [Serializable]
        public struct PoolConfig
        {
            public GameObject Prefab;
            public int Prewarm;
        }

        public static NetworkObjectPool Instance { get; private set; }

        [SerializeField] List<PoolConfig> m_Pools = new();

        readonly Dictionary<GameObject, Stack<NetworkObject>> m_Free = new();
        readonly List<GameObject> m_Registered = new();

        public int CreatedCount { get; private set; }

        void Awake()
        {
            Instance = this;
            var net = NetworkManager.Singleton;
            if (net == null) return;

            foreach (var config in m_Pools)
            {
                if (config.Prefab == null || m_Free.ContainsKey(config.Prefab)) continue;
                var stack = new Stack<NetworkObject>(config.Prewarm);
                m_Free.Add(config.Prefab, stack);
                for (int i = 0; i < config.Prewarm; i++) stack.Push(Create(config.Prefab));
                net.PrefabHandler.AddHandler(config.Prefab, new Handler(config.Prefab, this));
                m_Registered.Add(config.Prefab);
            }
        }

        void OnDestroy()
        {
            var net = NetworkManager.Singleton;
            if (net != null && net.PrefabHandler != null)
                foreach (var prefab in m_Registered) net.PrefabHandler.RemoveHandler(prefab);
            m_Registered.Clear();
            if (Instance == this) Instance = null;
        }

        /// <summary>Server: take an instance, position it and activate it. Call Spawn() on the result.</summary>
        public NetworkObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!m_Free.TryGetValue(prefab, out var stack))
                throw new InvalidOperationException($"Prefab {prefab.name} is not pooled");

            var instance = stack.Count > 0 ? stack.Pop() : Create(prefab);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.gameObject.SetActive(true);
            return instance;
        }

        void Return(GameObject prefab, NetworkObject instance)
        {
            instance.gameObject.SetActive(false);
            m_Free[prefab].Push(instance);
        }

        NetworkObject Create(GameObject prefab)
        {
            var go = Instantiate(prefab);
            go.SetActive(false);
            CreatedCount++;
            return go.GetComponent<NetworkObject>();
        }

        sealed class Handler : INetworkPrefabInstanceHandler
        {
            readonly GameObject m_Prefab;
            readonly NetworkObjectPool m_Pool;

            public Handler(GameObject prefab, NetworkObjectPool pool)
            {
                m_Prefab = prefab;
                m_Pool = pool;
            }

            public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation) =>
                m_Pool.Get(m_Prefab, position, rotation);

            public void Destroy(NetworkObject networkObject) => m_Pool.Return(m_Prefab, networkObject);
        }
    }
}
