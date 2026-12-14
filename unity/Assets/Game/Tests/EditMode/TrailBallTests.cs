using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class TrailBallTests
    {
        [Test]
        public void Trail_InterpolatesBetweenSamples()
        {
            var trail = new Trail(8);
            trail.Record(0f, 0f, 0f);
            trail.Record(1f, 10f, 20f);
            Assert.That(trail.TrySample(0.5f, out var x, out var y), Is.True);
            Assert.That(x, Is.EqualTo(5f).Within(1e-4));
            Assert.That(y, Is.EqualTo(10f).Within(1e-4));
        }

        [Test]
        public void Trail_CannotSampleBeforeItsOldestPoint()
        {
            var trail = new Trail(8);
            Assert.That(trail.TrySample(0f, out _, out _), Is.False);
            trail.Record(1f, 0f, 0f);
            Assert.That(trail.TrySample(0.9f, out _, out _), Is.False);
            trail.Clear();
            Assert.That(trail.Count, Is.EqualTo(0));
        }

        [Test]
        public void Trail_DropsOldestWhenFullAndIgnoresOutOfOrderSamples()
        {
            var trail = new Trail(3);
            for (int i = 0; i < 5; i++) trail.Record(i, i, 0f);
            trail.Record(3f, 99f, 99f);   // not newer than the last sample: ignored
            Assert.That(trail.Count, Is.EqualTo(3));
            Assert.That(trail.TrySample(1.5f, out _, out _), Is.False);
            Assert.That(trail.TrySample(3.5f, out var x, out _), Is.True);
            Assert.That(x, Is.EqualTo(3.5f).Within(1e-4));
        }

        [Test]
        public void Followers_HitForHalfAndChargeTheirOwnGaugeMost()
        {
            Assert.That(FollowerRules.BallAttack(20f, true), Is.EqualTo(20f));
            Assert.That(FollowerRules.BallAttack(20f, false), Is.EqualTo(10f));
            Assert.That(FollowerRules.GaugeFor(1, 1), Is.EqualTo(1f));
            Assert.That(FollowerRules.GaugeFor(0, 1), Is.EqualTo(0.25f));
            Assert.That(FollowerRules.Delay(1), Is.GreaterThan(FollowerRules.Delay(0)));
        }

        [Test]
        public void Followers_ReachWhereTheLeaderTouched()
        {
            // Leader radius 18 touching an enemy of radius 40 has its center 58 px away.
            Assert.That(FollowerRules.Touches(58f, 0f, 18f, 0f, 0f, 40f), Is.True);
            Assert.That(FollowerRules.Touches(70f, 0f, 18f, 0f, 0f, 40f), Is.False);
        }

        [Test]
        public void HitGate_CountsAPassOnce()
        {
            var gate = new HitGate(0.3f);
            Assert.That(gate.TryHit(1, 7, 0f), Is.True);
            Assert.That(gate.TryHit(1, 7, 0.1f), Is.False);
            Assert.That(gate.TryHit(2, 7, 0.1f), Is.True);
            Assert.That(gate.TryHit(1, 7, 0.35f), Is.True);
        }
    
        [Test]
        public void HitReplay_EachFollowerReplaysEachLeaderHitOnce()
        {
            var replay = new HitReplay(2);
            replay.Add(1.00f, 7, 10f, 20f);
            replay.Add(1.05f, 9);
            var due = new List<HitReplay.Hit>();
            replay.Due(0, 1.02f, due);
            Assert.That(due.Select(h => h.Target), Is.EqualTo(new[] { 7 }));
            Assert.That(due[0].X, Is.EqualTo(10f));
            Assert.That(due[0].Y, Is.EqualTo(20f));
            due.Clear();
            replay.Due(0, 1.20f, due);
            Assert.That(due.Select(h => h.Target), Is.EqualTo(new[] { 9 }));
            due.Clear();
            replay.Due(0, 1.30f, due);
            Assert.That(due, Is.Empty);
            replay.Due(1, 1.30f, due);
            Assert.That(due.Select(h => h.Target), Is.EqualTo(new[] { 7, 9 }));
        }

        [Test]
        public void HitReplay_ClearAndPruneDropHits()
        {
            var replay = new HitReplay(1);
            replay.Add(1f, 1);
            replay.Add(2f, 2);
            replay.Prune(1.5f);
            Assert.That(replay.Pending, Is.EqualTo(1));
            replay.Clear();
            var due = new List<HitReplay.Hit>();
            replay.Due(0, 5f, due);
            Assert.That(due, Is.Empty);
        }
    
        [Test]
        public void TouchPoint_SitsAtTheSumOfTheRadii()
        {
            FollowerRules.TouchPoint(100f, 0f, 0f, 0f, 58f, out var x, out var y);
            Assert.That(x, Is.EqualTo(58f).Within(1e-4));
            Assert.That(y, Is.EqualTo(0f).Within(1e-4));
            FollowerRules.TouchPoint(3f, 4f, 0f, 0f, 10f, out x, out y);
            Assert.That(x, Is.EqualTo(6f).Within(1e-4));
            Assert.That(y, Is.EqualTo(8f).Within(1e-4));
        }
    
        [Test]
        public void TrailTime_CapsTheStreakLength()
        {
            Assert.That(FollowerRules.TrailTime(500f), Is.EqualTo(FollowerRules.TrailSeconds));
            Assert.That(FollowerRules.TrailTime(4000f) * 4000f, Is.EqualTo(FollowerRules.TrailMaxPx).Within(1e-3));
        }
    
        [Test]
        public void SecondsBackFor_MeasuresDistanceAlongThePath()
        {
            var trail = new Trail(16);
            // 1000 px/s to the right for 0.1 s, then straight back left (a rebound at x = 100).
            trail.Record(0.0f, 0f, 0f);
            trail.Record(0.1f, 100f, 0f);
            trail.Record(0.2f, 0f, 0f);
            // From t = 0.2, 150 px of path reaches back to x = 50 on the first leg: 0.15 s,
            // although the straight-line chord there is only 50 px.
            Assert.That(trail.SecondsBackFor(0.2f, 150f, 1f), Is.EqualTo(0.15f).Within(1e-4));
            Assert.That(trail.SecondsBackFor(0.2f, 50f, 1f), Is.EqualTo(0.05f).Within(1e-4));
            Assert.That(trail.SecondsBackFor(0.2f, 150f, 0.12f), Is.EqualTo(0.12f).Within(1e-4));
            // The path runs out: only 0.2 s of it exists.
            Assert.That(trail.SecondsBackFor(0.2f, 1000f, 1f), Is.EqualTo(0.2f).Within(1e-4));
        }
    }
}
