using System;
using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class CombatMathTests
    {
        [TestCase(0, 1f)]
        [TestCase(25, 1.5f)]
        [TestCase(50, 2f)]
        [TestCase(-5, 1f)]
        public void ComboMultiplier_GrowsByStep(int combo, float expected) =>
            Assert.That(CombatMath.ComboMultiplier(combo), Is.EqualTo(expected).Within(1e-5f));

        [Test]
        public void HitDamage_AppliesPowerAndCombo() =>
            Assert.That(CombatMath.HitDamage(10f, 50, 3f), Is.EqualTo(60));

        [Test]
        public void HitDamage_RoundsHalfAwayFromZero() =>
            Assert.That(CombatMath.HitDamage(5f, 0, 0.5f), Is.EqualTo(3)); // 2.5 -> 3

        [Test]
        public void HitDamage_NonPositiveInputsDealNothing()
        {
            Assert.That(CombatMath.HitDamage(0f, 10, 1f), Is.EqualTo(0));
            Assert.That(CombatMath.HitDamage(10f, 10, 0f), Is.EqualTo(0));
        }
    }

    public class SpeedLimitTests
    {
        [Test] public void UnderLimit_Unchanged() => Assert.That(SpeedLimit.ClampScale(100f, 200f), Is.EqualTo(1f));
        [Test] public void OverLimit_ScalesToMax() => Assert.That(4000f * SpeedLimit.ClampScale(4000f, 3200f), Is.EqualTo(3200f).Within(1e-3f));
        [Test] public void ZeroMax_Stops() => Assert.That(SpeedLimit.ClampScale(10f, 0f), Is.EqualTo(0f));
    }

    public class ComboTrackerTests
    {
        [Test]
        public void Break_ResetsCountButKeepsBest()
        {
            var c = new ComboTracker();
            c.Hit(); c.Hit(); c.Hit();
            c.Break();
            c.Hit();
            Assert.That(c.Count, Is.EqualTo(1));
            Assert.That(c.Best, Is.EqualTo(3));
        }
    }

    public class SkillGaugeTests
    {
        [Test]
        public void FillsToNeedAndCaps()
        {
            var g = new SkillGauge(3f);
            g.Add(2f);
            Assert.That(g.IsReady, Is.False);
            g.Add(5f);
            Assert.That(g.IsReady, Is.True);
            Assert.That(g.Value, Is.EqualTo(3f));
        }

        [Test]
        public void TryConsume_OnlyWhenReady()
        {
            var g = new SkillGauge(2f);
            g.Add(1f);
            Assert.That(g.TryConsume(), Is.False);
            g.Add(1f);
            Assert.That(g.TryConsume(), Is.True);
            Assert.That(g.Value, Is.EqualTo(0f));
        }

        [Test]
        public void NonPositiveNeed_Throws() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new SkillGauge(0f));
    }

    public class PartyHealthTests
    {
        [Test]
        public void DamageClampsAtZeroAndDefeats()
        {
            var hp = new PartyHealth(100);
            hp.Damage(150);
            Assert.That(hp.Current, Is.EqualTo(0));
            Assert.That(hp.IsDefeated, Is.True);
        }

        [Test]
        public void HealCapsAtMax_AndCannotRevive()
        {
            var hp = new PartyHealth(100);
            hp.Damage(30);
            hp.Heal(50);
            Assert.That(hp.Current, Is.EqualTo(100));
            hp.Damage(100);
            hp.Heal(50);
            Assert.That(hp.Current, Is.EqualTo(0));
        }
    }

    public class CombatClockTests
    {
        [Test]
        public void ExpiresAtLimit()
        {
            var c = new CombatClock(10f);
            c.Tick(9.5f);
            Assert.That(c.IsExpired, Is.False);
            Assert.That(c.Remaining, Is.EqualTo(0.5f).Within(1e-5f));
            c.Tick(1f);
            Assert.That(c.IsExpired, Is.True);
            Assert.That(c.Remaining, Is.EqualTo(0f));
        }
    }

    public class OutcomeRulesTests
    {
        [Test]
        public void StageCleared_WhenLastWaveIsDown_BeforeTheNextWaveDelayEnds() =>
            Assert.That(OutcomeRules.StageCleared(waveIndex: 2, waveCount: 3, waveDown: true), Is.True);

        [Test]
        public void StageNotCleared_WhenAnEarlierWaveIsDown() =>
            Assert.That(OutcomeRules.StageCleared(waveIndex: 1, waveCount: 3, waveDown: true), Is.False);

        [Test]
        public void StageNotCleared_WhileLastWaveFights() =>
            Assert.That(OutcomeRules.StageCleared(waveIndex: 2, waveCount: 3, waveDown: false), Is.False);

        [Test]
        public void StageCleared_PastTheLastWave() =>
            Assert.That(OutcomeRules.StageCleared(waveIndex: 3, waveCount: 3, waveDown: false), Is.True);

        [Test]
        public void Ongoing_ByDefault() =>
            Assert.That(OutcomeRules.Evaluate(false, new PartyHealth(10), new CombatClock(10f)), Is.EqualTo(CombatOutcome.Ongoing));

        [Test]
        public void ClearingWins_EvenWhenTimeJustRanOut()
        {
            var clock = new CombatClock(1f);
            clock.Tick(1f);
            Assert.That(OutcomeRules.Evaluate(true, new PartyHealth(10), clock), Is.EqualTo(CombatOutcome.Victory));
        }

        [Test]
        public void HpDefeat_BeatsTimeDefeat()
        {
            var hp = new PartyHealth(10);
            hp.Damage(10);
            var clock = new CombatClock(1f);
            clock.Tick(2f);
            Assert.That(OutcomeRules.Evaluate(false, hp, clock), Is.EqualTo(CombatOutcome.DefeatHp));
        }

        [Test]
        public void TimeDefeat_WhenClockExpires()
        {
            var clock = new CombatClock(1f);
            clock.Tick(1f);
            Assert.That(OutcomeRules.Evaluate(false, new PartyHealth(10), clock), Is.EqualTo(CombatOutcome.DefeatTime));
        }
    
        [Test]
        public void ComboAdd_RaisesCountAndBest()
        {
            var combo = new ComboTracker();
            combo.Hit();
            combo.Add(20);
            Assert.That(combo.Count, Is.EqualTo(21));
            Assert.That(combo.Best, Is.EqualTo(21));
            combo.Add(-5);
            Assert.That(combo.Count, Is.EqualTo(21));
        }

        [Test]
        public void EchoMakesFollowersHitAtFullAttack()
        {
            Assert.That(FollowerRules.BallAttack(20f, false, echo: true), Is.EqualTo(20f));
        }
    }
}
