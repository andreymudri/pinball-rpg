using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Frame-rate numbers for the on-device effects test: smoothed FPS, the worst
    /// frame in the last window, and the worst since ResetStats(). Logs a [perf] line
    /// every 10 s for `adb logcat`.
    public class PerfMonitor : MonoBehaviour
    {
        const float Window = 5f;
        const float LogInterval = 10f;

        public float SmoothedFps { get; private set; } = 60f;
        public float WindowMinFps { get; private set; } = 60f;
        public float SessionMinFps { get; private set; } = float.MaxValue;
        public FxSystem Fx;
        public CombatDirector Director;

        float windowTimer, windowMin = float.MaxValue, logTimer = LogInterval, warmup = 2f;

        public void ResetStats()
        {
            SessionMinFps = float.MaxValue;
            windowMin = float.MaxValue;
            warmup = 1f;
        }

        void Update()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float fps = 1f / dt;
            SmoothedFps = Mathf.Lerp(SmoothedFps, fps, 0.1f);

            // Skip the first moments after start or reset: loading hitches aren't gameplay.
            if (warmup > 0f) { warmup -= dt; return; }

            windowMin = Mathf.Min(windowMin, fps);
            SessionMinFps = Mathf.Min(SessionMinFps, fps);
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
                          $"particles={(Fx != null ? Fx.ParticleCount : 0)} fx_stress={(Fx != null && Fx.StressMode)} " +
                          $"ball_stress={(Director != null && Director.StressMode)}");
            }
        }
    }
}
