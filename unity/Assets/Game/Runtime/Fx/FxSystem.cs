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
            internal TextMesh Text3D, Shadow3D;
            internal MeshRenderer TextRenderer, ShadowRenderer;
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
        Font numberFont;
        float numberUnitScale = 1f;   // transform scale that makes a "0" one world unit tall
        readonly Stack<DamageNumber> numberPool = new Stack<DamageNumber>();
        // Fades go through _Color on the renderer: setting TextMesh.color rebuilds the text mesh,
        // which cost up to 10 ms a frame on the A31 with 40 numbers up.
        MaterialPropertyBlock fadeBlock;   // created on first use: Unity forbids it in a field initializer
        static readonly int ColorId = Shader.PropertyToID("_Color");
        Camera cam;
        Vector3 camBase;
        float trauma, stressTimer;

        public void Init(Camera camera)
        {
            cam = camera;
            camBase = cam.transform.position;
            sparks = CreateSparks();
            try { numberFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (System.ArgumentException) { numberFont = null; }
            if (numberFont == null) Debug.LogWarning("[fx] Built-in font not found; damage numbers disabled.");
            else
            {
                // Measure once so number sizes stay in field pixels whatever the font metrics are.
                var probe = MakeTextMesh("probe", 0);
                probe.text = "0";
                var probeRenderer = probe.GetComponent<MeshRenderer>();
                float h = probeRenderer != null ? probeRenderer.bounds.size.y : 0f;
                // If the mesh isn't built yet, fall back to roughly 0.7 of a 6.4-unit line.
                numberUnitScale = h > 0.0001f ? 1f / h : 1f / 4.5f;
                Debug.Log($"[fx] number font: '0' is {h:0.000} units tall at scale 1");
                Destroy(probe.gameObject);
            }
        }

        // ---- damage numbers ----------------------------------------------------
        // World-space TextMeshes from a pool. Their mesh is built once when the text is set;
        // after that only position, scale and color change, which is far cheaper on phones
        // than drawing every number through IMGUI each frame.

        TextMesh MakeTextMesh(string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = numberFont;
            tm.fontSize = 64;
            tm.characterSize = 1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = numberFont.material;
            mr.sortingOrder = sortingOrder;
            return tm;
        }

        DamageNumber RentNumber()
        {
            if (numberPool.Count > 0)
            {
                var n = numberPool.Pop();
                n.Text3D.gameObject.SetActive(true);
                n.Shadow3D.gameObject.SetActive(true);
                return n;
            }
            var shadow = MakeTextMesh("NumberShadow", 9);
            var text = MakeTextMesh("Number", 10);
            return new DamageNumber
            {
                Shadow3D = shadow, Text3D = text,
                ShadowRenderer = shadow.GetComponent<MeshRenderer>(), TextRenderer = text.GetComponent<MeshRenderer>(),
            };
        }

        void ReturnNumber(DamageNumber n)
        {
            n.Text3D.gameObject.SetActive(false);
            n.Shadow3D.gameObject.SetActive(false);
            numberPool.Push(n);
        }

        void PlaceNumber(DamageNumber n)
        {
            float k = n.Age / NumberLifetime;
            float pop = k < 0.15f ? 1f + (0.15f - k) * 3f : 1f;
            float heightPx = 22f * n.Scale * pop;
            float s = heightPx * PxSpace.Scale * numberUnitScale;
            var pos = PxSpace.ToWorld(n.PositionPx + new Vector2(0f, -60f * k));
            n.Text3D.transform.position = new Vector3(pos.x, pos.y, 0f);
            n.Text3D.transform.localScale = new Vector3(s, s, 1f);
            n.Shadow3D.transform.position = new Vector3(pos.x + 2f * PxSpace.Scale, pos.y - 2f * PxSpace.Scale, 0f);
            n.Shadow3D.transform.localScale = n.Text3D.transform.localScale;
            SetAlpha(n.TextRenderer, 1f - k * k);
            SetAlpha(n.ShadowRenderer, 0.6f * (1f - k));
        }

        void SetAlpha(MeshRenderer renderer, float alpha)
        {
            fadeBlock ??= new MaterialPropertyBlock();
            fadeBlock.SetColor(ColorId, new Color(1f, 1f, 1f, alpha));
            renderer.SetPropertyBlock(fadeBlock);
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
            Sfx.Play(powered ? Sfx.Cue.PowerHit : Sfx.Cue.Hit, powered ? 0.9f : 0.55f, 0.12f);
            Burst(positionPx, color, powered ? 28 : 12);
            AddNumber(positionPx, damage > 0 ? damage.ToString() : "0", powered ? new Color(1f, 0.55f, 0.2f) : Color.white, powered ? 1.4f : 1f);
            if (powered) Shake(0.25f);
        }

        public void Blocked(Vector2 positionPx)
        {
            Sfx.Play(Sfx.Cue.Blocked, 0.6f);
            AddNumber(positionPx, "BLOCK", new Color(0.6f, 0.9f, 1f), 0.9f);
        }

        public void Interrupted(Vector2 positionPx)
        {
            Sfx.Play(Sfx.Cue.Break, 0.9f);
            AddNumber(positionPx + new Vector2(0, -40), "BREAK!", new Color(1f, 0.95f, 0.4f), 1.3f);
            Burst(positionPx, new Color(1f, 0.95f, 0.4f), 30);
        }

        public void Kill(Vector2 positionPx, Color color, bool boss)
        {
            Sfx.Play(boss ? Sfx.Cue.BossKill : Sfx.Cue.Kill, boss ? 1f : 0.7f);
            Burst(positionPx, color, boss ? 150 : 40);
            Shake(boss ? 0.8f : 0.3f);
        }

        public void PartyHit(int amount)
        {
            Sfx.Play(Sfx.Cue.PartyHit, 0.8f, 0f);
            Shake(Mathf.Clamp01(0.2f + amount / 150f));
            AddNumber(new Vector2(PxSpace.FieldWidth / 2f, 150f), $"-{amount}", new Color(1f, 0.3f, 0.3f), 1.6f);
        }

        public void Shockwave()
        {
            Sfx.Play(Sfx.Cue.Shockwave, 1f, 0f);
            Shake(0.6f);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                Burst(new Vector2(360f, 600f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 260f, new Color(1f, 0.3f, 0.7f), 6);
            }
        }

        public void Skill(string characterName, string skillName, Color color)
        {
            Sfx.Play(Sfx.Cue.Skill, 0.8f, 0f);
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
            if (numberFont == null) return;
            if (Numbers.Count >= MaxNumbers)
            {
                ReturnNumber(Numbers[0]);
                Numbers.RemoveAt(0);
            }
            var n = RentNumber();
            n.PositionPx = positionPx + new Vector2(Random.Range(-14f, 14f), 0f);
            n.Text = text;
            n.Color = color;
            n.Scale = scale;
            n.Age = 0f;
            // Mesh colors are set only here, with the text, so the mesh is built once per number.
            n.Text3D.color = new Color(color.r, color.g, color.b, 1f);
            n.Shadow3D.color = Color.black;
            n.Text3D.text = text;
            n.Shadow3D.text = text;
            PlaceNumber(n);
            Numbers.Add(n);
        }

        /// Trauma-based shake: amount 0..1 adds up, decays quickly, offset grows with trauma squared.
        public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void Update()
        {
            var sw = PerfMonitor.Begin();
            try { Tick(); }
            finally { PerfMonitor.End(sw, ref PerfMonitor.FxTicks); }
        }

        void Tick()
        {
            float dt = Time.deltaTime;
            for (int i = Numbers.Count - 1; i >= 0; i--)
            {
                var n = Numbers[i];
                n.Age += dt;
                if (n.Age >= NumberLifetime)
                {
                    ReturnNumber(n);
                    Numbers.RemoveAt(i);
                }
                else PlaceNumber(n);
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
