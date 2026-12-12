using System;
using System.Collections.Generic;

namespace PinballRpg.Core
{
    /// Passive abilities: one per character, always on while that character is in the party.
    public enum AbilityKind
    {
        None,
        /// +Amount damage (fraction) while the combo is at least Threshold. Party-wide.
        ComboDamage,
        /// +Amount damage (fraction) on powered hits. Party-wide.
        PowerDamage,
        /// +Amount damage (fraction) against bosses. Party-wide.
        BossDamage,
        /// The party takes Amount (fraction) less damage. Party-wide.
        DamageReduction,
        /// This character's own skill gauge fills Amount (fraction) faster.
        GaugeBoost,
        /// This character's own skill gauge starts the fight Amount (fraction) full.
        StartCharged,
        /// The party's max HP is Amount (fraction) higher. Party-wide; usually a leader ability.
        PartyHp,
        /// Every hero's attack is Amount (fraction) higher. Party-wide; usually a leader ability.
        PartyAttack,
    }

    public readonly struct Ability
    {
        public readonly AbilityKind Kind;
        public readonly float Amount;
        public readonly int Threshold;
        public Ability(AbilityKind kind, float amount, int threshold = 0)
        {
            Kind = kind;
            Amount = amount;
            Threshold = threshold;
        }
    }

    public static class AbilityRules
    {
        /// Party-wide abilities can't cut damage taken below this fraction.
        public const float MinDamageTaken = 0.3f;

        /// Damage multiplier from every party ability that applies to this hit (bonuses add up).
        public static float DamageMultiplier(IEnumerable<Ability> party, int combo, bool powered, bool vsBoss)
        {
            float bonus = 0f;
            if (party != null)
                foreach (var a in party)
                {
                    if (a.Amount <= 0f) continue;
                    switch (a.Kind)
                    {
                        case AbilityKind.ComboDamage: if (combo >= a.Threshold) bonus += a.Amount; break;
                        case AbilityKind.PowerDamage: if (powered) bonus += a.Amount; break;
                        case AbilityKind.BossDamage: if (vsBoss) bonus += a.Amount; break;
                    }
                }
            return 1f + bonus;
        }

        /// Multiplier on damage the party takes.
        public static float DamageTakenMultiplier(IEnumerable<Ability> party)
        {
            float cut = 0f;
            if (party != null)
                foreach (var a in party)
                    if (a.Kind == AbilityKind.DamageReduction && a.Amount > 0f) cut += a.Amount;
            return Math.Max(MinDamageTaken, 1f - cut);
        }

        /// Multiplier on the party's max HP.
        public static float HpMultiplier(IEnumerable<Ability> party) => 1f + Sum(party, AbilityKind.PartyHp);

        /// Multiplier on every hero's attack.
        public static float AttackMultiplier(IEnumerable<Ability> party) => 1f + Sum(party, AbilityKind.PartyAttack);

        static float Sum(IEnumerable<Ability> party, AbilityKind kind)
        {
            float total = 0f;
            if (party != null)
                foreach (var a in party)
                    if (a.Kind == kind && a.Amount > 0f) total += a.Amount;
            return total;
        }

        /// The abilities a party has in effect: every member's passive plus the leader's (index 0) leader ability.
        public static List<Ability> InEffect(IList<Ability> passives, Ability leaderAbility)
        {
            var list = new List<Ability>(passives ?? new Ability[0]);
            if (leaderAbility.Kind != AbilityKind.None) list.Add(leaderAbility);
            return list;
        }

        /// How much one hit adds to this character's own gauge.
        public static float GaugeGain(Ability own) =>
            own.Kind == AbilityKind.GaugeBoost && own.Amount > 0f ? 1f + own.Amount : 1f;

        /// Fraction of this character's gauge filled at the start of a fight (0..1).
        public static float StartingGauge(Ability own) =>
            own.Kind == AbilityKind.StartCharged ? Math.Max(0f, Math.Min(1f, own.Amount)) : 0f;
    }
}
