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

    /// Owns one fight: builds the field, runs waves, routes hits into the pure
    /// combat rules, and decides victory or defeat (party HP or time).
    public class CombatDirector : MonoBehaviour
    {
        const float WaveDelay = 1f;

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

        public int WaveIndex { get; private set; }
        public int WaveCount => Setup.stage.waves.Count;
        public float PowerTimer { get; private set; }

        // Dev stats
        public int Hits, Drains, Tunnels, Kills;
        public float MaxSpeedPx;
        public bool StressMode;

        readonly Dictionary<Collider2D, EnemyUnit> enemyByCollider = new Dictionary<Collider2D, EnemyUnit>();
        PhysicsTuning t;
        float baseDamage, stressTimer, nextWaveTimer = -1f;

        public void Begin(CombatSetup setup)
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
            PowerInput.ChargeTime = t.powerChargeTime;
            PowerInput.Released += OnPowerFlip;

            var members = setup.party.Where(c => c != null).ToList();
            foreach (var c in members) Party.Add(new PartyMember { Def = c, Gauge = new SkillGauge(c.skillGaugeNeed) });
            Health = new PartyHealth(Mathf.Max(1, members.Sum(c => c.maxHp)));
            baseDamage = members.Count > 0 ? members.Average(c => c.attack) : 10f;
            Clock = new CombatClock(setup.stage.timeLimitSeconds);

            SpawnWave(0);
            RespawnBall();
        }

        void SpawnWave(int index)
        {
            WaveIndex = index;
            foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
            Enemies.Clear();
            enemyByCollider.Clear();
            if (index >= WaveCount) return;
            foreach (var spawn in Setup.stage.waves[index].spawns)
            {
                if (spawn.enemy == null) continue;
                var e = EnemyUnit.Create(spawn.enemy, spawn.positionPx, t);
                e.transform.SetParent(transform, true);
                Enemies.Add(e);
                enemyByCollider[e.Collider] = e;
            }
        }

        void RespawnBall() =>
            Ball.Respawn(FieldLayout.BallSpawn, new Vector2(Random.Range(-300f, 300f), 0f));

        void FixedUpdate()
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            float dt = Time.fixedDeltaTime;
            PowerTimer = Mathf.Max(0f, PowerTimer - dt);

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
            MaxSpeedPx = Mathf.Max(MaxSpeedPx, Ball.VelocityPx.magnitude);
            if (Outcome != CombatOutcome.Ongoing) return;

            Clock.Tick(Time.deltaTime);
            if (nextWaveTimer >= 0f)
            {
                nextWaveTimer -= Time.deltaTime;
                if (nextWaveTimer < 0f) SpawnWave(WaveIndex + 1);
            }

            bool cleared = WaveIndex >= WaveCount;
            Outcome = OutcomeRules.Evaluate(cleared, Health, Clock);
            if (Outcome != CombatOutcome.Ongoing)
            {
                Ball.Frozen = true;
                Debug.Log($"[combat] {Outcome} time={Clock.Elapsed:0.0}s hp={Health.Current}/{Health.Max} best_combo={Combo.Best} drains={Drains} tunnels={Tunnels}");
            }
        }

        void OnBallHit(Collider2D other)
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            if (!enemyByCollider.TryGetValue(other, out var e) || !e.Alive) return;
            Hits++;
            Combo.Hit();
            float power = PowerTimer > 0f ? t.powerMultiplier : 1f;
            DamageEnemy(e, CombatMath.HitDamage(baseDamage, Combo.Count, power));
            foreach (var m in Party) m.Gauge.Add(1f);
            Ball.Kick(Ball.PositionPx - e.PositionPx, t.bumperKick);
        }

        void DamageEnemy(EnemyUnit e, int amount)
        {
            if (!e.TakeDamage(amount)) return;
            Kills++;
            if (nextWaveTimer < 0f && Enemies.All(x => !x.Alive)) nextWaveTimer = WaveDelay;
        }

        void OnPowerFlip()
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
            Ball.VelocityPx = new Vector2(Random.Range(-0.25f, 0.25f), -1f).normalized * t.powerSpeed;
            PowerTimer = Mathf.Max(PowerTimer, t.powerDuration);
        }

        public bool TryUseSkill(int index)
        {
            if (Outcome != CombatOutcome.Ongoing || index < 0 || index >= Party.Count) return false;
            var m = Party[index];
            if (!m.Gauge.TryConsume()) return false;
            var skill = m.Def.skill;
            switch (skill.kind)
            {
                case SkillKind.DamageAllEnemies:
                    foreach (var e in Enemies.ToList()) if (e.Alive) DamageEnemy(e, Mathf.RoundToInt(skill.amount));
                    break;
                case SkillKind.PowerBoost:
                    PowerTimer = Mathf.Max(PowerTimer, skill.duration);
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
