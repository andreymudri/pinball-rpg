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
        /// This hero's attack in this fight (level, limit break and party attack bonuses applied).
        public float Attack;
        /// Gauge multiplier from this hero's own abilities (passive, and leader ability if leading).
        public float GaugeGain = 1f;
        public bool IsLeader;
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
        readonly List<EnemyUnit> tickBuffer = new List<EnemyUnit>();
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
            foreach (var r in GetComponentsInChildren<TrailRenderer>(true))
                if (r.sharedMaterial != null && seen.Add(r.sharedMaterial)) Destroy(r.sharedMaterial);
        }

        public int WaveIndex { get; private set; }
        public int WaveCount => Setup.stage.waves.Count;
        public float PowerTimer { get; private set; }
        /// Seconds left of a Guard skill (no damage taken) and of an Echo skill (followers hit at full attack).
        public float GuardTimer { get; private set; }
        public float EchoTimer { get; private set; }
        public float PowerMultiplier { get; private set; } = 1f;
        public int LastPowerLevel { get; private set; }
        /// 1 right after the party takes damage, fading to 0 (for the HUD).
        public float DamageFlash { get; private set; }

        // Dev stats
        public int Hits, Drains, Tunnels, Kills, Interrupts, SkillsUsed;
        public float MaxSpeedPx;
        public bool StressMode;
        /// Optional effects; gameplay works without it.
        public FxSystem Fx;

        readonly Dictionary<Collider2D, EnemyUnit> enemyByCollider = new Dictionary<Collider2D, EnemyUnit>();
        PhysicsTuning t;
        float stressTimer, nextWaveTimer = -1f;
        List<Ability> partyAbilities = new List<Ability>();

        // Followers: ghost balls that replay the leader's trail (Core/TrailBalls.cs).
        readonly Trail trail = new Trail();
        readonly HitGate followerGate = new HitGate(FollowerRules.RehitCooldown);
        readonly HitReplay replay = new HitReplay(FollowerRules.MaxFollowers);
        readonly List<HitReplay.Hit> dueHits = new List<HitReplay.Hit>();
        // Per-fight enemy ids for the follower gate and replay (Object.GetInstanceID is obsolete in Unity 6.7).
        readonly Dictionary<EnemyUnit, int> enemyIds = new Dictionary<EnemyUnit, int>();
        readonly Dictionary<int, EnemyUnit> enemyById = new Dictionary<int, EnemyUnit>();
        int nextEnemyId;
        readonly List<SpriteRenderer> followers = new List<SpriteRenderer>();
        readonly List<TrailRenderer> followerTrails = new List<TrailRenderer>();
        /// Follower positions in px (for the HUD or tests); only meaningful while visible.
        public readonly List<Vector2> FollowerPositionsPx = new List<Vector2>();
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
            PowerInput.Tapped += OnTap;

            // Slot 1 is the leader: the main ball. The other two heroes are the follower balls.
            var members = setup.party.Where(c => c != null).ToList();
            float Mult(CharacterDef c) => statMultiplierOf != null ? statMultiplierOf(c) : 1f;
            Ability ToAbility(AbilityDef a) => a != null ? a.ToCore() : default;
            var leaderAbility = members.Count > 0 ? ToAbility(members[0].leaderAbility) : default;
            partyAbilities = AbilityRules.InEffect(members.Select(c => ToAbility(c.ability)).ToList(), leaderAbility);
            damageTakenMult = AbilityRules.DamageTakenMultiplier(partyAbilities);
            float attackMult = AbilityRules.AttackMultiplier(partyAbilities);
            for (int i = 0; i < members.Count; i++)
            {
                var c = members[i];
                var own = ToAbility(c.ability);
                var m = new PartyMember
                {
                    Def = c,
                    Gauge = new SkillGauge(c.skillGaugeNeed),
                    Attack = c.attack * Mult(c) * attackMult,
                    IsLeader = i == 0,
                    GaugeGain = AbilityRules.GaugeGain(own) * (i == 0 ? AbilityRules.GaugeGain(leaderAbility) : 1f),
                };
                float start = AbilityRules.StartingGauge(own) + (i == 0 ? AbilityRules.StartingGauge(leaderAbility) : 0f);
                m.Gauge.Add(c.skillGaugeNeed * Mathf.Min(1f, start));
                Party.Add(m);
            }
            Health = new PartyHealth(Mathf.Max(1, Mathf.RoundToInt(
                members.Sum(c => c.maxHp * Mult(c)) * AbilityRules.HpMultiplier(partyAbilities))));
            if (members.Count > 0) Ball.GetComponent<SpriteRenderer>().color = members[0].color;
            for (int i = 1; i < members.Count && i <= FollowerRules.MaxFollowers; i++)
            {
                var go = SpriteFactory.Make("Follower" + i, SpriteFactory.Circle, members[i].color, 2);
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * (t.ballRadius * 2 * FollowerRules.VisualScale * PxSpace.Scale);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.enabled = false;
                followers.Add(sr);
                followerTrails.Add(MakeFollowerTrail(go, members[i].color));
                FollowerPositionsPx.Add(Vector2.zero);
            }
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
            enemyIds.Clear();
            enemyById.Clear();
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
            int id = ++nextEnemyId;
            enemyIds[e] = id;
            enemyById[id] = e;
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
                    if (GuardTimer > 0f)
                    {
                        if (Fx != null) Fx.Blocked(source.PositionPx);
                        break;
                    }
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

        void RespawnBall()
        {
            Ball.Respawn(FieldLayout.BallSpawn, new Vector2(Random.Range(-300f, 300f), 0f));
            // Followers vanish and come back with the main ball: start a fresh trail.
            trail.Clear();
            replay.Clear();
            foreach (var f in followers) f.enabled = false;
            foreach (var tr in followerTrails) { tr.Clear(); tr.emitting = false; }
        }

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
            GuardTimer = Mathf.Max(0f, GuardTimer - dt);
            EchoTimer = Mathf.Max(0f, EchoTimer - dt);

            Vector2 p = Ball.PositionPx;
            // The trail records physics states, not rendered frames: a rebound's contact point is a
            // physics state, and an interpolated frame almost never lands on it (followers cut the corner).
            if (followers.Count > 0) trail.Record(Time.fixedTime, p.x, p.y);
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
            // Once the last wave is down the clock stops, so the clear wins even if time runs out
            // during the next-wave delay.
            if (!OutcomeRules.StageCleared(WaveIndex, WaveCount, nextWaveTimer >= 0f)) Clock.Tick(dt);
            UpdateFollowers();
            tickBuffer.Clear();
            tickBuffer.AddRange(Enemies);
            foreach (var e in tickBuffer)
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
            HitEnemy(e, 0);
            // Queue the hit for each follower to replay (the rebound point reaches the trail via Step).
            // Followers are drawn at the exact touch point when they replay this hit (the ball's position
            // here can be a step short of touching, because Box2D reports contacts speculatively).
            if (followers.Count > 0 && enemyIds.TryGetValue(e, out int id))
            {
                Vector2 at = Ball.PositionPx;
                FollowerRules.TouchPoint(at.x, at.y, e.PositionPx.x, e.PositionPx.y, e.Def.radiusPx + t.ballRadius,
                    out float tx, out float ty);
                replay.Add(Time.time, id, tx, ty);
            }
            Ball.Kick(Ball.PositionPx - e.PositionPx, t.bumperKick);
        }

        /// A short fading streak behind a follower ball, in its hero's color.
        TrailRenderer MakeFollowerTrail(GameObject follower, Color color)
        {
            var tr = follower.AddComponent<TrailRenderer>();
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) tr.sharedMaterial = new Material(shader);
            tr.time = FollowerRules.TrailSeconds;
            tr.minVertexDistance = 0.05f;
            tr.widthMultiplier = t.ballRadius * 2 * FollowerRules.VisualScale * PxSpace.Scale * 0.8f;
            tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            tr.startColor = new Color(color.r, color.g, color.b, 0.6f);
            tr.endColor = new Color(color.r, color.g, color.b, 0f);
            tr.sortingOrder = 1;
            tr.emitting = false;
            return tr;
        }

        /// Moves the follower balls along the leader's trail and lets them hit what they pass.
        void UpdateFollowers()
        {
            if (followers.Count == 0) return;
            float now = Time.time;
            replay.Prune(now - FollowerRules.Delay(FollowerRules.MaxFollowers - 1) - 0.5f);
            for (int i = 0; i < followers.Count; i++)
            {
                var sr = followers[i];
                if (!trail.TrySample(now - FollowerRules.Delay(i), out float x, out float y))
                {
                    sr.enabled = false;
                    continue;
                }
                // Keep the streak under TrailMaxPx: walk back along this follower's own path until
                // TrailMaxPx is covered, and use that time, minus a frame of margin, because the
                // TrailRenderer keeps vertices up to a frame older than its time.
                float back = trail.SecondsBackFor(now - FollowerRules.Delay(i), FollowerRules.TrailMaxPx, FollowerRules.TrailSeconds);
                followerTrails[i].time = Mathf.Max(0.01f, back - Time.deltaTime);
                int hitter = i + 1;   // party index of this follower's hero
                dueHits.Clear();
                replay.Due(i, now - FollowerRules.Delay(i), dueHits);
                // A frame almost never lands on the rebound's physics step, so on the frame a replayed hit
                // fires, draw the follower at the leader's recorded contact point instead of the trail sample.
                if (dueHits.Count > 0)
                {
                    var last = dueHits[dueHits.Count - 1];
                    x = last.X;
                    y = last.Y;
                }
                var p = new Vector2(x, y);
                bool appearing = !sr.enabled;
                sr.enabled = true;
                sr.transform.position = PxSpace.ToWorld(p);
                if (appearing)
                {
                    // Start the streak where the follower appears, not from where it vanished.
                    followerTrails[i].Clear();
                    followerTrails[i].emitting = true;
                }
                FollowerPositionsPx[i] = p;
                // Replay the leader's hits this follower has reached (works at any ball speed)...
                foreach (var hit in dueHits)
                {
                    int id = hit.Target;
                    if (!enemyById.TryGetValue(id, out var e) || e == null || !e.Alive) continue;
                    if (!followerGate.TryHit(hitter, id, now)) continue;
                    HitEnemy(e, hitter);
                    if (Outcome != CombatOutcome.Ongoing) return;
                }
                // ...and hit anything else the trail passes over.
                foreach (var e in Enemies)
                {
                    if (!e.Alive || !FollowerRules.Touches(x, y, t.ballRadius, e.PositionPx.x, e.PositionPx.y, e.Def.radiusPx)) continue;
                    if (!enemyIds.TryGetValue(e, out int id) || !followerGate.TryHit(hitter, id, now)) continue;
                    HitEnemy(e, hitter);
                    if (Outcome != CombatOutcome.Ongoing) return;
                }
            }
        }

        /// One ball hit: party index `hitter` 0 is the leader's main ball, 1 and 2 the followers.
        void HitEnemy(EnemyUnit e, int hitter)
        {
            if (hitter >= Party.Count) return;
            var hero = Party[hitter];
            Hits++;
            Combo.Hit();
            for (int j = 0; j < Party.Count; j++)
                Party[j].Gauge.Add(FollowerRules.GaugeFor(j, hitter) * Party[j].GaugeGain);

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
            float attack = FollowerRules.BallAttack(hero.Attack, hero.IsLeader, EchoTimer > 0f);
            int dmg = CombatMath.HitDamage(attack * abilityMult, Combo.Count, PowerMultiplier);
            int dealt = EnemyRules.DamageThroughBarrier(dmg, e.BarrierUp, Powered);
            if (Fx != null)
            {
                if (dealt == 0 && dmg > 0) Fx.Blocked(e.PositionPx);
                else Fx.Hit(e.PositionPx, hero.IsLeader ? e.Def.color : hero.Def.color, dealt, Powered);
            }
            DamageEnemy(e, dealt);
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

            // The level 3 shockwave hits every enemy wherever the ball is.
            if (level >= t.powerLevelThresholds.Length)
            {
                if (Fx != null) Fx.Shockwave();
                foreach (var e in Enemies.ToList())
                    if (e.Alive) DamageEnemy(e, EnemyRules.DamageThroughBarrier(Mathf.RoundToInt(t.shockwaveDamage), e.BarrierUp, true));
            }
            if (!inReach) return;

            int i = Mathf.Clamp(level, 1, t.powerLevelSpeeds.Length) - 1;
            Ball.VelocityPx = new Vector2(Random.Range(-0.25f, 0.25f), -1f).normalized * t.powerLevelSpeeds[i];
            PowerMultiplier = Mathf.Max(PowerMultiplier, t.powerLevelMultipliers[Mathf.Min(i, t.powerLevelMultipliers.Length - 1)]);
            PowerTimer = Mathf.Max(PowerTimer, t.powerDuration);
            LastPowerLevel = level;
        }

        void OnTap(int side)
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            foreach (var f in Flippers)
                if (f.Side == side) f.Flip();
        }

        public bool TryUseSkill(int index)
        {
            if (Outcome != CombatOutcome.Ongoing || index < 0 || index >= Party.Count) return false;
            var m = Party[index];
            if (!m.Gauge.TryConsume()) return false;
            SkillsUsed++;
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
                case SkillKind.StrikeStrongest:
                {
                    EnemyUnit target = null;
                    foreach (var e in Enemies)
                        if (e.Alive && (target == null || e.Hp > target.Hp)) target = e;
                    if (target == null) break;
                    int amount = Mathf.RoundToInt(skill.amount * AbilityRules.DamageMultiplier(partyAbilities, Combo.Count, false, target.Def.isBoss));
                    if (Fx != null) Fx.Hit(target.PositionPx, m.Def.color, amount, true);
                    DamageEnemy(target, amount);
                    break;
                }
                case SkillKind.Guard:
                    GuardTimer = Mathf.Max(GuardTimer, skill.duration);
                    break;
                case SkillKind.Echo:
                    EchoTimer = Mathf.Max(EchoTimer, skill.duration);
                    break;
                case SkillKind.ComboSurge:
                    Combo.Add(Mathf.RoundToInt(skill.amount));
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
