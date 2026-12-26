using NUnit.Framework;
using UnityEngine;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Uçuş ekranının ve vagon çubuğunun yazıları, vagon rengi ve çubuğun ekrana sığması.
    /// </summary>
    public class FlightHudTests
    {
        [Test]
        public void Numbers_AreRoundedAndClamped()
        {
            var texts = new HudTexts();
            Assert.That(texts.Seconds(4.1f), Is.EqualTo("5"));
            Assert.That(texts.Seconds(-3f), Is.EqualTo("0"));
            Assert.That(texts.Seconds(5000f), Is.EqualTo("599"));
            Assert.That(texts.Whole(12), Is.EqualTo("12"));
            Assert.That(texts.Speed(7.26f), Is.EqualTo(7.3f.ToString("F1")));
            Assert.That(texts.Kits(2), Is.EqualTo("2/" + ShipChain.MaxRepairKits));
        }

        [Test]
        public void CreditPanel_ShowsLossOnlyWhenThereIsOne()
        {
            var texts = new HudTexts();
            Assert.That(texts.Credits(1250), Is.EqualTo("1250 kr"));
            Assert.That(texts.Income(300, 0), Is.EqualTo("+300 kr"));
            Assert.That(texts.Income(300, 45), Is.EqualTo("+300 kr  (-45)"));
            Assert.That(texts.Income(300, 0), Is.EqualTo("+300 kr"));
        }

        [Test]
        public void NextStop_FollowsTheRoute()
        {
            var texts = new HudTexts();
            Assert.That(texts.NextStop(2, "Vega", 3), Is.EqualTo("D / W: Vega (kalan 3 etap)"));
            Assert.That(texts.NextStop(2, "Vega", 1), Is.EqualTo("D / W: Vega (kalan 1 etap)"));
            Assert.That(texts.NextStop(4, "Orion", 1), Is.EqualTo("D / W: Orion (kalan 1 etap)"));
        }

        [Test]
        public void Footer_AddsTheRepairMessage()
        {
            var texts = new HudTexts();
            Assert.That(texts.Footer("Sefer başladı.", null), Is.EqualTo("Sefer başladı."));
            Assert.That(texts.Footer("Sefer başladı.", "Tamir bitti."), Is.EqualTo("Sefer başladı.  |  Tamir bitti."));
            Assert.That(texts.Footer("Vardın.", "Tamir bitti."), Is.EqualTo("Vardın.  |  Tamir bitti."));
            Assert.That(texts.Footer("Vardın.", string.Empty), Is.EqualTo("Vardın."));
        }

        [Test]
        public void UnchangedValues_ReuseTheSameText()
        {
            var texts = new HudTexts();
            Assert.That(texts.Credits(1250), Is.SameAs(texts.Credits(1250)));
            Assert.That(texts.Income(300, 45), Is.SameAs(texts.Income(300, 45)));
            Assert.That(texts.NextStop(2, "Vega", 3), Is.SameAs(texts.NextStop(2, "Vega", 3)));
            Assert.That(texts.Detached(2), Is.SameAs(texts.Detached(2)));
            Assert.That(texts.Footer("a", "b"), Is.SameAs(texts.Footer("a", "b")));
        }

        [Test]
        public void WagonName_ShowsHealth_AndHidesItWhenDetached()
        {
            var texts = new WagonTexts(16);
            Assert.That(texts.Name(ModuleKind.Turret, false, 80), Is.EqualTo("Taret %80"));
            Assert.That(texts.Name(ModuleKind.Turret, true, 80), Is.EqualTo("Taret ?"));
            Assert.That(WagonTexts.BuildKindLabels(),
                Is.EqualTo(new[] { "Kokpit", "Biyo", "Yolcu", "Yük", "Taret", "Kriyo", "İtici" }));
        }

        [Test]
        public void WagonInfo_KeepsItsTexts()
        {
            var texts = new WagonTexts(16);
            float fuel = 42f;
            var state = new ShipModuleState { Kind = ModuleKind.Hull, Integrity = 100f, MaxIntegrity = 100f, FuelCapacity = 100f };
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("Yakıt 42"));

            state = new ShipModuleState { Kind = ModuleKind.Turret, Integrity = 100f, MaxIntegrity = 100f };
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("Mermi " + ShipModuleState.TurretAmmoCapacity));

            state = new ShipModuleState { Kind = ModuleKind.Freight, Integrity = 100f, MaxIntegrity = 100f, CargoCapacity = 30, CurrentLoad = 12 };
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("Yük 12/30"));
            state.CurrentLoad = 13;
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("Yük 13/30"));
            state.IsUninspectedDerelict = true;
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("Yük ?"));
            state.Integrity = 10f;
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("TAMİR"));

            state = new ShipModuleState
            {
                Kind = ModuleKind.BioCargo, Integrity = 100f, MaxIntegrity = 100f, CurrentLoad = 1,
                BaseDecaySeconds = 90f, RemainingDecaySeconds = 30f,
            };
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("30 sn"));
            state.RemainingDecaySeconds = 0f;
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("BOZUK"));

            state = new ShipModuleState
            {
                Kind = ModuleKind.Passenger, Integrity = 10f, MaxIntegrity = 100f, CurrentLoad = 1, IsCriticalLost = true,
            };
            Assert.That(Info(texts, state, ref fuel), Is.EqualTo("KAYIP"));

            state = new ShipModuleState { Kind = ModuleKind.Thruster, Integrity = 100f, MaxIntegrity = 100f };
            Assert.That(Info(texts, state, ref fuel), Is.Empty);
        }

        private static string Info(WagonTexts texts, ShipModuleState state, ref float fuel)
        {
            WagonReadout readout = WagonReadout.Read(in state, false, ref fuel);
            return texts.Info(0, in readout, state.CargoCapacity);
        }

        [Test]
        public void Yellow_IsOnlyForFaultyWagons()
        {
            Color faulty = WagonBar.HealthColor(ModuleHealthStage.Malfunctioning, 0.2f);
            Assert.That(faulty, Is.EqualTo(new Color(1f, 0.85f, 0.15f, 1f)));
            Assert.That(WagonBar.HealthColor(ModuleHealthStage.Active, 0.61f), Is.EqualTo(UiPainter.Turquoise));
            Assert.That(WagonBar.HealthColor(ModuleHealthStage.Active, 0.6f), Is.EqualTo(UiPainter.Warning));
        }

        [Test]
        public void WagonBar_NeverTouchesTheCreditPanel_AndStaysUnderEightPercent(
            [Values(1, 4, 8, 12)] int count, [Values(false, true)] bool detached,
            [Values(1280f, 1600f, 2100f)] float width)
        {
            const float Height = 900f;
            var layout = new WagonBarLayout(width, Height, count, detached);

            Assert.That(layout.Panel.height, Is.LessThanOrEqualTo(Height * 0.08f));
            Assert.That(layout.Panel.xMin, Is.GreaterThanOrEqualTo(10f));
            Assert.That(layout.Panel.xMax, Is.LessThan(width - FlightHudScreen.CreditPanelWidth - 10f));
            Assert.That(layout.WagonX(count - 1, detached), Is.GreaterThan(layout.Panel.xMin));
            Assert.That(layout.WagonX(0, false) + layout.Pitch, Is.LessThan(layout.Panel.xMax));
        }

        [Test]
        public void WagonBar_PutsTheCockpitOnTheRight_AndLeavesAGapBeforeDetachedWagons()
        {
            var layout = new WagonBarLayout(1600f, 900f, 3, true);
            Assert.That(layout.WagonX(0, false), Is.GreaterThan(layout.WagonX(1, false)));
            Assert.That(layout.WagonX(1, false) - layout.WagonX(2, true), Is.GreaterThan(layout.Pitch + 5f));
        }

        [TestCase(DerelictHintKind.CoolingLeak, "Soğutma Sızıntısı")]
        [TestCase(DerelictHintKind.FaintLifeSign, "Zayıf Yaşam Sinyali")]
        [TestCase(DerelictHintKind.None, "Ağır Metal")]
        public void Wreck_HintsAtItsContent(DerelictHintKind hint, string expected)
        {
            Assert.That(WreckPanel.HintText(hint), Is.EqualTo(expected));
        }
    }
}
