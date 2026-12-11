using UnityEngine;

namespace PinballRpg.Data
{
    /// Every physics and feel constant, in pixels on the 720x1280 field (y down).
    [CreateAssetMenu(menuName = "PinballRpg/Physics Tuning", fileName = "PhysicsTuning")]
    public class PhysicsTuning : ScriptableObject
    {
        public float gravity = 1400f;
        public float ballRadius = 18f;
        [Tooltip("Hard cap on ball speed. Bumper kicks add energy, so without it the ball runs away.")]
        public float maxBallSpeed = 3200f;
        public float ballBounce = 0.5f;
        public float ballFriction = 0.05f;

        public float flipperLength = 150f;
        public float flipperAngleDeg = 30f;
        public float flipTime = 0.07f;
        public float flipHold = 0.10f;
        public float flipCooldown = 0.05f;
        public float autoFlipRadius = 175f;
        [Tooltip("Engine-independent fix that guarantees the flipper's surface speed on contact.")]
        public bool flipAssist = true;

        public float powerChargeTime = 0.6f;
        public float powerSpeed = 2600f;
        public float powerMultiplier = 3f;
        public float powerDuration = 1f;

        public float bumperKick = 250f;
        public float enemyBounce = 0.9f;
        public float wallBounce = 0.4f;
    }
}
