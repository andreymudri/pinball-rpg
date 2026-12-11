using System;
using System.Collections.Generic;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// The ball: body, speed cap, and collision events. Runs after the flippers
    /// (execution order 100) so the cap applies to anything they added this step.
    [DefaultExecutionOrder(100)]
    public class BallController : MonoBehaviour
    {
        public event Action<Collider2D> Hit;
        public readonly HashSet<Collider2D> Touching = new HashSet<Collider2D>();

        public Rigidbody2D Body { get; private set; }
        PhysicsTuning tuning;

        public static BallController Create(PhysicsTuning t)
        {
            var go = SpriteFactory.Make("Ball", SpriteFactory.Circle, new Color(1f, 0.85f, 0.35f), 2);
            go.transform.localScale = Vector3.one * (t.ballRadius * 2 * PxSpace.Scale);
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.sharedMaterial = new PhysicsMaterial2D { bounciness = t.ballBounce, friction = t.ballFriction };
            var rb = go.AddComponent<Rigidbody2D>();
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
            rb.mass = 1f;
            var ball = go.AddComponent<BallController>();
            ball.Body = rb;
            ball.tuning = t;
            return ball;
        }

        public Vector2 PositionPx => PxSpace.ToPx(Body.position);

        public Vector2 VelocityPx
        {
            get => PxSpace.VelToPx(Body.linearVelocity);
            set => Body.linearVelocity = PxSpace.VelToWorld(value);
        }

        public bool Frozen
        {
            get => !Body.simulated;
            set => Body.simulated = !value;
        }

        public void Respawn(Vector2 positionPx, Vector2 velocityPx)
        {
            Body.position = PxSpace.ToWorld(positionPx);
            transform.position = Body.position;
            VelocityPx = velocityPx;
            Body.angularVelocity = 0f;
            Touching.Clear();
        }

        public void Kick(Vector2 directionPx, float speedPx)
        {
            Body.AddForce(PxSpace.VelToWorld(directionPx.normalized * speedPx) * Body.mass, ForceMode2D.Impulse);
        }

        void FixedUpdate()
        {
            Vector2 v = Body.linearVelocity;
            float scale = SpeedLimit.ClampScale(v.magnitude, tuning.maxBallSpeed * PxSpace.Scale);
            if (scale < 1f) Body.linearVelocity = v * scale;
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            Touching.Add(c.collider);
            Hit?.Invoke(c.collider);
        }

        void OnCollisionStay2D(Collision2D c) => Touching.Add(c.collider);

        void OnCollisionExit2D(Collision2D c) => Touching.Remove(c.collider);
    }
}
