using System.Collections.Generic;
using UnityEngine;

namespace PinballProto
{
    /// Forwards the ball's collisions to the prototype and tracks what it is touching.
    public class BallProbe : MonoBehaviour
    {
        public PinballPrototype Owner;
        public readonly HashSet<Collider2D> Touching = new HashSet<Collider2D>();

        void OnCollisionEnter2D(Collision2D c)
        {
            Touching.Add(c.collider);
            Owner.OnBallHit(c.collider);
        }

        void OnCollisionStay2D(Collision2D c) => Touching.Add(c.collider);

        void OnCollisionExit2D(Collision2D c) => Touching.Remove(c.collider);
    }
}
