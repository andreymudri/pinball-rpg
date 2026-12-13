using System;
using System.Collections.Generic;

namespace PinballRpg.Core
{
    public enum DailyKind { WinFights, DefeatEnemies, UseSkills, ReachCombo }

    [Serializable]
    public class DailyMission
    {
        public DailyKind kind;
        public int target;
        public int progress;
        public bool claimed;
        public bool Done => progress >= target;
    }

    [Serializable]
    public class DailyState
    {
        /// Local date as yyyymmdd; the missions reset when it changes.
        public int day;
        public List<DailyMission> missions = new List<DailyMission>();
        public bool bonusClaimed;
    }

    /// What one fight contributes to the daily missions.
    public readonly struct FightTally
    {
        public readonly bool Won;
        public readonly int Kills, SkillsUsed, BestCombo;
        public FightTally(bool won, int kills, int skillsUsed, int bestCombo)
        {
            Won = won;
            Kills = kills;
            SkillsUsed = skillsUsed;
            BestCombo = bestCombo;
        }
    }

    /// Three missions a day, picked from the kinds by the date, each paying glimmer, plus a bonus for all three.
    public static class DailyRules
    {
        public const int MissionsPerDay = 3;
        public const int Reward = 100;
        public const int BonusReward = 200;

        public static int DayKey(DateTime local) => local.Year * 10000 + local.Month * 100 + local.Day;

        public static int TargetFor(DailyKind kind)
        {
            switch (kind)
            {
                case DailyKind.WinFights: return 2;
                case DailyKind.DefeatEnemies: return 30;
                case DailyKind.UseSkills: return 5;
                default: return 60;   // ReachCombo: best combo in a single fight
            }
        }

        /// Starts a new set of missions when the day changed (or there were none). Returns true if it did.
        public static bool Refresh(ProfileData p, int dayKey)
        {
            if (p.daily != null && p.daily.day == dayKey && p.daily.missions != null && p.daily.missions.Count > 0) return false;
            var kinds = new List<DailyKind>((DailyKind[])Enum.GetValues(typeof(DailyKind)));
            // Deterministic per day: drop one kind, chosen by the date, and keep the order.
            kinds.RemoveAt(Math.Abs(dayKey) % kinds.Count);
            p.daily = new DailyState { day = dayKey };
            for (int i = 0; i < MissionsPerDay && i < kinds.Count; i++)
                p.daily.missions.Add(new DailyMission { kind = kinds[i], target = TargetFor(kinds[i]) });
            return true;
        }

        /// Adds one fight's results to today's missions.
        public static void Record(ProfileData p, FightTally f)
        {
            if (p.daily?.missions == null) return;
            foreach (var m in p.daily.missions)
            {
                switch (m.kind)
                {
                    case DailyKind.WinFights: if (f.Won) m.progress++; break;
                    case DailyKind.DefeatEnemies: m.progress += Math.Max(0, f.Kills); break;
                    case DailyKind.UseSkills: m.progress += Math.Max(0, f.SkillsUsed); break;
                    case DailyKind.ReachCombo: m.progress = Math.Max(m.progress, f.BestCombo); break;
                }
                if (m.progress > m.target) m.progress = m.target;
            }
        }

        /// Pays a finished, unclaimed mission. Returns the glimmer paid (0 if it can't be claimed).
        public static int Claim(ProfileData p, int index)
        {
            var list = p.daily?.missions;
            if (list == null || index < 0 || index >= list.Count) return 0;
            var m = list[index];
            if (!m.Done || m.claimed) return 0;
            m.claimed = true;
            ProfileRules.Earn(p, Reward);
            return Reward;
        }

        public static bool CanClaimBonus(ProfileData p) =>
            p.daily?.missions != null && p.daily.missions.Count > 0 && !p.daily.bonusClaimed &&
            p.daily.missions.TrueForAll(m => m.claimed);

        public static int ClaimBonus(ProfileData p)
        {
            if (!CanClaimBonus(p)) return 0;
            p.daily.bonusClaimed = true;
            ProfileRules.Earn(p, BonusReward);
            return BonusReward;
        }

        public static string Describe(DailyMission m)
        {
            switch (m.kind)
            {
                case DailyKind.WinFights: return $"Win {m.target} fights";
                case DailyKind.DefeatEnemies: return $"Defeat {m.target} enemies";
                case DailyKind.UseSkills: return $"Use {m.target} skills";
                default: return $"Reach a {m.target} combo in one fight";
            }
        }
    }
}
