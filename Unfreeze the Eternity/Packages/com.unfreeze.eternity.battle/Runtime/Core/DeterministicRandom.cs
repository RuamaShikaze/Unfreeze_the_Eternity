using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Random source abstraction so battles can be replayed and tested deterministically.</summary>
    public interface IRandomSource
    {
        /// <summary>Returns an integer in [0, <paramref name="maxExclusive"/>).</summary>
        int NextInt(int maxExclusive);
    }

    /// <summary>Small deterministic xorshift32 generator.</summary>
    public sealed class SeededRandom : IRandomSource
    {
        private uint _state;

        public SeededRandom(int seed)
        {
            Seed = seed;
            _state = unchecked((uint)seed);
            if (_state == 0)
            {
                _state = 0x9E3779B9u;
            }
        }

        public int Seed { get; }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "maxExclusive must be positive.");
            }

            unchecked
            {
                uint x = _state;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                _state = x;
                return (int)(x % (uint)maxExclusive);
            }
        }
    }
}
