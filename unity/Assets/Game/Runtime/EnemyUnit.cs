using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// An enemy on the field: a static bumper with HP.
    public class EnemyUnit : MonoBehaviour
    {
        public EnemyDef Def { get; private set; }
        public int Hp { get; private set; }
        public bool Alive => Hp > 0;
        public Vector2 PositionPx { get; private set; }
        public Collider2D Collider { get; private set; }

        SpriteRenderer sr;
        float flash;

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
            return e;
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
            sr.color = flash > 0f ? Color.white : Def.color;
        }
    }
}
