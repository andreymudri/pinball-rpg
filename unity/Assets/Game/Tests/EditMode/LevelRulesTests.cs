using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class LevelRulesTests
    {
        [Test]
        public void MaxLevel_RisesWithLimitBreak()
        {
            Assert.That(LevelRules.MaxLevel(0), Is.EqualTo(20));
            Assert.That(LevelRules.MaxLevel(2), Is.EqualTo(40));
            Assert.That(LevelRules.MaxLevel(4), Is.EqualTo(60));
            Assert.That(LevelRules.MaxLevel(9), Is.EqualTo(60));
        }

        [Test]
        public void AddXp_LevelsUpAndCarriesRemainder()
        {
            var u = new OwnedUnit { unitId = "a", level = 1 };
            // 100 to reach 2, 130 to reach 3.
            Assert.That(LevelRules.AddXp(u, 250), Is.EqualTo(2));
            Assert.That(u.level, Is.EqualTo(3));
            Assert.That(u.xp, Is.EqualTo(20));
        }

        [Test]
        public void AddXp_StopsAtCapAndDropsExtra()
        {
            var u = new OwnedUnit { unitId = "a", level = 19 };
            LevelRules.AddXp(u, 100000);
            Assert.That(u.level, Is.EqualTo(20));
            Assert.That(u.xp, Is.EqualTo(0));
            Assert.That(LevelRules.AddXp(u, 500), Is.EqualTo(0));

            u.limitBreak = 1;   // cap is now 30
            Assert.That(LevelRules.AddXp(u, LevelRules.XpToNext(20)), Is.EqualTo(1));
            Assert.That(u.level, Is.EqualTo(21));
        }

        [Test]
        public void AddXp_IgnoresNonPositiveAndFixesLevelZero()
        {
            var u = new OwnedUnit { unitId = "a", level = 0 };
            Assert.That(LevelRules.AddXp(u, 0), Is.EqualTo(0));
            Assert.That(LevelRules.AddXp(u, 50), Is.EqualTo(0));
            Assert.That(u.level, Is.EqualTo(1));
            Assert.That(u.xp, Is.EqualTo(50));
        }

        [Test]
        public void XpForFight_WinsPayMoreOnLaterStages()
        {
            Assert.That(LevelRules.XpForFight(CombatOutcome.Victory, 0), Is.EqualTo(80));
            Assert.That(LevelRules.XpForFight(CombatOutcome.Victory, 2), Is.EqualTo(160));
            Assert.That(LevelRules.XpForFight(CombatOutcome.DefeatHp, 1), Is.EqualTo(30));
            Assert.That(LevelRules.XpForFight(CombatOutcome.Ongoing, 1), Is.EqualTo(0));
        }

        [Test]
        public void StatMultiplier_CombinesLevelAndLimitBreak()
        {
            Assert.That(LevelRules.StatMultiplier(1), Is.EqualTo(1f).Within(1e-5));
            Assert.That(LevelRules.StatMultiplier(11), Is.EqualTo(1.2f).Within(1e-5));
            var u = new OwnedUnit { unitId = "a", level = 11, limitBreak = 1 };
            Assert.That(ProfileRules.UnitStatMultiplier(u), Is.EqualTo(1.2f * 1.08f).Within(1e-4));
            Assert.That(ProfileRules.UnitStatMultiplier(null), Is.EqualTo(1f));
        }

        [Test]
        public void Migrate_Version1_SetsLevelOneAndBumpsVersion()
        {
            var p = new ProfileData { version = 1 };
            p.units.Add(new OwnedUnit { unitId = "a", level = 0, xp = -5 });
            Assert.That(ProfileRules.Migrate(p), Is.True);
            Assert.That(p.version, Is.EqualTo(ProfileData.CurrentVersion));
            Assert.That(p.units[0].level, Is.EqualTo(1));
            Assert.That(p.units[0].xp, Is.EqualTo(0));
        }

        [Test]
        public void Migrate_RejectsUnknownVersions()
        {
            Assert.That(ProfileRules.Migrate(new ProfileData { version = 0 }), Is.False);
            Assert.That(ProfileRules.Migrate(new ProfileData { version = ProfileData.CurrentVersion + 1 }), Is.False);
            Assert.That(ProfileRules.Migrate(null), Is.False);
        }
    }
}
