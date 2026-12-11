using System;
using Unity.Collections;
using Unity.Netcode;

namespace DeadFrequency.Model
{
    /// <summary>One row of the lobby, replicated through a NetworkList owned by the server.</summary>
    public struct LobbyPlayerState : INetworkSerializable, IEquatable<LobbyPlayerState>
    {
        public ulong ClientId;
        public FixedString64Bytes Name;
        public byte ColorIndex;
        public CharacterId Character;
        public bool IsReady;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref Character);
            serializer.SerializeValue(ref IsReady);
        }

        public bool Equals(LobbyPlayerState other) =>
            ClientId == other.ClientId && Name.Equals(other.Name) && ColorIndex == other.ColorIndex &&
            Character == other.Character && IsReady == other.IsReady;

        public override bool Equals(object obj) => obj is LobbyPlayerState other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ClientId, Name, ColorIndex, (byte)Character, IsReady);
    }
}
