using System;

namespace MmoSlice
{
    public interface IRandomSource
    {
        float Value { get; }
        float Range(float min, float max);
    }

    public sealed class SeededRandomSource : IRandomSource
    {
        #region State

        private readonly Random random;

        #endregion

        #region Properties

        public float Value => (float)random.NextDouble();

        #endregion

        #region Public API

        public SeededRandomSource(int seed)
        {
            random = new Random(seed);
        }

        public SeededRandomSource()
        {
            random = new Random();
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * Value;
        }

        #endregion
    }

    public sealed class FixedRandomSource : IRandomSource
    {
        #region State

        private readonly float value;

        #endregion

        #region Properties

        public float Value => value;

        #endregion

        #region Public API

        public FixedRandomSource(float value)
        {
            this.value = value;
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * value;
        }

        #endregion
    }
}
