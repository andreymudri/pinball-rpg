using System;
using System.Collections.Generic;
using System.Linq;

// Gacha rules: pure, deterministic given an IRandom, and unit-tested.
// In-game currency only; there is no real-money purchase anywhere in this project.
namespace PinballRpg.Core
{
    public interface IRandom
    {
        /// Uniform in [0, 1).
        double NextDouble();
        /// Uniform in [0, maxExclusive).
        int Next(int maxExclusive);
    }

    public sealed class SystemRandom : IRandom
    {
        readonly Random rng;
        public SystemRandom(int? seed = null) => rng = seed.HasValue ? new Random(seed.Value) : new Random();
        public double NextDouble() => rng.NextDouble();
        public int Next(int maxExclusive) => rng.Next(maxExclusive);
    }

    /// Star rarities, lowest first. Rates must sum to 1.
    public sealed class BannerRules
    {
        public int[] Stars { get; }
        public double[] Rates { get; }
        /// The top rarity is guaranteed on this pull number since the last top (0 = no pity).
        public int HardPity { get; }
        /// A multi-pull of this size guarantees at least the second rarity once (0 = off).
        public int MultiGuaranteeSize { get; }
        /// Chance that a top-rarity result is one of the banner's featured units.
        public double FeaturedShare { get; }

        public int TopStar => Stars[Stars.Length - 1];
        public int GuaranteedFloorStar => Stars.Length > 1 ? Stars[Stars.Length - 2] : Stars[0];

        public BannerRules(int[] stars, double[] rates, int hardPity, int multiGuaranteeSize, double featuredShare)
        {
            if (stars == null || rates == null || stars.Length == 0 || stars.Length != rates.Length)
                throw new ArgumentException("Stars and rates must be non-empty and the same length.");
            double sum = 0;
            foreach (var r in rates)
            {
                if (r < 0) throw new ArgumentException("Rates can't be negative.");
                sum += r;
            }
            if (Math.Abs(sum - 1.0) > 1e-6) throw new ArgumentException($"Rates must sum to 1 (got {sum}).");
            for (int i = 1; i < stars.Length; i++)
                if (stars[i] <= stars[i - 1]) throw new ArgumentException("Stars must be ascending.");
            Stars = stars;
            Rates = rates;
            HardPity = Math.Max(0, hardPity);
            MultiGuaranteeSize = Math.Max(0, multiGuaranteeSize);
            FeaturedShare = Math.Max(0, Math.Min(1, featuredShare));
        }

        /// 3/4/5 stars at 85/12/3%, top guaranteed by pull 80, a 10-pull guarantees 4 stars or better, 50% featured.
        public static BannerRules Standard() =>
            new BannerRules(new[] { 3, 4, 5 }, new[] { 0.85, 0.12, 0.03 }, hardPity: 80, multiGuaranteeSize: 10, featuredShare: 0.5);
    }

    /// Per-banner pull history that the pity rules need. Save it with the player's data.
    public sealed class PityState
    {
        public int PullsSinceTop { get; set; }
        public int TotalPulls { get; set; }
    }

    public readonly struct PullResult
    {
        public readonly int Star;
        public readonly bool Featured;
        public readonly bool FromPity;
        public PullResult(int star, bool featured, bool fromPity)
        {
            Star = star;
            Featured = featured;
            FromPity = fromPity;
        }
    }

    public static class GachaRules
    {
        /// One pull. `floorStar` forces at least that rarity (used by the multi-pull guarantee).
        public static PullResult Pull(BannerRules rules, PityState pity, IRandom rng, int floorStar = 0)
        {
            pity.TotalPulls++;
            pity.PullsSinceTop++;
            bool pityHit = rules.HardPity > 0 && pity.PullsSinceTop >= rules.HardPity;

            int star = pityHit ? rules.TopStar : RollStar(rules, rng);
            if (star < floorStar) star = floorStar;

            bool featured = false;
            if (star == rules.TopStar)
            {
                pity.PullsSinceTop = 0;
                featured = rng.NextDouble() < rules.FeaturedShare;
            }
            return new PullResult(star, featured, pityHit);
        }

        /// `count` pulls. If count reaches MultiGuaranteeSize and nothing at or above the floor
        /// rarity appeared, the last pull is raised to it.
        public static List<PullResult> PullMany(BannerRules rules, PityState pity, IRandom rng, int count)
        {
            var results = new List<PullResult>(count);
            bool guarantee = rules.MultiGuaranteeSize > 0 && count >= rules.MultiGuaranteeSize;
            bool metFloor = false;
            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                int floor = guarantee && last && !metFloor ? rules.GuaranteedFloorStar : 0;
                var r = Pull(rules, pity, rng, floor);
                if (r.Star >= rules.GuaranteedFloorStar) metFloor = true;
                results.Add(r);
            }
            return results;
        }

        static int RollStar(BannerRules rules, IRandom rng)
        {
            double roll = rng.NextDouble();
            double acc = 0;
            for (int i = 0; i < rules.Rates.Length; i++)
            {
                acc += rules.Rates[i];
                if (roll < acc) return rules.Stars[i];
            }
            return rules.Stars[rules.Stars.Length - 1];
        }

        /// Picks a unit id: featured ones when the pull was featured (and any exist), otherwise the pool.
        public static string PickUnit(PullResult result, IReadOnlyList<string> pool, IReadOnlyList<string> featured, IRandom rng)
        {
            bool hasFeatured = featured != null && featured.Count > 0;
            var from = result.Featured && hasFeatured ? featured : pool;
            if (!result.Featured && hasFeatured && pool != null)
            {
                // A lost 50/50 must not land on a featured unit, or the featured share goes above 50%.
                var rest = pool.Where(id => !featured.Contains(id)).ToList();
                if (rest.Count > 0) from = rest;
            }
            if (from == null || from.Count == 0) throw new InvalidOperationException($"No units for {result.Star} stars.");
            return from[rng.Next(from.Count)];
        }
    }
}
