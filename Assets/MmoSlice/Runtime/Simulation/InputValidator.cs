using UnityEngine;

namespace MmoSlice
{
    public enum InputVerdict : byte
    {
        Accepted,
        Stale,
        TooFarAhead,
        RateExceeded
    }

    public sealed class InputValidator
    {
        #region State

        private readonly int maxBurst;
        private readonly int maxTickGap;
        private float budget;
        private uint lastTick;

        #endregion

        #region Properties

        public uint LastAcceptedTick => lastTick;
        public int Accepted { get; private set; }
        public int RejectedForRate { get; private set; }
        public int RejectedOther { get; private set; }
        public float Budget => budget;

        #endregion

        #region Public API

        public InputValidator(int maxBurst, int maxTickGap)
        {
            this.maxBurst = Mathf.Max(1, maxBurst);
            this.maxTickGap = Mathf.Max(1, maxTickGap);
            budget = this.maxBurst;
        }

        public void OnServerTick()
        {
            budget = Mathf.Min(maxBurst, budget + 1f);
        }

        public InputVerdict Validate(MoveInput input)
        {
            if (input.Tick <= lastTick)
            {
                return InputVerdict.Stale;
            }

            if (input.Tick - lastTick > (uint)maxTickGap)
            {
                RejectedOther++;
                return InputVerdict.TooFarAhead;
            }

            if (budget < 1f)
            {
                RejectedForRate++;
                lastTick = input.Tick;
                return InputVerdict.RateExceeded;
            }

            budget -= 1f;
            lastTick = input.Tick;
            Accepted++;
            return InputVerdict.Accepted;
        }

        #endregion
    }
}
