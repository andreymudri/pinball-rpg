using System.Collections.Generic;
using PinballRpg.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PinballRpg.Runtime
{
    /// Combat HUD built with uGUI at runtime, laid out on a 720-wide virtual canvas
    /// (the same coordinates the old IMGUI HUD used). Text is only rewritten when the value
    /// behind it changes, so the canvas rebuilds rarely. Keep game logic out of it.
    public class CombatHud : MonoBehaviour
    {
        public CombatDirector Director;
        public FxSystem Fx;
        public PerfMonitor Perf;
        public bool ShowDevStats = true;
        /// How to play, over the field at the start of the fight (first fights only).
        public bool ShowControlsHint;
        /// Extra line on the result screen (rewards).
        public string ResultExtra;
        public System.Action OnRetry;
        public System.Action OnHome;
        /// Set after a win when the next stage is open: the result screen offers it directly.
        public System.Action OnNext;

        const float W = PxSpace.FieldWidth;
        /// Pause sits in the top-right corner; with dev stats on, their toggles take that corner.
        float PauseX => ShowDevStats ? 460f : W - 90f;
        float GuiScale => Screen.width / W;
        float GuiHeight => Screen.height / GuiScale;

        /// Android back button: pause or resume the fight; on the result screen, go Home.
        public void Back()
        {
            if (Director == null) return;
            if (Director.Outcome != CombatOutcome.Ongoing) { OnHome?.Invoke(); return; }
            Director.SetPaused(!Director.Paused);
        }

        /// Screen position (pixels, y up) -> over a HUD control?
        public bool IsOverHud(Vector2 screenPos)
        {
            float x = screenPos.x / GuiScale;
            float y = (Screen.height - screenPos.y) / GuiScale;
            bool bottomBar = y > GuiHeight - 170f;
            bool devToggles = ShowDevStats && y < 280f && x > 520f;
            bool pauseButton = y < 100f && x > PauseX - 10f && x < PauseX + 80f;
            return bottomBar || devToggles || pauseButton || Director.Paused || Director.Outcome != CombatOutcome.Ongoing;
        }

        // ---- widgets ------------------------------------------------------------

        static readonly Color[] LevelColors =
        {
            new Color(1f, 0.85f, 0.35f), new Color(1f, 0.6f, 0.25f), new Color(1f, 0.35f, 0.2f), new Color(1f, 0.2f, 0.6f),
        };

        class EnemyLabel
        {
            public Text Hp, Status;
            public int LastHp = int.MinValue;
            public int LastStatusKey = -1;
        }

        class SkillButton
        {
            public Button Button;
            public Text Label;
            /// Gauge fill, rising from the bottom of the button.
            public Image Fill;
            public int LastPct = -1;
            public bool LastReady;
        }

        Font font;
        RectTransform root;
        Text topText, hpText, devText, powerLevelText, effectsText;
        long lastEffectsKey = -1;
        Image hpFill, powerFill, flash;
        Text stressLabel, assistLabel, fxStressLabel;
        Button pauseButton;
        readonly List<EnemyLabel> enemyLabels = new List<EnemyLabel>();
        readonly List<SkillButton> skillButtons = new List<SkillButton>();
        RectTransform cutInBand;
        Image cutInImage;
        Text cutInTitle, cutInSubtitle;
        GameObject pausePanel, resultPanel, nextButton;
        Text waveBanner, controlsHint;
        float controlsHintTimer;
        const float ControlsHintTime = 6f;
        float waveBannerTimer;
        int bannerWave;
        const float WaveBannerTime = 1.4f;
        Text resultTitle, resultStats, resultExtra;
        RectTransform powerBar;
        readonly List<RectTransform> powerTicks = new List<RectTransform>();

        // last shown values, so text is only rebuilt on change
        int lastSecond = -1, lastWave = -1, lastHp = -1, lastCombo = -1, lastPowerX = -1, lastLevel = -1;
        bool lastStress, lastAssist, lastFxStress, built;
        float devTimer;
        CombatOutcome lastOutcome = CombatOutcome.Ongoing;
        string lastResultExtra;

        void Start() => Build();

        void LateUpdate()
        {
            if (!built) return;
            var sw = PerfMonitor.Begin();
            try { Refresh(); }
            finally { PerfMonitor.End(sw, ref PerfMonitor.GuiTicks); }
        }

        // ---- building -------------------------------------------------------------

        void Build()
        {
            if (Director == null || Director.Setup == null || Fx == null || Perf == null) return;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (System.ArgumentException) { font = null; }

            EnsureEventSystem();

            var canvasGo = new GameObject("CombatHudCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, PxSpace.FieldHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;   // 720 canvas units across, like the field
            canvasGo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;

            var d = Director;

            // Damage flash sits under everything else.
            flash = MakeImage(root, "Flash", new Color(1f, 0.1f, 0.1f, 0f));
            Stretch(flash.rectTransform);
            flash.enabled = false;

            // Top bar
            topText = MakeText(root, "Top", 20, TextAnchor.UpperLeft);
            PlaceTop(topText.rectTransform, 40, 30, 420, 30);
            var hpBack = MakeImage(root, "HpBack", new Color(0.2f, 0.2f, 0.25f));
            PlaceTop(hpBack.rectTransform, 40, 62, 440, 14);
            hpFill = MakeImage(hpBack.rectTransform, "HpFill", new Color(0.35f, 0.85f, 0.45f));
            var hpRt = hpFill.rectTransform;
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.one;
            hpRt.pivot = new Vector2(0f, 0.5f);
            hpRt.offsetMin = hpRt.offsetMax = Vector2.zero;
            hpText = MakeText(root, "Hp", 16, TextAnchor.UpperLeft);
            PlaceTop(hpText.rectTransform, 40, 78, 440, 24);
            // Active timed effects: power flip, Guard and Echo skills.
            effectsText = MakeText(root, "Effects", 18, TextAnchor.UpperLeft);
            effectsText.color = new Color(1f, 0.85f, 0.35f);
            PlaceTop(effectsText.rectTransform, 40, 102, 480, 26);

            pauseButton = MakeButton(root, "Pause", "II", 22, Color.white, () => Director.SetPaused(true)).button;
            PlaceTop((RectTransform)pauseButton.transform, PauseX, 24, 70, 60);

            // Dev stats and toggles
            if (ShowDevStats)
            {
                devText = MakeText(root, "Dev", 16, TextAnchor.UpperLeft);
                PlaceTop(devText.rectTransform, 40, 130, 480, 100);
                var b1 = MakeButton(root, "Stress", "", 18, Color.white, () => Director.StressMode = !Director.StressMode);
                PlaceTop((RectTransform)b1.button.transform, 540, 30, 150, 50);
                stressLabel = b1.label;
                var b2 = MakeButton(root, "Assist", "", 18, Color.white, () => Director.SetAssist(!Director.AssistOn));
                PlaceTop((RectTransform)b2.button.transform, 540, 90, 150, 50);
                assistLabel = b2.label;
                var b3 = MakeButton(root, "FxStress", "", 18, Color.white, () =>
                {
                    Fx.StressMode = !Fx.StressMode;
                    Perf.ResetStats();
                });
                PlaceTop((RectTransform)b3.button.transform, 540, 150, 150, 50);
                fxStressLabel = b3.label;
                var b4 = MakeButton(root, "ResetMin", "Reset min", 18, Color.white, () => Perf.ResetStats());
                PlaceTop((RectTransform)b4.button.transform, 540, 210, 150, 50);
            }

            // Power charge bar: fill plus a tick per level threshold (bottom-anchored)
            var powerGo = new GameObject("PowerBar", typeof(RectTransform));
            powerBar = (RectTransform)powerGo.transform;
            powerBar.SetParent(root, false);
            PlaceBottom(powerBar, 30, 176, 660, 10);
            Stretch(MakeImage(powerBar, "Track", new Color(1f, 1f, 1f, 0.1f)).rectTransform);
            powerFill = MakeImage(powerBar, "Fill", LevelColors[0]);
            var pf = powerFill.rectTransform;
            pf.anchorMin = new Vector2(0f, 0f);
            pf.anchorMax = new Vector2(0f, 1f);
            pf.pivot = new Vector2(0f, 0.5f);
            pf.offsetMin = pf.offsetMax = Vector2.zero;
            var thresholds = d.PowerInput.Thresholds;
            float full = thresholds.Length > 0 ? thresholds[thresholds.Length - 1] : 1f;
            foreach (float th in thresholds)
            {
                var tick = MakeImage(powerBar, "Tick", new Color(1f, 1f, 1f, 0.6f)).rectTransform;
                tick.anchorMin = tick.anchorMax = new Vector2(0f, 0.5f);
                tick.pivot = new Vector2(0.5f, 0.5f);
                tick.sizeDelta = new Vector2(2f, 18f);
                tick.anchoredPosition = new Vector2(660f * (th / full), 0f);
                powerTicks.Add(tick);
            }
            powerLevelText = MakeText(root, "PowerLevel", 20, TextAnchor.LowerLeft);
            PlaceBottom(powerLevelText.rectTransform, 30, 188, 300, 26);

            // Skill buttons
            for (int i = 0; i < d.Party.Count; i++)
            {
                int index = i;
                var m = d.Party[i];
                var b = MakeButton(root, "Skill" + i, "", 22, m.Def.color, () => Director.TryUseSkill(index));
                PlaceBottom((RectTransform)b.button.transform, 30 + i * 230, 30, 200, 130);
                // Charging: a dark button with the gauge rising in the hero's color and white text.
                // Ready: the full color button with dark text, so it reads as tappable at a glance.
                var colors = b.button.colors;
                colors.disabledColor = new Color(m.Def.color.r * 0.22f, m.Def.color.g * 0.22f, m.Def.color.b * 0.22f, 1f);
                b.button.colors = colors;
                var fill = MakeImage((RectTransform)b.button.transform, "Fill",
                    new Color(m.Def.color.r * 0.6f, m.Def.color.g * 0.6f, m.Def.color.b * 0.6f, 1f));
                var fr = fill.rectTransform;
                fr.anchorMin = Vector2.zero;
                fr.anchorMax = new Vector2(1f, 0f);
                fr.offsetMin = fr.offsetMax = Vector2.zero;
                fill.transform.SetAsFirstSibling();   // under the label
                skillButtons.Add(new SkillButton { Button = b.button, Label = b.label, Fill = fill });
            }

            // Skill cut-in band
            var cutGo = new GameObject("CutIn", typeof(RectTransform));
            cutInBand = (RectTransform)cutGo.transform;
            cutInBand.SetParent(root, false);
            cutInBand.anchorMin = cutInBand.anchorMax = new Vector2(0f, 0.58f);
            cutInBand.pivot = new Vector2(0f, 1f);
            cutInBand.sizeDelta = new Vector2(W, 120f);
            cutInImage = MakeImage(cutInBand, "Band", Color.white);
            Stretch(cutInImage.rectTransform);
            cutInTitle = MakeText(cutInBand, "Title", 44, TextAnchor.MiddleCenter);
            PlaceTop(cutInTitle.rectTransform, 0, 8, W, 60);
            cutInSubtitle = MakeText(cutInBand, "Subtitle", 22, TextAnchor.MiddleCenter);
            PlaceTop(cutInSubtitle.rectTransform, 0, 70, W, 36);
            cutGo.SetActive(false);

            // Pause overlay
            pausePanel = MakeOverlay("Pause", out var pauseTitle, out _, out _);
            pauseTitle.text = "PAUSED";
            AddOverlayButtons(pausePanel, "Resume", () => Director.SetPaused(false), "Give up", () => OnHome?.Invoke());
            pausePanel.SetActive(false);

            // Result overlay
            resultPanel = MakeOverlay("Result", out resultTitle, out resultStats, out resultExtra);
            AddOverlayButtons(resultPanel, "Retry", () => OnRetry?.Invoke(), "Home", () => OnHome?.Invoke());
            var next = MakeButton((RectTransform)resultPanel.transform, "Next", "Next stage  >", 26, new Color(1f, 0.85f, 0.4f),
                () => OnNext?.Invoke());
            next.label.fontStyle = FontStyle.Bold;
            PlaceCenter((RectTransform)next.button.transform, W / 2 - 250, 170, 500, 90);
            nextButton = next.button.gameObject;
            nextButton.SetActive(false);
            resultPanel.SetActive(false);

            // "WAVE 2/4" between waves, so a new wave never just appears.
            waveBanner = MakeText(root, "WaveBanner", 52, TextAnchor.MiddleCenter);
            waveBanner.fontStyle = FontStyle.Bold;
            AddOutline(waveBanner);
            PlaceCenter(waveBanner.rectTransform, 0, 20, W, 140);   // below the enemy rows
            waveBanner.gameObject.SetActive(false);
            bannerWave = d.WaveIndex;

            if (ShowControlsHint)
            {
                controlsHint = MakeText(root, "ControlsHint", 24, TextAnchor.MiddleCenter);
                controlsHint.text = "Tap left or right to flip\nHold, then release, to power flip\nTap a skill when it says READY";
                controlsHint.lineSpacing = 1.3f;
                AddOutline(controlsHint);
                PlaceCenter(controlsHint.rectTransform, 0, 60, W, 140);
                controlsHintTimer = ControlsHintTime;
            }
            // Banners sit under the pause and result overlays (created earlier, so move them below).
            waveBanner.transform.SetSiblingIndex(pausePanel.transform.GetSiblingIndex());
            if (controlsHint != null) controlsHint.transform.SetSiblingIndex(pausePanel.transform.GetSiblingIndex());

            built = true;
            Refresh();
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();   // legacy Input Manager, touch included
        }

        GameObject MakeOverlay(string name, out Text title, out Text stats, out Text extra)
        {
            var panel = MakeImage(root, name, new Color(0f, 0f, 0f, 0.75f));
            Stretch(panel.rectTransform);
            panel.raycastTarget = true;   // swallow taps behind the overlay
            title = MakeText(panel.rectTransform, "Title", 48, TextAnchor.MiddleCenter);
            PlaceCenter(title.rectTransform, 0, -120, W, 80);
            stats = MakeText(panel.rectTransform, "Stats", 22, TextAnchor.MiddleCenter);
            PlaceCenter(stats.rectTransform, 0, -40, W, 30);
            extra = MakeText(panel.rectTransform, "Extra", 22, TextAnchor.UpperCenter);
            PlaceCenter(extra.rectTransform, 0, -4, W, 60);   // room for a level-up line
            return panel.gameObject;
        }

        void AddOverlayButtons(GameObject panel, string left, UnityEngine.Events.UnityAction onLeft,
                               string right, UnityEngine.Events.UnityAction onRight)
        {
            var rt = (RectTransform)panel.transform;
            var a = MakeButton(rt, left, left, 22, Color.white, onLeft);
            PlaceCenter((RectTransform)a.button.transform, W / 2 - 250, 70, 240, 80);
            var b = MakeButton(rt, right, right, 22, Color.white, onRight);
            PlaceCenter((RectTransform)b.button.transform, W / 2 + 10, 70, 240, 80);
        }

        Text MakeText(RectTransform parent, string name, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static Image MakeImage(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        (Button button, Text label) MakeButton(RectTransform parent, string name, string text, int size, Color tint,
                                               UnityEngine.Events.UnityAction onClick)
        {
            var img = MakeImage(parent, name, Color.white);
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            // Selectable.Reset() only fills targetGraphic in the editor, so set it for player builds.
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = tint;
            colors.highlightedColor = tint;
            colors.selectedColor = tint;
            colors.pressedColor = tint * 0.75f;
            colors.disabledColor = new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f, 0.6f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            var label = MakeText(img.rectTransform, "Label", size, TextAnchor.MiddleCenter);
            label.color = new Color(0.08f, 0.08f, 0.12f);
            Stretch(label.rectTransform);
            label.text = text;
            return (button, label);
        }

        // Positions in canvas units, y measured down from the top edge.
        static void PlaceTop(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // y is the distance from the bottom edge to the element's bottom.
        static void PlaceBottom(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // x from the left edge, y down from the vertical center (the old IMGUI gh / 2 + y).
        static void PlaceCenter(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// "POWER x3 2.1s   GUARD 3.4s   ECHO 4.0s". Rebuilt only when a shown tenth changes, so no
        /// string is allocated on frames where nothing visible changed.
        void SetEffects(CombatDirector d, int powerX)
        {
            int p = powerX > 0 ? Mathf.CeilToInt(d.PowerTimer * 10f) : 0;
            int g = Mathf.CeilToInt(d.GuardTimer * 10f), e = Mathf.CeilToInt(d.EchoTimer * 10f);
            long key = ((long)powerX << 48) | ((long)p << 32) | ((long)g << 16) | (long)e;
            if (key == lastEffectsKey) return;
            lastEffectsKey = key;
            string s = "";
            if (p > 0) s += $"POWER x{powerX} {p / 10f:0.0}s   ";
            if (g > 0) s += $"GUARD {g / 10f:0.0}s   ";
            if (e > 0) s += $"ECHO {e / 10f:0.0}s";
            effectsText.text = s;
        }

        static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        static void SetText(Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        // ---- per frame ------------------------------------------------------------

        void Refresh()
        {
            var d = Director;
            if (d == null) return;
            bool ongoing = d.Outcome == CombatOutcome.Ongoing;

            // Top bar
            int second = Mathf.CeilToInt(d.Clock.Remaining);
            int wave = Mathf.Min(d.WaveIndex + 1, d.WaveCount);
            if (second != lastSecond || wave != lastWave)
            {
                lastSecond = second;
                lastWave = wave;
                int shown = Mathf.Max(0, (int)d.Clock.Remaining);
                topText.text = $"{d.Setup.stage.displayName}   Wave {wave}/{d.WaveCount}   {shown / 60}:{shown % 60:00}";
            }
            int powerX = d.PowerTimer > 0f ? Mathf.RoundToInt(d.PowerMultiplier) : 0;
            if (d.Health.Current != lastHp || d.Combo.Count != lastCombo || powerX != lastPowerX)
            {
                lastHp = d.Health.Current;
                lastCombo = d.Combo.Count;
                lastPowerX = powerX;
                hpText.text = $"HP {d.Health.Current}/{d.Health.Max}   combo {d.Combo.Count}";
                float hpFrac = d.Health.Max > 0 ? (float)d.Health.Current / d.Health.Max : 0f;
                hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hpFrac), 1f);
                hpFill.color = hpFrac > 0.3f ? new Color(0.35f, 0.85f, 0.45f) : new Color(0.95f, 0.3f, 0.25f);
            }
            pauseButton.interactable = ongoing && !d.Paused;
            SetEffects(d, powerX);

            // Dev stats: 4 updates a second is plenty
            if (devText != null)
            {
                devTimer -= Time.unscaledDeltaTime;
                if (devTimer <= 0f)
                {
                    devTimer = 0.25f;
                    string min = Perf.SessionMinFps < 10000f ? Perf.SessionMinFps.ToString("0") : "-";
                    devText.text =
                        $"FPS {Perf.SmoothedFps:0} (min5s {Perf.WindowMinFps:0}, min {min})  parts {Fx.ParticleCount}\n" +
                        $"slow {Perf.SlowFrames}  hitch {Perf.HitchFrames} / {Perf.FramesCounted}  worst {Perf.WorstFrameMs:0}ms\n" +
                        $"speed {d.Ball.VelocityPx.magnitude:0} (max {d.MaxSpeedPx:0})\n" +
                        $"hits {d.Hits}  best {d.Combo.Best}  interrupts {d.Interrupts}  drains {d.Drains}  TUNNELS {d.Tunnels}";
                }
                if (d.StressMode != lastStress || !builtToggles) { lastStress = d.StressMode; stressLabel.text = $"Stress: {(d.StressMode ? "ON" : "off")}"; }
                if (d.AssistOn != lastAssist || !builtToggles) { lastAssist = d.AssistOn; assistLabel.text = $"Assist: {(d.AssistOn ? "ON" : "off")}"; }
                if (Fx.StressMode != lastFxStress || !builtToggles) { lastFxStress = Fx.StressMode; fxStressLabel.text = $"FX stress: {(Fx.StressMode ? "ON" : "off")}"; }
                builtToggles = true;
            }

            RefreshEnemyLabels(d);

            // Power bar
            var input = d.PowerInput;
            powerFill.rectTransform.anchorMax = new Vector2(input.Fill, 1f);
            if (input.Level != lastLevel)
            {
                lastLevel = input.Level;
                powerFill.color = LevelColors[Mathf.Clamp(input.Level, 0, LevelColors.Length - 1)];
                SetText(powerLevelText, input.Level > 0 ? $"POWER LV {input.Level}" : "");
            }

            // Skill buttons
            for (int i = 0; i < skillButtons.Count && i < d.Party.Count; i++)
            {
                var m = d.Party[i];
                var sb = skillButtons[i];
                int pct = Mathf.FloorToInt(100f * m.Gauge.Fraction);
                bool ready = m.Gauge.IsReady;
                if (pct != sb.LastPct || ready != sb.LastReady)
                {
                    sb.LastPct = pct;
                    sb.LastReady = ready;
                    sb.Label.text = $"{m.Def.displayName}\n{m.Def.skill.displayName}\n{(ready ? "READY" : pct + "%")}";
                    sb.Label.color = ready ? new Color(0.08f, 0.08f, 0.12f) : Color.white;
                    sb.Label.fontStyle = ready ? FontStyle.Bold : FontStyle.Normal;
                    sb.Fill.enabled = !ready;
                    sb.Fill.rectTransform.anchorMax = new Vector2(1f, m.Gauge.Fraction);
                }
                sb.Button.interactable = ready && ongoing && !d.Paused;
                // A ready skill breathes, so it catches the eye during play.
                float pulse = ready && ongoing ? 1f + 0.04f * Mathf.Sin(Time.time * 8f) : 1f;
                sb.Button.transform.localScale = new Vector3(pulse, pulse, 1f);
            }

            // Cut-in
            var cut = Fx.ActiveCutIn;
            if (cut != null)
            {
                if (!cutInBand.gameObject.activeSelf)
                {
                    cutInBand.gameObject.SetActive(true);
                    cutInTitle.text = cut.Title;
                    cutInSubtitle.text = cut.Subtitle;
                }
                else if (cutInTitle.text != cut.Title)
                {
                    cutInTitle.text = cut.Title;
                    cutInSubtitle.text = cut.Subtitle;
                }
                cutInImage.color = new Color(cut.Color.r, cut.Color.g, cut.Color.b, 0.85f);
                float k = cut.Age / FxSystem.CutInLifetime;
                float slide = k < 0.2f ? 1f - k / 0.2f : k > 0.8f ? -(k - 0.8f) / 0.2f : 0f;
                cutInBand.anchoredPosition = new Vector2(slide * W, 0f);
            }
            else if (cutInBand.gameObject.activeSelf) cutInBand.gameObject.SetActive(false);

            // Wave banner: fades in fast, holds, fades out.
            if (d.WaveIndex != bannerWave && d.WaveIndex < d.WaveCount && ongoing)
            {
                bannerWave = d.WaveIndex;
                bool boss = d.Enemies.Exists(e => e.Def.isBoss);
                waveBanner.text = $"WAVE {d.WaveIndex + 1}/{d.WaveCount}" + (boss ? "\n<size=30>BOSS</size>" : "");
                waveBanner.color = boss ? new Color(1f, 0.45f, 0.4f) : Color.white;
                waveBannerTimer = WaveBannerTime;
                waveBanner.gameObject.SetActive(true);
            }
            if (waveBannerTimer > 0f)
            {
                waveBannerTimer -= Time.deltaTime;
                float age = WaveBannerTime - waveBannerTimer;
                float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01(waveBannerTimer / 0.4f);
                var c = waveBanner.color;
                waveBanner.color = new Color(c.r, c.g, c.b, a);
                if (waveBannerTimer <= 0f || !ongoing) { waveBannerTimer = 0f; waveBanner.gameObject.SetActive(false); }
            }

            // Controls hint: fades out after a few seconds, or soon after the first touch.
            if (controlsHint != null && controlsHintTimer > 0f)
            {
                if (d.PowerInput.Charging && controlsHintTimer > 0.6f) controlsHintTimer = 0.6f;
                controlsHintTimer -= Time.deltaTime;
                controlsHint.color = new Color(1f, 1f, 1f, Mathf.Clamp01(controlsHintTimer / 0.6f) * 0.95f);
                if (controlsHintTimer <= 0f || !ongoing) controlsHint.gameObject.SetActive(false);
            }

            // Party hit flash
            bool flashOn = d.DamageFlash > 0f;
            if (flash.enabled != flashOn) flash.enabled = flashOn;
            if (flashOn) flash.color = new Color(1f, 0.1f, 0.1f, 0.35f * d.DamageFlash);

            // Overlays
            if (pausePanel.activeSelf != d.Paused) pausePanel.SetActive(d.Paused);
            bool showResult = !ongoing;
            if (resultPanel.activeSelf != showResult) resultPanel.SetActive(showResult);
            if (showResult && (d.Outcome != lastOutcome || ResultExtra != lastResultExtra))
            {
                lastOutcome = d.Outcome;
                lastResultExtra = ResultExtra;
                resultTitle.text = d.Outcome switch
                {
                    CombatOutcome.Victory => "VICTORY",
                    CombatOutcome.DefeatHp => "DEFEATED",
                    _ => "TIME UP",
                };
                resultStats.text = $"time {d.Clock.Elapsed:0.0}s   best combo {d.Combo.Best}";
                resultExtra.text = ResultExtra ?? "";
                nextButton.SetActive(OnNext != null);
            }
        }

        bool builtToggles;

        void RefreshEnemyLabels(CombatDirector d)
        {
            var cam = Camera.main;
            int used = 0;
            if (cam != null)
            {
                float toCanvas = W / Screen.width;
                float fieldScale = FieldFraming.For(cam.aspect).Scale;
                foreach (var e in d.Enemies)
                {
                    if (!e.Alive) continue;
                    if (used == enemyLabels.Count)
                    {
                        var hp = MakeText(root, "EnemyHp", 22, TextAnchor.MiddleCenter);
                        var st = MakeText(root, "EnemyStatus", 22, TextAnchor.MiddleCenter);
                        hp.rectTransform.anchorMin = hp.rectTransform.anchorMax = Vector2.zero;
                        st.rectTransform.anchorMin = st.rectTransform.anchorMax = Vector2.zero;
                        hp.rectTransform.sizeDelta = new Vector2(120f, 30f);
                        // Enemies flash white on hits and pulse during windups: outline the text.
                        AddOutline(hp);
                        AddOutline(st);
                        st.rectTransform.sizeDelta = new Vector2(180f, 28f);
                        // Keep labels under the overlays and buttons.
                        hp.transform.SetSiblingIndex(1);
                        st.transform.SetSiblingIndex(1);
                        enemyLabels.Add(new EnemyLabel { Hp = hp, Status = st });
                    }
                    var label = enemyLabels[used++];
                    if (!label.Hp.gameObject.activeSelf)
                    {
                        label.Hp.gameObject.SetActive(true);
                        label.Status.gameObject.SetActive(true);
                    }
                    Vector3 sp = cam.WorldToScreenPoint(PxSpace.ToWorld(e.PositionPx));
                    var cp = new Vector2(sp.x * toCanvas, sp.y * toCanvas);
                    label.Hp.rectTransform.anchoredPosition = cp;
                    // Above the enemy, not on it: the body pulses yellow during a windup.
                    label.Status.rectTransform.anchoredPosition = cp + new Vector2(0f, e.Def.radiusPx * fieldScale + 16f);
                    if (e.Hp != label.LastHp)
                    {
                        label.LastHp = e.Hp;
                        label.Hp.text = e.Hp.ToString();
                    }
                    // The windup countdown changes every frame: compare a key built from tenths and flags,
                    // and only build the string when the key changes.
                    int tenths = e.Runner.IsWindingUp ? Mathf.RoundToInt(e.Runner.Timer * 10f) + 1 : 0;
                    int key = tenths * 4 + (e.BarrierUp ? 1 : 0) + (e.Enraged ? 2 : 0);
                    if (key != label.LastStatusKey)
                    {
                        string status = (e.Runner.IsWindingUp ? $"! {e.Runner.Timer:0.0}" : "")
                                        + (e.BarrierUp ? " SHIELD" : "") + (e.Enraged ? " RAGE" : "");
                        status = status.Trim();
                        label.LastStatusKey = key;
                        label.Status.text = status;
                        label.Status.color = e.Runner.IsWindingUp ? new Color(1f, 0.9f, 0.4f) : new Color(0.6f, 0.9f, 1f);
                    }
                }
            }
            for (int i = used; i < enemyLabels.Count; i++)
            {
                if (!enemyLabels[i].Hp.gameObject.activeSelf) continue;
                enemyLabels[i].Hp.gameObject.SetActive(false);
                enemyLabels[i].Status.gameObject.SetActive(false);
                enemyLabels[i].LastHp = int.MinValue;
                enemyLabels[i].LastStatusKey = -1;
            }
        }
    }
}
