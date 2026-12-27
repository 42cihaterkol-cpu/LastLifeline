using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Genel fiyat ve oranlar: asset eski değerleri koruyor mu, sahneye bağlı mı ve her
    /// işlem ile yazı gerçekten verilen değeri mi okuyor.
    /// </summary>
    public class EconomyRulesTests
    {
        private const string AssetPath = "Assets/_Project/Data/Economy.asset";
        private const string ScenePath = "Assets/_Project/Scenes/SectorFlight.unity";
        private const int Station = 1;

        // Varsayılanların hepsinden farklı: eski sabiti okuyan işlem testte ortaya çıkar
        private static readonly EconomyRules Custom = new EconomyRules(170, 310, 50, 20, 30, 10);

        private static ShipChain BuildTrain(ModuleKind kind, out DLNode<ShipModuleState> wagon)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            wagon = chain.AddModuleLast(new ModuleSpec(1, kind, 12f, 20, 100f, 0f, 90f));
            return chain;
        }

        private static void Load(DLNode<ShipModuleState> wagon, float value, int destination)
        {
            wagon.Value.CurrentLoad = 10;
            wagon.Value.CargoValue = value;
            wagon.Value.CargoDestinationId = destination;
        }

        private static StarMap BuildMap()
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
            }

            return StarMap.CreateRing(nodes, 22f, 2.3f);
        }

        // ------------------------------------------------------------------ Asset

        [Test]
        public void Asset_KeepsTheOldValues()
        {
            EconomyDefinition asset = AssetDatabase.LoadAssetAtPath<EconomyDefinition>(AssetPath);
            Assert.That(asset != null, Is.True, AssetPath + " bulunamadı");
            AssertOldValues(asset.ToRules());
        }

        [Test]
        public void Defaults_KeepTheOldValues() => AssertOldValues(EconomyRules.Default);

        private static void AssertOldValues(EconomyRules rules)
        {
            Assert.That(rules.RepairKitPrice, Is.EqualTo(150));
            Assert.That(rules.RewindPrice, Is.EqualTo(300));
            Assert.That(rules.SellRatePercent, Is.EqualTo(60));
            Assert.That(rules.ScrapRatePercent, Is.EqualTo(15));
            Assert.That(rules.WrongStationPercent, Is.EqualTo(40));
            Assert.That(rules.WrongStationFactor, Is.EqualTo(0.4f));
            Assert.That(rules.SpoiledValueFactor, Is.EqualTo(0.25f));
        }

        [Test]
        public void DeliveryPay_ScalesMarketCargo_Bonus_AndVip()
        {
            var economy = new EconomyRules(150, 300, 60, 15, 40, 25, deliveryPayPercent: 80);
            Assert.That(EconomyRules.Default.DeliveryPayPercent, Is.EqualTo(100));
            Assert.That(StationContracts.GetReward(StationContracts.AlphaDock, ModuleKind.Freight, 450f, economy), Is.EqualTo(360f));
            Assert.That(StationContracts.GetReward(StationContracts.VegaColony, ModuleKind.Passenger, 600f, economy), Is.EqualTo(600f), "%80 x 1,25 prim");

            var market = new StationMarket(economy: economy);
            market.Open(StationContracts.AlphaDock);
            market.AddContract(
                new StationContract("Cargo_FreightTools", StationContracts.CeresOutpost),
                new CargoOffer(1, "Alet", 150f, 5f, requiredModuleKind: ModuleKind.Freight));
            Assert.That(market.Board[0].Value, Is.EqualTo(120f));

            market.SyncVip(
                true, StationContracts.AlphaDock, StationContracts.CeresOutpost, "VIP", 1.5f,
                new CargoOffer(StationMarket.VipOfferId, "Diplomat", 600f, 1.5f, 2, ModuleKind.Passenger));
            Assert.That(market.GetRow(0).Value, Is.EqualTo(720f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 60, 15, 40, 25, deliveryPayPercent: -1));
        }

        [Test]
        public void Scene_ReferencesTheAsset()
        {
            string scene = File.ReadAllText(ScenePath);
            Assert.That(scene.Contains("economy: {fileID: 11400000, guid: " + AssetDatabase.AssetPathToGUID(AssetPath)), Is.True);
        }

        [Test]
        public void ImpossibleValues_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(-1, 300, 60, 15, 40, 25));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 101, 15, 40, 25));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 60, 15, 40, -1));
        }

        // ------------------------------------------------------------------ Kurallar

        [Test]
        public void SellAndScrap_PayTheGivenRates()
        {
            int price = StationServices.GetSellValue(ModuleKind.Freight, null, new EconomyRules(0, 0, 100, 0, 0, 0));
            var wallet = new CreditWallet(0);
            ShipChain chain = BuildTrain(ModuleKind.Freight, out DLNode<ShipModuleState> wagon);
            StationServices.SellConfirmed(true, wallet, chain, wagon, out int sold, out _, null, Custom);
            chain = BuildTrain(ModuleKind.Freight, out wagon);
            StationServices.ScrapConfirmed(true, wallet, chain, wagon, out int scrapped, out _, null, Custom);

            Assert.That(sold, Is.EqualTo(price * 50 / 100));
            Assert.That(scrapped, Is.EqualTo(price * 20 / 100));
            Assert.That(StationServices.GetSellValue(ModuleKind.Freight, null, Custom), Is.EqualTo(sold));
            Assert.That(StationServices.GetScrapValue(ModuleKind.Freight, null, Custom), Is.EqualTo(scrapped));
            Assert.That(wallet.Balance, Is.EqualTo(sold + scrapped));
        }

        [Test]
        public void RepairKit_CostsTheGivenPrice()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, out _);
            var wallet = new CreditWallet(170);
            Assert.That(StationServices.CheckBuyRepairKit(0, 169, Custom), Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(StationServices.CheckBuyRepairKit(0, 170, Custom), Is.EqualTo(StationServiceStatus.Success));
            Assert.That(MarketActions.BuyRepairKit(chain, true, wallet, Custom), Does.StartWith("Tamir Kiti satın alındı (-170 kr)."));
            Assert.That(wallet.Balance, Is.EqualTo(0));
            Assert.That(MarketActions.BuyRepairKit(chain, true, wallet, Custom), Is.EqualTo("Tamir Kiti için yetersiz kredi (170 kr)."));
        }

        [Test]
        public void Rewind_CostsTheGivenPrice()
        {
            var charge = new RewindCharge(Custom.RewindPrice);
            var wallet = new CreditWallet(309);
            Assert.That(charge.TryUse(false, false, RewindCharge.MinRecords, wallet), Is.EqualTo(RewindBlock.NotEnoughCredits));
            wallet.Earn(1);
            Assert.That(charge.TryUse(false, false, RewindCharge.MinRecords, wallet), Is.EqualTo(RewindBlock.None));
            Assert.That(wallet.Balance, Is.EqualTo(0));
        }

        [Test]
        public void WrongStation_PaysTheGivenShare_AndTheTargetPaysInFull()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, out DLNode<ShipModuleState> wagon);
            Load(wagon, 200f, destination: 3);
            var reputation = new ReputationModel();
            Assert.That(TripEconomy.GetDropPay(in wagon.Value, Station, reputation, Custom), Is.EqualTo(60));
            Assert.That(TripEconomy.GetDropPay(in wagon.Value, 3, reputation, Custom), Is.EqualTo(200));

            var wallet = new CreditWallet(0);
            MarketActions.Drop(chain, wagon, wallet, reputation, Station, out int pay, Custom);
            Assert.That(pay, Is.EqualTo(60));
            Assert.That(wallet.Balance, Is.EqualTo(60));
        }

        [Test]
        public void SpoiledCargo_PaysTheGivenShare_Everywhere()
        {
            ShipChain chain = BuildTrain(ModuleKind.BioCargo, out DLNode<ShipModuleState> wagon);
            Load(wagon, 400f, destination: 2);
            wagon.Value.RemainingDecaySeconds = 0f;
            var reputation = new ReputationModel();

            TripEconomy.Estimate(chain, out float current, out float full, Custom);
            Assert.That(current, Is.EqualTo(40f).Within(0.001f));
            Assert.That(full, Is.EqualTo(400f));
            Assert.That(MarketRules.GetRewardRate(in wagon.Value, reputation, out _, Custom), Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(TripEconomy.GetDropPay(in wagon.Value, Station, reputation, Custom), Is.EqualTo(12)); // 400 x %10 x %30
            Assert.That(TripEconomy.Deliver(chain, new CreditWallet(0), reputation, 2, Custom), Is.EqualTo(40));
        }

        [TestCase(0f)] // şimdiden bozuk
        [TestCase(0.01f)] // yolda bozulacak
        public void RouteSuggestion_CountsSpoiledCargoAtTheGivenShare(float secondsLeft)
        {
            ShipChain chain = BuildTrain(ModuleKind.BioCargo, out DLNode<ShipModuleState> wagon);
            Load(wagon, 5000f, destination: 2);
            wagon.Value.RemainingDecaySeconds = secondsLeft;
            var costs = new RouteCostModel(0.1f, 0f, 0.1f, 1000f);
            var planner = new RoutePlanner(BuildMap(), Custom);

            Assert.That(planner.FindTopRoutes(Station, chain, new ReputationModel(), in costs), Is.GreaterThan(0));
            Assert.That(planner.GetSuggestion(0).Income, Is.EqualTo(500f).Within(0.01f));
        }

        // ------------------------------------------------------------------ Ekrandaki yazılar

        [Test]
        public void StationTexts_ShowTheGivenValues()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, out DLNode<ShipModuleState> wagon);
            Load(wagon, 200f, destination: 3);
            var wagons = new WagonPanelTexts(Custom);
            wagons.RefreshRows(chain, new ReputationModel(), StationPrices.Default, BuildMap(), Station);
            WagonRow row = wagons.GetRow(0);
            Assert.That(row.SellLabel, Is.EqualTo("Sat  +" + StationServices.GetSellValue(ModuleKind.Freight, null, Custom) + " kr"));
            Assert.That(row.ScrapLabel, Is.EqualTo("Hurda  +" + StationServices.GetScrapValue(ModuleKind.Freight, null, Custom) + " kr"));
            Assert.That(row.DropLabel, Is.EqualTo("Burada bırak (%30)  +60 kr"));

            var market = new MarketPanelTexts(
                new StationMarket(), new OfferLabels(), new CargoManifest<CargoLabel>(4), 4, wagons, null,
                new Texture2D[StationPrices.KindCount], Custom);
            Assert.That(market.KitPriceText, Is.EqualTo("170 kr"));
            market.RefreshRepairKit(chain, 169);
            Assert.That(market.CanBuyKit, Is.False);
            market.SetStation(StationContracts.VegaColony);
            Assert.That(market.HintText, Does.EndWith("%30."));
            market.SetStation(Station);
            Assert.That(market.HintText, Is.EqualTo("Yük almak bedava. Hedefte tam ücret, başka istasyonda %30."));
        }

        [Test]
        public void StationTexts_LookTheSame_WithTheOldValues()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, out DLNode<ShipModuleState> wagon);
            Load(wagon, 200f, destination: 3);
            var wagons = new WagonPanelTexts();
            wagons.RefreshRows(chain, new ReputationModel(), StationPrices.Default, BuildMap(), Station);
            Assert.That(wagons.GetRow(0).DropLabel, Is.EqualTo("Burada bırak (%40)  +80 kr"));
        }
    }
}
