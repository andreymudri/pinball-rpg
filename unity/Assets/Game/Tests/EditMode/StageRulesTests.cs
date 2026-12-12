using System.Collections.Generic;
using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class StageRulesTests
    {
        static readonly string[] Ids = { "a", "b", "c" };

        [Test]
        public void FirstStage_IsAlwaysUnlocked()
        {
            Assert.That(StageRules.IsUnlocked(Ids, 0, new List<string>()), Is.True);
            Assert.That(StageRules.IsUnlocked(Ids, 0, null), Is.True);
        }

        [Test]
        public void LaterStage_UnlocksWhenPreviousIsCleared()
        {
            var cleared = new List<string>();
            Assert.That(StageRules.IsUnlocked(Ids, 1, cleared), Is.False);
            cleared.Add("a");
            Assert.That(StageRules.IsUnlocked(Ids, 1, cleared), Is.True);
            Assert.That(StageRules.IsUnlocked(Ids, 2, cleared), Is.False);
        }

        [Test]
        public void OutOfRange_IsLocked()
        {
            Assert.That(StageRules.IsUnlocked(Ids, -1, new List<string>()), Is.False);
            Assert.That(StageRules.IsUnlocked(Ids, 3, new List<string> { "a", "b", "c" }), Is.False);
        }

        [Test]
        public void FurthestUnlocked_StopsAtFirstGap()
        {
            Assert.That(StageRules.FurthestUnlocked(Ids, new List<string>()), Is.EqualTo(0));
            Assert.That(StageRules.FurthestUnlocked(Ids, new List<string> { "a" }), Is.EqualTo(1));
            Assert.That(StageRules.FurthestUnlocked(Ids, new List<string> { "a", "b", "c" }), Is.EqualTo(2));
            // Clearing a later stage without the one before it doesn't skip ahead.
            Assert.That(StageRules.FurthestUnlocked(Ids, new List<string> { "b" }), Is.EqualTo(0));
            Assert.That(StageRules.FurthestUnlocked(new string[0], null), Is.EqualTo(-1));
        }
    }
}
