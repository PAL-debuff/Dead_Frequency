using DeadFrequency.Model;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Implemented by player components whose state must survive a disconnect. The server saves into
    /// the player's <see cref="PlayerSession"/> when the player object despawns, and restores it when
    /// the player reconnects and is spawned again.
    /// </summary>
    public interface IPersistentPlayerState
    {
        void SaveTo(PlayerSession session);
        void RestoreFrom(PlayerSession session);
    }
}
