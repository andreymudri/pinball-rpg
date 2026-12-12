using PinballRpg.Core;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Placeholder IMGUI HUD, laid out on a 720-wide virtual canvas.
    /// It will be replaced by real UI in step 2c; keep game logic out of it.
    public class CombatHud : MonoBehaviour
    {
        public CombatDirector Director;
        public FxSystem Fx;
        public PerfMonitor Perf;
        public bool ShowDevStats = true;
        /// Extra line on the result screen (rewards).
        public string ResultExtra;
        public System.Action OnRetry;
        public System.Action OnHome;

        float GuiScale => Screen.width / PxSpace.FieldWidth;
        float GuiHeight => Screen.height / GuiScale;

        /// Screen position (pixels, y up) -> over a HUD control?
        public bool IsOverHud(Vector2 screenPos)
        {
            float x = screenPos.x / GuiScale;
            float y = (Screen.height - screenPos.y) / GuiScale;
            bool bottomBar = y > GuiHeight - 170f;
            bool devToggles = ShowDevStats && y < 280f && x > 520f;
            bool pauseButton = y < 100f && x > 450f && x < 540f;
            return bottomBar || devToggles || pauseButton || Director.Paused || Director.Outcome != CombatOutcome.Ongoing;
        }

        string SessionMinText() => Perf.SessionMinFps < 10000f ? Perf.SessionMinFps.ToString("0") : "-";

        // Styles are built once. Every distinct font size makes Unity rasterize the font again into
        // its dynamic atlas, so damage numbers use a few fixed sizes and get their pop from a
        // matrix scale instead of a new font size every frame.
        static readonly int[] NumberSizes = { 24, 30, 38, 44 };
        GUIStyle label, small, smallBtn, bigBtn, center, title, cutTitle;
        GUIStyle[] numberStyles;

        void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            smallBtn = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            bigBtn = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            center = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            title = new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            cutTitle = new GUIStyle(title) { fontSize = 44 };
            numberStyles = new GUIStyle[NumberSizes.Length];
            for (int i = 0; i < NumberSizes.Length; i++)
                numberStyles[i] = new GUIStyle(center) { fontSize = NumberSizes[i] };
        }

        GUIStyle NumberStyle(float scale)
        {
            int want = Mathf.RoundToInt(26 * scale);
            for (int i = 0; i < NumberSizes.Length; i++)
                if (want <= NumberSizes[i]) return numberStyles[i];
            return numberStyles[NumberSizes.Length - 1];
        }

        void OnGUI()
        {
            var d = Director;
            if (d == null || d.Setup == null || Fx == null || Perf == null) return;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * GuiScale);
            float gh = GuiHeight;

            EnsureStyles();
            var prevColor = GUI.color;

            // Top bar: stage, wave, timer, party HP
            float remaining = d.Clock.Remaining;
            GUI.Label(new Rect(40, 30, 420, 30),
                $"{d.Setup.stage.displayName}   Wave {Mathf.Min(d.WaveIndex + 1, d.WaveCount)}/{d.WaveCount}   " +
                $"{(int)remaining / 60}:{(int)remaining % 60:00}", label);
            float hpFrac = (float)d.Health.Current / d.Health.Max;
            GUI.color = new Color(0.2f, 0.2f, 0.25f);
            GUI.DrawTexture(new Rect(40, 62, 440, 14), SpriteFactory.White);
            GUI.color = hpFrac > 0.3f ? new Color(0.35f, 0.85f, 0.45f) : new Color(0.95f, 0.3f, 0.25f);
            GUI.DrawTexture(new Rect(40, 62, 440 * hpFrac, 14), SpriteFactory.White);
            GUI.color = prevColor;
            GUI.Label(new Rect(40, 78, 440, 24), $"HP {d.Health.Current}/{d.Health.Max}   combo {d.Combo.Count}" +
                (d.PowerTimer > 0f ? $"   POWER x{d.PowerMultiplier:0}" : ""), small);

            // Pause button
            GUI.enabled = d.Outcome == CombatOutcome.Ongoing && !d.Paused;
            if (GUI.Button(new Rect(460, 24, 70, 60), "II", bigBtn))
                d.SetPaused(true);
            GUI.enabled = true;

            // Dev stats and toggles
            if (ShowDevStats)
            {
                GUI.Label(new Rect(40, 104, 480, 100),
                    $"FPS {Perf.SmoothedFps:0} (min5s {Perf.WindowMinFps:0}, min {SessionMinText()})  parts {Fx.ParticleCount}\n" +
                    $"slow {Perf.SlowFrames}  hitch {Perf.HitchFrames} / {Perf.FramesCounted}  worst {Perf.WorstFrameMs:0}ms\n" +
                    $"speed {d.Ball.VelocityPx.magnitude:0} (max {d.MaxSpeedPx:0})\n" +
                    $"hits {d.Hits}  best {d.Combo.Best}  interrupts {d.Interrupts}  drains {d.Drains}  TUNNELS {d.Tunnels}", small);
                if (GUI.Button(new Rect(540, 30, 150, 50), $"Stress: {(d.StressMode ? "ON" : "off")}", smallBtn))
                    d.StressMode = !d.StressMode;
                if (GUI.Button(new Rect(540, 90, 150, 50), $"Assist: {(d.AssistOn ? "ON" : "off")}", smallBtn))
                    d.SetAssist(!d.AssistOn);
                if (GUI.Button(new Rect(540, 150, 150, 50), $"FX stress: {(Fx.StressMode ? "ON" : "off")}", smallBtn))
                {
                    Fx.StressMode = !Fx.StressMode;
                    Perf.ResetStats();
                }
                if (GUI.Button(new Rect(540, 210, 150, 50), "Reset min", smallBtn))
                    Perf.ResetStats();
            }

            // Enemy HP labels
            var cam = Camera.main;
            if (cam != null)
            {
                foreach (var e in d.Enemies)
                {
                    if (!e.Alive) continue;
                    Vector3 sp = cam.WorldToScreenPoint(PxSpace.ToWorld(e.PositionPx));
                    var gp = new Vector2(sp.x / GuiScale, (Screen.height - sp.y) / GuiScale);
                    GUI.Label(new Rect(gp.x - 60, gp.y - 15, 120, 30), e.Hp.ToString(), center);
                    string status = (e.Runner.IsWindingUp ? $"! {e.Runner.Timer:0.0}" : "")
                                    + (e.BarrierUp ? " SHIELD" : "") + (e.Enraged ? " RAGE" : "");
                    if (status.Length > 0)
                    {
                        GUI.color = e.Runner.IsWindingUp ? new Color(1f, 0.9f, 0.4f) : new Color(0.6f, 0.9f, 1f);
                        GUI.Label(new Rect(gp.x - 90, gp.y + 12, 180, 28), status.Trim(), center);
                        GUI.color = prevColor;
                    }
                }
            }

            // Power charge bar: fill plus a tick per level threshold
            var input = d.PowerInput;
            Color[] levelColors = { new Color(1f, 0.85f, 0.35f), new Color(1f, 0.6f, 0.25f), new Color(1f, 0.35f, 0.2f), new Color(1f, 0.2f, 0.6f) };
            GUI.color = levelColors[Mathf.Clamp(input.Level, 0, levelColors.Length - 1)];
            GUI.DrawTexture(new Rect(30, gh - 186, 660 * input.Fill, 10), SpriteFactory.White);
            GUI.color = new Color(1, 1, 1, 0.6f);
            var thresholds = input.Thresholds;
            float full = thresholds.Length > 0 ? thresholds[thresholds.Length - 1] : 1f;
            foreach (float th in thresholds)
                GUI.DrawTexture(new Rect(30 + 660 * (th / full) - 1, gh - 190, 2, 18), SpriteFactory.White);
            GUI.color = prevColor;
            if (input.Level > 0)
                GUI.Label(new Rect(30, gh - 214, 300, 26), $"POWER LV {input.Level}", label);

            // Skill buttons
            for (int i = 0; i < d.Party.Count; i++)
            {
                var m = d.Party[i];
                int pct = Mathf.FloorToInt(100f * m.Gauge.Fraction);
                GUI.color = m.Def.color;
                GUI.enabled = m.Gauge.IsReady && d.Outcome == CombatOutcome.Ongoing && !d.Paused;
                if (GUI.Button(new Rect(30 + i * 230, gh - 160, 200, 130),
                        $"{m.Def.displayName}\n{m.Def.skill.displayName}\n{(m.Gauge.IsReady ? "READY" : pct + "%")}", bigBtn))
                    d.TryUseSkill(i);
            }
            GUI.enabled = true;
            GUI.color = prevColor;

            // Floating damage numbers
            if (cam != null)
            {
                foreach (var n in Fx.Numbers)
                {
                    float k = n.Age / FxSystem.NumberLifetime;
                    Vector3 sp = cam.WorldToScreenPoint(PxSpace.ToWorld(n.PositionPx));
                    var gp = new Vector2(sp.x / GuiScale, (Screen.height - sp.y) / GuiScale - 60f * k);
                    var style = NumberStyle(n.Scale);
                    float pop = k < 0.15f ? 1f + (0.15f - k) * 3f : 1f;
                    var saved = GUI.matrix;
                    if (pop > 1f) GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), gp * GuiScale);
                    GUI.color = new Color(0, 0, 0, 0.6f * (1f - k));
                    GUI.Label(new Rect(gp.x - 98, gp.y - 18, 200, 40), n.Text, style);
                    GUI.color = new Color(n.Color.r, n.Color.g, n.Color.b, 1f - k * k);
                    GUI.Label(new Rect(gp.x - 100, gp.y - 20, 200, 40), n.Text, style);
                    GUI.matrix = saved;
                }
                GUI.color = prevColor;
            }

            // Skill cut-in: a colored band that slides in, holds, and slides out
            var cut = Fx.ActiveCutIn;
            if (cut != null)
            {
                float k = cut.Age / FxSystem.CutInLifetime;
                float slide = k < 0.2f ? 1f - k / 0.2f : k > 0.8f ? -(k - 0.8f) / 0.2f : 0f;
                float x = slide * PxSpace.FieldWidth;
                float y = gh * 0.42f;
                GUI.color = new Color(cut.Color.r, cut.Color.g, cut.Color.b, 0.85f);
                GUI.DrawTexture(new Rect(x, y, PxSpace.FieldWidth, 120), SpriteFactory.White);
                GUI.color = prevColor;
                GUI.Label(new Rect(x, y + 8, PxSpace.FieldWidth, 60), cut.Title, cutTitle);
                GUI.Label(new Rect(x, y + 70, PxSpace.FieldWidth, 36), cut.Subtitle, center);
            }

            // Party hit flash
            if (d.DamageFlash > 0f)
            {
                GUI.color = new Color(1f, 0.1f, 0.1f, 0.35f * d.DamageFlash);
                GUI.DrawTexture(new Rect(0, 0, PxSpace.FieldWidth, gh), SpriteFactory.White);
                GUI.color = prevColor;
            }

            // Pause overlay
            if (d.Paused)
            {
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(new Rect(0, 0, PxSpace.FieldWidth, gh), SpriteFactory.White);
                GUI.color = prevColor;
                GUI.Label(new Rect(0, gh / 2 - 120, PxSpace.FieldWidth, 80), "PAUSED", title);
                if (GUI.Button(new Rect(PxSpace.FieldWidth / 2 - 250, gh / 2 + 30, 240, 80), "Resume", bigBtn))
                    d.SetPaused(false);
                if (GUI.Button(new Rect(PxSpace.FieldWidth / 2 + 10, gh / 2 + 30, 240, 80), "Give up", bigBtn))
                    OnHome?.Invoke();
            }

            // Result overlay
            if (d.Outcome != CombatOutcome.Ongoing)
            {
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(new Rect(0, 0, PxSpace.FieldWidth, gh), SpriteFactory.White);
                GUI.color = prevColor;
                string text = d.Outcome switch
                {
                    CombatOutcome.Victory => "VICTORY",
                    CombatOutcome.DefeatHp => "DEFEATED",
                    _ => "TIME UP",
                };
                GUI.Label(new Rect(0, gh / 2 - 120, PxSpace.FieldWidth, 80), text, title);
                GUI.Label(new Rect(0, gh / 2 - 40, PxSpace.FieldWidth, 30),
                    $"time {d.Clock.Elapsed:0.0}s   best combo {d.Combo.Best}", center);
                if (!string.IsNullOrEmpty(ResultExtra))
                    GUI.Label(new Rect(0, gh / 2 - 8, PxSpace.FieldWidth, 30), ResultExtra, center);
                if (GUI.Button(new Rect(PxSpace.FieldWidth / 2 - 250, gh / 2 + 30, 240, 80), "Retry", bigBtn))
                    OnRetry?.Invoke();
                if (GUI.Button(new Rect(PxSpace.FieldWidth / 2 + 10, gh / 2 + 30, 240, 80), "Home", bigBtn))
                    OnHome?.Invoke();
            }
        }
    }
}
