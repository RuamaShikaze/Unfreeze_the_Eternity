using System;

namespace Unfreeze.Eternity.Run
{
    /// <summary>Random source abstraction so reward offers can be deterministic in tests/replays.</summary>
    public interface IRunRandomSource
    {
        /// <summary>Returns an integer in [0, <paramref name="maxExclusive"/>).</summary>
        int NextInt(int maxExclusive);
    }

    /// <summary>Deterministic xorshift32 random source owned by one run.</summary>
    public sealed class SeededRunRandom : IRunRandomSource
    {
        private uint _state;

        public SeededRunRandom(int seed)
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
