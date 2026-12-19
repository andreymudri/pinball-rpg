using NUnit.Framework;
using PinballRpg.Runtime;

namespace PinballRpg.Tests
{
    /// The camera frames the playable field between the HUD's top and bottom bands. At 16:9 the field
    /// used to fill the screen, so the stage title and pause button sat on the top wall and the skill
    /// buttons covered the flippers.
    public class FieldFramingTests
    {
        // Screen units are the HUD canvas units: 720 across, height = 720 / aspect.
        static (float top, float bottom) Span(float aspect)
        {
            var f = FieldFraming.For(aspect);
            return (f.FieldToScreenY(FieldFraming.SpanTop), f.FieldToScreenY(FieldFraming.SpanBottom));
        }

        [TestCase(1080f / 2400f)]   // A31, 20:9
        [TestCase(720f / 1280f)]    // 16:9
        [TestCase(3f / 4f)]         // tablet
        [TestCase(1080f / 2640f)]   // 22:9
        public void PlayableFieldClearsBothHudBands(float aspect)
        {
            var (top, bottom) = Span(aspect);
            float height = 720f / aspect;
            Assert.GreaterOrEqual(top, FieldFraming.HudTop - 0.01f);
            Assert.LessOrEqual(bottom, height - FieldFraming.HudBottom + 0.01f);
        }

        [Test]
        public void TallPhonesKeepFullScale()
        {
            Assert.AreEqual(1f, FieldFraming.For(1080f / 2400f).Scale, 1e-4f);
        }

        [Test]
        public void ShortScreensShrinkToFit()
        {
            var f = FieldFraming.For(720f / 1280f);
            Assert.Less(f.Scale, 1f);
            Assert.Greater(f.Scale, 0.8f);
        }

        [Test]
        public void FieldStaysCentredHorizontally()
        {
            var f = FieldFraming.For(720f / 1280f);
            Assert.AreEqual(360f, f.CenterPx.x, 1e-3f);
        }
    }
}
