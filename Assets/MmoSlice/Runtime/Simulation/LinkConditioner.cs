using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice
{
    public static class LinkSimulation
    {
        #region State

        private static float latencyMs;
        private static float jitterMs;
        private static float lossPercent;

        #endregion

        #region Properties

        public static float LatencyMs
        {
            get => latencyMs;
            set => latencyMs = Mathf.Max(0f, value);
        }

        public static float JitterMs
        {
            get => jitterMs;
            set => jitterMs = Mathf.Max(0f, value);
        }

        public static float LossPercent
        {
            get => lossPercent;
            set => lossPercent = Mathf.Clamp(value, 0f, 100f);
        }

        public static bool Active => latencyMs > 0f || jitterMs > 0f || lossPercent > 0f;

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            latencyMs = 0f;
            jitterMs = 0f;
            lossPercent = 0f;
        }

        #endregion
    }

    public sealed class LinkConditioner<T>
    {
        #region State

        private struct Pending
        {
            public double DeliverAt;
            public T Item;
        }

        private readonly List<Pending> queue = new List<Pending>();
        private readonly IRandomSource random;

        #endregion

        #region Properties

        public int Queued => queue.Count;
        public int Dropped { get; private set; }

        #endregion

        #region Public API

        public LinkConditioner(IRandomSource random)
        {
            this.random = random;
        }

        public void Send(T item, double now, float latencyMs, float jitterMs, float lossPercent)
        {
            if (lossPercent > 0f && random.Value * 100f < lossPercent)
            {
                Dropped++;
                return;
            }

            double delay = (latencyMs + (jitterMs > 0f ? random.Range(-jitterMs, jitterMs) : 0f)) / 1000d;
            queue.Add(new Pending { DeliverAt = now + System.Math.Max(0d, delay), Item = item });
        }

        public void Receive(double now, List<T> delivered)
        {
            for (int i = 0; i < queue.Count;)
            {
                if (queue[i].DeliverAt <= now)
                {
                    delivered.Add(queue[i].Item);
                    queue.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }

        public void Clear()
        {
            queue.Clear();
        }

        #endregion
    }
}
