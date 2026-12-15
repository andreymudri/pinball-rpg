using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    /// Replays a fixed list of values, then repeats the last one.
    sealed class ScriptedRandom : IRandom
    {
        readonly Queue<double> values;
        double last;
        public ScriptedRandom(params double[] v) { values = new Queue<double>(v); last = v.Length > 0 ? v[v.Length - 1] : 0; }
        public double NextDouble() => values.Count > 0 ? (last = values.Dequeue()) : last;
        public int Next(int maxExclusive) => (int)(NextDouble() * maxExclusive);
    }

    public class BannerRulesTests
    {
        [Test]
        public void RatesMustSumToOne() =>
            Assert.Throws<ArgumentException>(() => new BannerRules(new[] { 3, 5 }, new[] { 0.5, 0.4 }, 0, 0, 0));

        [Test]
        public void StarsMustAscend() =>
            Assert.Throws<ArgumentException>(() => new BannerRules(new[] { 5, 3 }, new[] { 0.5, 0.5 }, 0, 0, 0));

        [Test]
        public void Standard_IsValid()
        {
            var r = BannerRules.Standard();
            Assert.That(r.TopStar, Is.EqualTo(5));
            Assert.That(r.GuaranteedFloorStar, Is.EqualTo(4));
        }
    }

    public class GachaRulesTests
    {
        static readonly BannerRules Rules = BannerRules.Standard();

        [TestCase(0.00, 3)]
        [TestCase(0.849, 3)]
        [TestCase(0.85, 4)]
        [TestCase(0.969, 4)]
        [TestCase(0.975, 5)]
        public void Pull_MapsRollToRarity(double roll, int expectedStar)
        {
            var r = GachaRules.Pull(Rules, new PityState(), new ScriptedRandom(roll, 0.9));
            Assert.That(r.Star, Is.EqualTo(expectedStar));
        }

        [Test]
        public void HardPity_GuaranteesTopOnPull80()
        {
            var pity = new PityState();
            var rng = new ScriptedRandom(0.0);   // always the lowest rarity on a normal roll
            for (int i = 1; i < 80; i++) Assert.That(GachaRules.Pull(Rules, pity, rng).Star, Is.EqualTo(3));
            var r = GachaRules.Pull(Rules, pity, rng);
            Assert.That(r.Star, Is.EqualTo(5));
            Assert.That(r.FromPity, Is.True);
            Assert.That(pity.PullsSinceTop, Is.EqualTo(0));
            Assert.That(pity.TotalPulls, Is.EqualTo(80));
        }

        [Test]
        public void NaturalTop_ResetsPity()
        {
            var pity = new PityState { PullsSinceTop = 50 };
            GachaRules.Pull(Rules, pity, new ScriptedRandom(0.99, 0.9));
            Assert.That(pity.PullsSinceTop, Is.EqualTo(0));
        }

        [Test]
        public void Featured_FollowsShare()
        {
            Assert.That(GachaRules.Pull(Rules, new PityState(), new ScriptedRandom(0.99, 0.49)).Featured, Is.True);
            Assert.That(GachaRules.Pull(Rules, new PityState(), new ScriptedRandom(0.99, 0.51)).Featured, Is.False);
        }

        [Test]
        public void TenPull_GuaranteesFourStarOnLastWhenNoneAppeared()
        {
            var results = GachaRules.PullMany(Rules, new PityState(), new ScriptedRandom(0.0), 10);
            Assert.That(results.Take(9).All(r => r.Star == 3), Is.True);
            Assert.That(results[9].Star, Is.EqualTo(4));
        }

        [Test]
        public void TenPull_NoBoostWhenFloorAlreadyMet()
        {
            var rolls = new List<double> { 0.9 };          // first pull: 4 stars
            rolls.AddRange(Enumerable.Repeat(0.0, 9));     // the rest: 3 stars
            var results = GachaRules.PullMany(Rules, new PityState(), new ScriptedRandom(rolls.ToArray()), 10);
            Assert.That(results[0].Star, Is.EqualTo(4));
            Assert.That(results[9].Star, Is.EqualTo(3));
        }

        [Test]
        public void SinglePulls_DontGetTheMultiGuarantee()
        {
            var results = GachaRules.PullMany(Rules, new PityState(), new ScriptedRandom(0.0), 1);
            Assert.That(results[0].Star, Is.EqualTo(3));
        }

        [Test]
        public void LongRun_RatesAreRoughlyRight()
        {
            var noPity = new BannerRules(new[] { 3, 4, 5 }, new[] { 0.85, 0.12, 0.03 }, 0, 0, 0.5);
            var rng = new SystemRandom(12345);
            var pity = new PityState();
            int n = 200000, five = 0;
            for (int i = 0; i < n; i++) if (GachaRules.Pull(noPity, pity, rng).Star == 5) five++;
            Assert.That(five / (double)n, Is.EqualTo(0.03).Within(0.003));
        }

        [Test]
        public void PickUnit_UsesFeaturedListWhenFeatured()
        {
            var pool = new[] { "a", "b" };
            var featured = new[] { "star" };
            var r = new PullResult(5, featured: true, fromPity: false);
            Assert.That(GachaRules.PickUnit(r, pool, featured, new ScriptedRandom(0.7)), Is.EqualTo("star"));
            var normal = new PullResult(5, featured: false, fromPity: false);
            Assert.That(GachaRules.PickUnit(normal, pool, featured, new ScriptedRandom(0.7)), Is.EqualTo("b"));
        }

        [Test]
        public void PickUnit_OffFeaturedResultNeverReturnsAFeaturedUnit()
        {
            // The featured hero is also in the top-rarity pool. A lost 50/50 must not pick it,
            // or the featured share climbs above 50%.
            var pool = new[] { "star", "a", "b" };
            var featured = new[] { "star" };
            var normal = new PullResult(5, featured: false, fromPity: false);
            foreach (var v in new[] { 0.0, 0.4, 0.9 })
                Assert.That(GachaRules.PickUnit(normal, pool, featured, new ScriptedRandom(v)), Is.Not.EqualTo("star"));
        }

        [Test]
        public void PickUnit_OffFeaturedFallsBackToPoolWhenOnlyFeaturedRemain()
        {
            var normal = new PullResult(5, featured: false, fromPity: false);
            Assert.That(GachaRules.PickUnit(normal, new[] { "star" }, new[] { "star" }, new ScriptedRandom(0.5)), Is.EqualTo("star"));
        }
    }
}
