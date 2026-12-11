using System.Collections.Generic;
using PinballRpg.Core;
using UnityEngine;

namespace PinballRpg.Data
{
    /// In-memory default content, so the game runs with no assets set up.
    /// The editor menu PinballRpg > Create Default Content saves the same values as assets.
    public static class DefaultContent
    {
        public static CombatSetup Create() => Create(out _);

        /// Also returns the enemy definitions the stage references (for saving as assets).
        public static CombatSetup Create(out List<EnemyDef> enemies)
        {
            var setup = ScriptableObject.CreateInstance<CombatSetup>();
            setup.name = "DefaultCombatSetup";
            setup.tuning = ScriptableObject.CreateInstance<PhysicsTuning>();
            setup.tuning.name = "DefaultPhysicsTuning";
            setup.party = new[]
            {
                Character("vanguard", "Vanguard", new Color(0.3f, 0.55f, 0.95f), 400, 8f, 12f,
                    new SkillDef { displayName = "Rally", kind = SkillKind.HealParty, amount = 150f }),
                Character("arcanist", "Arcanist", new Color(0.65f, 0.4f, 0.9f), 250, 14f, 20f,
                    new SkillDef { displayName = "Starfall", kind = SkillKind.DamageAllEnemies, amount = 90f }),
                Character("ranger", "Ranger", new Color(0.35f, 0.8f, 0.45f), 300, 10f, 30f,
                    new SkillDef { displayName = "Overdrive", kind = SkillKind.PowerBoost, duration = 3f }),
            };
            setup.stage = Stage(out enemies);
            return setup;
        }

        public static CharacterDef Character(string id, string name, Color color, int hp, float attack, float need, SkillDef skill, int stars = 3)
        {
            var c = ScriptableObject.CreateInstance<CharacterDef>();
            c.name = name;
            c.id = id; c.displayName = name; c.color = color; c.stars = stars;
            c.maxHp = hp; c.attack = attack; c.skillGaugeNeed = need; c.skill = skill;
            return c;
        }

        public static EnemyDef Enemy(string id, string name, int hp, float radius, Color color, bool boss)
        {
            var e = ScriptableObject.CreateInstance<EnemyDef>();
            e.name = name;
            e.id = id; e.displayName = name; e.maxHp = hp; e.radiusPx = radius; e.color = color; e.isBoss = boss;
            return e;
        }

        /// Returns the stage plus the enemy definitions it references (for saving as assets).
        public static StageDef Stage(out List<EnemyDef> enemies)
        {
            var slime = Enemy("blob", "Blob", 120, 44f, new Color(0.85f, 0.3f, 0.35f), false);
            slime.firstActionDelay = 4f;
            slime.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 25f, windup: 1.2f, cooldown: 6f));

            var shell = Enemy("shellback", "Shellback", 260, 52f, new Color(0.9f, 0.55f, 0.2f), false);
            shell.firstActionDelay = 3f;
            shell.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 4f, windup: 0.8f, cooldown: 4f));
            shell.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 45f, windup: 1.5f, cooldown: 4f));

            var boss = Enemy("warden", "Warden", 1500, 90f, new Color(0.75f, 0.15f, 0.45f), true);
            boss.firstActionDelay = 2f;
            boss.enrageBelowHpFraction = 0.5f;
            boss.enrageSpeedMultiplier = 1.5f;
            boss.summon = slime;
            boss.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 70f, windup: 1.5f, cooldown: 4f));
            boss.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 2f, windup: 1f, cooldown: 5f));
            boss.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 5f, windup: 1f, cooldown: 4f));
            boss.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 110f, windup: 2.2f, cooldown: 5f));

            enemies = new List<EnemyDef> { slime, shell, boss };

            var stage = ScriptableObject.CreateInstance<StageDef>();
            stage.name = "TrainingGrounds";
            stage.id = "training_grounds";
            stage.displayName = "Training Grounds";
            stage.timeLimitSeconds = 180f;
            stage.waves = new List<WaveDef>
            {
                Wave((slime, 240, 380), (slime, 480, 380), (slime, 360, 560)),
                Wave((shell, 200, 420), (slime, 360, 330), (shell, 520, 420)),
                Wave((boss, 360, 420)),
            };
            return stage;
        }

        static WaveDef Wave(params (EnemyDef def, float x, float y)[] spawns)
        {
            var w = new WaveDef();
            foreach (var s in spawns)
                w.spawns.Add(new EnemySpawn { enemy = s.def, positionPx = new Vector2(s.x, s.y) });
            return w;
        }
    }
}
