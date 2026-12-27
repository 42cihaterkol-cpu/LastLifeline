using NUnit.Framework;
using UnityEngine;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Pazar panelinin yazıları, vagon seçimi ve yükleme işlemlerinin sonuçları.
    /// </summary>
    public class MarketPanelTests
    {
        private const int Station = 1;

        /// <summary>Sahnesiz pazar: gerçek pazar, kayıt ve yazılar; peron yok.</summary>
        private sealed class Desk
        {
            public readonly StationMarket Market = new StationMarket();
            public readonly ShipChain Chain = new ShipChain(ModuleSpec.CreateHull());
            public readonly StarMap Map;
            public readonly MarketActions Actions;
            public readonly MarketPanelTexts Texts;
            private readonly WagonPanelTexts _wagons = new WagonPanelTexts();
            private readonly ReputationModel _reputation = new ReputationModel();

            public Desk(params ModuleKind[] kinds)
            {
                var nodes = new StarNode[StationContracts.StationCount];
                for (int i = 0; i < nodes.Length; i++)
                {
                    nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
                }

                Map = StarMap.CreateRing(nodes, 22f, 2.3f);
                for (int i = 0; i < kinds.Length; i++)
                {
                    Chain.AddModuleLast(new ModuleSpec(i + 1, kinds[i], 12f, 10, 100f));
                }

                var labels = new OfferLabels();
                var cargo = new CargoManifest<CargoLabel>(8);
                Actions = new MarketActions(Market, labels, cargo, null);
                Texts = new MarketPanelTexts(Market, labels, cargo, 8, _wagons, null, new Texture2D[StationPrices.KindCount]);
                Market.Open(Station);
            }

            public int WagonId(int row) => _wagons.GetRow(row).Node.Value.ModuleId;

            public void Add(int id, string name, ModuleKind kind, float value, int volume, int destination = 3)
                => Market.Board.TryAddOffer(new CargoOffer(
                    id, name, value, 2f, volume, kind, ColonyCrisisTag.FuelShortage, destination, Station, CargoRarity.Rare));

            public void Refresh()
            {
                _wagons.RefreshRows(Chain, _reputation, StationPrices.Default, Map, Station);
                Texts.Refresh(Chain, _reputation, Map);
            }
        }

        [Test]
        public void Row_ShowsTheOffer()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            desk.Refresh();

            MarketRow row = desk.Texts.GetRow(0);
            Assert.That(desk.Texts.RowCount, Is.EqualTo(1));
            Assert.That(desk.Texts.AllWagonsText, Is.EqualTo("1 yük"));
            Assert.That(row.Cell(0), Is.EqualTo("Demir"));
            Assert.That(row.Cell(1), Is.EqualTo("120 kr"));
            Assert.That(row.Cell(2), Is.EqualTo("S3"));
            Assert.That(row.Cell(3), Is.EqualTo(2f.ToString("F1")));
            Assert.That(row.Cell(4), Is.EqualTo("60"));
            Assert.That(row.Cell(5), Is.EqualTo("Yakıt Kıtlığı"));
            Assert.That(row.Cell(6), Is.EqualTo("Nadir"));
            Assert.That(row.Cell(7), Is.EqualTo("Yük x4"));
            Assert.That(row.BuyLabel, Is.EqualTo("Al"));
            Assert.That(row.CanBuy, Is.True);
        }

        [Test]
        public void VipRow_IsFirst_AndHidesTheCrisis()
        {
            var desk = new Desk(ModuleKind.Passenger);
            desk.Add(1, "Yolcular", ModuleKind.Passenger, 900f, 2);
            desk.Add(StationMarket.VipOfferId, "Vip", ModuleKind.Passenger, 100f, 1);
            desk.Refresh();
            Assert.That(desk.Texts.GetRow(0).Name, Is.EqualTo("VIP Vali"));
            Assert.That(desk.Texts.GetRow(0).Crisis, Is.Empty);
        }

        [Test]
        public void SelectedWagon_FiltersOffers_AndIsForgottenWhenSold()
        {
            var desk = new Desk(ModuleKind.Freight, ModuleKind.Turret);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            desk.Add(2, "Aşı", ModuleKind.BioCargo, 120f, 4);
            desk.Refresh();
            Assert.That(desk.Texts.RowCount, Is.EqualTo(2));
            Assert.That(desk.Texts.StripLoad(0), Is.EqualTo("0/10"));
            Assert.That(desk.Texts.StripLoad(1), Is.EqualTo("Taret"));

            desk.Texts.Select(desk.WagonId(0));
            desk.Refresh();
            Assert.That(desk.Texts.SelectedRow, Is.EqualTo(0));
            Assert.That(desk.Texts.RowCount, Is.EqualTo(1));

            desk.Texts.Select(desk.WagonId(1));
            desk.Refresh();
            Assert.That(desk.Texts.RowCount, Is.EqualTo(0));

            desk.Chain.RemoveModule(desk.Chain.Attached.Tail);
            desk.Refresh();
            Assert.That(desk.Texts.SelectedRow, Is.EqualTo(-1));
            Assert.That(desk.Texts.SelectedModuleId, Is.EqualTo(MarketRules.AllWagons));
            Assert.That(desk.Texts.RowCount, Is.EqualTo(2));
        }

        [Test]
        public void FaultyWagon_SaysSoOnlyWhenSelected()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            desk.Chain.Attached.Tail.Value.Integrity = 30f;
            desk.Refresh();
            Assert.That(desk.Texts.GetRow(0).BuyLabel, Is.EqualTo("Vagon yok"));

            desk.Texts.Select(desk.WagonId(0));
            desk.Refresh();
            Assert.That(desk.Texts.GetRow(0).BuyLabel, Is.EqualTo("Arızalı"));
            Assert.That(desk.Texts.GetRow(0).CanBuy, Is.False);
        }

        [Test]
        public void LoadOffer_NamesTheCargoInTheWagon()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            desk.Chain.Attached.Tail.Value.CurrentLoad = 2;
            desk.Chain.Attached.Tail.Value.CargoDestinationId = 3;
            desk.Refresh();
            Assert.That(desk.Actions.LoadOffer(desk.Chain, 1, MarketRules.AllWagons, desk.Map, null),
                Is.EqualTo("Demir yüklendi. Hedef: S3."));

            desk.Refresh();
            desk.Texts.Select(desk.WagonId(0));
            desk.Refresh();
            Assert.That(desk.Texts.ItemCount, Is.EqualTo(2));
            Assert.That(desk.Texts.GetItem(0).Name, Is.EqualTo("Demir"));
            Assert.That(desk.Texts.GetItem(0).Units, Is.EqualTo("4 birim"));
            Assert.That(desk.Texts.GetItem(1).Name, Is.EqualTo("Karışık yük"));
            Assert.That(desk.Texts.GetItem(1).Units, Is.EqualTo("2 birim"));
            Assert.That(desk.Texts.ItemTarget, Is.EqualTo("S3"));
        }

        [Test]
        public void LoadOffer_ExplainsWhyItFailed()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 11);
            desk.Add(2, "Aşı", ModuleKind.BioCargo, 120f, 4);
            Assert.That(desk.Actions.LoadOffer(desk.Chain, 1, MarketRules.AllWagons, desk.Map, null),
                Is.EqualTo("Yer yok: yük alınamadı."));
            Assert.That(desk.Actions.LoadOffer(desk.Chain, 2, MarketRules.AllWagons, desk.Map, null),
                Is.EqualTo("Vagon yok: yük alınamadı."));
            Assert.That(desk.Actions.LoadOffer(desk.Chain, 9, MarketRules.AllWagons, desk.Map, null), Is.Null);
        }

        [Test]
        public void AutoLoad_TellsWhatItLoaded()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            Assert.That(desk.Actions.AutoLoad(desk.Chain, null),
                Is.EqualTo("Otomatik yükleme: 1 teklif yüklendi (4 birim, 120 kr teslim ücreti)."));
            Assert.That(desk.Actions.Cargo.Count, Is.EqualTo(1));
            Assert.That(desk.Actions.Cargo[0].Label.Name, Is.EqualTo("Demir"));
            Assert.That(desk.Actions.AutoLoad(desk.Chain, null),
                Is.EqualTo("Alınabilecek yük yok: uygun vagon yok, dolu veya başka hedefe yük taşıyor."));
        }

        [Test]
        public void Drop_TellsThePay()
        {
            var desk = new Desk(ModuleKind.Freight);
            desk.Add(1, "Demir", ModuleKind.Freight, 120f, 4);
            desk.Actions.LoadOffer(desk.Chain, 1, MarketRules.AllWagons, desk.Map, null);
            var wallet = new CreditWallet(0);
            string message = MarketActions.Drop(
                desk.Chain, desk.Chain.Attached.Tail, wallet, new ReputationModel(), Station + 1, out int pay);
            Assert.That(pay, Is.GreaterThan(0));
            Assert.That(wallet.Balance, Is.EqualTo(pay));
            Assert.That(message, Is.EqualTo("Yük burada bırakıldı: +" + pay + " kr."));
        }

        [Test]
        public void RepairKit_ShowsStockAndWhyItCannotBeBought()
        {
            var desk = new Desk();
            desk.Texts.RefreshRepairKit(desk.Chain, 1000);
            int kits = desk.Chain.RepairKits;
            Assert.That(desk.Texts.KitStockText, Is.EqualTo("Stok " + kits + "/5"));
            Assert.That(desk.Texts.KitBuyLabel, Is.EqualTo("Satın al"));
            Assert.That(desk.Texts.CanBuyKit, Is.True);
            desk.Texts.RefreshRepairKit(desk.Chain, ShipChain.RepairKitPrice - 1);
            Assert.That(desk.Texts.KitBuyLabel, Is.EqualTo("Kredi yok"));

            var wallet = new CreditWallet(ShipChain.RepairKitPrice);
            Assert.That(MarketActions.BuyRepairKit(desk.Chain, true, wallet),
                Is.EqualTo("Tamir Kiti satın alındı (-150 kr). Envanter: " + (kits + 1) + "/5."));
            Assert.That(MarketActions.BuyRepairKit(desk.Chain, true, wallet),
                Is.EqualTo("Tamir Kiti için yetersiz kredi (150 kr)."));

            while (desk.Chain.TryAddRepairKit())
            {
            }

            desk.Texts.RefreshRepairKit(desk.Chain, 1000);
            Assert.That(desk.Texts.KitBuyLabel, Is.EqualTo("Dolu"));
            Assert.That(desk.Texts.CanBuyKit, Is.False);
            Assert.That(MarketActions.BuyRepairKit(desk.Chain, true, new CreditWallet(1000)),
                Is.EqualTo("Tamir kiti stoğu dolu (en fazla 5 adet)."));
        }

        [Test]
        public void Hint_TellsTheStationsBonus()
        {
            MarketPanelTexts texts = new Desk().Texts;
            texts.SetStation(StationContracts.VegaColony);
            Assert.That(texts.HintText, Is.EqualTo("Yük almak bedava. Vega yolcuları +%25 öder; hedef dışı istasyon %40."));
            texts.SetStation(StationContracts.HeliosBioLab);
            Assert.That(texts.HintText, Is.EqualTo("Yük almak bedava. Helios biyo yükü +%25 öder; hedef dışı istasyon %40."));
        }

        [TestCase(CargoFit.Ok, "Al")]
        [TestCase(CargoFit.NoRoom, "Yer yok")]
        [TestCase(CargoFit.OtherDestination, "Hedef farklı")]
        [TestCase(CargoFit.Waiting, "Sırada")]
        [TestCase(CargoFit.NoWagon, "Vagon yok")]
        public void BuyButton_ExplainsTheFit(CargoFit fit, string expected)
        {
            Assert.That(MarketPanelTexts.FitLabel(fit), Is.EqualTo(expected));
        }

        [TestCase("Cargo_BioOrgans", "Kriyo Doku Kapsülü")]
        [TestCase("Cargo_FreightTools", "Endüstri Dronları")]
        [TestCase("Cargo_PassengerMedics", "Revir Ekibi")]
        [TestCase("Baska", "yedek")]
        public void OfferNames_AreTurkish(string assetName, string expected)
        {
            Assert.That(OfferLabels.Translate(assetName, "yedek"), Is.EqualTo(expected));
        }

        [Test]
        public void ColumnTitles_SortByTheirOwnColumn()
        {
            var expected = new[]
            {
                MarketSortColumn.Name, MarketSortColumn.Value, MarketSortColumn.Destination, MarketSortColumn.Mass,
                MarketSortColumn.ValuePerMass, MarketSortColumn.CrisisTag, MarketSortColumn.Rarity,
            };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(MarketPanel.ColumnAt(i), Is.EqualTo(expected[i]));
            }
        }
    }
}
