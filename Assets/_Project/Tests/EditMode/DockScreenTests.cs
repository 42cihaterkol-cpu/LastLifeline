using NUnit.Framework;
using UnityEngine;
using Game.Runtime;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. İstasyon giriş düğmeleri ve panel yanındaki düğmeler: ölçek, panelin yeri,
    /// yuvarlak düğmenin tıklama alanı ve ekran adları.
    /// </summary>
    public class DockScreenTests
    {
        private const float Tolerance = 0.001f;

        [TestCase(1920f, 1080f, 1f)]
        [TestCase(2560f, 1440f, 1.33333f)]
        [TestCase(1280f, 1080f, 1f)]
        [TestCase(640f, 1080f, 0.5f)]
        public void DockMenu_ShrinksToFitTheScreen(float width, float height, float expected)
        {
            Assert.That(DockMenuScreen.ScaleFor(width, height), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(1920f, 1080f, 1f)]
        [TestCase(1484f, 1080f, 1f)]
        [TestCase(742f, 1080f, 0.5f)]
        public void Panel_ShrinksUntilTheRailFits(float width, float height, float expected)
        {
            Assert.That(StationRail.ScaleFor(width, height), Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Panel_IsCentered_UnlessTheRailNeedsTheSpace()
        {
            Assert.That(StationRail.PanelLeft(1920f), Is.EqualTo(340f));
            Assert.That(StationRail.PanelLeft(1484f), Is.EqualTo(224f), "20 kenar + 190 düğme + 14 boşluk");
        }

        [Test]
        public void RoundButton_IgnoresItsCorners()
        {
            var center = new Vector2(100f, 100f);
            Assert.That(DockMenuScreen.IsInsideCircle(center, center, 150f), Is.True);
            Assert.That(DockMenuScreen.IsInsideCircle(new Vector2(175f, 100f), center, 150f), Is.True, "tam kenar");
            Assert.That(DockMenuScreen.IsInsideCircle(new Vector2(170f, 170f), center, 150f), Is.False, "köşe");
        }

        [Test]
        public void Tabs_KeepTheirNames()
        {
            Assert.That(StationRail.Title(StationTab.Market), Is.EqualTo("PAZAR"));
            Assert.That(StationRail.Title(StationTab.Wagons), Is.EqualTo("VAGON BAKIM"));
            Assert.That(StationRail.Title(StationTab.Route), Is.EqualTo("ROTA"));
        }

        [Test]
        public void Station_OpensOnTheWagonPanelFirst()
        {
            Assert.That(default(StationTab), Is.EqualTo(StationTab.Wagons));
        }
    }
}
