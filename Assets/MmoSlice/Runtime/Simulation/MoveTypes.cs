using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public struct MoveInput : INetworkSerializable
    {
        #region State

        public uint Tick;
        public sbyte X;
        public sbyte Z;

        #endregion

        #region Properties

        public Vector2 Direction
        {
            get
            {
                Vector2 direction = new Vector2(X / 127f, Z / 127f);
                float sqrMagnitude = direction.sqrMagnitude;
                return sqrMagnitude > 1f ? direction / Mathf.Sqrt(sqrMagnitude) : direction;
            }
        }

        public bool IsIdle => X == 0 && Z == 0;

        #endregion

        #region Public API

        public static MoveInput Create(uint tick, Vector2 direction)
        {
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            return new MoveInput
            {
                Tick = tick,
                X = (sbyte)Mathf.RoundToInt(direction.x * 127f),
                Z = (sbyte)Mathf.RoundToInt(direction.y * 127f)
            };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Tick);
            serializer.SerializeValue(ref X);
            serializer.SerializeValue(ref Z);
        }

        #endregion
    }

    public struct InputPacket : INetworkSerializable
    {
        #region State

        public const int Capacity = 4;

        public byte Count;
        public MoveInput First;
        public MoveInput Second;
        public MoveInput Third;
        public MoveInput Fourth;

        #endregion

        #region Public API

        public MoveInput Get(int index)
        {
            switch (index)
            {
                case 0: return First;
                case 1: return Second;
                case 2: return Third;
                default: return Fourth;
            }
        }

        public void Add(MoveInput input)
        {
            switch (Count)
            {
                case 0: First = input; break;
                case 1: Second = input; break;
                case 2: Third = input; break;
                case 3: Fourth = input; break;
                default: return;
            }

            Count++;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Count);

            if (Count > 0) serializer.SerializeValue(ref First);
            if (Count > 1) serializer.SerializeValue(ref Second);
            if (Count > 2) serializer.SerializeValue(ref Third);
            if (Count > 3) serializer.SerializeValue(ref Fourth);
        }

        #endregion
    }

    public struct MoveState
    {
        #region State

        public Vector2 Position;
        public float Yaw;

        #endregion

        #region Public API

        public MoveState(Vector2 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
        }

        public Vector3 ToWorld()
        {
            return new Vector3(Position.x, 0f, Position.y);
        }

        public static Vector2 ToPlanar(Vector3 world)
        {
            return new Vector2(world.x, world.z);
        }

        #endregion
    }
}
