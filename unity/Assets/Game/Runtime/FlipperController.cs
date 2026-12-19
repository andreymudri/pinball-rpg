using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// One auto-flipper: a kinematic body driven through rest -> up -> hold -> down.
    public class FlipperController : MonoBehaviour
    {
        enum State { Rest, Up, Hold, Down }

        /// -1 = left (blade points right), +1 = right (blade points left).
        public int Side { get; private set; }
        public Vector2 PivotPx { get; private set; }
        public bool Assist { get; set; }

        PhysicsTuning t;
        BallController ball;
        Rigidbody2D rb;
        Collider2D col;
        State state = State.Rest;
        float angle, restAngle, upAngle, timer, omega; // degrees, counter-clockwise (y up); omega in rad/s

        public static FlipperController Create(int side, Vector2 pivotPx, PhysicsTuning t, BallController ball)
        {
            var go = new GameObject(side < 0 ? "FlipperL" : "FlipperR");
            var f = go.AddComponent<FlipperController>();
            f.Side = side;
            f.PivotPx = pivotPx;
            f.t = t;
            f.ball = ball;
            f.Assist = t.flipAssist;
            f.restAngle = side * t.flipperAngleDeg;   // blade tilted down toward the centre
            f.upAngle = -side * t.flipperAngleDeg;
            f.angle = f.restAngle;

            go.transform.position = PxSpace.ToWorld(pivotPx);
            go.transform.rotation = Quaternion.Euler(0, 0, f.angle);
            f.rb = go.AddComponent<Rigidbody2D>();
            f.rb.bodyType = RigidbodyType2D.Kinematic;
            f.rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            float dir = -side, len = t.flipperLength * PxSpace.Scale, s = PxSpace.Scale;
            var poly = go.AddComponent<PolygonCollider2D>();
            poly.points = new[]
            {
                new Vector2(0, 14 * s), new Vector2(dir * len, 6 * s),
                new Vector2(dir * len, -6 * s), new Vector2(0, -14 * s),
            };
            poly.sharedMaterial = new PhysicsMaterial2D { bounciness = 0.2f, friction = 0.3f };
            f.col = poly;

            var vis = SpriteFactory.Make("Vis", SpriteFactory.Square, new Color(0.95f, 0.95f, 1f), 1);
            vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = new Vector3(dir * len / 2f, 0, 0);
            vis.transform.localScale = new Vector3(len, 20 * s, 1);
            return f;
        }

        public bool InReach(Vector2 ballPx) => Vector2.Distance(ballPx, PivotPx) <= t.autoFlipRadius;

        public void Flip()
        {
            if (state != State.Rest && state != State.Down) return;
            state = State.Up;
            Sfx.Play(Sfx.Cue.Flip, 0.35f, 0.08f);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Step(dt);
            CheckAutoFlip();
        }

        void Step(float dt)
        {
            float speed = Mathf.Abs(upAngle - restAngle) / t.flipTime;
            float prev = angle;
            switch (state)
            {
                case State.Up:
                    angle = Mathf.MoveTowards(angle, upAngle, speed * dt);
                    if (Mathf.Approximately(angle, upAngle)) { state = State.Hold; timer = t.flipHold; }
                    break;
                case State.Hold:
                    timer -= dt;
                    if (timer <= 0f) state = State.Down;
                    break;
                case State.Down:
                    angle = Mathf.MoveTowards(angle, restAngle, speed * 0.4f * dt);
                    if (Mathf.Approximately(angle, restAngle)) { state = State.Rest; timer = t.flipCooldown; }
                    break;
                default:
                    timer -= dt;
                    break;
            }
            omega = (angle - prev) * Mathf.Deg2Rad / dt;
            rb.MoveRotation(angle);
            if (Assist && state == State.Up) ApplyAssist();
        }

        /// Guarantee the ball at least the flipper's surface speed at the contact point.
        void ApplyAssist()
        {
            if (!ball.Touching.Contains(col)) return;
            Vector2 r = ball.Body.position - PxSpace.ToWorld(PivotPx);
            var surface = new Vector2(-omega * r.y, omega * r.x);
            if (surface.magnitude < 0.01f) return;
            Vector2 n = surface.normalized;
            float along = Vector2.Dot(ball.Body.linearVelocity, n);
            if (along < surface.magnitude) ball.Body.linearVelocity += n * (surface.magnitude - along);
        }

        /// Fires when the ball is about to reach the resting blade, not merely near it. The swing
        /// takes only flipTime (~0.07 s), so flipping on proximity alone swings and drops back
        /// before a falling ball arrives. This estimates time to contact from the ball's distance
        /// to the blade and its speed toward it.
        void CheckAutoFlip()
        {
            if (state != State.Rest || timer > 0f || ball.Frozen) return;
            if (ShouldAutoFlip(Side, PivotPx, ball.PositionPx, ball.VelocityPx, t)) Flip();
        }

        /// The auto-flip decision in field pixels (y down) for the flipper on `side` (-1 left, +1 right).
        /// A ball sliding toward the tip near the pivot waits: the blade barely moves there, so a flip
        /// only sends a ball that rolled off the side slope back up it, forever. It flips once the ball
        /// reaches the sweet spot. A ball falling onto the pivot still flips, since waiting gains nothing.
        public static bool ShouldAutoFlip(int side, Vector2 pivotPx, Vector2 ballPx, Vector2 velPx, PhysicsTuning t)
        {
            if ((ballPx - pivotPx).magnitude > t.autoFlipRadius) return false;

            // Resting blade as a segment from the pivot to the tip, tilted down toward the centre.
            float rad = t.flipperAngleDeg * Mathf.Deg2Rad;
            var along = new Vector2(-side * Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 seg = along * t.flipperLength;
            float u = Mathf.Clamp01(Vector2.Dot(ballPx - pivotPx, seg) / seg.sqrMagnitude);
            Vector2 toBall = ballPx - (pivotPx + seg * u);
            float dist = toBall.magnitude;
            if (dist < 0.01f) return true;
            Vector2 n = toBall / dist;
            if (n.y > 0f) return false;                              // ball is under the blade

            float approach = -Vector2.Dot(velPx, n);                 // px/s toward the blade
            float slide = Vector2.Dot(velPx, along);                 // px/s toward the tip
            if (u < t.autoFlipSweetSpot && slide > 0f && slide >= approach) return false;

            float halfThickness = Mathf.Lerp(14f, 6f, u);
            float gap = dist - t.ballRadius - halfThickness;
            if (gap <= t.autoFlipContactGap) return true;
            if (approach <= 0f) return false;                        // moving away or sliding along
            return gap / approach <= t.autoFlipLeadTime;
        }
    }
}
