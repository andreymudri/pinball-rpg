using System;
using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class DailyTests
    {
        static ProfileData Fresh(int day = 20261213)
        {
            var p = new ProfileData();
            DailyRules.Refresh(p, day);
            return p;
        }

        [Test]
        public void Refresh_GivesThreeMissionsOncePerDay()
        {
            var p = Fresh();
            Assert.That(p.daily.missions.Count, Is.EqualTo(DailyRules.MissionsPerDay));
            p.daily.missions[0].progress = 1;
            Assert.That(DailyRules.Refresh(p, 20261213), Is.False);
            Assert.That(p.daily.missions[0].progress, Is.EqualTo(1));
            Assert.That(DailyRules.Refresh(p, 20261214), Is.True);
            Assert.That(p.daily.missions[0].progress, Is.EqualTo(0));
        }

        [Test]
        public void Refresh_StartsFromAnEmptyStateLikeAnOldSave()
        {
            var p = new ProfileData { daily = new DailyState() };
            Assert.That(DailyRules.Refresh(p, 20261213), Is.True);
            Assert.That(p.daily.missions.Count, Is.EqualTo(3));
        }

        [Test]
        public void Record_CountsFightsAndKeepsTheBestCombo()
        {
            var p = new ProfileData();
            p.daily = new DailyState { day = 1 };
            foreach (DailyKind k in Enum.GetValues(typeof(DailyKind)))
                p.daily.missions.Add(new DailyMission { kind = k, target = DailyRules.TargetFor(k) });
            DailyRules.Record(p, new FightTally(true, 12, 2, 40));
            DailyRules.Record(p, new FightTally(false, 25, 1, 30));
            Assert.That(p.daily.missions[0].progress, Is.EqualTo(1));    // wins
            Assert.That(p.daily.missions[1].progress, Is.EqualTo(30));   // kills, capped at the target
            Assert.That(p.daily.missions[2].progress, Is.EqualTo(3));    // skills
            Assert.That(p.daily.missions[3].progress, Is.EqualTo(40));   // best combo, not a sum
        }

        [Test]
        public void Claim_PaysOnceAndOnlyWhenDone_ThenTheBonus()
        {
            var p = Fresh();
            Assert.That(DailyRules.Claim(p, 0), Is.EqualTo(0));
            foreach (var m in p.daily.missions) m.progress = m.target;
            Assert.That(DailyRules.ClaimBonus(p), Is.EqualTo(0));
            for (int i = 0; i < 3; i++) Assert.That(DailyRules.Claim(p, i), Is.EqualTo(DailyRules.Reward));
            Assert.That(DailyRules.Claim(p, 0), Is.EqualTo(0));
            Assert.That(DailyRules.ClaimBonus(p), Is.EqualTo(DailyRules.BonusReward));
            Assert.That(DailyRules.ClaimBonus(p), Is.EqualTo(0));
            Assert.That(p.glimmer, Is.EqualTo(3 * DailyRules.Reward + DailyRules.BonusReward));
        }

        [Test]
        public void DayKey_IsTheLocalDate()
        {
            Assert.That(DailyRules.DayKey(new DateTime(2026, 12, 13, 23, 59, 0)), Is.EqualTo(20261213));
        }
    }
}
