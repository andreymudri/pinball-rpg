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
    }
}
