using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice
{
    public struct PredictedFrame
    {
        public uint Tick;
        public MoveInput Input;
        public MoveState State;
        public double SentAt;
    }

    public sealed class PredictionBuffer
    {
        #region State

        private readonly PredictedFrame[] frames;
        private readonly bool[] used;

        #endregion

        #region Properties

        public int Capacity => frames.Length;

        #endregion

        #region Public API

        public PredictionBuffer(int capacity)
        {
            frames = new PredictedFrame[Mathf.Max(2, capacity)];
            used = new bool[frames.Length];
        }

        public void Store(PredictedFrame frame)
        {
            int index = (int)(frame.Tick % (uint)frames.Length);
            frames[index] = frame;
            used[index] = true;
        }

        public bool TryGet(uint tick, out PredictedFrame frame)
        {
            int index = (int)(tick % (uint)frames.Length);
            frame = frames[index];
            return used[index] && frame.Tick == tick;
        }

        public void Clear()
        {
            for (int i = 0; i < used.Length; i++)
            {
                used[i] = false;
            }
        }

        #endregion
    }

    public delegate MoveState MoveStepFunction(MoveState state, MoveInput input);

    public sealed class ClientPredictor
    {
        #region State

        private readonly PredictionBuffer buffer;
        private readonly MoveStepFunction step;
        private readonly float epsilon;
        private MoveState state;
        private uint nextTick = 1;
        private uint lastAckedTick;
        private bool hasAck;

        #endregion

        #region Properties

        public MoveState State => state;
        public uint NextTick => nextTick;
        public uint LastAckedTick => lastAckedTick;
        public int Reconciliations { get; private set; }
        public float LastCorrection { get; private set; }
        public int PendingInputs => (int)(nextTick - 1 - lastAckedTick);

        #endregion

        #region Public API

        public ClientPredictor(int capacity, float epsilon, MoveStepFunction step, MoveState initial)
        {
            buffer = new PredictionBuffer(capacity);
            this.step = step;
            this.epsilon = epsilon;
            state = initial;
        }

        public MoveInput Predict(Vector2 direction, double now = 0d)
        {
            MoveInput input = MoveInput.Create(nextTick, direction);
            state = step(state, input);
            buffer.Store(new PredictedFrame { Tick = nextTick, Input = input, State = state, SentAt = now });
            nextTick++;
            return input;
        }

        public void CollectNewest(int count, ref InputPacket packet)
        {
            packet = default;
            uint newest = nextTick - 1;
            count = Mathf.Min(count, InputPacket.Capacity);

            for (int back = count - 1; back >= 0; back--)
            {
                if (newest <= (uint)back)
                {
                    continue;
                }

                if (buffer.TryGet(newest - (uint)back, out PredictedFrame frame))
                {
                    packet.Add(frame.Input);
                }
            }
        }

        public bool TryGetSentTime(uint tick, out double sentAt)
        {
            bool found = buffer.TryGet(tick, out PredictedFrame frame);
            sentAt = frame.SentAt;
            return found;
        }

        public bool Reconcile(uint ackedTick, MoveState serverState)
        {
            if (hasAck && ackedTick < lastAckedTick)
            {
                return false;
            }

            hasAck = true;
            lastAckedTick = ackedTick;

            if (buffer.TryGet(ackedTick, out PredictedFrame acked))
            {
                float error = (acked.State.Position - serverState.Position).magnitude;

                if (error <= epsilon)
                {
                    return false;
                }
            }

            MoveState before = state;
            MoveState replayed = serverState;

            if (ackedTick > 0 && buffer.TryGet(ackedTick, out PredictedFrame corrected))
            {
                corrected.State = serverState;
                buffer.Store(corrected);
            }

            for (uint tick = ackedTick + 1; tick < nextTick; tick++)
            {
                if (!buffer.TryGet(tick, out PredictedFrame frame))
                {
                    continue;
                }

                replayed = step(replayed, frame.Input);
                frame.State = replayed;
                buffer.Store(frame);
            }

            state = replayed;
            float correction = (before.Position - replayed.Position).magnitude;

            if (correction <= epsilon)
            {
                return false;
            }

            LastCorrection = correction;
            Reconciliations++;
            return true;
        }

        public void Reset(MoveState newState)
        {
            state = newState;
            buffer.Clear();
        }

        #endregion
    }
}
