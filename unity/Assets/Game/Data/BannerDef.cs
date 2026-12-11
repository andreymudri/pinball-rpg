using System.Collections.Generic;
using PinballRpg.Core;
using UnityEngine;

namespace PinballRpg.Data
{
    /// A summon banner. Rates and pity use BannerRules.Standard() (3/4/5 stars at 85/12/3%,
    /// a 5-star by pull 80, a 10-pull guarantees 4 stars or better). Featured units
    /// take half of all 5-star results. Costs are in glimmer, which is earned by playing only.
    [CreateAssetMenu(menuName = "PinballRpg/Banner", fileName = "Banner")]
    public class BannerDef : ScriptableObject
    {
        [Tooltip("Stable id used for pity in save data. Don't rename after release.")]
        public string id = "standard";
        public string displayName = "Banner";
        public List<CharacterDef> featured = new List<CharacterDef>();

        public BannerRules Rules => BannerRules.Standard();

        public List<string> FeaturedIds()
        {
            var ids = new List<string>();
            foreach (var c in featured) if (c != null) ids.Add(c.id);
            return ids;
        }
    }
}
