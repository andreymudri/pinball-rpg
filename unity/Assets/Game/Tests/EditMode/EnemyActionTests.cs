using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class EnemyActionRunnerTests
    {
        static readonly EnemyAction Hit = new EnemyAction(EnemyActionKind.Attack, 10f, windup: 1f, cooldown: 2f);
        static readonly EnemyAction Shield = new EnemyAction(EnemyActionKind.Barrier, 3f, windup: 0.5f, cooldown: 1f);

        [Test]
        public void EmptyPattern_NeverFires()
        {
            var r = new EnemyActionRunner(new EnemyAction[0], 0f);
            Assert.That(r.Tick(100f, out _), Is.False);
            Assert.That(r.Current, Is.EqualTo(EnemyActionRunner.Phase.Idle));
        }

        [Test]
        public void FiresAfterFirstDelayThenWindup()
        {
            var r = new EnemyActionRunner(new[] { Hit }, firstDelay: 2f);
            Assert.That(r.Tick(1.9f, out _), Is.False);
            Assert.That(r.Tick(0.2f, out _), Is.False);           // now winding up
            Assert.That(r.IsWindingUp, Is.True);
            Assert.That(r.Tick(1f, out var fired), Is.True);
            Assert.That(fired.Kind, Is.EqualTo(EnemyActionKind.Attack));
            Assert.That(fired.Amount, Is.EqualTo(10f));
        }

        [Test]
        public void CyclesThroughPatternInOrder()
        {
            var r = new EnemyActionRunner(new[] { Hit, Shield }, firstDelay: 0f);
            r.Tick(0.01f, out _);                                  // into Hit's windup
            Assert.That(r.Tick(1f, out var a), Is.True);
            Assert.That(a.Kind, Is.EqualTo(EnemyActionKind.Attack));
            r.Tick(1f, out _);                                     // Shield cooldown done -> windup
            Assert.That(r.Tick(0.5f, out var b), Is.True);
            Assert.That(b.Kind, Is.EqualTo(EnemyActionKind.Barrier));
            Assert.That(r.Index, Is.EqualTo(0));
        }

        [Test]
        public void Interrupt_RestartsSameActionFromCooldown()
        {
            var r = new EnemyActionRunner(new[] { Hit, Shield }, firstDelay: 0f);
            r.Tick(0.01f, out _);
            Assert.That(r.IsWindingUp, Is.True);
            Assert.That(r.Interrupt(), Is.True);
            Assert.That(r.Current, Is.EqualTo(EnemyActionRunner.Phase.Cooldown));
            Assert.That(r.Timer, Is.EqualTo(2f));
            Assert.That(r.Index, Is.EqualTo(0));
            Assert.That(r.Interrupt(), Is.False);
        }

        [Test]
        public void SpeedMultiplier_ShortensWaits()
        {
            var r = new EnemyActionRunner(new[] { Hit }, firstDelay: 2f) { SpeedMultiplier = 2f };
            r.Tick(1f, out _);                                     // 2 s of cooldown at 2x
            Assert.That(r.IsWindingUp, Is.True);
            Assert.That(r.Tick(0.5f, out _), Is.True);             // 1 s windup at 2x
        }

        [Test]
        public void ZeroWindup_FiresOnTheSameTick()
        {
            var instant = new EnemyAction(EnemyActionKind.Attack, 5f, windup: 0f, cooldown: 1f);
            var r = new EnemyActionRunner(new[] { instant }, firstDelay: 1f);
            Assert.That(r.Tick(1f, out var fired), Is.True);
            Assert.That(fired.Amount, Is.EqualTo(5f));
        }
    }

    public class EnemyRulesTests
    {
        [TestCase(50, 100, 0.5f, true)]
        [TestCase(51, 100, 0.5f, false)]
        [TestCase(10, 100, 0f, false)]
        [TestCase(0, 100, 0.5f, false)]
        public void IsEnraged(int hp, int max, float threshold, bool expected) =>
            Assert.That(EnemyRules.IsEnraged(hp, max, threshold), Is.EqualTo(expected));

        [Test]
        public void Barrier_AbsorbsNormalHits_PowerHitsBreakThrough()
        {
            Assert.That(EnemyRules.DamageThroughBarrier(30, barrierUp: true, powerHit: false), Is.EqualTo(0));
            Assert.That(EnemyRules.DamageThroughBarrier(30, barrierUp: true, powerHit: true), Is.EqualTo(30));
            Assert.That(EnemyRules.DamageThroughBarrier(30, barrierUp: false, powerHit: false), Is.EqualTo(30));
        }
    }

    public class PowerFlipRulesTests
    {
        static readonly float[] Thresholds = { 0.35f, 0.7f, 1.1f };

        [TestCase(0f, 0)]
        [TestCase(0.34f, 0)]
        [TestCase(0.35f, 1)]
        [TestCase(0.9f, 2)]
        [TestCase(5f, 3)]
        public void LevelFor(float seconds, int expected) =>
            Assert.That(PowerFlipRules.LevelFor(seconds, Thresholds), Is.EqualTo(expected));

        [TestCase(0f, -1)]
        [TestCase(359f, -1)]
        [TestCase(360f, 1)]
        [TestCase(719f, 1)]
        public void TapSide_SplitsTheScreenInHalf(float x, int expected) =>
            Assert.That(PowerFlipRules.TapSide(x, 720f), Is.EqualTo(expected));
    }
}
