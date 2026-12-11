using System;
using System.Collections.Generic;

// The player's persistent state and the rules that change it. Plain [Serializable]
// classes with public fields so Unity's JsonUtility can save them as-is.
// "Glimmer" is the in-game currency; it is only ever earned by playing.
namespace PinballRpg.Core
{
    [Serializable]
    public class OwnedUnit
    {
        public string unitId;
        public int stars;
        /// 0..ProfileRules.MaxLimitBreak; each duplicate adds one.
        public int limitBreak;
    }

    [Serializable]
    public class BannerPity
    {
        public string bannerId;
        public int pullsSinceTop;
        public int totalPulls;
    }

    [Serializable]
    public class ProfileData
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public int glimmer;
        public List<OwnedUnit> units = new List<OwnedUnit>();
        public List<BannerPity> pity = new List<BannerPity>();
        public List<string> clearedStages = new List<string>();
        /// Unit ids in party order (up to 3).
        public List<string> party = new List<string>();
    }

    public enum PullOutcomeKind { NewUnit, LimitBreak, ConvertedToGlimmer }

    public readonly struct PullOutcome
    {
        public readonly string UnitId;
        public readonly int Stars;
        public readonly PullOutcomeKind Kind;
        /// New limit-break level, or the glimmer refunded.
        public readonly int Value;
        public PullOutcome(string unitId, int stars, PullOutcomeKind kind, int value)
        {
            UnitId = unitId;
            Stars = stars;
            Kind = kind;
            Value = value;
        }
    }

    public static class ProfileRules
    {
        public const int MaxLimitBreak = 4;
        public const int SinglePullCost = 150;
        public const int MultiPullCost = 1500;
        public const int MultiPullSize = 10;
        public const float StatBonusPerLimitBreak = 0.08f;

        /// A new profile: the starter party and enough glimmer for a first 10-pull plus change.
        public static ProfileData NewProfile(IEnumerable<(string id, int stars)> starters, int startingGlimmer = 3000)
        {
            var p = new ProfileData { glimmer = startingGlimmer };
            foreach (var (id, stars) in starters)
            {
                p.units.Add(new OwnedUnit { unitId = id, stars = stars });
                if (p.party.Count < 3) p.party.Add(id);
            }
            return p;
        }

        public static OwnedUnit Find(ProfileData p, string unitId) => p.units.Find(u => u.unitId == unitId);

        public static bool TrySpend(ProfileData p, int cost)
        {
            if (cost < 0 || p.glimmer < cost) return false;
            p.glimmer -= cost;
            return true;
        }

        public static void Earn(ProfileData p, int amount)
        {
            if (amount > 0) p.glimmer = checked(p.glimmer + amount);
        }

        /// Glimmer refunded for a copy past max limit break.
        public static int OverflowRefund(int stars) => stars >= 5 ? 300 : stars == 4 ? 60 : 15;

        /// Adds a pulled unit: new, limit break, or (past max) converted to glimmer.
        public static PullOutcome AddPulledUnit(ProfileData p, string unitId, int stars)
        {
            var owned = Find(p, unitId);
            if (owned == null)
            {
                p.units.Add(new OwnedUnit { unitId = unitId, stars = stars });
                return new PullOutcome(unitId, stars, PullOutcomeKind.NewUnit, 0);
            }
            if (owned.limitBreak < MaxLimitBreak)
            {
                owned.limitBreak++;
                return new PullOutcome(unitId, stars, PullOutcomeKind.LimitBreak, owned.limitBreak);
            }
            int refund = OverflowRefund(stars);
            Earn(p, refund);
            return new PullOutcome(unitId, stars, PullOutcomeKind.ConvertedToGlimmer, refund);
        }

        public static BannerPity PityFor(ProfileData p, string bannerId)
        {
            var b = p.pity.Find(x => x.bannerId == bannerId);
            if (b != null) return b;
            b = new BannerPity { bannerId = bannerId };
            p.pity.Add(b);
            return b;
        }

        /// Stat multiplier from limit breaks: +8% per level.
        public static float StatMultiplier(int limitBreak) =>
            1f + StatBonusPerLimitBreak * Math.Max(0, Math.Min(MaxLimitBreak, limitBreak));

        /// Party slots can only hold owned units, without repeats, at most 3.
        public static bool TrySetParty(ProfileData p, IList<string> unitIds)
        {
            if (unitIds == null || unitIds.Count == 0 || unitIds.Count > 3) return false;
            var seen = new HashSet<string>();
            foreach (var id in unitIds)
                if (id == null || !seen.Add(id) || Find(p, id) == null) return false;
            p.party = new List<string>(unitIds);
            return true;
        }
    }

    public static class RewardRules
    {
        public const int ClearReward = 300;
        public const int FirstClearBonus = 700;
        public const int LossReward = 50;

        /// Glimmer for a finished fight. A win also pays up to +50% for HP left.
        public static int ForFight(CombatOutcome outcome, bool firstClear, float hpFraction)
        {
            switch (outcome)
            {
                case CombatOutcome.Victory:
                    float hp = Math.Max(0f, Math.Min(1f, hpFraction));
                    int reward = (int)Math.Round(ClearReward * (1f + 0.5f * hp));
                    return reward + (firstClear ? FirstClearBonus : 0);
                case CombatOutcome.DefeatHp:
                case CombatOutcome.DefeatTime:
                    return LossReward;
                default:
                    return 0;
            }
        }
    }
}

namespace PinballRpg.Core
{
    /// Spending glimmer on a banner: cost, pulls with the banner's saved pity, and adding units.
    public static class SummonRules
    {
        public static int CostFor(int count) =>
            count == ProfileRules.MultiPullSize ? ProfileRules.MultiPullCost : count * ProfileRules.SinglePullCost;

        /// Returns null (and changes nothing) when the player can't afford it or a pool is empty.
        public static List<PullOutcome> Summon(ProfileData profile, string bannerId, BannerRules rules,
            Func<int, IReadOnlyList<string>> poolForStars, IReadOnlyList<string> featuredIds, IRandom rng, int count)
        {
            if (count <= 0) return null;
            foreach (int star in rules.Stars)
            {
                var pool = poolForStars(star);
                if (pool == null || pool.Count == 0) return null;
            }
            if (!ProfileRules.TrySpend(profile, CostFor(count))) return null;

            var saved = ProfileRules.PityFor(profile, bannerId);
            var pity = new PityState { PullsSinceTop = saved.pullsSinceTop, TotalPulls = saved.totalPulls };
            var outcomes = new List<PullOutcome>(count);
            foreach (var pull in GachaRules.PullMany(rules, pity, rng, count))
            {
                bool topFeatured = pull.Star == rules.TopStar && featuredIds != null && featuredIds.Count > 0;
                string id = GachaRules.PickUnit(pull, poolForStars(pull.Star), topFeatured ? featuredIds : null, rng);
                outcomes.Add(ProfileRules.AddPulledUnit(profile, id, pull.Star));
            }
            saved.pullsSinceTop = pity.PullsSinceTop;
            saved.totalPulls = pity.TotalPulls;
            return outcomes;
        }
    }
}
