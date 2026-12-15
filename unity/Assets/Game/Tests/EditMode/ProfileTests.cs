using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class ProfileRulesTests
    {
        static ProfileData Starter() =>
            ProfileRules.NewProfile(new[] { ("a", 3), ("b", 4), ("c", 5), ("d", 3) }, startingGlimmer: 1000);

        [Test]
        public void NewProfile_OwnsStartersAndFillsPartyOfThree()
        {
            var p = Starter();
            Assert.That(p.units.Count, Is.EqualTo(4));
            Assert.That(p.party, Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(p.glimmer, Is.EqualTo(1000));
            Assert.That(p.version, Is.EqualTo(ProfileData.CurrentVersion));
        }

        [Test]
        public void NewProfile_StartsWith3000GlimmerByDefault() =>
            Assert.That(ProfileRules.NewProfile(new[] { ("a", 3) }).glimmer, Is.EqualTo(3000));

        [Test]
        public void TrySpend_FailsWhenShort_AndLeavesBalance()
        {
            var p = Starter();
            Assert.That(ProfileRules.TrySpend(p, 1500), Is.False);
            Assert.That(p.glimmer, Is.EqualTo(1000));
            Assert.That(ProfileRules.TrySpend(p, 150), Is.True);
            Assert.That(p.glimmer, Is.EqualTo(850));
        }

        [Test]
        public void Duplicates_LimitBreakUpToMax_ThenRefund()
        {
            var p = Starter();
            var first = ProfileRules.AddPulledUnit(p, "x", 5);
            Assert.That(first.Kind, Is.EqualTo(PullOutcomeKind.NewUnit));
            for (int i = 1; i <= ProfileRules.MaxLimitBreak; i++)
            {
                var r = ProfileRules.AddPulledUnit(p, "x", 5);
                Assert.That(r.Kind, Is.EqualTo(PullOutcomeKind.LimitBreak));
                Assert.That(r.Value, Is.EqualTo(i));
            }
            var overflow = ProfileRules.AddPulledUnit(p, "x", 5);
            Assert.That(overflow.Kind, Is.EqualTo(PullOutcomeKind.ConvertedToGlimmer));
            Assert.That(p.glimmer, Is.EqualTo(1000 + ProfileRules.OverflowRefund(5)));
            Assert.That(ProfileRules.Find(p, "x").limitBreak, Is.EqualTo(ProfileRules.MaxLimitBreak));
        }

        [Test]
        public void PityFor_CreatesOncePerBanner()
        {
            var p = Starter();
            var a = ProfileRules.PityFor(p, "standard");
            a.pullsSinceTop = 12;
            Assert.That(ProfileRules.PityFor(p, "standard").pullsSinceTop, Is.EqualTo(12));
            Assert.That(p.pity.Count, Is.EqualTo(1));
        }

        [TestCase(0, 1f)]
        [TestCase(2, 1.16f)]
        [TestCase(4, 1.32f)]
        [TestCase(9, 1.32f)]
        public void StatMultiplier(int lb, float expected) =>
            Assert.That(ProfileRules.StatMultiplier(lb), Is.EqualTo(expected).Within(1e-5f));

        [Test]
        public void TrySetParty_RejectsUnownedRepeatsAndTooMany()
        {
            var p = Starter();
            Assert.That(ProfileRules.TrySetParty(p, new[] { "a", "zzz" }), Is.False);
            Assert.That(ProfileRules.TrySetParty(p, new[] { "a", "a" }), Is.False);
            Assert.That(ProfileRules.TrySetParty(p, new[] { "a", "b", "c", "d" }), Is.False);
            Assert.That(ProfileRules.TrySetParty(p, new[] { "d", "a" }), Is.True);
            Assert.That(p.party, Is.EqualTo(new[] { "d", "a" }));
        }
    }

    public class RewardRulesTests
    {
        [Test]
        public void Victory_PaysForHpLeft_AndFirstClearBonus()
        {
            Assert.That(RewardRules.ForFight(CombatOutcome.Victory, false, 0f), Is.EqualTo(300));
            Assert.That(RewardRules.ForFight(CombatOutcome.Victory, false, 1f), Is.EqualTo(450));
            Assert.That(RewardRules.ForFight(CombatOutcome.Victory, true, 1f), Is.EqualTo(1150));
            Assert.That(RewardRules.ForFight(CombatOutcome.Victory, false, 0.5f), Is.EqualTo(375));
            Assert.That(RewardRules.ForFight(CombatOutcome.Victory, true, 0f), Is.EqualTo(1000));
        }

        [Test]
        public void Defeat_PaysParticipation()
        {
            Assert.That(RewardRules.ForFight(CombatOutcome.DefeatHp, true, 0f), Is.EqualTo(50));
            Assert.That(RewardRules.ForFight(CombatOutcome.DefeatTime, false, 0.5f), Is.EqualTo(50));
            Assert.That(RewardRules.ForFight(CombatOutcome.Ongoing, false, 1f), Is.EqualTo(0));
        }
    }
}

