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

        public float flipperLength = 165f;
        public float flipperAngleDeg = 30f;
        public float flipTime = 0.07f;
        public float flipHold = 0.10f;
        public float flipCooldown = 0.05f;
        [Tooltip("Coarse filter: auto-flip only looks at the ball within this distance of the pivot.")]
        public float autoFlipRadius = 190f;
        [Tooltip("Auto-flip fires when the ball is this many seconds from touching the resting blade, " +
                 "so the blade meets it mid-swing instead of swinging early and missing.")]
        public float autoFlipLeadTime = 0.04f;
        [Tooltip("A ball this close to the resting blade (px) is flipped right away, e.g. when it rolls down the blade.")]
        public float autoFlipContactGap = 6f;
        [Tooltip("A ball sliding toward the tip closer to the pivot than this share of the blade waits for the " +
                 "sweet spot. Flipping at the pivot sent a ball off the side slope straight back up it.")]
        [Range(0f, 1f)] public float autoFlipSweetSpot = 0.35f;
        [Tooltip("Engine-independent fix that guarantees the flipper's surface speed on contact.")]
        public bool flipAssist = true;

        [Header("Power flip (hold to charge, release near a flipper)")]
        [Tooltip("Seconds of holding needed for levels 1, 2 and 3.")]
        public float[] powerLevelThresholds = { 0.35f, 0.7f, 1.1f };
        [Tooltip("Launch speed (px/s) per level.")]
        public float[] powerLevelSpeeds = { 2000f, 2600f, 3200f };
        [Tooltip("Damage multiplier per level while powered.")]
        public float[] powerLevelMultipliers = { 2f, 3f, 4f };
        public float powerDuration = 1f;
        [Tooltip("Level 3 also hits every enemy for this much.")]
        public float shockwaveDamage = 60f;

        public float bumperKick = 250f;
        public float enemyBounce = 0.9f;
        public float wallBounce = 0.4f;
    }
}
