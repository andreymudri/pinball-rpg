using System;

// Pure combat rules: no UnityEngine references (see Game.Core.asmdef), so they
// are unit-tested in edit mode and stay identical whatever drives them.
namespace PinballRpg.Core
{
    public static class CombatMath
    {
        /// Every this many combo hits adds +100% damage.
        public const int ComboStep = 50;

        public static float ComboMultiplier(int combo) => 1f + Math.Max(0, combo) / (float)ComboStep;

        public static int HitDamage(float baseDamage, int combo, float powerMultiplier)
        {
            if (baseDamage <= 0f || powerMultiplier <= 0f) return 0;
            return (int)Math.Round(baseDamage * powerMultiplier * ComboMultiplier(combo), MidpointRounding.AwayFromZero);
        }
    }

    public static class SpeedLimit
    {
        /// Factor to multiply a velocity by so its length does not exceed max.
        public static float ClampScale(float speed, float max)
        {
            if (max <= 0f) return 0f;
            return speed > max ? max / speed : 1f;
        }
    }

    public sealed class ComboTracker
    {
        public int Count { get; private set; }
        public int Best { get; private set; }

        public void Hit()
        {
            Count++;
            if (Count > Best) Best = Count;
        }

        public void Break() => Count = 0;

        /// Adds `hits` to the combo at once (combo-surge skills).
        public void Add(int hits)
        {
            if (hits <= 0) return;
            Count += hits;
            if (Count > Best) Best = Count;
        }
    }

    public sealed class SkillGauge
    {
        public float Need { get; }
        public float Value { get; private set; }
        public bool IsReady => Value >= Need;
        public float Fraction => Value / Need;

        public SkillGauge(float need)
        {
            if (need <= 0f) throw new ArgumentOutOfRangeException(nameof(need), "Gauge need must be positive.");
            Need = need;
        }

        public void Add(float amount)
        {
            if (amount <= 0f) return;
            Value = Math.Min(Need, Value + amount);
        }

        public bool TryConsume()
        {
            if (!IsReady) return false;
            Value = 0f;
            return true;
        }
    }

    /// Shared party HP pool (the whole party loses together).
    public sealed class PartyHealth
    {
        public int Max { get; }
        public int Current { get; private set; }
        public bool IsDefeated => Current <= 0;

        public PartyHealth(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max), "Max HP must be positive.");
            Max = max;
            Current = max;
        }

        public void Damage(int amount)
        {
            if (amount <= 0) return;
            Current = Math.Max(0, Current - amount);
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDefeated) return;
            Current = Math.Min(Max, Current + amount);
        }
    }

    public sealed class CombatClock
    {
        public float Limit { get; }
        public float Elapsed { get; private set; }
        public float Remaining => Math.Max(0f, Limit - Elapsed);
        public bool IsExpired => Elapsed >= Limit;

        public CombatClock(float limitSeconds)
        {
            if (limitSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(limitSeconds), "Time limit must be positive.");
            Limit = limitSeconds;
        }

        public void Tick(float dt)
        {
            if (dt > 0f) Elapsed = Math.Min(Limit, Elapsed + dt);
        }
    }

    public enum CombatOutcome { Ongoing, Victory, DefeatHp, DefeatTime }

    public static class OutcomeRules
    {
        /// Clearing the last wave wins even on the frame the clock runs out;
        /// running out of HP beats running out of time.
        public static CombatOutcome Evaluate(bool allWavesCleared, PartyHealth hp, CombatClock clock)
        {
            if (allWavesCleared) return CombatOutcome.Victory;
            if (hp.IsDefeated) return CombatOutcome.DefeatHp;
            if (clock.IsExpired) return CombatOutcome.DefeatTime;
            return CombatOutcome.Ongoing;
        }

        /// The stage is cleared as soon as the last wave is down, before the next-wave delay
        /// runs out. `waveDown` is true while that delay is running.
        public static bool StageCleared(int waveIndex, int waveCount, bool waveDown) =>
            waveIndex >= waveCount || (waveDown && waveIndex == waveCount - 1);
    }
}
