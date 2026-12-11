using System.Collections.Generic;
using UnityEngine;

namespace PinballProto
{
    /// Flipper-feel prototype (Unity side of the engine bake-off).
    /// The scene is built in code so it stays a 1:1 match with godot/main.gd.
    /// Every tuning value is in pixels on a 720x1280 portrait field with y pointing
    /// down, exactly as in Godot, and converted to Unity units (1 unit = 100 px,
    /// y up) at the edges. See docs/prototype-spec.md. Requires Unity 6.
    public class PinballPrototype : MonoBehaviour
    {
        // ---- tuning: keep identical to the Godot version ---------------------
        const float W = 720f, H = 1280f, HUD_TOP = 1120f;
        const float GRAVITY = 1400f;
        const float BALL_R = 18f;
        const float FLIPPER_LEN = 150f;
        const float FLIPPER_ANGLE_DEG = 30f;
        const float FLIP_TIME = 0.07f, FLIP_HOLD = 0.10f, FLIP_COOLDOWN = 0.05f;
        const float AUTO_FLIP_RADIUS = 175f;
        const float POWER_CHARGE_TIME = 0.6f, POWER_SPEED = 2600f, POWER_MULT = 3f, POWER_DURATION = 1f;
        const float BASE_DAMAGE = 10f, BUMPER_KICK = 250f;
        const float ENEMY_RADIUS = 48f; const int ENEMY_HP = 120; const float RESPAWN_DELAY = 2f;
        const float STRESS_SPEED = 4000f, STRESS_INTERVAL = 1.5f;
        static readonly Vector2 LEFT_PIVOT = new Vector2(180, 1020), RIGHT_PIVOT = new Vector2(540, 1020);

        const float PX = 0.01f;
        static Vector2 ToWorld(Vector2 px) => new Vector2(px.x * PX, -px.y * PX);
        static Vector2 ToPx(Vector2 w) => new Vector2(w.x / PX, -w.y / PX);
        static Vector2 VelToWorld(Vector2 pxPerSec) => new Vector2(pxPerSec.x * PX, -pxPerSec.y * PX);
        static Vector2 VelToPx(Vector2 w) => new Vector2(w.x / PX, -w.y / PX);

        enum St { Rest, Up, Hold, Down }

        class Flipper
        {
            public Rigidbody2D Body; public Collider2D Col;
            public Vector2 PivotPx; public int Side;           // -1 left (blade +x), +1 right (blade -x)
            public float Rest, Up, Angle, Timer, Omega;        // Unity degrees, counter-clockwise
            public St State = St.Rest;
        }

        class Enemy
        {
            public GameObject Go; public Collider2D Col; public SpriteRenderer Sr;
            public Vector2 PosPx; public int Hp; public float Respawn, Flash;
        }

        class Member
        {
            public string Name; public Color Color; public float Need; public int Dmg; public float Gauge;
        }

        Sprite circleSprite, squareSprite;
        Texture2D whiteTex;
        Rigidbody2D ball; BallProbe probe;
        readonly List<Flipper> flippers = new List<Flipper>();
        readonly List<Enemy> enemies = new List<Enemy>();
        readonly List<Member> party = new List<Member>();
        readonly Dictionary<Collider2D, Enemy> enemyByCol = new Dictionary<Collider2D, Enemy>();

        bool charging, stress, assist = true;
        float charge, powerTimer, stressTimer, logTimer = 10f, fps = 60f, maxSpeed;
        int hits, combo, bestCombo, drains, tunnels, kills;

        static readonly Color EnemyColor = new Color(0.85f, 0.25f, 0.3f);

