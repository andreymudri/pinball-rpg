using UnityEngine;

namespace PinballRpg.Data
{
    /// One fight: who you bring, where you fight, how it feels.
    [CreateAssetMenu(menuName = "PinballRpg/Combat Setup", fileName = "CombatSetup")]
    public class CombatSetup : ScriptableObject
    {
        public PhysicsTuning tuning;
        public StageDef stage;
        public CharacterDef[] party = new CharacterDef[3];
    }
}
