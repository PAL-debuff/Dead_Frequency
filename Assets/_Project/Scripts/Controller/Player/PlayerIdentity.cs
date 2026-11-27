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

            // Remember where the player was so a reconnect puts them back in the same place.
            if (IsServer && ConnectionManager.Instance != null)
            {
                var session = ConnectionManager.Instance.Sessions.GetByToken(FindToken());
                if (session != null) session.LastPosition = transform.position;
            }
        }

        string FindToken()
        {
            foreach (var s in ConnectionManager.Instance.Sessions.All)
                if (s.ClientId == OwnerClientId) return s.Token;
            return null;
        }
    }
}
