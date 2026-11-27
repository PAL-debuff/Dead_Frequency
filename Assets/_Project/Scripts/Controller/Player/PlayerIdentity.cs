using System;
using System.Collections.Generic;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Who this player is (name, colour, character). Written once by the server before spawn,
    /// so it costs nothing after the spawn message.
    /// </summary>
    public sealed class PlayerIdentity : NetworkBehaviour
    {
        static readonly List<PlayerIdentity> s_All = new();

        public static IReadOnlyList<PlayerIdentity> All => s_All;
        public static PlayerIdentity Local { get; private set; }
        public static event Action<PlayerIdentity> LocalPlayerSpawned;

        [SerializeField] Transform m_CameraTarget;

        public readonly NetworkVariable<FixedString64Bytes> DisplayName = new();
        public readonly NetworkVariable<byte> ColorIndex = new();
        public readonly NetworkVariable<CharacterId> Character = new();

        public Transform CameraTarget => m_CameraTarget != null ? m_CameraTarget : transform;

        public void ServerInitialize(PlayerSession session)
        {
            DisplayName.Value = session.PlayerName;
            ColorIndex.Value = (byte)session.ColorIndex;
            Character.Value = session.Character;
        }

        public override void OnNetworkSpawn()
        {
            s_All.Add(this);
            name = $"Player [{DisplayName.Value}] (client {OwnerClientId})";

            // Reconnect: restore everything the player had when they dropped.
            if (IsServer)
            {
                var session = FindSession();
                if (session != null && session.HasSavedState)
                    foreach (var state in GetComponents<IPersistentPlayerState>()) state.RestoreFrom(session);
            }

            if (IsOwner)
            {
                Local = this;
                LocalPlayerSpawned?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            s_All.Remove(this);
            if (Local == this) Local = null;

            // Save progress so a reconnect within the grace window gets it back.
            if (IsServer && ConnectionManager.Instance != null)
            {
                var session = FindSession();
                if (session == null) return;
                session.LastPosition = transform.position;
                foreach (var state in GetComponents<IPersistentPlayerState>()) state.SaveTo(session);
                session.HasSavedState = true;
            }
        }

        PlayerSession FindSession()
        {
            // Search by client id rather than the registry's client map: by the time the player object
            // despawns after a disconnect, the client id may already be unbound from the session.
            foreach (var s in ConnectionManager.Instance.Sessions.All)
                if (s.ClientId == OwnerClientId) return s;
            return null;
        }
    }
}
