using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// An enemy on the field: a static bumper with HP and an action pattern.
    /// The director ticks it, so everything pauses when the fight ends.
    public class EnemyUnit : MonoBehaviour
    {
        public EnemyDef Def { get; private set; }
        public int Hp { get; private set; }
        public bool Alive => Hp > 0;
        public Vector2 PositionPx { get; private set; }
        public Collider2D Collider { get; private set; }
        public EnemyActionRunner Runner { get; private set; }
        public float BarrierTimer { get; private set; }
        public bool BarrierUp => BarrierTimer > 0f;
        public bool Enraged => EnemyRules.IsEnraged(Hp, Def.maxHp, Def.enrageBelowHpFraction);

        SpriteRenderer sr;
        GameObject barrierVis;
        float flash, pulse;

        public static EnemyUnit Create(EnemyDef def, Vector2 positionPx, PhysicsTuning t)
        {
            var go = SpriteFactory.Make(def.displayName, SpriteFactory.Circle, def.color);
            go.transform.position = PxSpace.ToWorld(positionPx);
            go.transform.localScale = Vector3.one * (def.radiusPx * 2 * PxSpace.Scale);
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.sharedMaterial = new PhysicsMaterial2D { bounciness = t.enemyBounce, friction = 0f };

            var e = go.AddComponent<EnemyUnit>();
            e.Def = def;
            e.Hp = def.maxHp;
            e.PositionPx = positionPx;
            e.Collider = col;
            e.sr = go.GetComponent<SpriteRenderer>();
            e.Runner = new EnemyActionRunner(def.pattern.Select(a => a.ToCore()).ToList(), def.firstActionDelay);

            e.barrierVis = SpriteFactory.Make("Barrier", SpriteFactory.Circle, new Color(0.4f, 0.85f, 1f, 0.35f), 1);
            e.barrierVis.transform.SetParent(go.transform, false);
            e.barrierVis.transform.localScale = Vector3.one * 1.3f;
            e.barrierVis.SetActive(false);
            return e;
        }

        /// Removes the enemy from the field, with the physics material it made for itself:
        /// that is an asset, so destroying the GameObject alone would leave it behind.
        public void Release()
        {
            if (Collider != null && Collider.sharedMaterial != null) Discard(Collider.sharedMaterial);
            Discard(gameObject);
        }

        // Destroy is deferred and edit mode refuses it; DestroyImmediate covers tests.
        static void Discard(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// Advances the pattern. Returns true with the action when one fires.
        public bool Tick(float dt, out EnemyAction fired)
        {
            fired = default;
            if (!Alive) return false;
            if (BarrierTimer > 0f)
            {
                BarrierTimer = Mathf.Max(0f, BarrierTimer - dt);
                barrierVis.SetActive(BarrierUp);
            }
            Runner.SpeedMultiplier = Enraged ? Def.enrageSpeedMultiplier : 1f;
            return Runner.Tick(dt, out fired);
        }

        public void RaiseBarrier(float seconds)
        {
            BarrierTimer = Mathf.Max(BarrierTimer, seconds);
            barrierVis.SetActive(true);
        }

        public void BreakBarrier()
        {
            BarrierTimer = 0f;
            barrierVis.SetActive(false);
        }

        /// Returns true if this hit killed it.
        public bool TakeDamage(int amount)
        {
            if (!Alive || amount <= 0) return false;
            Hp = Mathf.Max(0, Hp - amount);
            flash = 0.15f;
            if (Alive) return false;
            gameObject.SetActive(false);
            return true;
        }

        void Update()
        {
            flash = Mathf.Max(0f, flash - Time.deltaTime);
            Color baseColor = Enraged ? Color.Lerp(Def.color, Color.red, 0.5f) : Def.color;
            if (Runner.IsWindingUp)
            {
                // Telegraph: pulse brighter, faster as the wind-up runs out.
                pulse += Time.deltaTime * Mathf.Lerp(18f, 6f, Mathf.Clamp01(Runner.Timer));
                baseColor = Color.Lerp(baseColor, new Color(1f, 0.95f, 0.5f), 0.5f + 0.5f * Mathf.Sin(pulse));
            }
            sr.color = flash > 0f ? Color.white : baseColor;
        }
    }
}
