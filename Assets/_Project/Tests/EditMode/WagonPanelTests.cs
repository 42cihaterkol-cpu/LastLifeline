using NUnit.Framework;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. İstasyonun Vagon panelindeki yazılar, satış sorusu ve işlem sonucu cümleleri.
    /// </summary>
    public class WagonPanelTests
    {
        private const int Station = 1;

        private static StarMap BuildMap()
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
            }

            return StarMap.CreateRing(nodes, 22f, 2.3f);
        }

        private static ShipChain BuildTrain(params ModuleKind[] kinds)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < kinds.Length; i++)
            {
                chain.AddModuleLast(new ModuleSpec(i + 1, kinds[i], 12f, 20, 100f, 0f, 90f));
            }

            return chain;
        }

        private static WagonPanelTexts BuildRows(ShipChain chain)
        {
            var texts = new WagonPanelTexts();
            texts.RefreshRows(chain, new ReputationModel(), StationPrices.Default, BuildMap(), Station);
            return texts;
        }

        [Test]
        public void Rows_FollowTheTrain_WithoutTheCockpit()
        {
            WagonPanelTexts texts = BuildRows(BuildTrain(ModuleKind.BioCargo, ModuleKind.Turret, ModuleKind.FuelCryo));
            Assert.That(texts.RowCount, Is.EqualTo(3));
            Assert.That(texts.GetRow(0).Name, Is.EqualTo("1. Biyo Kargo"));
            Assert.That(texts.GetRow(1).Name, Is.EqualTo("2. Taret"));
            Assert.That(texts.GetRow(2).Name, Is.EqualTo("3. Yakıt / Kriyo"));
            Assert.That(texts.GetRow(0).Health, Is.EqualTo("%100"));

            texts.RefreshRows(null, new ReputationModel(), StationPrices.Default, BuildMap(), Station);
            Assert.That(texts.RowCount, Is.EqualTo(0));
        }

        [Test]
        public void Row_ShowsTheStationsTradeValues()
        {
            WagonRow row = BuildRows(BuildTrain(ModuleKind.Freight)).GetRow(0);
            int sell = StationServices.GetSellValue(ModuleKind.Freight);
            int scrap = StationServices.GetScrapValue(ModuleKind.Freight);
            Assert.That(row.SellLabel, Is.EqualTo("Sat  +" + sell + " kr"));
            Assert.That(row.SellConfirmLabel, Is.EqualTo("Onayla  +" + sell + " kr"));
            Assert.That(row.ScrapLabel, Is.EqualTo("Hurda  +" + scrap + " kr"));
            Assert.That(row.ScrapConfirmLabel, Is.EqualTo("Onayla  +" + scrap + " kr"));
        }

        [Test]
        public void FaultyWagon_CanOnlyBeScrapped()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            Assert.That(BuildRows(chain).GetRow(0).IsDamaged, Is.False);

            chain.Attached.Tail.Value.Integrity = 30f;
            WagonRow row = BuildRows(chain).GetRow(0);
            Assert.That(row.IsDamaged, Is.True);
            Assert.That(row.Health, Is.EqualTo("%30  (arızalı)"));
            Assert.That(row.Load, Is.EqualTo("0 / 20  (arızalı)"));
        }

        [Test]
        public void Load_WarnsAboutPassengersAndSpoiledCargo()
        {
            ShipChain chain = BuildTrain(ModuleKind.Passenger, ModuleKind.BioCargo);
            DLNode<ShipModuleState> passenger = chain.Attached.Head.Next;
            passenger.Value.CurrentLoad = 4;
            passenger.Next.Value.CurrentLoad = 5;
            passenger.Next.Value.RemainingDecaySeconds = 0f;

            WagonPanelTexts texts = BuildRows(chain);
            Assert.That(texts.GetRow(0).Load, Is.EqualTo("4 / 20  (yolcu var)"));
            Assert.That(texts.GetRow(1).Load, Is.EqualTo("5 / 20  (bozuk)"));
        }

        [Test]
        public void Target_IsShownOnlyForLoadedWagons()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            Assert.That(BuildRows(chain).GetRow(0).Target, Is.Null);

            ref ShipModuleState wagon = ref chain.Attached.Tail.Value;
            wagon.CurrentLoad = 10;
            wagon.CargoValue = 200f;
            wagon.CargoDestinationId = 4;
            WagonRow row = BuildRows(chain).GetRow(0);
            int pay = TripEconomy.GetDropPay(in wagon, Station, new ReputationModel());
            Assert.That(row.Target, Does.StartWith("Hedef: S4   Ücret: "));
            Assert.That(pay, Is.GreaterThan(0));
            Assert.That(row.DropLabel, Is.EqualTo("Burada bırak (%40)  +" + pay + " kr"));
            Assert.That(row.DropConfirmLabel, Is.EqualTo("Onayla  +" + pay + " kr"));

            wagon.CargoDestinationId = 0;
            Assert.That(BuildRows(chain).GetRow(0).Target, Does.StartWith("Hedef: her istasyon"));
        }

        [Test]
        public void ServiceButtons_AreClosedWhenNothingIsNeeded_AndPartialWhenPoor()
        {
            var texts = new WagonPanelTexts();
            ShipChain chain = BuildTrain(ModuleKind.Turret, ModuleKind.Freight);
            texts.RefreshServices(chain, null, 1000, new ReputationModel(), StationPrices.Default);
            Assert.That(texts.RefuelLabel, Is.EqualTo("Yakıt Dolu"));
            Assert.That(texts.AmmoLabel, Is.EqualTo("Cephane Dolu"));
            Assert.That(texts.RepairLabel, Is.EqualTo("Onarım Gerekmiyor"));
            Assert.That(texts.CanRefuel || texts.CanRefillAmmo || texts.CanRepair, Is.False);

            chain.Attached.Head.Next.Value.ShotsFired = 20;
            chain.Attached.Tail.Value.Integrity = 30f;
            texts.RefreshServices(chain, null, 1000, new ReputationModel(), StationPrices.Default);
            Assert.That(texts.AmmoLabel, Does.StartWith("Cephane Doldur  "));
            Assert.That(texts.RepairLabel, Does.StartWith("Tümünü Onar  "));
            Assert.That(texts.CanRefillAmmo && texts.CanRepair, Is.True);

            texts.RefreshServices(chain, null, 3, new ReputationModel(), StationPrices.Default);
            Assert.That(texts.AmmoLabel, Does.StartWith("Kısmi Cephane  "));
            texts.RefreshServices(null, null, 1000, new ReputationModel(), StationPrices.Default);
            Assert.That(texts.CanRefillAmmo || texts.CanRepair, Is.False);
        }

        [TestCase(ModuleKind.BioCargo, "Kapasite: 20 birim")]
        [TestCase(ModuleKind.Passenger, "Kapasite: 20 yolcu")]
        [TestCase(ModuleKind.Freight, "Kapasite: 20 birim")]
        [TestCase(ModuleKind.FuelCryo, "Kapasite: 150 yakıt")]
        [TestCase(ModuleKind.Thruster, "Hız bonusu: +6")]
        [TestCase(ModuleKind.Hull, "")]
        public void Card_ShowsWhatTheWagonCarries(ModuleKind kind, string expected)
        {
            Assert.That(WagonPanelTexts.CapacityText(kind, 20, 150f, 6f), Is.EqualTo(expected));
        }

        private static CargoManifest<CargoLabel> Load(ShipChain chain, params string[] names)
        {
            var manifest = new CargoManifest<CargoLabel>(16);
            for (int i = 0; i < names.Length; i++)
            {
                manifest.BeginLoading(chain);
                chain.LoadPayload(chain.Attached.Tail, 2);
                var offers = new[] { new CargoOffer(i + 1, names[i], 50f, 1f, 2, chain.Attached.Tail.Value.Kind) };
                manifest.EndLoading(chain, offers, new[] { new CargoLabel { Name = names[i] } }, 1);
            }

            return manifest;
        }

        private static string Question(ShipChain chain, CargoManifest<CargoLabel> cargo, bool scrap = false)
        {
            var window = new SellAskWindow();
            window.Open("1. Yük", in chain.Attached.Tail.Value, cargo, scrap);
            return window.QuestionText;
        }

        [Test]
        public void SellQuestion_NamesTheCargo()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            CargoManifest<CargoLabel> cargo = Load(chain, "Demir");
            Assert.That(Question(chain, cargo), Is.EqualTo("Bu vagonda Demir var. Satarsan yük de gider."));
            Assert.That(Question(chain, cargo, scrap: true), Is.EqualTo("Bu vagonda Demir var. Hurdaya ayırırsan yük de gider."));
        }

        [Test]
        public void SellQuestion_ListsEachCargoOnce_AndCountsTheRest()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            Assert.That(Question(chain, Load(chain, "Demir", "Demir", "Bakır")),
                Is.EqualTo("Bu vagonda Demir, Bakır var. Satarsan yük de gider."));

            chain = BuildTrain(ModuleKind.Freight);
            Assert.That(Question(chain, Load(chain, "Demir", "Bakır", "Cam", "Kum")),
                Is.EqualTo("Bu vagonda Demir, Bakır ve 2 yük daha var. Satarsan yük de gider."));
        }

        [TestCase(ModuleKind.Passenger, "yolcular")]
        [TestCase(ModuleKind.BioCargo, "biyo yük")]
        [TestCase(ModuleKind.Freight, "karışık yük")]
        public void SellQuestion_DescribesUnnamedCargo(ModuleKind kind, string expected)
        {
            ShipChain chain = BuildTrain(kind);
            chain.Attached.Tail.Value.CurrentLoad = 5;
            Assert.That(Question(chain, new CargoManifest<CargoLabel>(16)),
                Is.EqualTo("Bu vagonda " + expected + " var. Satarsan yük de gider."));
        }

        [Test]
        public void SellQuestion_KeepsItsButtons_AndClosesOnCancel()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            var cargo = new CargoManifest<CargoLabel>(16);
            var window = new SellAskWindow();
            Assert.That(window.IsOpen, Is.False);

            window.Open("1. Yük", in chain.Attached.Tail.Value, cargo, false);
            Assert.That(window.IsOpen, Is.True);
            Assert.That(window.ModuleId, Is.EqualTo(chain.Attached.Tail.Value.ModuleId));
            Assert.That(window.TitleText, Is.EqualTo("1. Yük"));
            Assert.That(window.ConfirmText, Is.EqualTo("YİNE DE SAT"));

            window.Open("1. Yük", in chain.Attached.Tail.Value, cargo, true);
            Assert.That(window.ConfirmText, Is.EqualTo("YİNE DE AYIR"));
            window.Close();
            Assert.That(window.IsOpen, Is.False);
        }

        [Test]
        public void Messages_TellWhatHappened()
        {
            const StationServiceStatus Ok = StationServiceStatus.Success;
            Assert.That(WagonMessages.Trade(Ok, ModuleTradeResult.Success, false, 90), Is.EqualTo("Vagon satıldı (+90 kr)."));
            Assert.That(WagonMessages.Trade(Ok, ModuleTradeResult.Success, true, 40), Is.EqualTo("Vagon hurdaya ayrıldı (+40 kr)."));
            Assert.That(WagonMessages.Trade(StationServiceStatus.InvalidModule, ModuleTradeResult.NotIntact, false, 0),
                Is.EqualTo("Hasarlı/bozuk vagon satılamaz; Hurda kullanın."));
            Assert.That(WagonMessages.Buy(Ok, "Taret", 300), Is.EqualTo("Taret satın alındı (-300 kr)."));
            Assert.That(WagonMessages.Refuel(Ok, 40.4f, 80), Is.EqualTo("Depo tamamen dolduruldu (+40 yakıt, -80 kr)."));
            Assert.That(WagonMessages.Refuel(StationServiceStatus.Partial, 5f, 10), Is.EqualTo("Kısmi yakıt ikmali (+5 yakıt, -10 kr)."));
            Assert.That(WagonMessages.Ammo(Ok, 12, 24), Is.EqualTo("Cephane: +12 mermi, -24 kr"));
            Assert.That(WagonMessages.Repair(StationServiceStatus.Partial, 1, 60), Is.EqualTo("Kısmi onarım: 1 vagon onarıldı (-60 kr)."));
            Assert.That(WagonMessages.TacticalOrder(0), Is.EqualTo("Vagonlar dizildi: hepsi taret menzilinde."));
            Assert.That(WagonMessages.TacticalOrder(2), Is.EqualTo("Vagonlar dizildi: 2 vagon taret menzili dışında."));
        }

        [Test]
        public void RepairButton_NamesTheHull()
        {
            var texts = new WagonPanelTexts();
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            chain.ApplyDamage(chain.Hull, 5f);
            texts.RefreshServices(chain, null, 1000, new ReputationModel(80f), StationPrices.Default);
            Assert.That(texts.RepairLabel, Is.EqualTo("Kokpiti Onar  40 kr"));
            Assert.That(texts.CanRepair, Is.True);

            chain.Attached.Tail.Value.Integrity = chain.Attached.Tail.Value.MaxIntegrity * 0.2f;
            texts.RefreshServices(chain, null, 1000, new ReputationModel(80f), StationPrices.Default);
            Assert.That(texts.RepairLabel, Is.EqualTo("Tümünü Onar  80 kr"));

            Assert.That(WagonMessages.Repair(StationServiceStatus.Success, 1, 40, 30, true), Is.EqualTo("Kokpit onarıldı (-40 kr)."));
            Assert.That(WagonMessages.Repair(StationServiceStatus.Success, 3, 120, 30, true),
                Is.EqualTo("Kokpit ve 2 vagon onarıldı (-120 kr)."));
            Assert.That(WagonMessages.Repair(StationServiceStatus.Partial, 1, 40, 30, true),
                Is.EqualTo("Kısmi onarım: Kokpit onarıldı (-40 kr)."));
            Assert.That(WagonMessages.Repair(StationServiceStatus.Success, 2, 80), Is.EqualTo("2 arızalı vagon onarıldı (-80 kr)."));
        }

        [Test]
        public void RowRepairButton_ShowsThePrice_AndIsClosedForHealthyWagonsOrShortCredits()
        {
            var reputation = new ReputationModel(80f);
            ShipChain chain = BuildTrain(ModuleKind.Freight, ModuleKind.Turret, ModuleKind.BioCargo);
            chain.ApplyDamage(chain.Hull.Next, 80f);
            chain.ApplyDamage(chain.Hull.Next.Next, 40f);
            WagonPanelTexts texts = BuildRows(chain);

            texts.RefreshRowRepairs(chain, 40, reputation, StationPrices.Default);
            Assert.That(texts.GetRow(0).RepairLabel, Is.EqualTo("Onar  40 kr"));
            Assert.That(texts.GetRow(0).CanRepair, Is.True);
            Assert.That(texts.GetRow(1).CanRepair, Is.False, "Arızalı olmayan vagonda düğme kapalı olmalı.");
            Assert.That(texts.GetRow(2).CanRepair, Is.False);
            Assert.That(texts.GetRow(2).RepairLabel, Is.EqualTo("Onarım Yok"));

            texts.RefreshRowRepairs(chain, 39, reputation, StationPrices.Default);
            Assert.That(texts.GetRow(0).RepairLabel, Is.EqualTo("Onar  40 kr"), "Para yetmese de ücret görünmeli.");
            Assert.That(texts.GetRow(0).CanRepair, Is.False);
        }

        [TestCase(1330f)]
        [TestCase(1000f)]
        public void RowButtons_StayInTheRow_AndDoNotOverlap(float width)
        {
            var row = new WagonRowLayout(width);
            Assert.That(row.HealthX, Is.GreaterThanOrEqualTo(row.NameX + row.NameWidth));
            Assert.That(row.UpX, Is.GreaterThan(row.HealthX + row.HealthWidth));
            Assert.That(row.HealthWidth, Is.GreaterThan(width * 0.13f), "\"%30  (arızalı)\" sığmalı.");
            Assert.That(row.DownX, Is.GreaterThan(row.UpX + WagonRowLayout.ArrowWidth));
            Assert.That(row.RepairX, Is.GreaterThan(row.DownX + WagonRowLayout.ArrowWidth));
            Assert.That(row.SellX, Is.GreaterThan(row.RepairX + row.RepairWidth));
            Assert.That(row.ScrapX, Is.GreaterThan(row.SellX + row.TradeWidth));
            Assert.That(row.ScrapX + row.TradeWidth, Is.LessThan(width));
        }

        [Test]
        public void RepairOneMessages_TellWhatHappened()
        {
            Assert.That(WagonMessages.RepairOne(StationServiceStatus.Success, "Taret vagonu", 40),
                Is.EqualTo("Taret vagonu onarıldı (-40 kr)."));
            Assert.That(WagonMessages.RepairOne(StationServiceStatus.InsufficientCredits, "Taret vagonu", 0),
                Is.EqualTo("Onarım için yetersiz kredi."));
        }
    }
}
