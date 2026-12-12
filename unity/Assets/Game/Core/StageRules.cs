using System.Collections.Generic;

namespace PinballRpg.Core
{
    /// Stage progression: stages are played in order, and each one unlocks when the one
    /// before it has been cleared. The first stage is always open.
    public static class StageRules
    {
        public static bool IsUnlocked(IReadOnlyList<string> orderedStageIds, int index, ICollection<string> clearedIds)
        {
            if (orderedStageIds == null || index < 0 || index >= orderedStageIds.Count) return false;
            if (index == 0) return true;
            return clearedIds != null && clearedIds.Contains(orderedStageIds[index - 1]);
        }

        /// The furthest unlocked stage: where the Home screen starts the player.
        public static int FurthestUnlocked(IReadOnlyList<string> orderedStageIds, ICollection<string> clearedIds)
        {
            if (orderedStageIds == null || orderedStageIds.Count == 0) return -1;
            int best = 0;
            for (int i = 1; i < orderedStageIds.Count; i++)
                if (IsUnlocked(orderedStageIds, i, clearedIds)) best = i;
                else break;
            return best;
        }
    }
}
