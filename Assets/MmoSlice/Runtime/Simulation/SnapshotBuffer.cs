using UnityEngine;

namespace MmoSlice
{
    public struct EntitySnapshot
    {
        public double Time;
        public Vector2 Position;
        public float Yaw;
    }

    public sealed class SnapshotBuffer
    {
        #region State

        private readonly EntitySnapshot[] items;
        private readonly float maxExtrapolation;
        private readonly float snapDistance;
        private readonly float expectedInterval;
        private int start;
        private int count;

        #endregion

        #region Properties

        public int Count => count;
        public double NewestTime => count == 0 ? 0d : Get(count - 1).Time;

        #endregion

        #region Public API

        public SnapshotBuffer(int capacity, float expectedInterval, float maxExtrapolation, float snapDistance)
        {
            items = new EntitySnapshot[Mathf.Max(4, capacity)];
            this.expectedInterval = expectedInterval;
            this.maxExtrapolation = maxExtrapolation;
            this.snapDistance = snapDistance;
        }

        public bool Add(double time, Vector2 position, float yaw)
        {
            if (count > 0)
            {
                EntitySnapshot newest = Get(count - 1);

                if (time <= newest.Time)
                {
                    return false;
                }

                bool resumedAfterIdle = time - newest.Time > expectedInterval * 2.5f;
                bool teleported = (position - newest.Position).sqrMagnitude > snapDistance * snapDistance;

                if (teleported)
                {
                    count = 0;
                }
                else if (resumedAfterIdle)
                {
                    Push(new EntitySnapshot { Time = time - expectedInterval, Position = newest.Position, Yaw = newest.Yaw });
                }
            }

            Push(new EntitySnapshot { Time = time, Position = position, Yaw = yaw });
            return true;
        }

        public bool Sample(double renderTime, out Vector2 position, out float yaw)
        {
            position = default;
            yaw = 0f;

            if (count == 0)
            {
                return false;
            }

            EntitySnapshot oldest = Get(0);

            if (count == 1 || renderTime <= oldest.Time)
            {
                position = oldest.Position;
                yaw = oldest.Yaw;
                return true;
            }

            for (int i = count - 1; i >= 1; i--)
            {
                EntitySnapshot from = Get(i - 1);

                if (renderTime < from.Time)
                {
                    continue;
                }

                EntitySnapshot to = Get(i);

                if (renderTime <= to.Time)
                {
                    float t = (float)((renderTime - from.Time) / (to.Time - from.Time));
                    position = Vector2.LerpUnclamped(from.Position, to.Position, t);
                    yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, t);
                    return true;
                }

                float span = (float)(to.Time - from.Time);
                float ahead = Mathf.Min((float)(renderTime - to.Time), maxExtrapolation);
                Vector2 velocity = span > 0.0001f ? (to.Position - from.Position) / span : Vector2.zero;
                position = to.Position + velocity * ahead;
                yaw = to.Yaw;
                return true;
            }

            position = oldest.Position;
            yaw = oldest.Yaw;
            return true;
        }

        public void Clear()
        {
            count = 0;
            start = 0;
        }

        #endregion

        #region Private Methods

        private EntitySnapshot Get(int index)
        {
            return items[(start + index) % items.Length];
        }

        private void Push(EntitySnapshot snapshot)
        {
            if (count == items.Length)
            {
                start = (start + 1) % items.Length;
                count--;
            }

            items[(start + count) % items.Length] = snapshot;
            count++;
        }

        #endregion
    }

    public sealed class InterpolationClock
    {
        #region State

        private readonly double snapThreshold;
        private readonly double adjustRate;
        private double offset;
        private bool initialized;

        #endregion

        #region Properties

        public bool Initialized => initialized;
        public double Offset => offset;

        #endregion

        #region Public API

        public InterpolationClock(double snapThreshold = 0.5d, double adjustRate = 0.1d)
        {
            this.snapThreshold = snapThreshold;
            this.adjustRate = adjustRate;
        }

        public void OnSnapshot(double serverTime, double localTime)
        {
            double sample = localTime - serverTime;

            if (!initialized || System.Math.Abs(sample - offset) > snapThreshold)
            {
                offset = sample;
                initialized = true;
                return;
            }

            offset += (sample - offset) * adjustRate;
        }

        public double RenderTime(double localTime, double delay)
        {
            return localTime - offset - delay;
        }

        public void Reset()
        {
            initialized = false;
            offset = 0d;
        }

        #endregion
    }
}
