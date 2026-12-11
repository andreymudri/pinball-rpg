using System;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Hold anywhere on the field to charge; release at full charge to power flip.
    /// Uses legacy input: touches also arrive as mouse events (Input.simulateMouseWithTouches).
    public class PowerFlipInput : MonoBehaviour
    {
        public event Action Released;
        public float ChargeTime = 0.6f;
        /// Screen position (pixels, y up) -> true if it is over a HUD control.
        public Func<Vector2, bool> IsBlocked;

        public float Charge { get; private set; }
        public bool Charging { get; private set; }

        void Update()
        {
            if (Input.GetMouseButtonDown(0) && !(IsBlocked?.Invoke(Input.mousePosition) ?? false))
            {
                Charging = true;
                Charge = 0f;
            }
            if (Input.GetMouseButtonUp(0) && Charging)
            {
                Charging = false;
                if (Charge >= 1f) Released?.Invoke();
                Charge = 0f;
            }
            if (Charging) Charge = Mathf.Min(1f, Charge + Time.deltaTime / ChargeTime);
        }
    }
}
