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
        public void EmptyPool_Refuses()
        {
            var p = Rich();
            var r = SummonRules.Summon(p, "b", BannerRules.Standard(), s => s == 4 ? new string[0] : Pools[s], null, new SystemRandom(1), 1);
            Assert.That(r, Is.Null);
            Assert.That(p.glimmer, Is.EqualTo(10000));
        }
    }
}
