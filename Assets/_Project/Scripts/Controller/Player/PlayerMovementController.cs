using System.Collections.Generic;
using DeadFrequency.Model;
using DeadFrequency.Network;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Server-authoritative movement with client-side prediction and reconciliation.
    ///
    /// Owner client: each tick samples input, simulates it locally right away (prediction), stores the
    ///   input and resulting state in a ring buffer, and sends the last 3 inputs to the server (unreliable).
    /// Server: applies queued inputs with the same <see cref="PlayerMotor"/>, rate-limited so a client
    ///   cannot move faster by sending more inputs, then broadcasts the authoritative state (unreliable,
    ///   only when it changes, plus a keep-alive).
    /// Owner on receiving state: compares with what it predicted for that input tick. If they differ,
    ///   it rewinds to the server state and replays the unacknowledged inputs. The visible jump is
    ///   smoothed out by a decaying visual offset.
    /// Other clients: interpolate between buffered snapshots, 100 ms in the past.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
    public sealed class PlayerMovementController : NetworkBehaviour
    {
        const int BufferSize = 1024;
        const float ReconcileThreshold = 0.05f;
        const int MaxInputsPerServerTick = 2;
        const int MaxQueuedInputs = 6;
        const int KeepAliveTicks = 15;
        const double InterpolationDelay = 0.1;

        [SerializeField] MotorSettings m_Settings = MotorSettings.Default;
        [SerializeField] Transform m_VisualRoot;

        CharacterController m_Controller;
        PlayerInputReader m_Input;

        MotorState m_Current;
        MotorState m_PreviousTick; // for smoothing between ticks when rendering

        // Owner prediction history, indexed by tick % BufferSize.
        readonly PlayerInputFrame[] m_InputHistory = new PlayerInputFrame[BufferSize];
        readonly MotorState[] m_StateHistory = new MotorState[BufferSize];
        readonly int[] m_StateHistoryTick = new int[BufferSize];
        int m_LastLocalTick = -1;
        InputBatch m_Outgoing;

        // Server.
        readonly Queue<PlayerInputFrame> m_ServerQueue = new();
        int m_LastReceivedTick = -1;
        int m_LastProcessedTick = -1;
        PlayerNetState m_LastSent;
        int m_TicksSinceSend;

        // Remote interpolation.
        struct Snapshot
        {
            public double Time;
            public Vector3 Position;
            public float Yaw;
        }

        readonly List<Snapshot> m_Snapshots = new();
        int m_LatestServerTick = -1;

        Vector3 m_VisualOffset;

        PlayerHealth m_Health;
        PlayerLoadout m_Loadout;
        PlayerInteractor m_Interactor;

        /// <summary>
        /// Derived only from replicated state (life state, passives), so the server and the predicting
        /// client compute the same value. When it changes, at most one correction happens.
        /// </summary>
        public float SpeedMultiplier
        {
            get
            {
                if (m_Health != null && !m_Health.IsAlive) return 0f;
                float speed = m_Loadout != null ? m_Loadout.MoveSpeedMultiplier : 1f;
                return m_Interactor != null ? speed * m_Interactor.CarrySpeedMultiplier : speed;
            }
        }
        public float DashCooldownRemaining => m_Current.DashCooldown;
        public float DashCooldownTotal => m_Settings.DashCooldown;
        public Transform VisualRoot => m_VisualRoot;

        float TickDelta => 1f / NetworkManager.NetworkConfig.TickRate;
        bool SimulatesLocally => IsServer || (IsOwner && NetDebug.PredictionEnabled);

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Input = GetComponent<PlayerInputReader>();
            m_Health = GetComponent<PlayerHealth>();
            m_Loadout = GetComponent<PlayerLoadout>();
            m_Interactor = GetComponent<PlayerInteractor>();
        }

        public override void OnNetworkSpawn()
        {
            Vector3 start = transform.position;
            start.y = 0f;
            m_Current = new MotorState { Position = start, Yaw = transform.eulerAngles.y };
            m_PreviousTick = m_Current;

            // Only machines that run the motor need a live CharacterController.
            m_Controller.enabled = IsServer || IsOwner;
            m_Input.enabled = IsOwner;

            NetworkManager.NetworkTickSystem.Tick += HandleTick;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null)
                NetworkManager.NetworkTickSystem.Tick -= HandleTick;
            m_Input.enabled = false;
        }

        void HandleTick()
        {
            if (IsServer) ServerTick();
            else if (IsOwner) OwnerTick();
        }

        // ------------------------------------------------------------------ server

        void ServerTick()
        {
            m_PreviousTick = m_Current;

            if (IsOwner)
            {
                // Host's own player: no network round trip, simulate directly.
                var frame = m_Input.Sample(NetworkManager.LocalTime.Tick, m_Current.Position);
                m_Current = PlayerMotor.Step(m_Current, frame, TickDelta, m_Controller, m_Settings, SpeedMultiplier);
                m_LastProcessedTick = frame.Tick;
            }
            else
            {
                // A long backlog means the client sped up or a burst arrived late: drop the oldest
                // frames instead of letting the player drift further and further behind.
                while (m_ServerQueue.Count > MaxQueuedInputs) m_ServerQueue.Dequeue();

                for (int n = 0; n < MaxInputsPerServerTick && m_ServerQueue.Count > 0; n++)
                {
                    var frame = m_ServerQueue.Dequeue();
                    m_Current = PlayerMotor.Step(m_Current, frame, TickDelta, m_Controller, m_Settings, SpeedMultiplier);
                    m_LastProcessedTick = frame.Tick;
                }
            }

            var state = PlayerNetState.From(m_Current, m_LastProcessedTick, NetworkManager.ServerTime.Tick);
            m_TicksSinceSend++;
            if (!state.MotionDiffers(m_LastSent) && m_TicksSinceSend < KeepAliveTicks) return;

            m_LastSent = state;
            m_TicksSinceSend = 0;
            ReceiveStateRpc(state);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        void SubmitInputRpc(InputBatch batch)
        {
            for (int i = 0; i < batch.Count; i++)
            {
                var frame = batch.Get(i);
                if (frame.Tick <= m_LastReceivedTick) continue; // duplicate from redundancy
                m_ServerQueue.Enqueue(frame);
                m_LastReceivedTick = frame.Tick;
            }
        }

        // ------------------------------------------------------------------ owner (client)

        void OwnerTick()
        {
            int tick = NetworkManager.LocalTime.Tick;
            if (tick <= m_LastLocalTick) return;
            m_LastLocalTick = tick;

            var frame = m_Input.Sample(tick, m_Current.Position);

            if (NetDebug.PredictionEnabled)
            {
                m_PreviousTick = m_Current;
                m_Current = PlayerMotor.Step(m_Current, frame, TickDelta, m_Controller, m_Settings, SpeedMultiplier);
                int i = tick % BufferSize;
                m_InputHistory[i] = frame;
                m_StateHistory[i] = m_Current;
                m_StateHistoryTick[i] = tick;
            }

            m_Outgoing.Push(frame);
            SubmitInputRpc(m_Outgoing);
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        void ReceiveStateRpc(PlayerNetState state)
        {
            if (IsOwner) NetDebug.LastServerStateTime = Time.realtimeSinceStartup;
            if (state.ServerTick < m_LatestServerTick) return; // arrived out of order
            m_LatestServerTick = state.ServerTick;

            if (IsOwner && NetDebug.PredictionEnabled) Reconcile(state);
            else AddSnapshot(state);
        }

        void Reconcile(PlayerNetState state)
        {
            int ackTick = state.InputTick;
            if (ackTick < 0) return;

            var server = state.ToMotor();
            int i = ackTick % BufferSize;
            if (m_StateHistoryTick[i] == ackTick)
            {
                var predicted = m_StateHistory[i];
                float error = Vector3.Distance(predicted.Position, server.Position);
                if (error <= ReconcileThreshold && Mathf.Abs(predicted.DashTime - server.DashTime) < 0.02f)
                    return; // prediction was right
                NetDebug.LastCorrectionDistance = error;
            }

            // Rewind to the authoritative state and replay every input the server hasn't processed yet.
            Vector3 before = m_Current.Position;
            server.Yaw = m_Current.Yaw; // aim is purely local, keep it responsive
            var replay = server;
            m_StateHistory[i] = replay;
            m_StateHistoryTick[i] = ackTick;

            for (int t = ackTick + 1; t <= m_LastLocalTick; t++)
            {
                int j = t % BufferSize;
                if (m_InputHistory[j].Tick != t) continue;
                replay = PlayerMotor.Step(replay, m_InputHistory[j], TickDelta, m_Controller, m_Settings, SpeedMultiplier);
                m_StateHistory[j] = replay;
                m_StateHistoryTick[j] = t;
            }

            m_Current = replay;
            m_PreviousTick.Position += m_Current.Position - before;
            m_VisualOffset += before - m_Current.Position; // hide the snap; it decays over a few frames
            NetDebug.Corrections++;
        }

        // ------------------------------------------------------------------ interpolation (non-owners)

        void AddSnapshot(PlayerNetState state)
        {
            var snap = new Snapshot
            {
                Time = state.ServerTick / (double)NetworkManager.NetworkConfig.TickRate,
                Position = new Vector3(state.X, 0f, state.Z),
                Yaw = state.Yaw * (360f / 65536f),
            };

            // The server only sends when something changes, so after an idle gap, insert a copy of the
            // previous snapshot just before the new one. Otherwise movement would be smeared over the gap.
            if (m_Snapshots.Count > 0)
            {
                var last = m_Snapshots[m_Snapshots.Count - 1];
                double gap = snap.Time - last.Time;
                if (gap > 2.0 * TickDelta)
                    m_Snapshots.Add(new Snapshot { Time = snap.Time - TickDelta, Position = last.Position, Yaw = last.Yaw });
            }

            m_Snapshots.Add(snap);
            if (m_Snapshots.Count > 32) m_Snapshots.RemoveRange(0, m_Snapshots.Count - 32);

            if (IsOwner)
            {
                // Prediction is off: keep the motor state in sync so turning it back on is seamless.
                m_Current = state.ToMotor();
                m_PreviousTick = m_Current;
                PlayerMotor.Place(m_Controller, m_Current.Position);
            }
        }

        void SampleSnapshots(double renderTime, out Vector3 position, out float yaw)
        {
            if (m_Snapshots.Count == 0)
            {
                position = transform.position;
                yaw = m_VisualRoot != null ? m_VisualRoot.eulerAngles.y : 0f;
                return;
            }

            while (m_Snapshots.Count >= 2 && m_Snapshots[1].Time <= renderTime) m_Snapshots.RemoveAt(0);

            var a = m_Snapshots[0];
            if (m_Snapshots.Count == 1 || renderTime <= a.Time)
            {
                position = a.Position;
                yaw = a.Yaw;
                return;
            }

            var b = m_Snapshots[1];
            float u = (float)((renderTime - a.Time) / (b.Time - a.Time));
            position = Vector3.Lerp(a.Position, b.Position, u);
            yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, u);
        }

        // ------------------------------------------------------------------ rendering

        void LateUpdate()
        {
            if (!IsSpawned || m_VisualRoot == null) return;

            Vector3 renderPosition;
            float renderYaw;

            if (SimulatesLocally)
            {
                // The simulation runs at 30 Hz; blend between the last two ticks for smooth frames.
                float alpha = Mathf.Clamp01((float)(NetworkManager.LocalTime.TickOffset / TickDelta));
                renderPosition = Vector3.Lerp(m_PreviousTick.Position, m_Current.Position, alpha);
                renderYaw = IsOwner ? m_Current.Yaw : Mathf.LerpAngle(m_PreviousTick.Yaw, m_Current.Yaw, alpha);
            }
            else
            {
                SampleSnapshots(NetworkManager.ServerTime.Time - InterpolationDelay, out renderPosition, out renderYaw);
                if (!IsOwner) transform.position = renderPosition;
            }

            m_VisualOffset = Vector3.Lerp(m_VisualOffset, Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime));
            m_VisualRoot.SetPositionAndRotation(renderPosition + m_VisualOffset, Quaternion.Euler(0f, renderYaw, 0f));
        }
    }
}
