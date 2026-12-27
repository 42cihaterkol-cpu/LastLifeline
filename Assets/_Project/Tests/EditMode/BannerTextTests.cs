using NUnit.Framework;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Telgraf, fırtına, VIP ve kırmızı uyarı yazıları ile telgrafın göründüğü ekranlar.
    /// </summary>
    public class BannerTextTests
    {
        private static readonly string[] Kinds = { "Kokpit", "Biyo", "Yolcu", "Yük", "Taret", "Kriyo", "İtici" };

        private static TelegraphTexts BuildTexts()
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
            }

            return new TelegraphTexts(StarMap.CreateRing(nodes, 22f, 2.3f));
        }

        private static string Text(TelegraphTexts texts, TelegraphKind kind, int argument = 0)
            => texts.ForSignal(new RadioSignal(1, SignalPriority.Trade, 0, TelegraphCode.Encode(kind, argument), 0f));

        [Test]
        public void Telegraph_KeepsItsTexts()
        {
            TelegraphTexts texts = BuildTexts();
            Assert.That(Text(texts, TelegraphKind.Raider, (int)ThreatSide.Top), Is.EqualTo("Korsan gemisi yaklaşıyor: üst taraf"));
            Assert.That(Text(texts, TelegraphKind.Raider, (int)ThreatSide.Bottom), Is.EqualTo("Korsan gemisi yaklaşıyor: alt taraf"));
            Assert.That(Text(texts, TelegraphKind.StormWarning, TelegraphCode.Line(2, 3)), Is.EqualTo("Fırtına geliyor: S2 - S3"));
            Assert.That(Text(texts, TelegraphKind.StormStarted, TelegraphCode.Line(6, 1)), Is.EqualTo("GÜNEŞ FIRTINASI: S6 - S1"));
            Assert.That(Text(texts, TelegraphKind.StormEnded), Is.EqualTo("Güneş fırtınası sona erdi."));
            Assert.That(Text(texts, TelegraphKind.VipArrived, 4), Is.EqualTo("VIP yolcu: S4 pazarında"));
            Assert.That(Text(texts, TelegraphKind.VipLeft, 4), Is.EqualTo("VIP yolcu ayrıldı: S4"));
            Assert.That(Text(texts, TelegraphKind.WreckSighted), Is.EqualTo("Enkaz sinyali: ileride, alt şeritte."));
            Assert.That(Text(texts, TelegraphKind.WreckSighted, 1), Is.EqualTo("Enkaz sinyali: ileride, üst şeritte."));
            Assert.That(texts.Delivery(5, 320), Is.EqualTo("Teslimat: S5, +320 kr"));
        }

        [TestCase(DerelictRevealOutcome.IntactBioCargo, "Enkazdan çıkan: sağlam biyo kargo.")]
        [TestCase(DerelictRevealOutcome.SpoiledBioCargo, "Enkazdan çıkan: bozulmuş biyo kargo.")]
        [TestCase(DerelictRevealOutcome.SurvivingPassengers, "Enkazdan çıkan: hayatta kalan yolcular.")]
        [TestCase(DerelictRevealOutcome.SparePartsFreight, "Enkazdan çıkan: tamir kitleri.")]
        public void RevealedWreck_NamesItsContent(DerelictRevealOutcome outcome, string expected)
        {
            Assert.That(Text(BuildTexts(), TelegraphKind.WreckRevealed, (int)outcome), Is.EqualTo(expected));
        }

        [TestCase(TelegraphKind.None)]
        [TestCase(TelegraphKind.Asteroid)]
        [TestCase(TelegraphKind.AsteroidShower)]
        [TestCase(TelegraphKind.WagonDetached)]
        public void EventsWithTheirOwnWarning_AreNotTelegraphed(TelegraphKind kind)
        {
            Assert.That(Text(BuildTexts(), kind), Is.Null);
        }

        [Test]
        public void StormText_FollowsThePhase()
        {
            TelegraphTexts texts = BuildTexts();
            Assert.That(texts.Storm(StormPhase.None, 0, 0), Is.Null);
            Assert.That(texts.Storm(StormPhase.Warning, 1, 2), Is.EqualTo("Fırtına geliyor: S1 - S2"));
            Assert.That(texts.Storm(StormPhase.Active, 1, 2), Is.EqualTo("GÜNEŞ FIRTINASI: S1 - S2"));
        }

        [TestCase(GameScreen.FlightHud, true)]
        [TestCase(GameScreen.PauseMenu, true)]
        [TestCase(GameScreen.FuelRescue, true)]
        [TestCase(GameScreen.StarMapEditor, false)]
        [TestCase(GameScreen.Station, false)]
        [TestCase(GameScreen.Leaderboard, false)]
        [TestCase(GameScreen.Victory, false)]
        [TestCase(GameScreen.Intro, false)]
        [TestCase(GameScreen.StoryNote, false)]
        public void Telegraph_IsHiddenOnFullScreens(GameScreen screen, bool shown)
        {
            Assert.That(TelegraphBanner.IsShownOn(screen), Is.EqualTo(shown));
        }

        [TestCase(SystemAlertKind.FuelLow, ModuleKind.Hull, 0, "YAKIT KRİTİK: %25 altı!")]
        [TestCase(SystemAlertKind.WagonDetached, ModuleKind.Freight, -1, "VAGON KOPTU: Yük — Geri dönüp kenetle")]
        [TestCase(SystemAlertKind.WagonDestroyed, ModuleKind.Turret, -1, "VAGON PATLADI: Taret")]
        [TestCase(SystemAlertKind.WagonHealthCritical, ModuleKind.Hull, 0, "Kokpit: Can %30 altı!")]
        [TestCase(SystemAlertKind.WagonHealthCritical, ModuleKind.Thruster, 11, "#11 İtici: Can %30 altı!")]
        [TestCase(SystemAlertKind.BioCargoExpiring, ModuleKind.BioCargo, 3, "#3 Biyo: Süre 20 sn altı!")]
        [TestCase(SystemAlertKind.TurretAmmoLow, ModuleKind.Turret, 5, "#5 Taret: Mermi %20 altı!")]
        public void Alerts_KeepTheirTexts(SystemAlertKind kind, ModuleKind wagon, int index, string expected)
        {
            var alert = new SystemAlertEntry(kind, 7, wagon, index);
            Assert.That(new AlertBanners(Kinds).TextOf(in alert), Is.EqualTo(expected));
        }
    }
}
