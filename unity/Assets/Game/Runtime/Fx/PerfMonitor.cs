using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Frame-rate numbers for the on-device effects test: smoothed FPS, the worst
    /// frame in the last window, and the worst since ResetStats(). Logs a [perf] line
    /// every 10 s for `adb logcat`.
    public class PerfMonitor : MonoBehaviour
    {
        // CPU time spent in our own code, summed between log lines. If these are small while
        // frames are slow, the cost is in Unity's rendering or the GPU, not in game scripts.
        public static long GuiTicks, FxTicks, SimTicks;
        public static System.Diagnostics.Stopwatch Begin() => System.Diagnostics.Stopwatch.StartNew();
        public static void End(System.Diagnostics.Stopwatch sw, ref long bucket) => bucket += sw.ElapsedTicks;
        static float Ms(long ticks, int frames) =>
            frames <= 0 ? 0f : (float)(ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / frames);
        int logFrames;

        const float Window = 5f;
        const float LogInterval = 10f;

        public float SmoothedFps { get; private set; } = 60f;
        public float WindowMinFps { get; private set; } = 60f;
        public float SessionMinFps { get; private set; } = float.MaxValue;
        /// Frames since ResetStats() slower than 1/30 s and 1/20 s. One hitch and constant
        /// lag both drag the minimum down; these counts tell them apart.
        public int SlowFrames { get; private set; }
        public int HitchFrames { get; private set; }
        public int FramesCounted { get; private set; }
        /// Worst single frame since ResetStats(), in milliseconds.
        public float WorstFrameMs { get; private set; }
        public FxSystem Fx;
        public CombatDirector Director;

        float windowTimer, windowMin = float.MaxValue, logTimer = LogInterval, warmup = 2f;

        public void ResetStats()
        {
            SessionMinFps = float.MaxValue;
            windowMin = float.MaxValue;
            SlowFrames = HitchFrames = FramesCounted = 0;
            WorstFrameMs = 0f;
            warmup = 1f;
        }

        // Coming back from the background gives one frame as long as the time away: not a hitch.
        void OnApplicationPause(bool pausing)
        {
            if (!pausing) warmup = Mathf.Max(warmup, 0.5f);
        }

        void Update()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            if (Time.timeScale == 0f) return;   // paused fight: nothing to measure
            logFrames++;
            float fps = 1f / dt;
            SmoothedFps = Mathf.Lerp(SmoothedFps, fps, 0.1f);

            // Skip the first moments after start or reset: loading hitches aren't gameplay.
            if (warmup > 0f) { warmup -= dt; return; }

            windowMin = Mathf.Min(windowMin, fps);
            SessionMinFps = Mathf.Min(SessionMinFps, fps);
            FramesCounted++;
            if (dt > 1f / 30f) SlowFrames++;
            if (dt > 1f / 20f) HitchFrames++;
            WorstFrameMs = Mathf.Max(WorstFrameMs, dt * 1000f);
            windowTimer += dt;
            if (windowTimer >= Window)
            {
                WindowMinFps = windowMin;
                windowMin = float.MaxValue;
                windowTimer = 0f;
            }

            logTimer -= dt;
            if (logTimer <= 0f)
            {
                logTimer = LogInterval;
                Debug.Log($"[perf] fps={SmoothedFps:0} window_min={WindowMinFps:0} session_min={SessionMinFps:0} " +
                          $"worst_ms={WorstFrameMs:0} slow30={SlowFrames} hitch20={HitchFrames} frames={FramesCounted} " +
                          $"gc_mb={System.GC.GetTotalMemory(false) / 1048576f:0.0} " +
                          $"gui_ms={Ms(GuiTicks, logFrames):0.0} fx_ms={Ms(FxTicks, logFrames):0.0} sim_ms={Ms(SimTicks, logFrames):0.0} " +
                          $"numbers={(Fx != null ? Fx.Numbers.Count : 0)} screen={Screen.width}x{Screen.height} " +
                          $"particles={(Fx != null ? Fx.ParticleCount : 0)} fx_stress={(Fx != null && Fx.StressMode)} " +
                          $"ball_stress={(Director != null && Director.StressMode)}");
                GuiTicks = FxTicks = SimTicks = 0;
                logFrames = 0;
            }
        }
    }
}
