using UnityEngine;

namespace PinballRpg.Data
{
    [CreateAssetMenu(menuName = "PinballRpg/Character", fileName = "Character")]
    public class CharacterDef : ScriptableObject
    {
        public string id = "character";
        public string displayName = "Character";
        public Color color = Color.white;
        [Min(1)] public int maxHp = 300;
        [Tooltip("Base damage this character adds to every ball hit (averaged over the party).")]
        [Min(0)] public float attack = 10f;
        [Tooltip("Combo hits needed to fill the skill gauge.")]
        [Min(1)] public float skillGaugeNeed = 12f;
        public SkillDef skill = new SkillDef();
    }
}
