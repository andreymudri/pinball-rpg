using System.Collections.Generic;
using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    public class PartyMember
    {
        public CharacterDef Def;
        public SkillGauge Gauge;
    }

    /// Owns one fight: builds the field, runs waves and enemy patterns, routes
    /// hits into the pure combat rules, and decides victory or defeat (HP or time).
    public class CombatDirector : MonoBehaviour
    {
        const float WaveDelay = 1f;
        const int MaxEnemiesOnField = 6;

        public CombatSetup Setup { get; private set; }
        public BallController Ball { get; private set; }
        public PowerFlipInput PowerInput { get; private set; }
        public readonly List<FlipperController> Flippers = new List<FlipperController>();
        public readonly List<PartyMember> Party = new List<PartyMember>();
        public readonly List<EnemyUnit> Enemies = new List<EnemyUnit>();
        public readonly ComboTracker Combo = new ComboTracker();
        public PartyHealth Health { get; private set; }
        public CombatClock Clock { get; private set; }
        public CombatOutcome Outcome { get; private set; } = CombatOutcome.Ongoing;
        /// Raised once when the fight ends.
        public event System.Action<CombatOutcome> Finished;

        /// True while the fight is paused (pause button or the app going to the background).
        /// Pausing sets Time.timeScale to 0, so physics, timers and effects all stop.
        public bool Paused { get; private set; }

        public void SetPaused(bool paused)
        {
            if (paused && Outcome != CombatOutcome.Ongoing) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        // Home button, screen off or a call: stop the clock until the player taps Resume.
        void OnApplicationPause(bool pausing)
        {
            if (pausing) SetPaused(true);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor) SetPaused(true);
        }

        void OnDestroy()
        {
            if (Paused) Time.timeScale = 1f;
        }

        /// Destroys the physics materials and particle materials this fight created at runtime.
        /// They are assets, not scene objects, so destroying the fight's GameObjects leaves them
        /// behind. Call before destroying the fight. Shared assets (fonts, sprites) are not touched.
        public void ReleaseRuntimeAssets()
        {
            var seen = new HashSet<UnityEngine.Object>();
            foreach (var c in GetComponentsInChildren<Collider2D>(true))
                if (c.sharedMaterial != null && seen.Add(c.sharedMaterial)) Destroy(c.sharedMaterial);
            foreach (var rb in GetComponentsInChildren<Rigidbody2D>(true))
                if (rb.sharedMaterial != null && seen.Add(rb.sharedMaterial)) Destroy(rb.sharedMaterial);
            foreach (var r in GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (r.sharedMaterial != null && seen.Add(r.sharedMaterial)) Destroy(r.sharedMaterial);
        }

        public int WaveIndex { get; private set; }
        public int WaveCount => Setup.stage.waves.Count;
        public float PowerTimer { get; private set; }
        public float PowerMultiplier { get; private set; } = 1f;
        public int LastPowerLevel { get; private set; }
        /// 1 right after the party takes damage, fading to 0 (for the HUD).
        public float DamageFlash { get; private set; }

        // Dev stats
        public int Hits, Drains, Tunnels, Kills, Interrupts;
        public float MaxSpeedPx;
        public bool StressMode;
        /// Optional effects; gameplay works without it.
        public FxSystem Fx;

        readonly Dictionary<Collider2D, EnemyUnit> enemyByCollider = new Dictionary<Collider2D, EnemyUnit>();
        PhysicsTuning t;
        float baseDamage, stressTimer, nextWaveTimer = -1f;
        readonly List<Ability> partyAbilities = new List<Ability>();
        float damageTakenMult = 1f;

        /// `statMultiplierOf` (optional) returns a character's stat multiplier (limit break and level).
        public void Begin(CombatSetup setup, System.Func<CharacterDef, float> statMultiplierOf = null)
        {
            Setup = setup;
            t = setup.tuning;
            Physics2D.gravity = new Vector2(0, -t.gravity * PxSpace.Scale);

            FieldLayout.BuildWalls(t).transform.SetParent(transform, false);
            Ball = BallController.Create(t);
            Ball.transform.SetParent(transform, true);
            Ball.Hit += OnBallHit;
            Flippers.Add(FlipperController.Create(-1, FieldLayout.LeftPivot, t, Ball));
            Flippers.Add(FlipperController.Create(1, FieldLayout.RightPivot, t, Ball));
            foreach (var f in Flippers) f.transform.SetParent(transform, true);

            PowerInput = gameObject.AddComponent<PowerFlipInput>();
            PowerInput.Thresholds = t.powerLevelThresholds;
            PowerInput.Released += OnPowerFlip;

            var members = setup.party.Where(c => c != null).ToList();
            foreach (var c in members)
            {
                var m = new PartyMember { Def = c, Gauge = new SkillGauge(c.skillGaugeNeed) };
                var own = c.ability != null ? c.ability.ToCore() : default;
                m.Gauge.Add(c.skillGaugeNeed * AbilityRules.StartingGauge(own));
                partyAbilities.Add(own);
                Party.Add(m);
            }
            damageTakenMult = AbilityRules.DamageTakenMultiplier(partyAbilities);
            float Mult(CharacterDef c) => statMultiplierOf != null ? statMultiplierOf(c) : 1f;
            Health = new PartyHealth(Mathf.Max(1, Mathf.RoundToInt(members.Sum(c => c.maxHp * Mult(c)))));
            baseDamage = members.Count > 0 ? members.Average(c => c.attack * Mult(c)) : 10f;
            Clock = new CombatClock(setup.stage.timeLimitSeconds);

            SpawnWave(0);
            RespawnBall();
        }

        // ---- waves & enemies ------------------------------------------------

        void SpawnWave(int index)
        {
            WaveIndex = index;
            foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
            Enemies.Clear();
            enemyByCollider.Clear();
            if (index >= WaveCount) return;
            foreach (var spawn in Setup.stage.waves[index].spawns)
                if (spawn.enemy != null) AddEnemy(spawn.enemy, spawn.positionPx);
        }

        void AddEnemy(EnemyDef def, Vector2 positionPx)
        {
            var e = EnemyUnit.Create(def, positionPx, t);
            e.transform.SetParent(transform, true);
            Enemies.Add(e);
            enemyByCollider[e.Collider] = e;
        }

        void SummonMinions(EnemyDef def, int count)
        {
            if (def == null) return;
            for (int i = 0; i < count && Enemies.Count(x => x.Alive) < MaxEnemiesOnField; i++)
            {
                // Try a few spots that don't overlap other enemies or the ball.
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var pos = new Vector2(Random.Range(120f, 600f), Random.Range(260f, 700f));
                    bool free = Enemies.All(x => !x.Alive || Vector2.Distance(x.PositionPx, pos) > x.Def.radiusPx + def.radiusPx + 40f)
                                && Vector2.Distance(Ball.PositionPx, pos) > def.radiusPx + t.ballRadius + 40f;
                    if (!free) continue;
                    AddEnemy(def, pos);
                    break;
                }
            }
        }

        void Perform(EnemyUnit source, EnemyAction action)
        {
            switch (action.Kind)
            {
                case EnemyActionKind.Attack:
                    int taken = Mathf.RoundToInt(action.Amount * damageTakenMult);
                    Health.Damage(taken);
                    DamageFlash = 1f;
                    if (Fx != null) Fx.PartyHit(taken);
                    break;
                case EnemyActionKind.Barrier:
                    source.RaiseBarrier(action.Amount);
                    break;
                case EnemyActionKind.Summon:
                    SummonMinions(source.Def.summon, Mathf.RoundToInt(action.Amount));
                    break;
            }
        }

        // ---- loop -------------------------------------------------------------

        void RespawnBall() =>
            Ball.Respawn(FieldLayout.BallSpawn, new Vector2(Random.Range(-300f, 300f), 0f));

        void FixedUpdate()
        {
            var sw = PerfMonitor.Begin();
            try { Step(); }
            finally { PerfMonitor.End(sw, ref PerfMonitor.SimTicks); }
        }

        void Step()
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            float dt = Time.fixedDeltaTime;
            PowerTimer = Mathf.Max(0f, PowerTimer - dt);
            if (PowerTimer <= 0f) PowerMultiplier = 1f;

            Vector2 p = Ball.PositionPx;
            if (FieldLayout.IsOutside(p))
            {
                Tunnels++;
                Debug.LogWarning($"TUNNEL at {p} speed {Ball.VelocityPx.magnitude:0}");
                RespawnBall();
            }
            else if (p.y > FieldLayout.DrainY)
            {
                Drains++;
                Combo.Break();
                RespawnBall();
            }

            if (StressMode)
            {
                stressTimer -= dt;
                if (stressTimer <= 0f)
                {
                    stressTimer = 1.5f;
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    Ball.VelocityPx = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * t.maxBallSpeed;
                }
            }
        }

        void Update()
        {
            var sw = PerfMonitor.Begin();
            try { Tick(); }
            finally { PerfMonitor.End(sw, ref PerfMonitor.SimTicks); }
        }

        void Tick()
        {
            MaxSpeedPx = Mathf.Max(MaxSpeedPx, Ball.VelocityPx.magnitude);
            DamageFlash = Mathf.Max(0f, DamageFlash - Time.deltaTime * 3f);
            if (Outcome != CombatOutcome.Ongoing) return;

            float dt = Time.deltaTime;
            Clock.Tick(dt);
            foreach (var e in Enemies.ToList())
                if (e.Alive && e.Tick(dt, out var action)) Perform(e, action);

            if (nextWaveTimer >= 0f)
            {
                nextWaveTimer -= dt;
                if (nextWaveTimer < 0f) SpawnWave(WaveIndex + 1);
            }

            Outcome = OutcomeRules.Evaluate(WaveIndex >= WaveCount, Health, Clock);
            if (Outcome != CombatOutcome.Ongoing)
            {
                Ball.Frozen = true;
                StressMode = false;
                if (Fx != null) Fx.StressMode = false;   // stress tests end with the fight
                Finished?.Invoke(Outcome);
                Debug.Log($"[combat] {Outcome} time={Clock.Elapsed:0.0}s hp={Health.Current}/{Health.Max} " +
                          $"best_combo={Combo.Best} interrupts={Interrupts} drains={Drains} tunnels={Tunnels}");
            }
        }

        // ---- hits, power flips, skills ---------------------------------------

        bool Powered => PowerTimer > 0f;

        void OnBallHit(Collider2D other)
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            if (!enemyByCollider.TryGetValue(other, out var e) || !e.Alive) return;
            Hits++;
            Combo.Hit();
            foreach (var m in Party) m.Gauge.Add(AbilityRules.GaugeGain(m.Def.ability != null ? m.Def.ability.ToCore() : default));

            if (Powered)
            {
                if (e.Runner.Interrupt())
                {
                    Interrupts++;
                    if (Fx != null) Fx.Interrupted(e.PositionPx);
                }
                if (e.BarrierUp) e.BreakBarrier();
            }
            float abilityMult = AbilityRules.DamageMultiplier(partyAbilities, Combo.Count, Powered, e.Def.isBoss);
            int dmg = CombatMath.HitDamage(baseDamage * abilityMult, Combo.Count, PowerMultiplier);
            int dealt = EnemyRules.DamageThroughBarrier(dmg, e.BarrierUp, Powered);
            if (Fx != null)
            {
                if (dealt == 0 && dmg > 0) Fx.Blocked(e.PositionPx);
                else Fx.Hit(e.PositionPx, e.Def.color, dealt, Powered);
            }
            DamageEnemy(e, dealt);
            Ball.Kick(Ball.PositionPx - e.PositionPx, t.bumperKick);
        }

        void DamageEnemy(EnemyUnit e, int amount)
        {
            if (!e.TakeDamage(amount)) return;
            Kills++;
            if (Fx != null) Fx.Kill(e.PositionPx, e.Def.color, e.Def.isBoss);
            if (nextWaveTimer < 0f && Enemies.All(x => !x.Alive)) nextWaveTimer = WaveDelay;
        }

        void OnPowerFlip(int level)
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            Vector2 bp = Ball.PositionPx;
            bool inReach = false;
            foreach (var f in Flippers)
            {
                f.Flip();
                inReach |= f.InReach(bp);
            }
            if (!inReach) return;

            int i = Mathf.Clamp(level, 1, t.powerLevelSpeeds.Length) - 1;
            Ball.VelocityPx = new Vector2(Random.Range(-0.25f, 0.25f), -1f).normalized * t.powerLevelSpeeds[i];
            PowerMultiplier = Mathf.Max(PowerMultiplier, t.powerLevelMultipliers[Mathf.Min(i, t.powerLevelMultipliers.Length - 1)]);
            PowerTimer = Mathf.Max(PowerTimer, t.powerDuration);
            LastPowerLevel = level;

            if (level >= t.powerLevelThresholds.Length)
            {
                if (Fx != null) Fx.Shockwave();
                foreach (var e in Enemies.ToList())
                    if (e.Alive) DamageEnemy(e, EnemyRules.DamageThroughBarrier(Mathf.RoundToInt(t.shockwaveDamage), e.BarrierUp, true));
            }
        }

        public bool TryUseSkill(int index)
        {
            if (Outcome != CombatOutcome.Ongoing || index < 0 || index >= Party.Count) return false;
            var m = Party[index];
            if (!m.Gauge.TryConsume()) return false;
            var skill = m.Def.skill;
            if (Fx != null) Fx.Skill(m.Def.displayName, skill.displayName, m.Def.color);
            switch (skill.kind)
            {
                case SkillKind.DamageAllEnemies:
                    // Skills ignore barriers: they are the answer to a shielded boss.
                    // Combo and boss abilities apply; power-hit abilities don't (a skill isn't a power hit).
                    foreach (var e in Enemies.ToList())
                    {
                        if (!e.Alive) continue;
                        int amount = Mathf.RoundToInt(skill.amount * AbilityRules.DamageMultiplier(partyAbilities, Combo.Count, false, e.Def.isBoss));
                        if (Fx != null) Fx.Hit(e.PositionPx, m.Def.color, amount, true);
                        DamageEnemy(e, amount);
                    }
                    break;
                case SkillKind.PowerBoost:
                    PowerTimer = Mathf.Max(PowerTimer, skill.duration);
                    PowerMultiplier = Mathf.Max(PowerMultiplier, t.powerLevelMultipliers[t.powerLevelMultipliers.Length - 1]);
                    break;
                case SkillKind.HealParty:
                    Health.Heal(Mathf.RoundToInt(skill.amount));
                    break;
            }
            return true;
        }

        public void SetAssist(bool on)
        {
            foreach (var f in Flippers) f.Assist = on;
        }

        public bool AssistOn => Flippers.Count > 0 && Flippers[0].Assist;
    }
}
