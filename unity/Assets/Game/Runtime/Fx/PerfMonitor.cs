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

        // Unity's own frame timings (main thread, render thread, GPU). They are on in development
        // builds; in other builds the values stay 0 unless Player Settings > Frame Timing Stats is on.
        readonly FrameTiming[] timing = new FrameTiming[1];
        double mainMs, renderMs, gpuMs, gpuMaxMs;
        int timedFrames, lastGcCount, hitchLogBudget = 5;
        int gcAtLastLog;

        /// Battery temperature in °C on Android (a stand-in for how hot the phone is), NaN elsewhere.
        /// A slowdown that grows with temperature is thermal throttling, not the game.
        static float BatteryTempC()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED");
                using var intent = activity.Call<AndroidJavaObject>("registerReceiver", null, filter);
                if (intent == null) return float.NaN;
                return intent.Call<int>("getIntExtra", "temperature", -10000) / 10f;
            }
            catch (System.Exception) { return float.NaN; }
#else
            return float.NaN;
#endif
        }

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

        void Awake() => lastGcCount = gcAtLastLog = System.GC.CollectionCount(0);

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

            FrameTimingManager.CaptureFrameTimings();
            bool haveTiming = FrameTimingManager.GetLatestTimings(1, timing) > 0;
            if (haveTiming)
            {
                mainMs += timing[0].cpuMainThreadFrameTime;
                renderMs += timing[0].cpuRenderThreadFrameTime;
                gpuMs += timing[0].gpuFrameTime;
                gpuMaxMs = System.Math.Max(gpuMaxMs, timing[0].gpuFrameTime);
                timedFrames++;
            }
            int gcCount = System.GC.CollectionCount(0);
            bool gcThisFrame = gcCount != lastGcCount;
            float fps = 1f / dt;
            SmoothedFps = Mathf.Lerp(SmoothedFps, fps, 0.1f);

            // Skip the first moments after start or reset: loading hitches aren't gameplay.
            if (warmup > 0f) { warmup -= dt; return; }

            windowMin = Mathf.Min(windowMin, fps);
            SessionMinFps = Mathf.Min(SessionMinFps, fps);
            FramesCounted++;
            if (dt > 1f / 30f) SlowFrames++;
            if (dt > 1f / 20f)
            {
                HitchFrames++;
                // One line per hitch (at most 5 every 10 s) says where that frame went.
                if (hitchLogBudget > 0)
                {
                    hitchLogBudget--;
                    Debug.Log($"[hitch] ms={dt * 1000f:0} gc={(gcThisFrame ? "yes" : "no")} " +
                              (haveTiming
                                  ? $"main_ms={timing[0].cpuMainThreadFrameTime:0.0} render_ms={timing[0].cpuRenderThreadFrameTime:0.0} gpu_ms={timing[0].gpuFrameTime:0.0} "
                                  : "timings=off ") +
                              $"particles={(Fx != null ? Fx.ParticleCount : 0)} temp_c={BatteryTempC():0.0}");
                }
            }
            lastGcCount = gcCount;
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
                int n = System.Math.Max(timedFrames, 1);
                Debug.Log($"[perf2] main_ms={mainMs / n:0.0} render_ms={renderMs / n:0.0} gpu_ms={gpuMs / n:0.0} gpu_max_ms={gpuMaxMs:0.0} " +
                          $"timed_frames={timedFrames} gc_runs={gcCount - gcAtLastLog} temp_c={BatteryTempC():0.0}");
                gcAtLastLog = gcCount;
                mainMs = renderMs = gpuMs = gpuMaxMs = 0;
                timedFrames = 0;
                hitchLogBudget = 5;
                GuiTicks = FxTicks = SimTicks = 0;
                logFrames = 0;
            }
        }
    }
}
