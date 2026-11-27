using DeadFrequency.Controller.Player;
using DeadFrequency.Model;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>Throw away an unwanted item (like Kitchen Chaos's trash counter).</summary>
    public sealed class Dumpster : Interactable
    {
        public override string GetPrompt(PlayerInteractor player, ItemId held) =>
            held != ItemId.None ? $"Throw away {GameDatabase.Instance.ItemName(held)}" : null;

        public override string GetWorldLabel() => "<b>DUMPSTER</b>";

        public override InteractResult ServerInteract(PlayerInteractor player)
        {
            if (player.Held == ItemId.None) return InteractResult.Unavailable;
            player.ServerSetHeld(ItemId.None);
            return InteractResult.Ok;
        }
    }
}
