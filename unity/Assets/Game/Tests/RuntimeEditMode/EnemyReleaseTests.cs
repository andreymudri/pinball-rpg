using NUnit.Framework;
using PinballRpg.Data;
using PinballRpg.Runtime;
using UnityEngine;

namespace PinballRpg.Tests
{
    /// Each enemy makes its own PhysicsMaterial2D. That is an asset, so destroying the enemy's
    /// GameObject leaves it behind: on the A31 the Profiler's Object Count grew by about 10 a fight
    /// (one per enemy of every wave but the last) over 20 fights in a row.
    public class EnemyReleaseTests
    {
        EnemyDef def;
        PhysicsTuning tuning;

        [SetUp]
        public void SetUp()
        {
            def = ScriptableObject.CreateInstance<EnemyDef>();
            tuning = ScriptableObject.CreateInstance<PhysicsTuning>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(def);
            Object.DestroyImmediate(tuning);
        }

        [Test]
        public void ReleaseDestroysTheEnemyAndItsPhysicsMaterial()
        {
            var enemy = EnemyUnit.Create(def, new Vector2(360f, 400f), tuning);
            var go = enemy.gameObject;
            var material = enemy.Collider.sharedMaterial;
            Assert.IsTrue(material != null, "enemy should own a physics material");

            enemy.Release();

            Assert.IsTrue(material == null, "physics material leaked");
            Assert.IsTrue(go == null, "enemy GameObject left behind");
        }
    }
}
