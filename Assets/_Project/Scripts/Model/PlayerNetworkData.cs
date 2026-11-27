using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Model
{
    /// <summary>
    /// One tick of player input, quantised for bandwidth: move axes as sbytes, aim as a ushort angle,
    /// buttons as a bitfield. About 8 bytes per frame.
    /// </summary>
    public struct PlayerInputFrame : INetworkSerializable
    {
        public const byte DashBit = 1 << 0;

        public int Tick;
        public sbyte MoveX;
        public sbyte MoveY;
        public ushort Aim;
        public byte Buttons;

        public Vector2 Move => new Vector2(MoveX, MoveY) / 127f;
        public bool Dash => (Buttons & DashBit) != 0;
        public float AimDegrees => Aim * (360f / 65536f);

        public static PlayerInputFrame Create(int tick, Vector2 move, float aimDegrees, bool dash)
        {
            move = Vector2.ClampMagnitude(move, 1f);
            return new PlayerInputFrame
            {
                Tick = tick,
                MoveX = (sbyte)Mathf.RoundToInt(move.x * 127f),
                MoveY = (sbyte)Mathf.RoundToInt(move.y * 127f),
                Aim = QuantizeAngle(aimDegrees),
                Buttons = dash ? DashBit : (byte)0,
            };
        }

        public static ushort QuantizeAngle(float degrees)
        {
            degrees = Mathf.Repeat(degrees, 360f);
            return (ushort)(Mathf.RoundToInt(degrees / 360f * 65536f) & 0xFFFF);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Tick);
            serializer.SerializeValue(ref MoveX);
            serializer.SerializeValue(ref MoveY);
            serializer.SerializeValue(ref Aim);
            serializer.SerializeValue(ref Buttons);
        }
    }

    /// <summary>
    /// The last few input frames, sent together over an unreliable channel. If a packet is lost,
    /// the next one still carries the missing frame, so we get loss tolerance without reliable delivery.
    /// </summary>
    public struct InputBatch : INetworkSerializable
    {
        public const int Capacity = 3;

        public byte Count;
        PlayerInputFrame m_A, m_B, m_C; // oldest to newest

        public PlayerInputFrame Get(int i) => i == 0 ? m_A : i == 1 ? m_B : m_C;

        public void Push(PlayerInputFrame frame)
        {
            if (Count < Capacity)
            {
                Set(Count, frame);
                Count++;
                return;
            }
            m_A = m_B;
            m_B = m_C;
            m_C = frame;
        }

        void Set(int i, PlayerInputFrame f)
        {
            if (i == 0) m_A = f;
            else if (i == 1) m_B = f;
            else m_C = f;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Count);
            if (Count > Capacity) Count = Capacity;
            if (Count > 0) m_A.NetworkSerialize(serializer);
            if (Count > 1) m_B.NetworkSerialize(serializer);
            if (Count > 2) m_C.NetworkSerialize(serializer);
        }
    }

    /// <summary>Full simulation state of the player motor. Must be deterministic on server and client.</summary>
    public struct MotorState
    {
        public Vector3 Position;
        public float Yaw;
        public float DashCooldown;
        public float DashTime;
        public Vector2 DashDir;
    }

    /// <summary>
    /// Authoritative player state the server sends to clients.
    /// <see cref="InputTick"/> is the last input frame the server applied (the owner reconciles against it).
    /// <see cref="ServerTick"/> timestamps the snapshot for interpolation on other clients.
    /// </summary>
    public struct PlayerNetState : INetworkSerializable
    {
        public int ServerTick;
        public int InputTick;
        public float X;
        public float Z;
        public ushort Yaw;
        public float DashCooldown;
        public float DashTime;
        public Vector2 DashDir;

        public static PlayerNetState From(in MotorState m, int inputTick, int serverTick) => new PlayerNetState
        {
            ServerTick = serverTick,
            InputTick = inputTick,
            X = m.Position.x,
            Z = m.Position.z,
            Yaw = PlayerInputFrame.QuantizeAngle(m.Yaw),
            DashCooldown = m.DashCooldown,
            DashTime = m.DashTime,
            DashDir = m.DashDir,
        };

        public MotorState ToMotor() => new MotorState
        {
            Position = new Vector3(X, 0f, Z),
            Yaw = Yaw * (360f / 65536f),
            DashCooldown = DashCooldown,
            DashTime = DashTime,
            DashDir = DashDir,
        };

        /// <summary>True when the visible motion differs (cooldown is ignored: it is deterministic).</summary>
        public bool MotionDiffers(in PlayerNetState other) =>
            X != other.X || Z != other.Z || Yaw != other.Yaw || DashTime != other.DashTime;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ServerTick);
            serializer.SerializeValue(ref InputTick);
            serializer.SerializeValue(ref X);
            serializer.SerializeValue(ref Z);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref DashCooldown);
            serializer.SerializeValue(ref DashTime);
            serializer.SerializeValue(ref DashDir);
        }
    }
}
