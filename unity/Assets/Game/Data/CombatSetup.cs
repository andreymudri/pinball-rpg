using UnityEngine;

namespace PinballRpg.Data
{
    /// One fight: who you bring, where you fight, how it feels.
    [CreateAssetMenu(menuName = "PinballRpg/Combat Setup", fileName = "CombatSetup")]
    public class CombatSetup : ScriptableObject
    {
        public PhysicsTuning tuning;
        [Tooltip("The first stage. Also the only stage when the list below is empty.")]
        public StageDef stage;
        [Tooltip("Every stage in play order (each unlocks when the one before it is cleared). Leave empty to use only `stage`.")]
        public System.Collections.Generic.List<StageDef> stages = new System.Collections.Generic.List<StageDef>();
        [Tooltip("Default party for a brand-new profile (the starters).")]
        public CharacterDef[] party = new CharacterDef[3];
        [Tooltip("Every collectible character.")]
        public RosterDef roster;
        [Tooltip("The first summon banner.")]
        public BannerDef banner;
        [Tooltip("More banners after the first, browsable on the Summon screen. Pity is kept per banner.")]
        public System.Collections.Generic.List<BannerDef> banners = new System.Collections.Generic.List<BannerDef>();
    }
}
