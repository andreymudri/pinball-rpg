using System.Collections.Generic;
using UnityEngine;

namespace PinballRpg.Data
{
    [CreateAssetMenu(menuName = "PinballRpg/Enemy", fileName = "Enemy")]
    public class EnemyDef : ScriptableObject
    {
        public string id = "enemy";
        public string displayName = "Enemy";
        public Color color = new Color(0.85f, 0.25f, 0.3f);
        [Min(1)] public int maxHp = 120;
        [Min(8)] public float radiusPx = 48f;
        public bool isBoss;

        [Header("Behaviour")]
        [Tooltip("Seconds before the first action's cooldown ends.")]
        [Min(0)] public float firstActionDelay = 3f;
        [Tooltip("Actions performed in order, then repeated.")]
        public List<EnemyActionDef> pattern = new List<EnemyActionDef>();
        [Tooltip("Enrage at or below this fraction of max HP (0 = never).")]
        [Range(0, 1)] public float enrageBelowHpFraction;
        [Min(1)] public float enrageSpeedMultiplier = 1.5f;
        [Tooltip("What Summon actions spawn.")]
        public EnemyDef summon;
    }
}
