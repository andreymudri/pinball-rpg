using System.Collections.Generic;
using UnityEngine;

namespace PinballRpg.Data
{
    /// Every collectible character in the game.
    [CreateAssetMenu(menuName = "PinballRpg/Roster", fileName = "Roster")]
    public class RosterDef : ScriptableObject
    {
        public List<CharacterDef> characters = new List<CharacterDef>();

        public CharacterDef Find(string id) => characters.Find(c => c != null && c.id == id);

        public List<string> IdsWithStars(int stars)
        {
            var ids = new List<string>();
            foreach (var c in characters)
                if (c != null && c.stars == stars) ids.Add(c.id);
            return ids;
        }
    }
}
