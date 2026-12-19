using NUnit.Framework;
using PinballRpg.Data;
using PinballRpg.Runtime;
using UnityEngine;

namespace PinballRpg.Tests
{
    /// The auto-flip decision, in field pixels (y down). A ball that rolls down the side slope reaches
    /// the left flipper at its pivot, where the blade has almost no speed. Flipping there only sent it
    /// back up the slope, and on the A31 it cycled slope -> pivot -> slope for 90 s while the party died.
    public class AutoFlipTests
    {
        PhysicsTuning t;

        [SetUp]
        public void SetUp() => t = ScriptableObject.CreateInstance<PhysicsTuning>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(t);

        static readonly Vector2 Pivot = FieldLayout.LeftPivot;

        // A point on the left resting blade at fraction u from the pivot, with the ball resting on it.
        Vector2 OnBlade(float u)
        {
            float rad = t.flipperAngleDeg * Mathf.Deg2Rad;        // blade tilts down toward the centre
            var along = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var up = new Vector2(along.y, -along.x);              // perpendicular, pointing up (y down)
            float halfThickness = Mathf.Lerp(14f, 6f, u);         // the blade tapers toward the tip
            return Pivot + along * (t.flipperLength * u) + up * (t.ballRadius + halfThickness + 2f);
        }

        bool Decide(Vector2 ballPx, Vector2 velPx) =>
            FlipperController.ShouldAutoFlip(-1, Pivot, ballPx, velPx, t);

        [Test]
        public void BallSlidingOntoThePivotWaits()
        {
            // The A31 case: coming off the slope at about 550 px/s, down and toward the tip.
            Assert.IsFalse(Decide(OnBlade(0.02f), new Vector2(410f, 360f)));
            Assert.IsFalse(Decide(OnBlade(0.2f), new Vector2(450f, 260f)));
        }

        [Test]
        public void BallRollingPastTheSweetSpotFlips()
        {
            Assert.IsTrue(Decide(OnBlade(0.5f), new Vector2(450f, 260f)));
            Assert.IsTrue(Decide(OnBlade(0.9f), new Vector2(450f, 260f)));
        }

        [Test]
        public void BallFallingOntoThePivotStillFlips()
        {
            // Mostly vertical: it bounces off, so waiting gains nothing.
            Assert.IsTrue(Decide(OnBlade(0.05f), new Vector2(40f, 900f)));
        }

        [Test]
        public void BallStoppedNearThePivotFlips()
        {
            // Not moving toward the tip any more: flip rather than hold it forever.
            Assert.IsTrue(Decide(OnBlade(0.1f), Vector2.zero));
        }

        [Test]
        public void BallFallingOntoTheTipFlipsInTime()
        {
            // 50 px above the tip at 1500 px/s: inside the lead time. The coarse radius must cover the
            // blade plus the ball plus that lead, or a longer blade misses balls coming down on its tip.
            float rad = t.flipperAngleDeg * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var up = new Vector2(along.y, -along.x);
            Vector2 ball = Pivot + along * t.flipperLength + up * (t.ballRadius + 6f + 50f);
            Assert.IsTrue(Decide(ball, -up * 1500f));
        }

        [Test]
        public void BallFarAwayDoesNothing()
        {
            Assert.IsFalse(Decide(new Vector2(360f, 400f), new Vector2(0f, 500f)));
        }
    }
}
