using System.Collections.Generic;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// All combat juice in one place: hit sparks (one pooled ParticleSystem), floating
    /// damage numbers, screen shake and skill cut-ins. Gameplay calls the methods
    /// below; the HUD draws numbers and cut-ins. Art is placeholder and original.
    public class FxSystem : MonoBehaviour
    {
        public class DamageNumber
        {
            public Vector2 PositionPx;
            public string Text;
            public Color Color;
            public float Age;
            public float Scale;
        }

        public class CutIn
        {
            public string Title;
            public string Subtitle;
            public Color Color;
            public float Age;
        }

        public const float NumberLifetime = 0.8f;
        public const float CutInLifetime = 0.9f;
        const int MaxNumbers = 40;

        public readonly List<DamageNumber> Numbers = new List<DamageNumber>();
        public CutIn ActiveCutIn { get; private set; }
        public bool StressMode;
        public int ParticleCount => sparks != null ? sparks.particleCount : 0;

        ParticleSystem sparks;
        Camera cam;
        Vector3 camBase;
        float trauma, stressTimer;

        public void Init(Camera camera)
        {
            cam = camera;
            camBase = cam.transform.position;
            sparks = CreateSparks();
        }

        ParticleSystem CreateSparks()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("[fx] Sprites/Default shader not found; hit sparks disabled.");
                return null;
            }
            var go = new GameObject("HitSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 0.3f;

            var emission = ps.emission;
            emission.enabled = false;           // we only Emit() manually

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(shader) { mainTexture = SpriteFactory.Circle.texture };
            renderer.sortingOrder = 5;
            ps.Play();
            return ps;
        }

        // ---- gameplay hooks ----------------------------------------------------

        public void Hit(Vector2 positionPx, Color color, int damage, bool powered)
        {
            Burst(positionPx, color, powered ? 28 : 12);
            AddNumber(positionPx, damage > 0 ? damage.ToString() : "0", powered ? new Color(1f, 0.55f, 0.2f) : Color.white, powered ? 1.4f : 1f);
            if (powered) Shake(0.25f);
        }

        public void Blocked(Vector2 positionPx) => AddNumber(positionPx, "BLOCK", new Color(0.6f, 0.9f, 1f), 0.9f);

        public void Interrupted(Vector2 positionPx)
        {
            AddNumber(positionPx + new Vector2(0, -40), "BREAK!", new Color(1f, 0.95f, 0.4f), 1.3f);
            Burst(positionPx, new Color(1f, 0.95f, 0.4f), 30);
        }

        public void Kill(Vector2 positionPx, Color color, bool boss)
        {
            Burst(positionPx, color, boss ? 150 : 40);
            Shake(boss ? 0.8f : 0.3f);
        }

        public void PartyHit(int amount)
        {
            Shake(Mathf.Clamp01(0.2f + amount / 150f));
            AddNumber(new Vector2(PxSpace.FieldWidth / 2f, 150f), $"-{amount}", new Color(1f, 0.3f, 0.3f), 1.6f);
        }

        public void Shockwave()
        {
            Shake(0.6f);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                Burst(new Vector2(360f, 600f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 260f, new Color(1f, 0.3f, 0.7f), 6);
            }
        }

        public void Skill(string characterName, string skillName, Color color)
        {
            ActiveCutIn = new CutIn { Title = skillName, Subtitle = characterName, Color = color };
            Shake(0.3f);
        }

        // ---- primitives ---------------------------------------------------------

        public void Burst(Vector2 positionPx, Color color, int count)
        {
            if (sparks == null || count <= 0) return;
            var p = new ParticleSystem.EmitParams
            {
                position = PxSpace.ToWorld(positionPx),
                startColor = color,
                applyShapeToPosition = true,
            };
            sparks.Emit(p, count);
        }

        public void AddNumber(Vector2 positionPx, string text, Color color, float scale)
        {
            if (Numbers.Count >= MaxNumbers) Numbers.RemoveAt(0);
            Numbers.Add(new DamageNumber
            {
                PositionPx = positionPx + new Vector2(Random.Range(-14f, 14f), 0f),
                Text = text, Color = color, Scale = scale,
            });
        }

        /// Trauma-based shake: amount 0..1 adds up, decays quickly, offset grows with trauma squared.
        public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = Numbers.Count - 1; i >= 0; i--)
            {
                Numbers[i].Age += dt;
                if (Numbers[i].Age >= NumberLifetime) Numbers.RemoveAt(i);
            }
            if (ActiveCutIn != null)
            {
                ActiveCutIn.Age += dt;
                if (ActiveCutIn.Age >= CutInLifetime) ActiveCutIn = null;
            }

            if (StressMode)
            {
                stressTimer -= dt;
                if (stressTimer <= 0f)
                {
                    stressTimer = 0.1f;
                    for (int i = 0; i < 8; i++)
                    {
                        var pos = new Vector2(Random.Range(80f, 640f), Random.Range(120f, 900f));
                        Burst(pos, Color.HSVToRGB(Random.value, 0.7f, 1f), 25);
                        AddNumber(pos, Random.Range(10, 999).ToString(), Color.white, 1f);
                    }
                    Shake(0.05f);
                }
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2.5f);
            float s = trauma * trauma * 0.18f;   // world units, so 18 px at full trauma
            float time = Time.time * 40f;
            var offset = new Vector3((Mathf.PerlinNoise(time, 0f) - 0.5f) * 2f * s, (Mathf.PerlinNoise(0f, time) - 0.5f) * 2f * s, 0f);
            cam.transform.position = camBase + offset;
        }
    }
}
