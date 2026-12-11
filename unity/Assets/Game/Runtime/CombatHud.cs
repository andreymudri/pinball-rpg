using PinballRpg.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinballRpg.Runtime
{
    /// Placeholder IMGUI HUD, laid out on a 720-wide virtual canvas.
    /// It will be replaced by real UI in step 2c; keep game logic out of it.
    public class CombatHud : MonoBehaviour
    {
        public CombatDirector Director;
        public bool ShowDevStats = true;

        float fps = 60f;

        float GuiScale => Screen.width / PxSpace.FieldWidth;
        float GuiHeight => Screen.height / GuiScale;

        /// Screen position (pixels, y up) -> over a HUD control?
        public bool IsOverHud(Vector2 screenPos)
        {
            float x = screenPos.x / GuiScale;
            float y = (Screen.height - screenPos.y) / GuiScale;
            bool bottomBar = y > GuiHeight - 170f;
            bool devToggles = ShowDevStats && y < 220f && x > 520f;
            return bottomBar || devToggles || Director.Outcome != CombatOutcome.Ongoing;
        }

        void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.1f);
        }

        void OnGUI()
        {
            var d = Director;
            if (d == null || d.Setup == null) return;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * GuiScale);
            float gh = GuiHeight;

            var label = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            var smallBtn = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            var bigBtn = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            var center = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            var title = new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            var prevColor = GUI.color;

            // Top bar: stage, wave, timer, party HP
            float remaining = d.Clock.Remaining;
            GUI.Label(new Rect(40, 30, 480, 30),
                $"{d.Setup.stage.displayName}   Wave {Mathf.Min(d.WaveIndex + 1, d.WaveCount)}/{d.WaveCount}   " +
                $"{(int)remaining / 60}:{(int)remaining % 60:00}", label);
            float hpFrac = (float)d.Health.Current / d.Health.Max;
            GUI.color = new Color(0.2f, 0.2f, 0.25f);
            GUI.DrawTexture(new Rect(40, 62, 440, 14), SpriteFactory.White);
            GUI.color = hpFrac > 0.3f ? new Color(0.35f, 0.85f, 0.45f) : new Color(0.95f, 0.3f, 0.25f);
            GUI.DrawTexture(new Rect(40, 62, 440 * hpFrac, 14), SpriteFactory.White);
            GUI.color = prevColor;
            GUI.Label(new Rect(40, 78, 440, 24), $"HP {d.Health.Current}/{d.Health.Max}   combo {d.Combo.Count}" +
                (d.PowerTimer > 0f ? "   POWER" : ""), small);

            // Dev stats and toggles
            if (ShowDevStats)
            {
                GUI.Label(new Rect(40, 104, 470, 60),
                    $"FPS {fps:0}  speed {d.Ball.VelocityPx.magnitude:0} (max {d.MaxSpeedPx:0})\n" +
                    $"hits {d.Hits}  best {d.Combo.Best}  drains {d.Drains}  TUNNELS {d.Tunnels}", small);
                if (GUI.Button(new Rect(540, 30, 150, 50), $"Stress: {(d.StressMode ? "ON" : "off")}", smallBtn))
                    d.StressMode = !d.StressMode;
                if (GUI.Button(new Rect(540, 90, 150, 50), $"Assist: {(d.AssistOn ? "ON" : "off")}", smallBtn))
                    d.SetAssist(!d.AssistOn);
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
                }
            }

            // Power charge bar
            float charge = d.PowerInput.Charge;
            GUI.color = charge >= 1f ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.85f, 0.35f);
            GUI.DrawTexture(new Rect(30, gh - 186, 660 * charge, 10), SpriteFactory.White);

            // Skill buttons
            for (int i = 0; i < d.Party.Count; i++)
            {
                var m = d.Party[i];
                int pct = Mathf.FloorToInt(100f * m.Gauge.Fraction);
                GUI.color = m.Def.color;
                GUI.enabled = m.Gauge.IsReady && d.Outcome == CombatOutcome.Ongoing;
                if (GUI.Button(new Rect(30 + i * 230, gh - 160, 200, 130),
                        $"{m.Def.displayName}\n{m.Def.skill.displayName}\n{(m.Gauge.IsReady ? "READY" : pct + "%")}", bigBtn))
                    d.TryUseSkill(i);
            }
            GUI.enabled = true;
            GUI.color = prevColor;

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
                if (GUI.Button(new Rect(PxSpace.FieldWidth / 2 - 120, gh / 2 + 10, 240, 80), "Retry", bigBtn))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }
}
