using System.Collections.Generic;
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

        // ---- Match progress, saved when the player object despawns and restored on reconnect.
        public bool HasSpawnedInMatch;
        public bool HasSavedState;
        public Vector3 LastPosition;
        public int Health;
        public int MaxHealth;
        public PlayerLifeState LifeState;
        public readonly List<WeaponSlot> Weapons = new();
        public readonly List<PassiveSlot> Passives = new();
        public int PendingUpgrades;
        public ItemId HeldItem;
        public int Kills;
        public int DamageDealt;

        public void ResetMatchProgress()
        {
            HasSpawnedInMatch = false;
            HasSavedState = false;
            LastPosition = Vector3.zero;
            Health = MaxHealth = 0;
            LifeState = PlayerLifeState.Alive;
            Weapons.Clear();
            Passives.Clear();
            PendingUpgrades = 0;
            HeldItem = ItemId.None;
            Kills = 0;
            DamageDealt = 0;
        }
    }
}
