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
    public enum SkillKind { DamageAllEnemies, PowerBoost, HealParty }

    /// Placeholder portrait silhouettes (until real art fills CharacterDef.portrait).
    public enum PortraitShape { Circle, Diamond, Triangle, Hexagon, Star, Shield }

    [Serializable]
    public class SkillDef
    {
        public string displayName = "Skill";
        public SkillKind kind = SkillKind.DamageAllEnemies;
        [Tooltip("Damage, heal amount, or unused for PowerBoost.")]
        public float amount = 50f;
        [Tooltip("Seconds, for PowerBoost.")]
        public float duration = 3f;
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
