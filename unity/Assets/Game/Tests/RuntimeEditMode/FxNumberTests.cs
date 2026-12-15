using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PinballRpg.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace PinballRpg.Tests
{
    /// Unity-side tests: they need Game.Runtime, so they live outside the EditMode folder that
    /// tools/core-tests also compiles without Unity.
    /// Damage numbers fade every frame. Setting TextMesh.color rebuilds the text mesh, which cost
    /// up to 10 ms a frame on the A31 with 40 numbers up, so the fade goes through the renderer's
    /// property block (the font shader multiplies vertex color by _Color) and the mesh color stays put.
    public class FxNumberTests
    {
        GameObject camGo, fxGo;
        FxSystem fx;

        [SetUp]
        public void SetUp()
        {
            camGo = new GameObject("TestCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            fxGo = new GameObject("TestFx");
            fx = fxGo.AddComponent<FxSystem>();
            // Init destroys its measuring probe with Destroy, which edit mode reports as an error.
            LogAssert.Expect(LogType.Error, new Regex("Destroy may not be called from edit mode"));
            fx.Init(cam);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(fxGo);
            Object.DestroyImmediate(camGo);
        }

        static TextMesh Mesh(FxSystem.DamageNumber n, string field) =>
            (TextMesh)typeof(FxSystem.DamageNumber)
                .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(n);

        void Place(FxSystem.DamageNumber n) =>
            typeof(FxSystem).GetMethod("PlaceNumber", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(fx, new object[] { n });

        static float BlockAlpha(TextMesh tm)
        {
            var block = new MaterialPropertyBlock();
            tm.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            return block.GetColor("_Color").a;
        }

        [Test]
        public void FontMaterialTakesAColorProperty()
        {
            fx.AddNumber(new Vector2(100f, 100f), "123", Color.red, 1f);
            var material = Mesh(fx.Numbers[0], "Text3D").GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(material.HasProperty("_Color"), material.shader.name);
        }

        [Test]
        public void AgingNumberFadesWithoutRewritingItsMeshColor()
        {
            fx.AddNumber(new Vector2(100f, 100f), "123", Color.red, 1f);
            var n = fx.Numbers[0];
            var text = Mesh(n, "Text3D");
            var shadow = Mesh(n, "Shadow3D");
            Color textColor = text.color, shadowColor = shadow.color;

            n.Age = FxSystem.NumberLifetime * 0.5f;
            Place(n);

            Assert.AreEqual(textColor, text.color, "text mesh color changed, so its mesh is rebuilt");
            Assert.AreEqual(shadowColor, shadow.color, "shadow mesh color changed, so its mesh is rebuilt");
            Assert.AreEqual(1f - 0.25f, BlockAlpha(text), 1e-4f);
            Assert.AreEqual(0.6f * 0.5f, BlockAlpha(shadow), 1e-4f);
        }

        [Test]
        public void ReusedNumberStartsOpaqueInItsNewColor()
        {
            fx.AddNumber(new Vector2(100f, 100f), "1", Color.red, 1f);
            var first = fx.Numbers[0];
            first.Age = FxSystem.NumberLifetime * 0.9f;
            Place(first);
            fx.Numbers.Clear();
            typeof(FxSystem).GetMethod("ReturnNumber", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(fx, new object[] { first });

            fx.AddNumber(new Vector2(100f, 100f), "2", Color.green, 1f);
            var reused = fx.Numbers[0];

            Assert.AreSame(Mesh(first, "Text3D"), Mesh(reused, "Text3D"), "the pool should hand back the same meshes");
            Assert.AreEqual(Color.green, Mesh(reused, "Text3D").color);
            Assert.AreEqual(1f, BlockAlpha(Mesh(reused, "Text3D")), 1e-4f);
            Assert.AreEqual(0.6f, BlockAlpha(Mesh(reused, "Shadow3D")), 1e-4f);
        }
    }
}
