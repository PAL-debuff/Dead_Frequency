using System;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// What the player carries and how they interact.
    ///
    /// The carried item is a single replicated byte (<see cref="ItemId"/>). The item stops being a
    /// network object while carried, which is cheaper than reparenting a networked item to the player.
    ///
    /// Client-side prediction for pickups: when the owner presses E on an item, the item appears in
    /// their hands and disappears from the world straight away. The request goes to the server with a
    /// sequence number. The server answers with <see cref="InteractResult"/>: if another player got the
    /// item first or the request was invalid, the client rolls back (item reappears, hands empty) and
    /// explains why.
    /// </summary>
    public sealed class PlayerInteractor : NetworkBehaviour, IPersistentPlayerState
    {
        const float RangeTolerance = 0.9f; // the server sees us slightly in the past
        const float PredictionTimeout = 1.5f;

        public event Action<InteractResult> InteractRejected;
        public event Action InteractConfirmed;
        /// <summary>Owner only: an interaction was sent. Argument is the predicted pickup (None for deliveries/other).</summary>
        public event Action<ItemId> InteractSent;
        /// <summary>Owner only: the player asked to drop what they carry.</summary>
        public event Action DropSent;

        readonly NetworkVariable<ItemId> m_Held = new();

        PlayerHealth m_Health;
        PlayerIdentity m_Identity;
        PlayerInputReader m_Input;

        // Owner prediction.
        int m_Sequence;
        int m_PendingSequence = -1;
        ItemId m_PredictedHeld;
        Interactable m_PendingHidden;
        float m_PendingTimeout;
        float m_ConfirmedUntil;

        // Owner hold state.
        Interactable m_HoldSent;

        // Server hold state.
        Interactable m_ServerHoldTarget;

        /// <summary>Authoritative carried item (server value).</summary>
        public ItemId Held => m_Held.Value;

        /// <summary>What to draw in the player's hands. Uses the prediction on the owner.</summary>
        public ItemId DisplayHeld
        {
            get
            {
                if (!IsOwner) return m_Held.Value;
                if (m_PendingSequence >= 0) return m_PredictedHeld;
                if (Time.time < m_ConfirmedUntil && m_Held.Value != m_PredictedHeld) return m_PredictedHeld;
                return m_Held.Value;
            }
        }

        public Interactable Focus { get; private set; }
        public string FocusPrompt { get; private set; }
        public string FocusHoldPrompt { get; private set; }
        public bool IsHolding => m_HoldSent != null;
        public CharacterId Character => m_Identity.Character.Value;

        /// <summary>Heavy items slow the carrier. Derived from replicated state, so prediction agrees.</summary>
        public float CarrySpeedMultiplier
        {
            get
            {
                if (m_Held.Value == ItemId.None || Character == CharacterId.Firefighter) return 1f;
                var item = GameDatabase.Instance.GetItem(m_Held.Value);
                return item != null && item.IsHeavy ? 0.7f : 1f;
            }
        }

        void Awake()
        {
            m_Health = GetComponent<PlayerHealth>();
            m_Identity = GetComponent<PlayerIdentity>();
            m_Input = GetComponent<PlayerInputReader>();
        }

        public override void OnNetworkSpawn()
        {
            m_Held.OnValueChanged += HandleHeldChanged;
            if (IsServer) m_Health.LifeStateChanged += HandleLifeChanged;
        }

        public override void OnNetworkDespawn()
        {
            m_Held.OnValueChanged -= HandleHeldChanged;
            if (IsServer) m_Health.LifeStateChanged -= HandleLifeChanged;
            if (m_ServerHoldTarget != null) m_ServerHoldTarget.ServerHoldReleased(this);
            m_ServerHoldTarget = null;
        }

        /// <summary>Every peer: a player's server-confirmed held item changed (pickup, delivery, drop). Used by effects.</summary>
        public static event Action<PlayerInteractor, ItemId, ItemId> HeldChanged;

        void HandleHeldChanged(ItemId previous, ItemId current)
        {
            m_ConfirmedUntil = 0f;
            HeldChanged?.Invoke(this, previous, current);
        }

        // ------------------------------------------------------------------ owner

        void Update()
        {
            if (IsServer) ServerUpdateHold();
            if (!IsOwner || !IsSpawned) return;

            bool canAct = m_Health.IsAlive && IsMatchRunning();
            FindFocus(canAct);

            if (canAct && Focus != null && FocusPrompt != null && m_PendingSequence < 0 && m_Input.Interact.WasPressedThisFrame())
                RequestInteract(Focus);

            if (canAct && m_Input.Drop.WasPressedThisFrame() && DisplayHeld != ItemId.None && m_PendingSequence < 0)
            {
                DropRpc();
                DropSent?.Invoke();
            }

            // Hold F: tell the server only when the target changes, not every frame.
            var wanted = canAct && Focus != null && FocusHoldPrompt != null && m_Input.Use.IsPressed() ? Focus : null;
            if (wanted != m_HoldSent)
            {
                m_HoldSent = wanted;
                SetHoldTargetRpc(wanted != null ? new NetworkObjectReference(wanted.NetworkObject) : default, wanted != null);
            }

            if (m_PendingSequence >= 0 && Time.time > m_PendingTimeout) RollBack(InteractResult.Unavailable);
        }

        static bool IsMatchRunning()
        {
            var flow = GameFlowController.Instance;
            return flow != null && flow.State == GameState.Playing;
        }

        void FindFocus(bool canAct)
        {
            Focus = null;
            FocusPrompt = FocusHoldPrompt = null;
            if (!canAct) return;

            ItemId held = DisplayHeld;
            float best = float.MaxValue;
            Vector3 me = transform.position;
            foreach (var it in Interactable.All)
            {
                if (it.NetworkObject == NetworkObject) continue; // not ourselves
                float d = Interactable.FlatDistance(me, it.InteractPoint);
                if (d > it.Radius || d >= best) continue;
                string prompt = it.GetPrompt(this, held);
                string hold = it.GetHoldPrompt(this, held);
                if (prompt == null && hold == null) continue;
                best = d;
                Focus = it;
                FocusPrompt = prompt;
                FocusHoldPrompt = hold;
            }
        }

        /// <summary>Dev/test hook: send an interaction request exactly as pressing E would.</summary>
        public void DevRequestInteract(Interactable target) => RequestInteract(target);

        void RequestInteract(Interactable target)
        {
            int seq = ++m_Sequence;
            ItemId predicted = DisplayHeld == ItemId.None ? target.PredictPickup(ItemId.None) : ItemId.None;
            if (predicted != ItemId.None)
            {
                m_PendingSequence = seq;
                m_PredictedHeld = predicted;
                m_PendingHidden = target;
                m_PendingTimeout = Time.time + PredictionTimeout;
                target.SetLocallyHidden(true);
            }
            InteractRpc(new NetworkObjectReference(target.NetworkObject), seq);
            InteractSent?.Invoke(predicted);
        }

        void RollBack(InteractResult reason)
        {
            if (m_PendingHidden != null) m_PendingHidden.SetLocallyHidden(false);
            m_PendingHidden = null;
            m_PendingSequence = -1;
            m_PredictedHeld = ItemId.None;
            InteractRejected?.Invoke(reason);
        }

        [Rpc(SendTo.Owner)]
        void InteractResultRpc(int sequence, InteractResult result)
        {
            bool wasPredicted = sequence == m_PendingSequence;
            if (result == InteractResult.Ok)
            {
                if (wasPredicted)
                {
                    // Keep showing the predicted item until the replicated value catches up.
                    m_PendingSequence = -1;
                    m_PendingHidden = null;
                    m_ConfirmedUntil = Time.time + 0.5f;
                }
                InteractConfirmed?.Invoke();
                return;
            }

            if (wasPredicted) RollBack(result);
            else InteractRejected?.Invoke(result);
        }

        // ------------------------------------------------------------------ server

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void InteractRpc(NetworkObjectReference target, int sequence)
        {
            var result = InteractResult.Unavailable;
            if (m_Health.IsAlive && IsMatchRunning() && target.TryGet(out var obj) && obj.TryGetComponent(out Interactable it) && obj != NetworkObject)
            {
                result = Interactable.FlatDistance(transform.position, it.InteractPoint) > it.Radius + RangeTolerance
                    ? InteractResult.TooFar
                    : it.ServerInteract(this);
            }
            InteractResultRpc(sequence, result);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void DropRpc()
        {
            if (m_Held.Value == ItemId.None) return;
            ServerDropAtFeet();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void SetHoldTargetRpc(NetworkObjectReference target, bool holding)
        {
            Interactable next = null;
            if (holding && target.TryGet(out var obj) && obj != NetworkObject) obj.TryGetComponent(out next);
            if (next == m_ServerHoldTarget) return;
            if (m_ServerHoldTarget != null) m_ServerHoldTarget.ServerHoldReleased(this);
            m_ServerHoldTarget = next;
        }

        void ServerUpdateHold()
        {
            var target = m_ServerHoldTarget;
            if (target == null) return;
            bool valid = target.IsSpawned && m_Health.IsAlive && IsMatchRunning()
                         && Interactable.FlatDistance(transform.position, target.InteractPoint) <= target.Radius + RangeTolerance
                         && target.ServerCanHold(this);
            if (!valid)
            {
                target.ServerHoldReleased(this);
                m_ServerHoldTarget = null;
                return;
            }
            target.ServerHoldTick(this, Time.deltaTime);
        }

        public void ServerSetHeld(ItemId item) => m_Held.Value = item;

        public void ServerDropAtFeet()
        {
            var item = m_Held.Value;
            m_Held.Value = ItemId.None;
            if (item != ItemId.None && ItemService.Instance != null)
                ItemService.Instance.ServerSpawnLoose(item, transform.position + transform.forward * 0.3f);
        }

        void HandleLifeChanged(PlayerLifeState state)
        {
            // Going down drops whatever you carry so a teammate can finish the job.
            if (state != PlayerLifeState.Alive && m_Held.Value != ItemId.None) ServerDropAtFeet();
        }

        // ------------------------------------------------------------------ persistence

        public void SaveTo(PlayerSession session) => session.HeldItem = m_Held.Value;
        public void RestoreFrom(PlayerSession session) => m_Held.Value = session.HeldItem;
    }
}
