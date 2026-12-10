using System;
using System.Collections.Generic;
using System.Text;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Interaction
{
    /// <summary>
    /// Server-authoritative orders (the "recipes" of this game).
    /// The radio always wants its next signal recipe; side orders for the generator, medical tent and
    /// armory appear over time and fail after 90 s. Order progress (which recipe slots are filled) is
    /// a bitmask inside the replicated <see cref="OrderState"/>, so the whole order board is one small
    /// NetworkList. Three radio signals call the evac helicopter.
    /// </summary>
    public sealed class OrderManager : NetworkBehaviour
    {
        public const int SignalsRequired = 3;
        const float SideOrderSeconds = 90f;
        const int MaxSideOrders = 2;
        const float TurretSeconds = 60f;

        public static OrderManager Instance { get; private set; }
        public static event Action<ToastType, byte> ToastReceived;

        NetworkList<OrderState> m_Orders;
        readonly NetworkVariable<byte> m_Signals = new();
        readonly NetworkVariable<double> m_TurretsUntil = new();

        float m_NextSideOrder;
        float m_NextRadioOrder;

        public NetworkList<OrderState> Orders => m_Orders;
        public int Signals => m_Signals.Value;
        public bool TurretsActive => IsSpawned && NetworkManager.ServerTime.Time < m_TurretsUntil.Value;
        public float TurretsRemaining => IsSpawned ? Mathf.Max(0f, (float)(m_TurretsUntil.Value - NetworkManager.ServerTime.Time)) : 0f;

        void Awake() => m_Orders = new NetworkList<OrderState>();

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                m_NextRadioOrder = 0f;
                m_NextSideOrder = Time.time + 25f;
                GameFlowController.ServerDeadlinesShifted += HandleDeadlinesShifted;
            }
        }

        public override void OnNetworkDespawn()
        {
            GameFlowController.ServerDeadlinesShifted -= HandleDeadlinesShifted;
            if (Instance == this) Instance = null;
        }

        public override void OnDestroy()
        {
            m_Orders?.Dispose();
            base.OnDestroy();
        }

        public bool TryGetOrder(StationType station, out OrderState order)
        {
            foreach (var o in m_Orders)
                if (o.Station == station)
                {
                    order = o;
                    return true;
                }
            order = default;
            return false;
        }

        // ------------------------------------------------------------------ server

        /// <summary>After a solo pause: order timers and the turret window resume where they left off.</summary>
        void HandleDeadlinesShifted(double delta)
        {
            if (m_TurretsUntil.Value > 0) m_TurretsUntil.Value += delta;
            for (int i = 0; i < m_Orders.Count; i++)
            {
                var order = m_Orders[i];
                if (order.ExpiresAt <= 0) continue; // radio orders never expire
                order.ExpiresAt += delta;
                m_Orders[i] = order;
            }
        }

        void Update()
        {
            if (!IsServer) return;
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing) return;
            double now = NetworkManager.ServerTime.Time;

            if (m_Signals.Value < SignalsRequired && !TryGetOrder(StationType.Radio, out _) && Time.time >= m_NextRadioOrder)
                AddOrder(StationType.Radio, 0);

            if (Time.time >= m_NextSideOrder && CountSideOrders() < MaxSideOrders)
            {
                m_NextSideOrder = Time.time + UnityEngine.Random.Range(30f, 45f);
                var station = PickFreeSideStation();
                if (station.HasValue)
                {
                    AddOrder(station.Value, now + SideOrderSeconds);
                    BroadcastToast(ToastType.NewOrder, (byte)station.Value);
                }
            }

            for (int i = m_Orders.Count - 1; i >= 0; i--)
            {
                var o = m_Orders[i];
                if (o.ExpiresAt <= 0 || now < o.ExpiresAt) continue;
                m_Orders.RemoveAt(i);
                BroadcastToast(ToastType.OrderFailed, (byte)o.Station);
                // Failing an order makes noise: a horde comes for the station.
                var where = DeliveryStation.Find(o.Station);
                if (where != null) WaveDirector.Instance?.ServerSpawnHorde(where.transform.position, 8);
            }
        }

        int CountSideOrders()
        {
            int n = 0;
            foreach (var o in m_Orders)
                if (o.Station != StationType.Radio) n++;
            return n;
        }

        StationType? PickFreeSideStation()
        {
            var free = new List<StationType>();
            foreach (StationType s in new[] { StationType.Generator, StationType.MedTent, StationType.Armory })
                if (!TryGetOrder(s, out _) && !(s == StationType.Generator && TurretsActive)) free.Add(s);
            if (free.Count == 0) return null;
            return free[UnityEngine.Random.Range(0, free.Count)];
        }

        void AddOrder(StationType station, double expiresAt)
        {
            var recipes = GameDatabase.Instance.Recipes;
            var candidates = new List<int>();
            for (int i = 0; i < recipes.Length; i++)
                if (recipes[i].Station == station) candidates.Add(i);
            if (candidates.Count == 0) return;
            m_Orders.Add(new OrderState
            {
                Station = station,
                Recipe = (byte)candidates[UnityEngine.Random.Range(0, candidates.Count)],
                FilledMask = 0,
                ExpiresAt = expiresAt,
            });
        }

        /// <summary>Validates a delivery against the station's active recipe and fills a slot.</summary>
        public InteractResult ServerDeliver(StationType station, PlayerInteractor player)
        {
            int index = -1;
            for (int i = 0; i < m_Orders.Count; i++)
                if (m_Orders[i].Station == station) { index = i; break; }
            if (index < 0) return InteractResult.NotNeeded;

            var held = player.Held;
            if (held == ItemId.None) return InteractResult.Unavailable;

            var order = m_Orders[index];
            var recipe = GameDatabase.Instance.GetRecipe(order.Recipe);
            int slot = -1;
            for (int j = 0; j < recipe.Items.Length; j++)
                if (recipe.Items[j] == held && (order.FilledMask & (1 << j)) == 0) { slot = j; break; }
            if (slot < 0) return InteractResult.WrongItem;

            player.ServerSetHeld(ItemId.None);
            order.FilledMask |= (byte)(1 << slot);
            if (order.FilledMask != recipe.FullMask)
            {
                m_Orders[index] = order;
                return InteractResult.Ok;
            }

            m_Orders.RemoveAt(index);
            CompleteOrder(station);
            return InteractResult.Ok;
        }

        void CompleteOrder(StationType station)
        {
            switch (station)
            {
                case StationType.Radio:
                    m_Signals.Value++;
                    if (m_Signals.Value >= SignalsRequired)
                    {
                        GameFlowController.Instance?.ServerCallEvac();
                        BroadcastToast(ToastType.EvacCalled, m_Signals.Value);
                    }
                    else
                    {
                        m_NextRadioOrder = Time.time + 6f;
                        BroadcastToast(ToastType.SignalSent, m_Signals.Value);
                    }
                    return;

                case StationType.Generator:
                    m_TurretsUntil.Value = NetworkManager.ServerTime.Time + TurretSeconds;
                    break;

                case StationType.MedTent:
                    foreach (var p in PlayerHealth.All)
                    {
                        if (p.IsAlive) p.ServerHeal(p.MaxHealth);
                        else p.ServerRevive(0.6f);
                    }
                    break;

                case StationType.Armory:
                    foreach (var p in PlayerHealth.All)
                        if (p.TryGetComponent(out PlayerLoadout loadout)) loadout.ServerGrantUpgrade();
                    break;
            }
            BroadcastToast(ToastType.OrderComplete, (byte)station);
        }

        public void BroadcastToast(ToastType type, byte argument) => ToastRpc(type, argument);

        [Rpc(SendTo.ClientsAndHost)]
        void ToastRpc(ToastType type, byte argument) => ToastReceived?.Invoke(type, argument);

        // ------------------------------------------------------------------ shared formatting

        /// <summary>Recipe items with delivered ones ticked green, plus the time left. Used by HUD and world labels.</summary>
        public static void AppendRecipe(StringBuilder sb, OrderState order)
        {
            var db = GameDatabase.Instance;
            var recipe = db.GetRecipe(order.Recipe);
            if (recipe == null) return;
            for (int j = 0; j < recipe.Items.Length; j++)
            {
                bool filled = (order.FilledMask & (1 << j)) != 0;
                if (j > 0) sb.Append("  ");
                sb.Append(filled ? "<color=#5DD16B>+" : "<color=#EDE8E0>").Append(db.ItemName(recipe.Items[j])).Append("</color>");
            }
            if (order.ExpiresAt > 0 && NetworkManager.Singleton != null)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt((float)(order.ExpiresAt - NetworkManager.Singleton.ServerTime.Time)));
                sb.Append(left <= 20 ? "  <color=#E5413A>" : "  <color=#9A968F>").Append(left).Append("s</color>");
            }
        }
    }
}
