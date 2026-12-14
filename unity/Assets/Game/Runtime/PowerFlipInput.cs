using System;
using PinballRpg.Core;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Hold anywhere on the field to charge through the power levels; release to
    /// power flip at the level reached. A release below level 1 is a tap: it flips that side's flipper.
    /// Uses legacy input: touches also arrive as mouse events (Input.simulateMouseWithTouches).
    public class PowerFlipInput : MonoBehaviour
    {
        /// Fired on release with the level reached (1..N).
        public event Action<int> Released;
        /// Fired on a release below level 1 with the tapped side (-1 left, +1 right).
        public event Action<int> Tapped;
        public float[] Thresholds = { 0.35f, 0.7f, 1.1f };
        /// Screen position (pixels, y up) -> true if it is over a HUD control.
        public Func<Vector2, bool> IsBlocked;

        public float ChargeSeconds { get; private set; }
        public bool Charging { get; private set; }
        public int Level => Charging ? PowerFlipRules.LevelFor(ChargeSeconds, Thresholds) : 0;
        public int MaxLevel => Thresholds.Length;
        /// 0..1 across the full charge range, for the HUD bar.
        public float Fill => Thresholds.Length == 0 ? 0f : Mathf.Clamp01(ChargeSeconds / Thresholds[Thresholds.Length - 1]);

        void Update()
        {
            if (Time.timeScale == 0f)
            {
                // Paused: drop any charge so a release after resuming doesn't fire.
                Charging = false;
                ChargeSeconds = 0f;
                return;
            }
            if (Input.GetMouseButtonDown(0) && !(IsBlocked?.Invoke(Input.mousePosition) ?? false))
            {
                Charging = true;
                ChargeSeconds = 0f;
            }
            if (Charging) ChargeSeconds += Time.deltaTime;
            if (Input.GetMouseButtonUp(0) && Charging)
            {
                int level = Level;
                Charging = false;
                ChargeSeconds = 0f;
                if (level > 0) Released?.Invoke(level);
                else Tapped?.Invoke(PowerFlipRules.TapSide(Input.mousePosition.x, Screen.width));
            }
        }
    }
}