namespace PinballRpg.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;
    using PinballRpg.Core;

    public class SummonRulesTests
    {
        static readonly Dictionary<int, IReadOnlyList<string>> Pools = new Dictionary<int, IReadOnlyList<string>>
        {
            { 3, new[] { "c1", "c2" } }, { 4, new[] { "r1" } }, { 5, new[] { "s1", "s2" } },
        };

        static ProfileData Rich() => ProfileRules.NewProfile(new[] { ("c1", 3) }, startingGlimmer: 10000);

        [Test]
        public void TenPull_CostsMultiPriceAndAddsTenOutcomes()
        {
            var p = Rich();
            var r = SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], new[] { "s1" }, new SystemRandom(7), 10);
            Assert.That(r.Count, Is.EqualTo(10));
            Assert.That(p.glimmer, Is.EqualTo(10000 - ProfileRules.MultiPullCost + r.Where(o => o.Kind == PullOutcomeKind.ConvertedToGlimmer).Sum(o => o.Value)));
            Assert.That(ProfileRules.PityFor(p, "b").totalPulls, Is.EqualTo(10));
        }

        [Test]
        public void NotEnoughGlimmer_ChangesNothing()
        {
            var p = ProfileRules.NewProfile(new[] { ("c1", 3) }, startingGlimmer: 100);
            Assert.That(SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], null, new SystemRandom(1), 1), Is.Null);
            Assert.That(p.glimmer, Is.EqualTo(100));
            Assert.That(p.pity, Is.Empty);
        }

        [Test]
        public void PityPersistsAcrossSummons()
        {
            var p = Rich();
            var lowRolls = new ScriptedRandom(0.0);   // always 3 stars unless pity or the 10-pull floor kicks in
            for (int i = 0; i < 79; i++)
            {
                p.glimmer = 10000;
                Assert.That(SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], null, lowRolls, 1)[0].Stars, Is.EqualTo(3));
            }
            p.glimmer = 10000;
            var last = SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], null, lowRolls, 1);
            Assert.That(last[0].Stars, Is.EqualTo(5));
            Assert.That(ProfileRules.PityFor(p, "b").pullsSinceTop, Is.EqualTo(0));
        }

        [Test]
        public void Costs_SingleIs150_TenIs1500()
        {
            Assert.That(SummonRules.CostFor(1), Is.EqualTo(150));
            Assert.That(SummonRules.CostFor(10), Is.EqualTo(1500));
        }

        [Test]
        public void OneShortOfTenPull_RefusesTenButAllowsOne()
        {
            var p = ProfileRules.NewProfile(new[] { ("c1", 3) }, startingGlimmer: 1499);
            Assert.That(SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], null, new SystemRandom(3), 10), Is.Null);
            Assert.That(p.glimmer, Is.EqualTo(1499));
            Assert.That(SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], null, new SystemRandom(3), 1), Has.Count.EqualTo(1));
        }

        // The v1 checklist's 10,000-pull check, through the same path the summon screen uses.
        // The featured hero is also in the 5-star pool, as on the real banners.
        [Test]
        public void TenThousandSinglePulls_MatchRatesPityAndFeaturedShare()
        {
            var pools = new Dictionary<int, IReadOnlyList<string>>
            {
                { 3, new[] { "c1", "c2", "c3", "c4", "c5" } }, { 4, new[] { "r1", "r2", "r3" } }, { 5, new[] { "s1", "s2", "s3", "s4", "s5" } },
            };
            var p = ProfileRules.NewProfile(new[] { ("c1", 3) }, startingGlimmer: 0);
            var rng = new SystemRandom(2026);
            const int n = 10000;
            var counts = new Dictionary<int, int> { { 3, 0 }, { 4, 0 }, { 5, 0 } };
            int featured = 0, sinceTop = 0, longestGap = 0;
            for (int i = 0; i < n; i++)
            {
                p.glimmer = SummonRules.CostFor(1);
                var o = SummonRules.Summon(p, "b", BannerRules.Standard(), s => pools[s], new[] { "s1" }, rng, 1)[0];
                counts[o.Stars]++;
                sinceTop++;
                if (o.Stars == 5)
                {
                    if (o.UnitId == "s1") featured++;
                    longestGap = System.Math.Max(longestGap, sinceTop);
                    sinceTop = 0;
                }
            }
            // Pity at 80 lifts the 5-star share from 3% to about 3.3%.
            Assert.That(counts[3] / (double)n, Is.EqualTo(0.85).Within(0.015), "3-star share");
            Assert.That(counts[4] / (double)n, Is.EqualTo(0.12).Within(0.012), "4-star share");
            Assert.That(counts[5] / (double)n, Is.InRange(0.027, 0.039), "5-star share");
            Assert.That(featured / (double)counts[5], Is.EqualTo(0.5).Within(0.09), "featured share of 5-stars");
            Assert.That(longestGap, Is.LessThanOrEqualTo(80), "hard pity");
        }

        [Test]
        public void EveryTenPull_HasAFourStarOrBetter()
        {
            var p = Rich();
            var rng = new SystemRandom(99);
            for (int i = 0; i < 1000; i++)
            {
                p.glimmer = SummonRules.CostFor(10);
                var r = SummonRules.Summon(p, "b", BannerRules.Standard(), s => Pools[s], new[] { "s1" }, rng, 10);
                Assert.That(r.Max(o => o.Stars), Is.GreaterThanOrEqualTo(4), $"10-pull #{i}");
            }
        }

        [Test]
        public void EmptyPool_Refuses()
        {
            var p = Rich();
            var r = SummonRules.Summon(p, "b", BannerRules.Standard(), s => s == 4 ? new string[0] : Pools[s], null, new SystemRandom(1), 1);
            Assert.That(r, Is.Null);
            Assert.That(p.glimmer, Is.EqualTo(10000));
        }
    }
}
