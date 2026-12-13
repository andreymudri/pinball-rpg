using System;
using System.Collections.Generic;
using PinballRpg.Core;
using UnityEngine;

// Content is data, not code: characters, enemies, stages and physics tuning are
// ScriptableObjects you create and edit in the Unity editor
// (Assets > Create > PinballRpg, or PinballRpg > Create Default Content).
// Each ScriptableObject lives in a file named after its class, which Unity needs
// to keep saved assets linked to their script.
// Elements are deliberately absent in v1; add an `element` field to the defs later.
namespace PinballRpg.Data
{
    public enum SkillKind
    {
        DamageAllEnemies,
        PowerBoost,
        HealParty,
        /// `amount` damage to the enemy with the most HP left; ignores barriers.
        StrikeStrongest,
        /// The party takes no damage for `duration` seconds.
        Guard,
        /// Follower balls hit at full attack for `duration` seconds.
        Echo,
        /// Adds `amount` to the combo.
        ComboSurge,
    }

    /// Placeholder portrait silhouettes (until real art fills CharacterDef.portrait).
    public enum PortraitShape { Circle, Diamond, Triangle, Hexagon, Star, Shield }

    [Serializable]
    public class SkillDef
    {
        public string displayName = "Skill";
        public SkillKind kind = SkillKind.DamageAllEnemies;
        [Tooltip("Damage (DamageAllEnemies, StrikeStrongest), heal amount, or combo hits (ComboSurge).")]
        public float amount = 50f;
        [Tooltip("Seconds, for PowerBoost, Guard and Echo.")]
        public float duration = 3f;
    }

    /// A character's passive ability (see Core/Abilities.cs).
    [Serializable]
    public class AbilityDef
    {
        public string displayName = "";
        public AbilityKind kind = AbilityKind.None;
        [Tooltip("Fraction: 0.2 = +20% (or 20% less damage taken, or 20% of the gauge).")]
        public float amount;
        [Tooltip("ComboDamage only: the combo needed.")]
        [Min(0)] public int threshold;

        public Ability ToCore() => new Ability(kind, amount, threshold);

        public string Describe()
        {
            int pct = Mathf.RoundToInt(amount * 100f);
            switch (kind)
            {
                case AbilityKind.ComboDamage: return $"+{pct}% damage at {threshold}+ combo";
                case AbilityKind.PowerDamage: return $"+{pct}% damage on power hits";
                case AbilityKind.BossDamage: return $"+{pct}% damage to bosses";
                case AbilityKind.DamageReduction: return $"party takes {pct}% less damage";
                case AbilityKind.GaugeBoost: return $"own skill gauge fills {pct}% faster";
                case AbilityKind.StartCharged: return $"starts with the skill {pct}% charged";
                case AbilityKind.PartyHp: return $"party max HP +{pct}%";
                case AbilityKind.PartyAttack: return $"party attack +{pct}%";
                default: return "none";
            }
        }
    }

    /// One step of an enemy's attack pattern (see Core/EnemyActions.cs).
    [Serializable]
    public class EnemyActionDef
    {
        public EnemyActionKind kind = EnemyActionKind.Attack;
        [Tooltip("Attack: damage to the party. Barrier: seconds. Summon: number of minions.")]
        public float amount = 20f;
        [Tooltip("Telegraph time before it fires. A power hit during it interrupts the action.")]
        [Min(0)] public float windup = 1f;
        [Tooltip("Wait before the wind-up starts.")]
        [Min(0)] public float cooldown = 5f;

        public EnemyAction ToCore() => new EnemyAction(kind, amount, windup, cooldown);

        public static EnemyActionDef Of(EnemyActionKind kind, float amount, float windup, float cooldown) =>
            new EnemyActionDef { kind = kind, amount = amount, windup = windup, cooldown = cooldown };
    }

    [Serializable]
    public class EnemySpawn
    {
        public EnemyDef enemy;
        [Tooltip("Position on the 720x1280 field, y pointing down.")]
        public Vector2 positionPx = new Vector2(360, 400);
    }

    [Serializable]
    public class WaveDef
    {
        public List<EnemySpawn> spawns = new List<EnemySpawn>();
    }
}
