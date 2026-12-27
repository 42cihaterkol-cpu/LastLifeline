using NUnit.Framework;
using UnityEngine;
using Game.Runtime;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Pazar / Vagon Bakım panelinin yeri ile sağdaki düğmelerin adları.
    /// </summary>
    public class DockScreenTests
    {
        private const float Tolerance = 0.001f;

        [TestCase(1920f, 1080f, 1f)]
        [TestCase(2560f, 1440f, 1.33333f)]
        [TestCase(1280f, 720f, 0.66667f)]
        public void Panel_KeepsItsSizeOnWideScreens(float width, float height, float expected)
        {
            Assert.That(new StationPanelLayout(width, height).Scale, Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(1920f, 1080f)]
        [TestCase(2560f, 1440f)]
        [TestCase(1280f, 720f)]
        [TestCase(1920f, 1200f)]
        [TestCase(1280f, 1024f)]
        [TestCase(1024f, 768f)]
        [TestCase(2560f, 1080f)]
        [TestCase(3840f, 1080f)]
        public void Panel_StaysLeftOfTheButtonsAndTheCredits(float width, float height)
        {
            var layout = new StationPanelLayout(width, height);
            var buttons = new RouteMapLayout(width, height);
            float left = layout.Panel.x * layout.Scale;
            float right = layout.Panel.xMax * layout.Scale;
            Assert.That(left, Is.GreaterThan(0f));
            Assert.That(right, Is.LessThan(FlightHudScreen.CreditLeftInPixels(width, height)));
            for (int i = 0; i < RouteMapLayout.RightCount; i++)
            {
                Assert.That(right, Is.LessThan(buttons.Right(i).x * buttons.Scale), "Düğme " + i);
            }

            Assert.That((left + right) * 0.5f, Is.LessThan(width * 0.5f), "Panel ortanın solunda durmalı.");
            Assert.That(layout.Panel.y, Is.GreaterThanOrEqualTo(0f));
            Assert.That(layout.Panel.yMax, Is.LessThanOrEqualTo(layout.Height));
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
