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
        /// 1..LevelRules.MaxLevel(limitBreak). Saves from version 1 have 0 here; Migrate sets 1.
        public int level = 1;
        /// XP toward the next level.
        public int xp;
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
        /// 2: units gained level and xp. 3: daily missions.
        public const int CurrentVersion = 3;
        public int version = CurrentVersion;
        public int glimmer;
        public List<OwnedUnit> units = new List<OwnedUnit>();
        public List<BannerPity> pity = new List<BannerPity>();
        public List<string> clearedStages = new List<string>();
        /// Unit ids in party order (up to 3).
        public List<string> party = new List<string>();
        /// Today's missions; DailyRules.Refresh fills it (null in saves before version 3).
        public DailyState daily;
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
                p.units.Add(new OwnedUnit { unitId = id, stars = stars, level = 1 });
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
                p.units.Add(new OwnedUnit { unitId = unitId, stars = stars, level = 1 });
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

        /// Brings an older save up to CurrentVersion. Returns false for a version this build can't read.
        public static bool Migrate(ProfileData p)
        {
            if (p == null || p.version < 1 || p.version > ProfileData.CurrentVersion) return false;
            if (p.units == null) p.units = new List<OwnedUnit>();
            if (p.pity == null) p.pity = new List<BannerPity>();
            if (p.clearedStages == null) p.clearedStages = new List<string>();
            if (p.party == null) p.party = new List<string>();
            foreach (var u in p.units)
            {
                if (u.level < 1) u.level = 1;
                if (u.xp < 0) u.xp = 0;
            }
            p.version = ProfileData.CurrentVersion;
            return true;
        }

        /// Total stat multiplier for an owned unit: limit break times level.
        public static float UnitStatMultiplier(OwnedUnit u) =>
            u == null ? 1f : StatMultiplier(u.limitBreak) * LevelRules.StatMultiplier(u.level);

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
    /// Character levels. Fights give every party member XP; the level cap rises with limit
    /// breaks (20 at LB0, +10 per LB, 60 at LB4), so duplicates still matter after levelling.
    public static class LevelRules
    {
        public const int BaseMaxLevel = 20;
        public const int MaxLevelPerLimitBreak = 10;
        public const float StatBonusPerLevel = 0.02f;

        public static int MaxLevel(int limitBreak) =>
            BaseMaxLevel + MaxLevelPerLimitBreak * Math.Max(0, Math.Min(ProfileRules.MaxLimitBreak, limitBreak));

        /// XP needed to go from `level` to level + 1.
        public static int XpToNext(int level) => 100 + 30 * (Math.Max(1, level) - 1);

        /// +2% stats per level above 1.
        public static float StatMultiplier(int level) => 1f + StatBonusPerLevel * (Math.Max(1, level) - 1);

        /// XP each party member gets for a fight. Later stages pay more; a loss still pays a little.
        public static int XpForFight(CombatOutcome outcome, int stageIndex)
        {
            int stage = Math.Max(0, stageIndex);
            return outcome == CombatOutcome.Victory ? 80 + 40 * stage
                : outcome == CombatOutcome.Ongoing ? 0
                : 20 + 10 * stage;
        }

        /// Adds XP and levels up as far as it reaches. At the cap, extra XP is dropped (and
        /// is kept again once a limit break raises the cap only from that point on).
        /// Returns the number of levels gained.
        public static int AddXp(OwnedUnit u, int amount)
        {
            if (u == null || amount <= 0) return 0;
            if (u.level < 1) u.level = 1;
            int cap = MaxLevel(u.limitBreak);
            if (u.level >= cap) { u.xp = 0; return 0; }
            int gained = 0;
            u.xp += amount;
            while (u.level < cap && u.xp >= XpToNext(u.level))
            {
                u.xp -= XpToNext(u.level);
                u.level++;
                gained++;
            }
            if (u.level >= cap) u.xp = 0;
            return gained;
        }
    }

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
