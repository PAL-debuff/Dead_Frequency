using UnityEngine;

namespace DeadFrequency.Model
{
    /// <summary>
    /// Server-side record of one player. It outlives the network connection so a player who drops
    /// can reconnect and get their progress back (see <see cref="PlayerSessionRegistry"/>).
    /// </summary>
    public sealed class PlayerSession
    {
        public string Token;
        public ulong ClientId;
        public string PlayerName;
        public int ColorIndex;
        public CharacterId Character;

        public bool IsConnected;
        public float DisconnectedAt;

        // Match progress, restored on reconnect. More fields (level, weapons, HP) are added with gameplay.
        public bool HasSpawnedInMatch;
        public Vector3 LastPosition;

        public void ResetMatchProgress()
        {
            HasSpawnedInMatch = false;
            LastPosition = Vector3.zero;
        }
    }
}
