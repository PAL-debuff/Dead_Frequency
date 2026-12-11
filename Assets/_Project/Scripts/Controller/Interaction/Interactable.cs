using System.Collections.Generic;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// Base class for every networked thing a player can interact with: items, spawn shelves,
    /// the workbench, delivery stations, the dumpster and downed teammates.
    ///
    /// Clients use the Get*Prompt methods only to choose a target and show a hint. Every action is
    /// sent to the server as a request (<see cref="PlayerInteractor"/>), and the server re-checks
    /// distance and rules in <see cref="ServerInteract"/> / <see cref="ServerHoldTick"/>.
    /// </summary>
    public abstract class Interactable : NetworkBehaviour
    {
        public static readonly List<Interactable> All = new();

        [SerializeField] float m_Radius = 2f;

        public float Radius => m_Radius;
        public virtual Vector3 InteractPoint => transform.position;

        public override void OnNetworkSpawn() => All.Add(this);
        public override void OnNetworkDespawn() => All.Remove(this);

        /// <summary>Text for the E action with the given held item, or null if E does nothing here.</summary>
        public abstract string GetPrompt(PlayerInteractor player, ItemId held);

        /// <summary>Text for the hold-F action, or null if there is none.</summary>
        public virtual string GetHoldPrompt(PlayerInteractor player, ItemId held) => null;

        /// <summary>Hold progress 0..1 to display, if any.</summary>
        public virtual float HoldProgress => 0f;

        /// <summary>Floating label above the object (station status etc.), or null.</summary>
        public virtual string GetWorldLabel() => null;

        /// <summary>For client-side prediction: which item pressing E would put in empty hands.</summary>
        public virtual ItemId PredictPickup(ItemId held) => ItemId.None;

        /// <summary>Client: hide the object locally while a predicted pickup waits for the server.</summary>
        public virtual void SetLocallyHidden(bool hidden) { }

        // ------------------------------------------------------------------ server

        public abstract InteractResult ServerInteract(PlayerInteractor player);
        public virtual bool ServerCanHold(PlayerInteractor player) => false;
        public virtual void ServerHoldTick(PlayerInteractor player, float deltaTime) { }
        public virtual void ServerHoldReleased(PlayerInteractor player) { }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