        void Start()
        {
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 120f;
            Physics2D.gravity = new Vector2(0, -GRAVITY * PX);
            BuildSprites();
            SetupCamera();
            BuildWalls();
            BuildFlippers();
            BuildEnemies();
            BuildBall();
            party.Add(new Member { Name = "Vanguard", Color = new Color(0.3f, 0.55f, 0.95f), Need = 12, Dmg = 40 });
            party.Add(new Member { Name = "Arcanist", Color = new Color(0.65f, 0.4f, 0.9f), Need = 20, Dmg = 90 });
            party.Add(new Member { Name = "Ranger", Color = new Color(0.35f, 0.8f, 0.45f), Need = 30, Dmg = 60 });
            RespawnBall();
        }

        // ---- construction -----------------------------------------------------

        void BuildSprites()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - d) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n); // 1 unit wide

            whiteTex = new Texture2D(4, 4);
            var w = new Color32[16];
            for (int i = 0; i < 16; i++) w[i] = new Color32(255, 255, 255, 255);
            whiteTex.SetPixels32(w); whiteTex.Apply();
            squareSprite = Sprite.Create(whiteTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4); // 1x1 unit
        }

        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            cam.transform.position = new Vector3(W * PX / 2f, -H * PX / 2f, -10f);
        }

        PhysicsMaterial2D Mat(float bounce, float friction) =>
            new PhysicsMaterial2D { bounciness = bounce, friction = friction };

        GameObject MakeSprite(string name, Sprite s, Color c, int order = 0)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c; sr.sortingOrder = order;
            return go;
        }

        void BuildWalls()
        {
            var segs = new[]
            {
                (new Vector2(20, 120), new Vector2(20, 880)),
                (new Vector2(20, 880), new Vector2(170, 1010)),
                (new Vector2(700, 120), new Vector2(700, 880)),
                (new Vector2(700, 880), new Vector2(550, 1010)),
                (new Vector2(20, 120), new Vector2(120, 20)),
                (new Vector2(120, 20), new Vector2(600, 20)),
                (new Vector2(600, 20), new Vector2(700, 120)),
            };
            var walls = new GameObject("Walls");
            var mat = Mat(0.4f, 0.1f);
            foreach (var (a, b) in segs)
            {
                var edge = walls.AddComponent<EdgeCollider2D>();
                edge.points = new[] { ToWorld(a), ToWorld(b) };
                edge.edgeRadius = 0f;
                edge.sharedMaterial = mat;

                var wa = ToWorld(a); var wb = ToWorld(b);
                var vis = MakeSprite("WallVis", squareSprite, new Color(0.55f, 0.65f, 0.9f));
                vis.transform.position = (wa + wb) / 2f;
                vis.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(wb.y - wa.y, wb.x - wa.x) * Mathf.Rad2Deg);
                vis.transform.localScale = new Vector3(Vector2.Distance(wa, wb), 6 * PX, 1);
            }
        }

        void BuildFlippers()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var f = new Flipper { Side = side, PivotPx = side == -1 ? LEFT_PIVOT : RIGHT_PIVOT };
                f.Rest = side * FLIPPER_ANGLE_DEG;   // y-up: left blade rests pointing down-right
                f.Up = -side * FLIPPER_ANGLE_DEG;
                f.Angle = f.Rest;
                float dir = -side;
                var pts = new[]
                {
                    new Vector2(0, 14 * PX), new Vector2(dir * FLIPPER_LEN * PX, 6 * PX),
                    new Vector2(dir * FLIPPER_LEN * PX, -6 * PX), new Vector2(0, -14 * PX),
                };
                var go = new GameObject(side == -1 ? "FlipperL" : "FlipperR");
                go.transform.position = ToWorld(f.PivotPx);
                go.transform.rotation = Quaternion.Euler(0, 0, f.Angle);
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                var poly = go.AddComponent<PolygonCollider2D>();
                poly.points = pts;
                poly.sharedMaterial = Mat(0.2f, 0.3f);

                var vis = MakeSprite("Vis", squareSprite, new Color(0.95f, 0.95f, 1f), 1);
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = new Vector3(dir * FLIPPER_LEN * PX / 2f, 0, 0);
                vis.transform.localScale = new Vector3(FLIPPER_LEN * PX, 20 * PX, 1);

                f.Body = rb; f.Col = poly;
                flippers.Add(f);
            }
        }

        void BuildEnemies()
        {
            foreach (var pos in new[] { new Vector2(240, 380), new Vector2(480, 380), new Vector2(360, 560) })
            {
                var go = MakeSprite("Enemy", circleSprite, EnemyColor);
                go.transform.position = ToWorld(pos);
                go.transform.localScale = Vector3.one * (ENEMY_RADIUS * 2 * PX);
                var col = go.AddComponent<CircleCollider2D>();
                col.radius = 0.5f;
                col.sharedMaterial = Mat(0.9f, 0f);
                var e = new Enemy { Go = go, Col = col, Sr = go.GetComponent<SpriteRenderer>(), PosPx = pos, Hp = ENEMY_HP };
                enemies.Add(e);
                enemyByCol[col] = e;
            }
        }

        void BuildBall()
        {
            var go = MakeSprite("Ball", circleSprite, new Color(1f, 0.85f, 0.35f), 2);
            go.transform.localScale = Vector3.one * (BALL_R * 2 * PX);
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.sharedMaterial = Mat(0.5f, 0.05f);
            ball = go.AddComponent<Rigidbody2D>();
            ball.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            ball.interpolation = RigidbodyInterpolation2D.Interpolate;
            ball.sleepMode = RigidbodySleepMode2D.NeverSleep;
            ball.mass = 1f;
            probe = go.AddComponent<BallProbe>();
            probe.Owner = this;
        }

        // ---- simulation -------------------------------------------------------

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var f in flippers) UpdateFlipper(f, dt);
            CheckAutoFlip();
            CheckBallBounds();
            powerTimer = Mathf.Max(0, powerTimer - dt);
            if (stress)
            {
                stressTimer -= dt;
                if (stressTimer <= 0)
                {
                    stressTimer = STRESS_INTERVAL;
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    ball.linearVelocity = VelToWorld(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * STRESS_SPEED);
                }
            }
        }

        void UpdateFlipper(Flipper f, float dt)
        {
            float speed = Mathf.Abs(f.Up - f.Rest) / FLIP_TIME;
            float prev = f.Angle;
            switch (f.State)
            {
                case St.Up:
                    f.Angle = Mathf.MoveTowards(f.Angle, f.Up, speed * dt);
                    if (Mathf.Approximately(f.Angle, f.Up)) { f.State = St.Hold; f.Timer = FLIP_HOLD; }
                    break;
                case St.Hold:
                    f.Timer -= dt;
                    if (f.Timer <= 0) f.State = St.Down;
                    break;
                case St.Down:
                    f.Angle = Mathf.MoveTowards(f.Angle, f.Rest, speed * 0.4f * dt);
                    if (Mathf.Approximately(f.Angle, f.Rest)) { f.State = St.Rest; f.Timer = FLIP_COOLDOWN; }
                    break;
                default:
                    f.Timer -= dt;
                    break;
            }
            f.Omega = (f.Angle - prev) * Mathf.Deg2Rad / dt;  // rad/s, counter-clockwise (y-up)
            f.Body.MoveRotation(f.Angle);
            if (assist && f.State == St.Up) FlipAssist(f);
        }

        /// Engine-independent backup, same as Godot: guarantee the ball at least the
        /// flipper's surface speed at the contact. Toggle off in the HUD to judge raw physics.
        void FlipAssist(Flipper f)
        {
            if (!probe.Touching.Contains(f.Col)) return;
            Vector2 r = ball.position - ToWorld(f.PivotPx);
            var surface = new Vector2(-f.Omega * r.y, f.Omega * r.x);
            if (surface.magnitude < 0.01f) return;
            var n = surface.normalized;
            float along = Vector2.Dot(ball.linearVelocity, n);
            if (along < surface.magnitude) ball.linearVelocity += n * (surface.magnitude - along);
        }

        void CheckAutoFlip()
        {
            Vector2 bp = ToPx(ball.position);
            Vector2 bv = VelToPx(ball.linearVelocity);
            foreach (var f in flippers)
            {
                if (f.State != St.Rest || f.Timer > 0) continue;
                Vector2 d = bp - f.PivotPx;
                if (d.magnitude > AUTO_FLIP_RADIUS) continue;
                if (d.x * -f.Side < -BALL_R) continue;   // behind the pivot
                if (d.y < -110f) continue;               // too far above
                if (bv.y < -150f) continue;              // already rising fast
                Flip(f);
            }
        }

        void Flip(Flipper f)
        {
            if (f.State == St.Rest || f.State == St.Down) f.State = St.Up;
        }

        void PowerFlip()
        {
            Vector2 bp = ToPx(ball.position);
            bool inReach = false;
            foreach (var f in flippers)
            {
                Flip(f);
                if (Vector2.Distance(bp, f.PivotPx) <= AUTO_FLIP_RADIUS) inReach = true;
            }
            if (!inReach) return;
            ball.linearVelocity = VelToWorld(new Vector2(Random.Range(-0.25f, 0.25f), -1f).normalized * POWER_SPEED);
            powerTimer = POWER_DURATION;
        }

        void CheckBallBounds()
        {
            Vector2 p = ToPx(ball.position);
            bool escaped = p.x < 0 || p.x > W || p.y < 0 || (p.y > 1030 && (p.x < 140 || p.x > 580));
            if (escaped)
            {
                tunnels++;
                Debug.LogWarning($"TUNNEL at {p} speed {VelToPx(ball.linearVelocity).magnitude:0}");
                RespawnBall();
            }
            else if (p.y > 1150)
            {
                drains++; combo = 0;
                RespawnBall();
            }
        }

        void RespawnBall()
        {
            ball.position = ToWorld(new Vector2(360, 200));
            ball.transform.position = ball.position;
            ball.linearVelocity = VelToWorld(new Vector2(Random.Range(-300f, 300f), 0));
            ball.angularVelocity = 0;
        }

        public void OnBallHit(Collider2D other)
        {
            if (!enemyByCol.TryGetValue(other, out var e) || e.Hp <= 0) return;
            hits++; combo++; bestCombo = Mathf.Max(bestCombo, combo);
            float mult = powerTimer > 0 ? POWER_MULT : 1f;
            Damage(e, Mathf.RoundToInt(BASE_DAMAGE * mult * (1f + combo / 50f)));
            foreach (var m in party) m.Gauge = Mathf.Min(m.Gauge + 1f, m.Need);
            Vector2 away = (ball.position - (Vector2)e.Go.transform.position).normalized;
            ball.AddForce(away * BUMPER_KICK * PX * ball.mass, ForceMode2D.Impulse);
        }

        void Damage(Enemy e, int amount)
        {
            if (e.Hp <= 0) return;
            e.Hp -= amount;
            e.Flash = 0.15f;
            if (e.Hp <= 0)
            {
                kills++;
                e.Respawn = RESPAWN_DELAY;
                e.Go.SetActive(false);
            }
        }

        void FireSkill(Member m)
        {
            if (m.Gauge < m.Need) return;
            m.Gauge = 0;
            foreach (var e in enemies) Damage(e, m.Dmg);
            if (m.Name == "Ranger") powerTimer = 3f;
        }

        // ---- input, camera & HUD ------------------------------------------------

        float GuiScale => Screen.width / W;
        float GuiHeight => Screen.height / GuiScale;

        void Update()
        {
            // Keep the full 720 px width visible on tall phones.
            var cam = Camera.main;
            if (cam != null) cam.orthographicSize = Mathf.Max(H * PX / 2f, W * PX / 2f / cam.aspect);

            // Legacy input; touches also arrive as mouse events (Input.simulateMouseWithTouches).
            float guiY = (Screen.height - Input.mousePosition.y) / GuiScale;
            bool overHud = guiY > GuiHeight - 170f || (guiY < 160f && Input.mousePosition.x / GuiScale > 520f);
            if (Input.GetMouseButtonDown(0) && !overHud) { charging = true; charge = 0; }
            if (Input.GetMouseButtonUp(0) && charging)
            {
                charging = false;
                if (charge >= 1f) PowerFlip();
                charge = 0;
            }
            if (charging) charge = Mathf.Min(1f, charge + Time.deltaTime / POWER_CHARGE_TIME);

            foreach (var e in enemies)
            {
                if (e.Hp <= 0)
                {
                    e.Respawn -= Time.deltaTime;
                    if (e.Respawn <= 0) { e.Hp = ENEMY_HP; e.Go.SetActive(true); }
                }
                e.Flash = Mathf.Max(0, e.Flash - Time.deltaTime);
                e.Sr.color = e.Flash > 0 ? Color.white : EnemyColor;
            }

            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.1f);
            maxSpeed = Mathf.Max(maxSpeed, VelToPx(ball.linearVelocity).magnitude);

            logTimer -= Time.deltaTime;
            if (logTimer <= 0)
            {
                logTimer = 10f;
                Debug.Log($"[proto] fps={fps:0} hits={hits} best_combo={bestCombo} drains={drains} tunnels={tunnels} max_speed={maxSpeed:0}");
            }
        }

        void OnGUI()
        {
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * GuiScale);
            float gh = GuiHeight;

            var small = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            var smallBtn = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            var big = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            var center = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };

            float speed = VelToPx(ball.linearVelocity).magnitude;
            GUI.Label(new Rect(40, 36, 460, 160),
                $"FPS {fps:0}   (physics ms: use Profiler)\nspeed {speed:0} (max {maxSpeed:0})\n" +
                $"hits {hits}  combo {combo} (best {bestCombo})\nkills {kills}  drains {drains}\n" +
                $"TUNNELS {tunnels}{(powerTimer > 0 ? "   POWER" : "")}", small);

            if (GUI.Button(new Rect(540, 36, 150, 50), $"Stress: {(stress ? "ON" : "off")}", smallBtn))
            { stress = !stress; stressTimer = 0; }
            if (GUI.Button(new Rect(540, 96, 150, 50), $"Assist: {(assist ? "ON" : "off")}", smallBtn))
                assist = !assist;

            // Enemy HP labels
            var cam = Camera.main;
            foreach (var e in enemies)
            {
                if (e.Hp <= 0 || cam == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(ToWorld(e.PosPx));
                var gp = new Vector2(sp.x / GuiScale, (Screen.height - sp.y) / GuiScale);
                GUI.Label(new Rect(gp.x - 48, gp.y - 15, 96, 30), e.Hp.ToString(), center);
            }

            // Charge bar
            var prevColor = GUI.color;
            GUI.color = charge >= 1f ? new Color(1, 0.4f, 0.2f) : new Color(1f, 0.85f, 0.35f);
            GUI.DrawTexture(new Rect(30, gh - 186, 660 * charge, 10), whiteTex);

            // Skill buttons
            for (int i = 0; i < party.Count; i++)
            {
                var m = party[i];
                int pct = Mathf.FloorToInt(100f * m.Gauge / m.Need);
                GUI.color = m.Color;
                GUI.enabled = pct >= 100;
                if (GUI.Button(new Rect(30 + i * 230, gh - 160, 200, 130), $"{m.Name}\n{(pct >= 100 ? "READY" : pct + "%")}", big))
                    FireSkill(m);
            }
            GUI.enabled = true;
            GUI.color = prevColor;
        }
    }

    static class PrototypeBootstrap
    {
        /// Spawns the prototype into whatever scene is open, so no scene file is needed.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (Object.FindAnyObjectByType<PinballPrototype>() != null) return;
            new GameObject("PinballPrototype").AddComponent<PinballPrototype>();
        }
    }
}
