using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Runtime;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="UiPainter"/>: ortak palet ve düğme renk kuralları, ekran
    /// sınıflarındaki eski değerlerle aynı mı.
    /// </summary>
    public class UiPainterTests
    {
        private static readonly Color Navy = new Color(0.05f, 0.08f, 0.16f, 1f);
        private static readonly Color Slate = new Color(0.17f, 0.23f, 0.36f, 1f);

        [Test]
        public void Palette_KeepsTheOldValues()
        {
            AssertColor(UiPainter.Navy, 0.05f, 0.08f, 0.16f);
            AssertColor(UiPainter.Row, 0.09f, 0.13f, 0.23f);
            AssertColor(UiPainter.Slate, 0.17f, 0.23f, 0.36f);
            AssertColor(UiPainter.Turquoise, 0.25f, 0.82f, 0.88f);
            AssertColor(UiPainter.OffWhite, 0.92f, 0.94f, 0.97f);
            AssertColor(UiPainter.Muted, 0.62f, 0.68f, 0.78f);
            AssertColor(UiPainter.Warning, 0.95f, 0.5f, 0.32f);
        }

        /// <summary>
        /// Fırtına yazıları ve düğmeleri onaylanan kızıldır: haritadaki yazıyla aynı renktir ve arızalı vagonun sarısına kaymaz.
        /// </summary>
        [Test]
        public void StormRed_IsTheApprovedRed_AndStaysAwayFromYellow()
        {
            AssertColor(UiPainter.StormRed, 1f, 0.38f, 0.33f);
            Assert.That(ColorUtility.ToHtmlStringRGB(UiPainter.StormRed), Is.EqualTo("FF6154"));
            Assert.That(UiPainter.StormRed.g, Is.LessThan(UiPainter.StormRed.r * 0.5f));
        }

        [Test]
        public void EnabledButton_KeepsItsColor_AndLightensUnderTheCursor()
        {
            Assert.That(UiPainter.ButtonFill(true, false, Slate), Is.EqualTo(Slate));
            Assert.That(UiPainter.ButtonFill(true, true, Slate), Is.EqualTo(Color.Lerp(Slate, Color.white, 0.18f)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DisabledButton_IsDimmed_AndIgnoresTheCursor(bool hover)
        {
            Assert.That(UiPainter.ButtonFill(false, hover, Slate), Is.EqualTo(Color.Lerp(Slate, Navy, 0.65f)));
        }

        [Test]
        public void ButtonText_IsReadable_OnEveryBackground()
        {
            var offWhite = new Color(0.92f, 0.94f, 0.97f, 1f);
            Color dimmed = Color.Lerp(new Color(0.62f, 0.68f, 0.78f, 1f), Navy, 0.35f);
            Assert.That(UiPainter.ButtonText(true, UiPainter.Turquoise), Is.EqualTo(Navy));
            Assert.That(UiPainter.ButtonText(true, Slate), Is.EqualTo(offWhite));
            Assert.That(UiPainter.ButtonText(false, UiPainter.Turquoise), Is.EqualTo(dimmed));
            Assert.That(UiPainter.ButtonText(false, Slate), Is.EqualTo(dimmed));
        }

        [Test]
        public void ButtonColors_DoNotAllocate()
        {
            Color sum = Color.black;
            TestDelegate paint = () =>
            {
                sum += UiPainter.ButtonFill(true, true, Slate) + UiPainter.ButtonFill(false, false, Slate);
                sum += UiPainter.ButtonText(true, UiPainter.Turquoise) + UiPainter.ButtonText(false, Slate);
            };

            paint();
            Assert.That(paint, Is.Not.AllocatingGCMemory());
        }

        private static void AssertColor(Color actual, float r, float g, float b)
        {
            Assert.That(actual, Is.EqualTo(new Color(r, g, b, 1f)));
        }
    }
}
