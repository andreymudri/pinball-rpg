using System;
using System.Collections.Generic;

namespace PinballRpg.Core
{
    public enum EnemyActionKind { Attack, Barrier, Summon }

    /// One step of an enemy's pattern: wait `Cooldown`, telegraph for `Windup`, then fire.
    public readonly struct EnemyAction
    {
        public readonly EnemyActionKind Kind;
        /// Attack: damage. Barrier: seconds. Summon: how many minions.
        public readonly float Amount;
        public readonly float Windup;
        public readonly float Cooldown;

        public EnemyAction(EnemyActionKind kind, float amount, float windup, float cooldown)
        {
            Kind = kind;
            Amount = amount;
            Windup = Math.Max(0f, windup);
            Cooldown = Math.Max(0f, cooldown);
        }
    }

    /// Cycles through an enemy's pattern. Pure state machine: the caller ticks it
    /// and performs whatever action it reports as fired.
    public sealed class EnemyActionRunner
    {
        public enum Phase { Idle, Cooldown, Windup }

        readonly IReadOnlyList<EnemyAction> pattern;

        public int Index { get; private set; }
        public Phase Current { get; private set; }
        /// Seconds left in the current phase.
        public float Timer { get; private set; }
        /// >1 makes everything faster (enrage).
        public float SpeedMultiplier { get; set; } = 1f;

        public bool IsWindingUp => Current == Phase.Windup;
        public EnemyAction CurrentAction => pattern[Index];

        public EnemyActionRunner(IReadOnlyList<EnemyAction> pattern, float firstDelay)
        {
            this.pattern = pattern ?? Array.Empty<EnemyAction>();
            if (this.pattern.Count == 0)
            {
                Current = Phase.Idle;
                return;
            }
            Current = Phase.Cooldown;
            Timer = Math.Max(0f, firstDelay);
        }

        /// Advances time. Returns true (and the action) when an action fires.
        /// At most one action fires per call.
        public bool Tick(float dt, out EnemyAction fired)
        {
            fired = default;
            if (Current == Phase.Idle || dt <= 0f) return false;
            Timer -= dt * Math.Max(0.01f, SpeedMultiplier);
            if (Timer > 0f) return false;

            if (Current == Phase.Cooldown)
            {
                Current = Phase.Windup;
                Timer = CurrentAction.Windup;
                if (Timer > 0f) return false;
            }

            fired = CurrentAction;
            Index = (Index + 1) % pattern.Count;
            Current = Phase.Cooldown;
            Timer = CurrentAction.Cooldown;
            return true;
        }

        /// A wind-up broken by the player: the same action restarts from its cooldown.
        /// Returns true if something was interrupted.
        public bool Interrupt()
        {
            if (Current != Phase.Windup) return false;
            Current = Phase.Cooldown;
            Timer = CurrentAction.Cooldown;
            return true;
        }
    }

    public static class EnemyRules
    {
        /// Enrage when HP falls to or below the threshold fraction (0 disables it).
        public static bool IsEnraged(int hp, int maxHp, float thresholdFraction) =>
            thresholdFraction > 0f && maxHp > 0 && hp > 0 && hp <= maxHp * thresholdFraction;

        /// Damage a hit deals to an enemy behind a barrier: power hits break through, others are absorbed.
        public static int DamageThroughBarrier(int damage, bool barrierUp, bool powerHit) =>
            barrierUp && !powerHit ? 0 : damage;
    }

    public static class PowerFlipRules
    {
        /// Level reached after holding for `chargeSeconds`: how many thresholds were passed (0 = none).
        public static int LevelFor(float chargeSeconds, IReadOnlyList<float> thresholds)
        {
            int level = 0;
            for (int i = 0; i < thresholds.Count; i++)
                if (chargeSeconds >= thresholds[i]) level = i + 1;
            return level;
        }

        /// Flipper side for a tap at screen x: -1 = left half, +1 = right half.
        public static int TapSide(float x, float screenWidth) => x < screenWidth / 2f ? -1 : 1;
    }
}
