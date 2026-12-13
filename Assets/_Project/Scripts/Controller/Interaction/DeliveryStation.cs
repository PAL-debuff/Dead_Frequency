using System.Collections.Generic;
using System.Text;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// A delivery counter (radio tower, generator, medical tent, armory). It holds no state of its own:
    /// the active order and which slots are filled live in <see cref="OrderManager"/>'s NetworkList,
    /// the single source of truth. Recipe validation happens on the server.
    /// </summary>
    public sealed class DeliveryStation : Interactable
    {
        public static readonly List<DeliveryStation> Stations = new();

        [SerializeField] StationType m_Station;
        [SerializeField] Transform m_InteractPoint;

        readonly StringBuilder m_Builder = new();

        public StationType Station => m_Station;
        public override Vector3 InteractPoint => m_InteractPoint != null ? m_InteractPoint.position : transform.position;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Stations.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            Stations.Remove(this);
        }

        public static DeliveryStation Find(StationType type)
        {
            foreach (var s in Stations)
                if (s.m_Station == type) return s;
            return null;
        }

        public static string StationName(StationType type) => type switch
        {
            StationType.Radio => "RADIO TOWER",
            StationType.Generator => "GENERATOR",
            StationType.MedTent => "MEDICAL TENT",
            _ => "ARMORY",
        };

        public override string GetPrompt(PlayerInteractor player, ItemId held)
        {
            var orders = OrderManager.Instance;
            if (held == ItemId.None || orders == null || !orders.TryGetOrder(m_Station, out _)) return null;
            return $"Deliver {GameDatabase.Instance.ItemName(held)} to {StationName(m_Station).ToLowerInvariant()}";
        }

        public override InteractResult ServerInteract(PlayerInteractor player)
        {
            var orders = OrderManager.Instance;
            return orders != null ? orders.ServerDeliver(m_Station, player) : InteractResult.Unavailable;
        }

        public override string GetWorldLabel()
        {
            m_Builder.Clear();
            var orders = OrderManager.Instance;
            OrderState order = default;
            bool open = orders != null && orders.TryGetOrder(m_Station, out order);
            // Idle stations stay quiet (dim name only); an open request is bright and lists its parts.
            m_Builder.Append(open ? "<b>" : "<b><color=#B9B3A8>").Append(StationName(m_Station)).Append(open ? "</b>" : "</color></b>");
            if (open)
            {
                m_Builder.Append("\n<size=70%>");
                OrderManager.AppendRecipe(m_Builder, order);
                m_Builder.Append("</size>");
            }
            else if (m_Station == StationType.Generator && orders != null && orders.TurretsActive)
                m_Builder.Append("\n<size=70%><color=#5DD16B>ONLINE</color></size>");
            return m_Builder.ToString();
        }
    }
}
