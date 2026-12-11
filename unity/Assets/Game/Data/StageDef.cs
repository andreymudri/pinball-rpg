using System.Collections.Generic;
using UnityEngine;

namespace PinballRpg.Data
{
    [CreateAssetMenu(menuName = "PinballRpg/Stage", fileName = "Stage")]
    public class StageDef : ScriptableObject
    {
        [Tooltip("Stable id used in save data (first-clear tracking). Don't rename after release.")]
        public string id = "stage";
        public string displayName = "Stage";
        [Min(1)] public float timeLimitSeconds = 180f;
        public List<WaveDef> waves = new List<WaveDef>();
    }
}
