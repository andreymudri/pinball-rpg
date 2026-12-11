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
            if (state == State.Rest || state == State.Down) state = State.Up;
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

        void CheckAutoFlip()
        {
            if (state != State.Rest || timer > 0f || ball.Frozen) return;
            Vector2 d = ball.PositionPx - PivotPx;
            if (d.magnitude > t.autoFlipRadius) return;
            if (d.x * -Side < -t.ballRadius) return;   // behind the pivot, not over the blade
            if (d.y < -110f) return;                   // too far above
            if (ball.VelocityPx.y < -150f) return;     // already rising fast
            Flip();
        }
    }
}
