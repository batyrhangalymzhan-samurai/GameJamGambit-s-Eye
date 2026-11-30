using System;

namespace Horse.Core
{
    /// <summary>
    /// Генератор PCG32 (M. O'Neill). Только целочисленная арифметика — одинаковый результат
    /// на Mono/IL2CPP (клиент) и CoreCLR (сервер). System.Random не используем: его алгоритм
    /// не гарантирован между рантаймами.
    /// </summary>
    public sealed class Pcg32
    {
        private ulong _state;
        private readonly ulong _inc;

        public Pcg32(ulong seed, ulong stream = 0xDA3E39CB94B95BDBUL)
        {
            unchecked
            {
                _inc = (stream << 1) | 1UL;
                _state = 0UL;
                NextUInt();
                _state += seed;
                NextUInt();
            }
        }

        public uint NextUInt()
        {
            unchecked
            {
                ulong old = _state;
                _state = old * 6364136223846793005UL + _inc;
                uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
                int rot = (int)(old >> 59);
                return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
            }
        }

        /// <summary>Равномерно в [0, maxExclusive), без смещения.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            uint bound = (uint)maxExclusive;
            uint threshold = (uint)((0x1_0000_0000UL - bound) % bound);
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold) return (int)(r % bound);
            }
        }

        /// <summary>Равномерно в [minInclusive, maxInclusive].</summary>
        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive < minInclusive) throw new ArgumentOutOfRangeException(nameof(maxInclusive));
            return minInclusive + NextInt(maxInclusive - minInclusive + 1);
        }
    }

    /// <summary>Независимые потоки случайности, выводимые из одного seed.</summary>
    internal enum RngStream : uint
    {
        Track = 1,
        Waves = 2,
        Courage = 3,
    }

    internal static class SeedMix
    {
        /// <summary>Финализатор SplitMix64.</summary>
        public static ulong Mix(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public static ulong Derive(int seed, RngStream stream, long index)
        {
            unchecked
            {
                ulong h = Mix((ulong)(uint)seed);
                h = Mix(h ^ ((ulong)stream * 0xD6E8FEB86659FD93UL));
                h = Mix(h ^ (ulong)index);
                return h;
            }
        }

        public static Pcg32 Create(int seed, RngStream stream, long index)
        {
            return new Pcg32(Derive(seed, stream, index), (ulong)stream * 2654435761UL + 1UL);
        }
    }

    internal static class Bits
    {
        public static int PopCount(int v)
        {
            uint x = (uint)v;
            int c = 0;
            while (x != 0) { x &= x - 1; c++; }
            return c;
        }

        public static int Percent(long part, long total)
        {
            if (total <= 0) return 0;
            return (int)((part * 100 + total / 2) / total);
        }

        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }
}
