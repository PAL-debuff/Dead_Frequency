using System.Collections.Generic;
using DeadFrequency.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadFrequency.Network
{
    /// <summary>
    /// Server only. When all clients finish loading a scene, spawns that scene's controller
    /// (LobbyController or GameFlowController). Spawning them dynamically, instead of placing them
    /// in the scene, keeps a single code path for host, dedicated server and late joiners.
    /// </summary>
    [RequireComponent(typeof(ConnectionManager))]
    public sealed class NetworkSceneDirector : MonoBehaviour
    {
        [SerializeField] NetworkObject m_LobbyControllerPrefab;
        [SerializeField] NetworkObject m_GameFlowPrefab;

        ConnectionManager m_Connection;
        NetworkManager m_Net;
        bool m_Hooked;

        void Awake()
        {
            m_Connection = GetComponent<ConnectionManager>();
            m_Net = GetComponent<NetworkManager>();
            m_Net.OnServerStarted += HandleServerStarted;
        }

        void OnDestroy()
        {
            if (m_Net == null) return;
            m_Net.OnServerStarted -= HandleServerStarted;
            if (m_Hooked && m_Net.SceneManager != null)
                m_Net.SceneManager.OnLoadEventCompleted -= HandleLoadCompleted;
        }

        void HandleServerStarted()
        {
            if (m_Hooked) return;
            m_Net.SceneManager.OnLoadEventCompleted += HandleLoadCompleted;
            m_Hooked = true;
        }

        void HandleLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (!m_Net.IsServer) return;

            foreach (var id in timedOut)
                Debug.LogWarning($"[Server] Client {id} timed out loading {sceneName}");

            if (sceneName == GameConstants.Scenes.Lobby)
            {
                m_Connection.MatchInProgress = false;
                SpawnController(m_LobbyControllerPrefab);
            }
            else if (sceneName == GameConstants.Scenes.Game)
            {
                m_Connection.MatchInProgress = true;
                SpawnController(m_GameFlowPrefab);
            }
        }

        static void SpawnController(NetworkObject prefab)
        {
            if (prefab == null) return;
            var instance = Instantiate(prefab);
            instance.Spawn(destroyWithScene: true);
        }
    }
}
