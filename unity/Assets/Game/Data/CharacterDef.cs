using UnityEngine;

namespace PinballRpg.Data
{
    [CreateAssetMenu(menuName = "PinballRpg/Character", fileName = "Character")]
    public class CharacterDef : ScriptableObject
    {
        public string id = "character";
        public string displayName = "Character";
        [Tooltip("Short role line shown in the collection, e.g. 'Shieldbearer'.")]
        public string role = "Adventurer";
        [TextArea(2, 4)] public string bio = "";
        public Color color = Color.white;
        [Range(3, 5)] public int stars = 3;

        [Header("Art")]
        [Tooltip("Silhouette used for the generated placeholder portrait.")]
        public PortraitShape shape = PortraitShape.Circle;
        [Tooltip("Art slot: drop a 512x512 portrait here to replace the generated one (see docs/art-spec.md).")]
        public Sprite portrait;

        [Header("Stats")]
        [Min(1)] public int maxHp = 300;
        [Tooltip("Base damage this character adds to every ball hit (averaged over the party).")]
        [Min(0)] public float attack = 10f;
        [Tooltip("Combo hits needed to fill the skill gauge.")]
        [Min(1)] public float skillGaugeNeed = 12f;
        public SkillDef skill = new SkillDef();
        [Tooltip("Passive ability, always on while this character is in the party.")]
        public AbilityDef ability = new AbilityDef();
        [Tooltip("Leader ability: only in effect while this character is the party leader (slot 1, the main ball).")]
        public AbilityDef leaderAbility = new AbilityDef();
    }
}
