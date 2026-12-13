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
            setup.roster = Roster();
            setup.party = new[] { setup.roster.Find("vanguard"), setup.roster.Find("arcanist"), setup.roster.Find("ranger") };
            setup.banner = Banner(setup.roster);
            setup.banners = new List<BannerDef> { StarfallBanner(setup.roster) };
            setup.stages = Stages(out enemies);
            setup.stage = setup.stages[0];
            return setup;
        }

        static SkillDef Heal(string name, float amount) => new SkillDef { displayName = name, kind = SkillKind.HealParty, amount = amount };
        static SkillDef Blast(string name, float amount) => new SkillDef { displayName = name, kind = SkillKind.DamageAllEnemies, amount = amount };
        static SkillDef Boost(string name, float seconds) => new SkillDef { displayName = name, kind = SkillKind.PowerBoost, duration = seconds };
        static SkillDef Strike(string name, float amount) => new SkillDef { displayName = name, kind = SkillKind.StrikeStrongest, amount = amount };
        static SkillDef Guard(string name, float seconds) => new SkillDef { displayName = name, kind = SkillKind.Guard, duration = seconds };
        static SkillDef Echo(string name, float seconds) => new SkillDef { displayName = name, kind = SkillKind.Echo, duration = seconds };
        static SkillDef Surge(string name, float hits) => new SkillDef { displayName = name, kind = SkillKind.ComboSurge, amount = hits };

        /// The roster: the original nine (three per rarity), then a second wave of two per rarity.
        public static RosterDef Roster()
        {
            var r = ScriptableObject.CreateInstance<RosterDef>();
            r.name = "Roster";
            r.characters = new List<CharacterDef>
            {
                WithLeader(WithAbility(Styled(Character("vanguard", "Vanguard", new Color(0.3f, 0.55f, 0.95f), 400, 8f, 12f, Guard("Shield Wall", 4f), 3),
                    "Shieldbearer", PortraitShape.Shield, "A town guard who volunteered for the arena because nobody else would."),
                    "Bulwark", AbilityKind.DamageReduction, 0.1f),
                    "Hold the Line", AbilityKind.PartyHp, 0.2f),
                WithLeader(WithAbility(Styled(Character("arcanist", "Arcanist", new Color(0.65f, 0.4f, 0.9f), 250, 14f, 20f, Blast("Starfall", 90f), 3),
                    "Spark mage", PortraitShape.Star, "Studies how the ball's momentum can be turned into raw light."),
                    "Quick Study", AbilityKind.GaugeBoost, 0.2f),
                    "Spark Chain", AbilityKind.ComboDamage, 0.25f, 10),
                WithLeader(WithAbility(Styled(Character("ranger", "Ranger", new Color(0.35f, 0.8f, 0.45f), 300, 10f, 30f, Strike("Piercing Arrow", 220f), 3),
                    "Scout", PortraitShape.Triangle, "Reads every rebound before it happens."),
                    "Sure Shot", AbilityKind.PowerDamage, 0.2f),
                    "Called Shot", AbilityKind.PowerDamage, 0.3f),

                WithLeader(WithAbility(Styled(Character("sorrel", "Sorrel", new Color(0.95f, 0.6f, 0.3f), 480, 10f, 16f, Heal("Ember Mend", 240f), 4),
                    "Field medic", PortraitShape.Circle, "Carries a lantern that warms wounds closed."),
                    "Warm Hearth", AbilityKind.DamageReduction, 0.15f),
                    "Lantern Ward", AbilityKind.PartyHp, 0.3f),
                WithLeader(WithAbility(Styled(Character("kestrel", "Kestrel", new Color(0.4f, 0.75f, 0.9f), 330, 13f, 24f, Echo("Tailwind", 5f), 4),
                    "Skyrunner", PortraitShape.Diamond, "Rides the updraft off every flipper."),
                    "Head Start", AbilityKind.StartCharged, 0.4f),
                    "Formation Flight", AbilityKind.PartyAttack, 0.15f),
                WithLeader(WithAbility(Styled(Character("quillon", "Quillon", new Color(0.85f, 0.85f, 0.5f), 300, 16f, 22f, Surge("Marginalia", 20f), 4),
                    "Archivist", PortraitShape.Hexagon, "Writes down every enemy's weakness, then throws the pages."),
                    "Footnotes", AbilityKind.ComboDamage, 0.2f, 20),
                    "Annotated Weakness", AbilityKind.BossDamage, 0.3f),

                WithLeader(WithAbility(Styled(Character("halcyon", "Halcyon", new Color(0.3f, 0.85f, 0.8f), 420, 20f, 26f, Blast("Tidebreak", 260f), 5),
                    "Stormcaller", PortraitShape.Hexagon, "Calm until the combo counter passes fifty."),
                    "Rising Tide", AbilityKind.ComboDamage, 0.3f, 50),
                    "High Tide", AbilityKind.ComboDamage, 0.5f, 50),
                WithLeader(WithAbility(Styled(Character("corvina", "Corvina", new Color(0.55f, 0.3f, 0.6f), 380, 18f, 28f, Boost("Night Surge", 6f), 5),
                    "Duskblade", PortraitShape.Diamond, "Strikes hardest when the ball is moving fastest."),
                    "Night Edge", AbilityKind.PowerDamage, 0.35f),
                    "Moonless Strike", AbilityKind.PowerDamage, 0.5f),
                WithLeader(WithAbility(Styled(Character("aurel", "Aurel", new Color(1f, 0.82f, 0.35f), 560, 15f, 22f, Heal("Dawn Vow", 420f), 5),
                    "Sunward knight", PortraitShape.Shield, "Has never let a party fall while standing."),
                    "Giantslayer", AbilityKind.BossDamage, 0.25f),
                    "Dawn Aegis", AbilityKind.DamageReduction, 0.25f),

                // Second wave of heroes.
                WithLeader(WithAbility(Styled(Character("bramble", "Bramble", new Color(0.45f, 0.6f, 0.3f), 360, 9f, 14f, Guard("Thorn Hedge", 3f), 3),
                    "Thornwarden", PortraitShape.Triangle, "Grows a hedge wherever the ball bounces twice."),
                    "Deep Roots", AbilityKind.GaugeBoost, 0.15f),
                    "Overgrowth", AbilityKind.PartyHp, 0.15f),
                WithLeader(WithAbility(Styled(Character("pip", "Pip", new Color(0.9f, 0.5f, 0.55f), 260, 12f, 18f, Surge("Spring Coil", 12f), 3),
                    "Tinkerer", PortraitShape.Circle, "Builds bumpers out of spare springs and good intentions."),
                    "Wound Up", AbilityKind.ComboDamage, 0.15f, 15),
                    "Clockwork Chain", AbilityKind.ComboDamage, 0.2f, 25),
                WithLeader(WithAbility(Styled(Character("marrow", "Marrow", new Color(0.8f, 0.78f, 0.7f), 310, 15f, 24f, Strike("Grave Mark", 320f), 4),
                    "Bone oracle", PortraitShape.Star, "Reads fortunes in cracked bones, mostly bad ones for bosses."),
                    "Omen", AbilityKind.BossDamage, 0.2f),
                    "Last Rites", AbilityKind.BossDamage, 0.35f),
                WithLeader(WithAbility(Styled(Character("selka", "Selka", new Color(0.25f, 0.5f, 0.75f), 450, 11f, 18f, Heal("Undertow", 260f), 4),
                    "Tidewarden", PortraitShape.Shield, "Pulls the wounded back from the edge like a receding wave."),
                    "Slack Tide", AbilityKind.StartCharged, 0.3f),
                    "Harbor Light", AbilityKind.PartyHp, 0.25f),
                WithLeader(WithAbility(Styled(Character("vesper", "Vesper", new Color(0.75f, 0.7f, 1f), 400, 19f, 24f, Echo("Twin Comets", 7f), 5),
                    "Starlight duelist", PortraitShape.Diamond, "Fights alongside two echoes of herself, a step behind."),
                    "Comet Tail", AbilityKind.PowerDamage, 0.25f),
                    "Constellation", AbilityKind.PartyAttack, 0.2f),
                WithLeader(WithAbility(Styled(Character("orrin", "Orrin", new Color(0.6f, 0.55f, 0.5f), 620, 14f, 26f, Guard("Bastion", 6f), 5),
                    "Stone colossus", PortraitShape.Hexagon, "Woke up under the arena and decided to stay."),
                    "Granite Skin", AbilityKind.DamageReduction, 0.2f),
                    "Mountain Stance", AbilityKind.DamageReduction, 0.3f),
            };
            return r;
        }

        static CharacterDef WithLeader(CharacterDef c, string name, AbilityKind kind, float amount, int threshold = 0)
        {
            c.leaderAbility = new AbilityDef { displayName = name, kind = kind, amount = amount, threshold = threshold };
            return c;
        }

        static CharacterDef WithAbility(CharacterDef c, string name, AbilityKind kind, float amount, int threshold = 0)
        {
            c.ability = new AbilityDef { displayName = name, kind = kind, amount = amount, threshold = threshold };
            return c;
        }

        static CharacterDef Styled(CharacterDef c, string role, PortraitShape shape, string bio)
        {
            c.role = role;
            c.shape = shape;
            c.bio = bio;
            return c;
        }

        public static BannerDef StarfallBanner(RosterDef roster)
        {
            var b = ScriptableObject.CreateInstance<BannerDef>();
            b.name = "StarfallBanner";
            b.id = "starfall";
            b.displayName = "Starfall Banner: Vesper";
            b.featured = new List<CharacterDef> { roster.Find("vesper") };
            return b;
        }

        public static BannerDef Banner(RosterDef roster)
        {
            var b = ScriptableObject.CreateInstance<BannerDef>();
            b.name = "LaunchBanner";
            b.id = "launch";
            b.displayName = "Launch Banner: Halcyon";
            b.featured = new List<CharacterDef> { roster.Find("halcyon") };
            return b;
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

        /// All v1 stages in play order, plus every enemy they reference (for saving as assets).
        public static List<StageDef> Stages(out List<EnemyDef> enemies)
        {
            var training = Stage(out enemies);
            var blob = enemies.Find(e => e.id == "blob");
            var shell = enemies.Find(e => e.id == "shellback");

            // Stage 2: Mirelight Hollow, a swamp of quick attackers and a summoner boss.
            var sprig = Enemy("sprig", "Sprig", 90, 38f, new Color(0.45f, 0.85f, 0.4f), false);
            sprig.firstActionDelay = 2.5f;
            sprig.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 18f, windup: 0.8f, cooldown: 3.5f));

            var lantern = Enemy("lanternmoth", "Lanternmoth", 200, 46f, new Color(0.95f, 0.85f, 0.35f), false);
            lantern.firstActionDelay = 3f;
            lantern.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 3f, windup: 0.6f, cooldown: 3f));
            lantern.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 35f, windup: 1.2f, cooldown: 3f));

            var mireQueen = Enemy("mire_queen", "Mire Queen", 2200, 95f, new Color(0.25f, 0.6f, 0.45f), true);
            mireQueen.firstActionDelay = 2f;
            mireQueen.enrageBelowHpFraction = 0.4f;
            mireQueen.enrageSpeedMultiplier = 1.6f;
            mireQueen.summon = sprig;
            mireQueen.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 3f, windup: 1f, cooldown: 4f));
            mireQueen.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 80f, windup: 1.6f, cooldown: 4f));
            mireQueen.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 4f, windup: 1f, cooldown: 4f));
            mireQueen.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 120f, windup: 2f, cooldown: 5f));

            var hollow = ScriptableObject.CreateInstance<StageDef>();
            hollow.name = "MirelightHollow";
            hollow.id = "mirelight_hollow";
            hollow.displayName = "Mirelight Hollow";
            hollow.timeLimitSeconds = 200f;
            hollow.waves = new List<WaveDef>
            {
                Wave((sprig, 200, 360), (sprig, 360, 300), (sprig, 520, 360), (blob, 360, 540)),
                Wave((lantern, 220, 420), (sprig, 360, 560), (lantern, 500, 420)),
                Wave((lantern, 180, 320), (shell, 360, 460), (lantern, 540, 320)),
                Wave((mireQueen, 360, 420)),
            };

            // Stage 3: Cinder Spire, heavy hitters and a boss that punishes slow play.
            var ember = Enemy("emberling", "Emberling", 160, 42f, new Color(1f, 0.45f, 0.2f), false);
            ember.firstActionDelay = 2f;
            ember.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 40f, windup: 1f, cooldown: 3.5f));

            var basalt = Enemy("basalt_golem", "Basalt Golem", 420, 60f, new Color(0.45f, 0.4f, 0.45f), false);
            basalt.firstActionDelay = 3.5f;
            basalt.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 5f, windup: 1f, cooldown: 3f));
            basalt.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 70f, windup: 2f, cooldown: 4f));

            var pyre = Enemy("pyre_tyrant", "Pyre Tyrant", 3000, 100f, new Color(0.9f, 0.2f, 0.15f), true);
            pyre.firstActionDelay = 2f;
            pyre.enrageBelowHpFraction = 0.5f;
            pyre.enrageSpeedMultiplier = 1.7f;
            pyre.summon = ember;
            pyre.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 90f, windup: 1.4f, cooldown: 3.5f));
            pyre.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 6f, windup: 1f, cooldown: 3f));
            pyre.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 2f, windup: 1f, cooldown: 4f));
            pyre.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 160f, windup: 2.4f, cooldown: 5f));

            var spire = ScriptableObject.CreateInstance<StageDef>();
            spire.name = "CinderSpire";
            spire.id = "cinder_spire";
            spire.displayName = "Cinder Spire";
            spire.timeLimitSeconds = 220f;
            spire.waves = new List<WaveDef>
            {
                Wave((ember, 220, 360), (ember, 500, 360), (shell, 360, 520)),
                Wave((basalt, 360, 400), (ember, 180, 560), (ember, 540, 560)),
                Wave((basalt, 220, 420), (lantern, 360, 300), (basalt, 500, 420)),
                Wave((pyre, 360, 420)),
            };

            // Stage 4: Glasswind Reach, fast crystal swarms and a boss that keeps its shield up.
            var shard = Enemy("shardling", "Shardling", 120, 34f, new Color(0.6f, 0.9f, 1f), false);
            shard.firstActionDelay = 1.8f;
            shard.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 28f, windup: 0.7f, cooldown: 3f));

            var prism = Enemy("prism_warden", "Prism Warden", 380, 52f, new Color(0.8f, 0.7f, 1f), false);
            prism.firstActionDelay = 2.5f;
            prism.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 4f, windup: 0.8f, cooldown: 2.5f));
            prism.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 55f, windup: 1.4f, cooldown: 3.5f));

            var gale = Enemy("gale_matriarch", "Gale Matriarch", 3600, 98f, new Color(0.5f, 0.8f, 0.95f), true);
            gale.firstActionDelay = 2f;
            gale.enrageBelowHpFraction = 0.45f;
            gale.enrageSpeedMultiplier = 1.6f;
            gale.summon = shard;
            gale.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 5f, windup: 1f, cooldown: 3f));
            gale.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 3f, windup: 1f, cooldown: 3.5f));
            gale.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 110f, windup: 1.6f, cooldown: 4f));

            var reach = MakeStage("GlasswindReach", "glasswind_reach", "Glasswind Reach", 230f,
                Wave((shard, 180, 340), (shard, 360, 280), (shard, 540, 340), (shard, 360, 480)),
                Wave((prism, 360, 380), (shard, 200, 540), (shard, 520, 540)),
                Wave((prism, 220, 360), (lantern, 360, 520), (prism, 500, 360)),
                Wave((gale, 360, 420)));

            // Stage 5: Hollowdeep Mines, armored enemies that reward power flips.
            var mite = Enemy("gravel_mite", "Gravel Mite", 150, 36f, new Color(0.65f, 0.55f, 0.4f), false);
            mite.firstActionDelay = 2f;
            mite.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 32f, windup: 0.9f, cooldown: 3f));

            var sentinel = Enemy("lode_sentinel", "Lode Sentinel", 560, 64f, new Color(0.7f, 0.6f, 0.25f), false);
            sentinel.firstActionDelay = 3f;
            sentinel.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 6f, windup: 1f, cooldown: 2.5f));
            sentinel.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 85f, windup: 2f, cooldown: 4f));

            var engine = Enemy("deep_engine", "Deep Engine", 4300, 104f, new Color(0.55f, 0.45f, 0.35f), true);
            engine.firstActionDelay = 2.5f;
            engine.enrageBelowHpFraction = 0.4f;
            engine.enrageSpeedMultiplier = 1.8f;
            engine.summon = mite;
            engine.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 7f, windup: 1.2f, cooldown: 3f));
            engine.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 130f, windup: 2f, cooldown: 4f));
            engine.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 2f, windup: 1f, cooldown: 3.5f));
            engine.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 190f, windup: 2.6f, cooldown: 5f));

            var mines = MakeStage("HollowdeepMines", "hollowdeep_mines", "Hollowdeep Mines", 240f,
                Wave((mite, 200, 360), (mite, 520, 360), (basalt, 360, 480)),
                Wave((sentinel, 360, 380), (mite, 180, 560), (mite, 540, 560)),
                Wave((sentinel, 220, 400), (ember, 360, 300), (sentinel, 500, 400)),
                Wave((engine, 360, 420)));

            // Stage 6: Starless Vault, the finale: a little of everything and the hardest boss.
            var wisp = Enemy("void_wisp", "Void Wisp", 140, 34f, new Color(0.45f, 0.35f, 0.7f), false);
            wisp.firstActionDelay = 1.5f;
            wisp.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 36f, windup: 0.7f, cooldown: 2.8f));

            var eclipse = Enemy("eclipse_knight", "Eclipse Knight", 520, 58f, new Color(0.3f, 0.25f, 0.45f), false);
            eclipse.firstActionDelay = 2.5f;
            eclipse.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 70f, windup: 1.4f, cooldown: 3f));
            eclipse.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 4f, windup: 0.8f, cooldown: 3f));

            var crown = Enemy("hollow_crown", "The Hollow Crown", 5200, 108f, new Color(0.6f, 0.45f, 0.85f), true);
            crown.firstActionDelay = 2f;
            crown.enrageBelowHpFraction = 0.5f;
            crown.enrageSpeedMultiplier = 1.8f;
            crown.summon = wisp;
            crown.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Summon, 3f, windup: 1f, cooldown: 3.5f));
            crown.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 140f, windup: 1.8f, cooldown: 4f));
            crown.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Barrier, 6f, windup: 1f, cooldown: 3f));
            crown.pattern.Add(EnemyActionDef.Of(EnemyActionKind.Attack, 220f, windup: 2.6f, cooldown: 5f));

            var vault = MakeStage("StarlessVault", "starless_vault", "Starless Vault", 260f,
                Wave((wisp, 180, 340), (wisp, 540, 340), (shard, 360, 300), (mite, 360, 500)),
                Wave((eclipse, 360, 380), (wisp, 200, 560), (wisp, 520, 560)),
                Wave((eclipse, 220, 400), (prism, 360, 300), (sentinel, 500, 400)),
                Wave((crown, 360, 420)));

            enemies.AddRange(new[] { sprig, lantern, mireQueen, ember, basalt, pyre,
                shard, prism, gale, mite, sentinel, engine, wisp, eclipse, crown });
            return new List<StageDef> { training, hollow, spire, reach, mines, vault };
        }

        static StageDef MakeStage(string assetName, string id, string displayName, float timeLimit, params WaveDef[] waves)
        {
            var st = ScriptableObject.CreateInstance<StageDef>();
            st.name = assetName;
            st.id = id;
            st.displayName = displayName;
            st.timeLimitSeconds = timeLimit;
            st.waves = new List<WaveDef>(waves);
            return st;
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
