using System;
using Fenrir.Config;

namespace Fenrir.Awakening
{
    /// <summary>
    /// Derives an Element deterministically from a seed GUID.
    /// The same seed always produces the same element.
    ///
    /// In MVP, non-Common results fall back to Common.
    /// Full distribution activates when non-Common elements are implemented.
    /// </summary>
    public static class ElementDistribution
    {
        private const bool MvpCommonOnly = true; // flip to false when rare elements ship

        public static Element Derive(Guid seed)
        {
            double roll = RollFromSeed(seed);

            Element element = RollElement(roll);

            // The rarer bands are rescaled before falling back, so each Common element keeps an equal share.
            if (MvpCommonOnly && element.GetTier() != ElementTier.Common)
                element = CommonQuarter((roll - GameConfig.CommonBandTop) / (1.0 - GameConfig.CommonBandTop));

            return element;
        }

        /// <summary>
        /// Maps a seed to a stable value in [0, 1).
        /// Reading the GUID's bytes directly is not uniform: a random (version 4) GUID
        /// fixes the version nibble in byte 7, which pinned the old roll to 0.50–0.63 and
        /// gave every seed the same element. Hashing all 16 bytes removes that structure,
        /// and uses no runtime-specific hash so the result is identical on every platform.
        /// </summary>
        private static double RollFromSeed(Guid seed)
        {
            const ulong FnvOffset = 14695981039346656037UL;
            const ulong FnvPrime  = 1099511628211UL;

            ulong hash = FnvOffset;
            foreach (byte b in seed.ToByteArray())
            {
                hash ^= b;
                hash *= FnvPrime;
            }

            // 64-bit finaliser (MurmurHash3 fmix64) so nearby seeds do not give nearby rolls
            hash ^= hash >> 33;
            hash *= 0xff51afd7ed558ccdUL;
            hash ^= hash >> 33;
            hash *= 0xc4ceb9fe1a85ec53UL;
            hash ^= hash >> 33;

            const int    MantissaBits = 53;
            const double Scale        = 1.0 / (1UL << MantissaBits);
            return (hash >> (64 - MantissaBits)) * Scale;
        }

        private static Element RollElement(double roll)
        {
            // Supreme: top 0.1%
            if (roll >= 0.999) return RollSupreme(roll);
            // Very Rare: next 0.9%
            if (roll >= 0.990) return RollVeryRare(roll);
            // Rare: next 6%
            if (roll >= GameConfig.CommonBandTop) return RollRare(roll);
            // Common: bottom 93%
            return RollCommon(roll);
        }

        private static Element RollCommon(double roll)
            => CommonQuarter(roll / GameConfig.CommonBandTop); // normalise into [0,1) within Common band

        private static Element CommonQuarter(double r)
        {
            if (r < 0.25) return Element.Fire;
            if (r < 0.50) return Element.Water;
            if (r < 0.75) return Element.Earth;
            return Element.Air;
        }

        private static Element RollRare(double roll)
        {
            double r = (roll - GameConfig.CommonBandTop) / 0.060;
            if (r < 0.25) return Element.Lightning;
            if (r < 0.50) return Element.Metal;
            if (r < 0.75) return Element.Ice;
            return Element.Nature;
        }

        private static Element RollVeryRare(double roll)
        {
            double r = (roll - 0.990) / 0.009;
            if (r < 0.333) return Element.Light;
            if (r < 0.666) return Element.Darkness;
            return Element.Shadow;
        }

        private static Element RollSupreme(double roll)
        {
            double r = (roll - 0.999) / 0.001;
            if (r < 0.25) return Element.Space;
            if (r < 0.50) return Element.Time;
            if (r < 0.75) return Element.Life;
            return Element.Death;
        }
    }
}
