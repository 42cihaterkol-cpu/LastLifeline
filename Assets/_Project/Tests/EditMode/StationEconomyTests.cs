using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="CreditWallet"/>, <see cref="StationPriceList"/> ve
    /// <see cref="StationServices"/> testleri: yetersiz bakiye, seferde red, dolu trende alım,
    /// kısmi yakıt ikmali, kısmi onarım, satış/hurdanın cüzdana eklenmesi ve Zero-GC.
    /// </summary>
    public class StationEconomyTests
    {
        private static ModuleSpec MakeSpec(ModuleKind kind, float maxIntegrity = 100f)
        {
            return new ModuleSpec(
                definitionId: (int)kind,
                kind: kind,
                mass: 10f,
                cargoCapacity: 10,
                maxIntegrity: maxIntegrity,
                fuelCapacity: kind == ModuleKind.FuelCryo ? 50f : 0f,
                baseDecaySeconds: kind == ModuleKind.BioCargo ? 60f : 0f);
        }

        // ------------------------------------------------------------------ CreditWallet & StationPriceList

        [TestCase(1.20f, 300, 360)]
        [TestCase(1.10f, 250, 275)]
        [TestCase(1.05f, 200, 210)]
        [TestCase(1.125f, 250, 282)]
        public void ScalePrice_IgnoresFloatErrorButStillRoundsUp(float multiplier, int basePrice, int expected)
        {
            Assert.That(StationPriceList.ScalePrice(basePrice, multiplier), Is.EqualTo(expected));
        }

        [Test]
        public void CreditWallet_DefaultStartsAt1000_NeverGoesNegative()
        {
            var wallet = new CreditWallet();
            Assert.That(wallet.Balance, Is.EqualTo(1000));

            Assert.That(wallet.TrySpend(400), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(600));

            Assert.That(wallet.TrySpend(601), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(600));

            wallet.Earn(250);
            Assert.That(wallet.Balance, Is.EqualTo(850));

            Assert.Throws<ArgumentOutOfRangeException>(() => new CreditWallet(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Earn(-1));
        }

        [Test]
        public void StationPrices_DefaultMatchesOldList_AndGivenPricesAreCharged()
        {
            for (int kind = 0; kind < StationPrices.KindCount; kind++)
            {
                bool expected = StationPriceList.TryGetBaseValue((ModuleKind)kind, out int old);
                Assert.That(StationPrices.Default.TryGetBaseValue((ModuleKind)kind, out int value), Is.EqualTo(expected));
                Assert.That(value, Is.EqualTo(old));
            }

            var prices = new StationPrices(new[] { 0, 310, 0, 0, 0, 0, 0 }, fuelPricePerUnit: 5, repairPricePerModule: 70);
            var wallet = new CreditWallet(1000);
            var rep = new ReputationModel(100f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            StationServiceStatus bought = StationServices.BuyModule(
                true, wallet, chain, rep, MakeSpec(ModuleKind.BioCargo), out DLNode<ShipModuleState> added, out int spent, prices);
            Assert.That(bought, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(spent, Is.EqualTo(310));
            Assert.That(wallet.Balance, Is.EqualTo(690));

            StationServiceStatus notSold = StationServices.BuyModule(
                true, wallet, chain, rep, MakeSpec(ModuleKind.Freight), out _, out _, prices);
            Assert.That(notSold, Is.EqualTo(StationServiceStatus.InvalidModule));

            StationServices.SellModule(true, wallet, chain, added, out int earned, out _, prices);
            Assert.That(earned, Is.EqualTo(186)); // 310'un %60'ı
            Assert.Throws<ArgumentException>(() => new StationPrices(new int[3], 2, 40));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationPrices(new int[StationPrices.KindCount], 0, 40));
        }

        [Test]
        public void StationPriceList_HasExpectedBaseValuesAndExcludesHull()
        {
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.BioCargo, out int bio), Is.True);
            Assert.That(bio, Is.EqualTo(300));
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.Passenger, out int pas), Is.True);
            Assert.That(pas, Is.EqualTo(250));
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.Freight, out int frt), Is.True);
            Assert.That(frt, Is.EqualTo(200));
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.Turret, out int tur), Is.True);
            Assert.That(tur, Is.EqualTo(350));
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.FuelCryo, out int cryo), Is.True);
            Assert.That(cryo, Is.EqualTo(300));
            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.Thruster, out int thr), Is.True);
            Assert.That(thr, Is.EqualTo(400));

            Assert.That(StationPriceList.TryGetBaseValue(ModuleKind.Hull, out int hull), Is.False);
            Assert.That(hull, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ Seferde Red (NotDocked)

        [Test]
        public void StationServices_WhenNotDocked_RejectsAllOperationsWithoutMutatingState()
        {
            var wallet = new CreditWallet(1000);
            var rep = new ReputationModel(100f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> freight = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            chain.ApplyDamage(freight, 80f); // Malfunctioning

            var flight = new ShipFlightSimulation(
                ShipFlightSpec.Default,
                new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel: 20f, maxFuel: 100f));

            Assert.That(
                StationServices.BuyModule(false, wallet, chain, rep, MakeSpec(ModuleKind.BioCargo), out DLNode<ShipModuleState> bought, out int buyCost),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(bought, Is.Null);
            Assert.That(buyCost, Is.EqualTo(0));

            Assert.That(
                StationServices.RefuelShip(false, wallet, flight, rep, out float fuelAdded, out int fuelCost),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(fuelAdded, Is.EqualTo(0f));
            Assert.That(fuelCost, Is.EqualTo(0));

            Assert.That(
                StationServices.RepairAllMalfunctioning(false, wallet, chain, rep, out int repaired, out int repairCost),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(repaired, Is.EqualTo(0));
            Assert.That(repairCost, Is.EqualTo(0));

            Assert.That(
                StationServices.SellModule(false, wallet, chain, freight, out int sellEarned, out ModuleTradeResult sellRes),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(sellEarned, Is.EqualTo(0));
            Assert.That(sellRes, Is.EqualTo(ModuleTradeResult.NotDocked));

            Assert.That(
                StationServices.ScrapModule(false, wallet, chain, freight, out int scrapEarned, out ModuleTradeResult scrapRes),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(scrapEarned, Is.EqualTo(0));
            Assert.That(scrapRes, Is.EqualTo(ModuleTradeResult.NotDocked));

            Assert.That(wallet.Balance, Is.EqualTo(1000));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(flight.State.Fuel, Is.EqualTo(20f));
        }

        // ------------------------------------------------------------------ Vagon Alımı (BuyModule)

        [Test]
        public void BuyModule_UsesBasePriceRegardlessOfReputation_AndRejectsInsufficientCredits()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var lowRep = new ReputationModel(0f); // İtibar etkisiz: PriceMultiplier = 1.0 -> BioCargo: 300
            var wallet = new CreditWallet(299);

            StationServiceStatus fail = StationServices.BuyModule(
                true, wallet, chain, lowRep, MakeSpec(ModuleKind.BioCargo), out DLNode<ShipModuleState> failNode, out int failCost);

            Assert.That(fail, Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(failNode, Is.Null);
            Assert.That(failCost, Is.EqualTo(0));
            Assert.That(wallet.Balance, Is.EqualTo(299));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));

            wallet.Earn(1); // 300
            StationServiceStatus ok = StationServices.BuyModule(
                true, wallet, chain, lowRep, MakeSpec(ModuleKind.BioCargo), out DLNode<ShipModuleState> bought, out int spent);

            Assert.That(ok, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(bought, Is.Not.Null);
            Assert.That(spent, Is.EqualTo(300));
            Assert.That(wallet.Balance, Is.EqualTo(0));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
        }

        [Test]
        public void BuyModule_WhenChainIsFull_DoesNotChargeWallet()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 1; i < ShipChain.MaxChainLength; i++)
            {
                chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            }

            Assert.That(chain.HasRoomForModule, Is.False);

            var wallet = new CreditWallet(1000);
            var rep = new ReputationModel(100f);

            StationServiceStatus status = StationServices.BuyModule(
                true, wallet, chain, rep, MakeSpec(ModuleKind.Turret), out DLNode<ShipModuleState> added, out int spent);

            Assert.That(status, Is.EqualTo(StationServiceStatus.ChainFull));
            Assert.That(added, Is.Null);
            Assert.That(spent, Is.EqualTo(0));
            Assert.That(wallet.Balance, Is.EqualTo(1000));
            Assert.That(chain.AttachedCount, Is.EqualTo(ShipChain.MaxChainLength));
        }

        // ------------------------------------------------------------------ Yakıt İkmali (RefuelShip)

        [Test]
        public void RefuelShip_SupportsFullPartialAndInsufficientCredits()
        {
            var rep = new ReputationModel(100f); // unitCost = 1
            var flight = new ShipFlightSimulation(
                ShipFlightSpec.Default,
                new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel: 50f, maxFuel: 100f));

            // 0 kredi -> InsufficientCredits
            var emptyWallet = new CreditWallet(0);
            Assert.That(
                StationServices.RefuelShip(true, emptyWallet, flight, rep, out float added0, out int spent0),
                Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(added0, Is.EqualTo(0f));
            Assert.That(spent0, Is.EqualTo(0));
            Assert.That(flight.State.Fuel, Is.EqualTo(50f));

            // 20 kredi -> 20 birim kısmi ikmal (Partial)
            var partialWallet = new CreditWallet(20);
            Assert.That(
                StationServices.RefuelShip(true, partialWallet, flight, rep, out float addedPartial, out int spentPartial),
                Is.EqualTo(StationServiceStatus.Partial));
            Assert.That(addedPartial, Is.EqualTo(20f).Within(0.001f));
            Assert.That(spentPartial, Is.EqualTo(20));
            Assert.That(partialWallet.Balance, Is.EqualTo(0));
            Assert.That(flight.State.Fuel, Is.EqualTo(70f).Within(0.001f));

            // Kalan 30 birim (itibar etkisiz -> unitCost = 1 -> 30 kredi) -> tam dolum (Success)
            var lowRep = new ReputationModel(0f);
            var fullWallet = new CreditWallet(200);
            Assert.That(
                StationServices.RefuelShip(true, fullWallet, flight, lowRep, out float addedFull, out int spentFull),
                Is.EqualTo(StationServiceStatus.Success));
            Assert.That(addedFull, Is.EqualTo(30f).Within(0.001f));
            Assert.That(spentFull, Is.EqualTo(30));
            Assert.That(fullWallet.Balance, Is.EqualTo(170));
            Assert.That(flight.State.Fuel, Is.EqualTo(100f).Within(0.001f));

            // Dolu depo -> NothingToDo
            Assert.That(
                StationServices.RefuelShip(true, fullWallet, flight, lowRep, out _, out _),
                Is.EqualTo(StationServiceStatus.NothingToDo));
        }

        // ------------------------------------------------------------------ Tümünü Onar (RepairAllMalfunctioning)

        [Test]
        public void RepairAllMalfunctioning_RepairsFrontToBackPartiallyWhenCreditsLimited()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> first = chain.AddModuleLast(MakeSpec(ModuleKind.BioCargo));
            DLNode<ShipModuleState> healthy = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            DLNode<ShipModuleState> second = chain.AddModuleLast(MakeSpec(ModuleKind.Turret));

            chain.ApplyDamage(first, 80f);  // %20 -> Malfunctioning
            chain.ApplyDamage(second, 75f); // %25 -> Malfunctioning

            var rep = new ReputationModel(100f); // 40 kredi / vagon
            var wallet = new CreditWallet(55);   // Yalnızca 1 vagon onarmaya yeter

            StationServiceStatus partial = StationServices.RepairAllMalfunctioning(
                true, wallet, chain, rep, out int repairedCount, out int spent);

            Assert.That(partial, Is.EqualTo(StationServiceStatus.Partial));
            Assert.That(repairedCount, Is.EqualTo(1));
            Assert.That(spent, Is.EqualTo(40));
            Assert.That(wallet.Balance, Is.EqualTo(15));
            Assert.That(first.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));
            Assert.That(first.Value.Integrity, Is.EqualTo(first.Value.MaxIntegrity));
            Assert.That(healthy.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));
            Assert.That(second.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));

            // Yetersiz bakiye (15 < 40) -> InsufficientCredits
            StationServiceStatus insufficient = StationServices.RepairAllMalfunctioning(
                true, wallet, chain, rep, out int rep0, out int spent0);
            Assert.That(insufficient, Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(rep0, Is.EqualTo(0));
            Assert.That(spent0, Is.EqualTo(0));

            // Kalan ikinci vagonu onar (itibar etkisiz -> taban 40 kredi) -> Success
            wallet.Earn(100); // 115
            var lowRep = new ReputationModel(0f);
            StationServiceStatus full = StationServices.RepairAllMalfunctioning(
                true, wallet, chain, lowRep, out int rep1, out int spent1);
            Assert.That(full, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(rep1, Is.EqualTo(1));
            Assert.That(spent1, Is.EqualTo(40));
            Assert.That(wallet.Balance, Is.EqualTo(75));
            Assert.That(second.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));
        }

        // ------------------------------------------------------------------ Sat / Hurda (SellModule / ScrapModule)

        [Test]
        public void SellAndScrapModule_CreditWalletAndRejectDamagedSell()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> intactBio = chain.AddModuleLast(MakeSpec(ModuleKind.BioCargo));  // taban 300 -> satış %60 = 180
            DLNode<ShipModuleState> brokenFrt = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));   // taban 200 -> hurda %15 = 30
            chain.ApplyDamage(brokenFrt, 80f); // Malfunctioning

            var wallet = new CreditWallet(100);

            // Hasarlı vagon satılamaz -> TradeRejected, bakiye ve zincir değişmez
            StationServiceStatus sellBroken = StationServices.SellModule(
                true, wallet, chain, brokenFrt, out int earned0, out ModuleTradeResult tradeRes0);
            Assert.That(sellBroken, Is.EqualTo(StationServiceStatus.TradeRejected));
            Assert.That(tradeRes0, Is.EqualTo(ModuleTradeResult.NotIntact));
            Assert.That(earned0, Is.EqualTo(0));
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(chain.AttachedCount, Is.EqualTo(3));

            // Sağlam BioCargo satılır -> +180 kredi
            StationServiceStatus sellOk = StationServices.SellModule(
                true, wallet, chain, intactBio, out int sellEarned, out ModuleTradeResult sellRes);
            Assert.That(sellOk, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(sellRes, Is.EqualTo(ModuleTradeResult.Success));
            Assert.That(sellEarned, Is.EqualTo(180));
            Assert.That(wallet.Balance, Is.EqualTo(280));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));

            // Hasarlı Freight hurdaya ayrılır -> +30 kredi
            StationServiceStatus scrapOk = StationServices.ScrapModule(
                true, wallet, chain, brokenFrt, out int scrapEarned, out ModuleTradeResult scrapRes);
            Assert.That(scrapOk, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(scrapRes, Is.EqualTo(ModuleTradeResult.Success));
            Assert.That(scrapEarned, Is.EqualTo(30));
            Assert.That(wallet.Balance, Is.EqualTo(310));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ Onaylanan satış / hurda

        private static DLNode<ShipModuleState> AddLoaded(ShipChain chain, ModuleKind kind, int load)
        {
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(MakeSpec(kind));
            chain.LoadPayload(wagon, load);
            return wagon;
        }

        [Test]
        public void SellConfirmed_WithPassengers_UnloadsThemForFreeAndSells()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddLoaded(chain, ModuleKind.Passenger, 4); // taban 250 -> satış %60 = 150
            wagon.Value.CargoValue = 500f;
            var wallet = new CreditWallet(100);

            // Onaysız satış yolcu varken hâlâ reddedilir
            StationServices.SellModule(true, wallet, chain, wagon, out _, out ModuleTradeResult unconfirmed);
            Assert.That(unconfirmed, Is.EqualTo(ModuleTradeResult.PassengersAboard));
            Assert.That(wagon.Value.CurrentLoad, Is.EqualTo(4));

            StationServiceStatus status = StationServices.SellConfirmed(
                true, wallet, chain, wagon, out int earned, out ModuleTradeResult result);

            Assert.That(status, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(result, Is.EqualTo(ModuleTradeResult.Success));
            Assert.That(earned, Is.EqualTo(150));
            Assert.That(wallet.Balance, Is.EqualTo(250));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
        }

        [Test]
        public void SellConfirmed_DamagedWagon_KeepsPassengersAndWagon()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddLoaded(chain, ModuleKind.Passenger, 4);
            chain.ApplyDamage(wagon, 80f); // Malfunctioning
            var wallet = new CreditWallet(100);

            StationServiceStatus status = StationServices.SellConfirmed(true, wallet, chain, wagon, out int earned, out _);

            Assert.That(status, Is.EqualTo(StationServiceStatus.TradeRejected));
            Assert.That(earned, Is.EqualTo(0));
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(wagon.Value.CurrentLoad, Is.EqualTo(4));
        }

        [Test]
        public void ScrapConfirmed_DamagedWagonWithPassengers_IsScrapped()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddLoaded(chain, ModuleKind.Passenger, 4); // taban 250 -> hurda %15 = 37
            chain.ApplyDamage(wagon, 80f);
            var wallet = new CreditWallet(100);

            StationServiceStatus status = StationServices.ScrapConfirmed(true, wallet, chain, wagon, out int earned, out _);

            Assert.That(status, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(earned, Is.EqualTo(37));
            Assert.That(wallet.Balance, Is.EqualTo(137));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
        }

        [Test]
        public void ConfirmedTrade_OtherCargoGoesWithTheWagon_AndPaysOnlyForTheWagon()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> sold = AddLoaded(chain, ModuleKind.Freight, 4);
            DLNode<ShipModuleState> scrapped = AddLoaded(chain, ModuleKind.Freight, 4);
            sold.Value.CargoValue = 900f;
            var wallet = new CreditWallet(0);

            StationServices.SellConfirmed(true, wallet, chain, sold, out int sellEarned, out _);
            StationServices.ScrapConfirmed(true, wallet, chain, scrapped, out int scrapEarned, out _);

            Assert.That(sellEarned, Is.EqualTo(120));
            Assert.That(scrapEarned, Is.EqualTo(30));
            Assert.That(wallet.Balance, Is.EqualTo(150));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
        }

        [Test]
        public void ConfirmedTrade_WhenRejected_LeavesPassengersAboard()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddLoaded(chain, ModuleKind.Passenger, 4);
            var wallet = new CreditWallet(100);
            var noPassengerTrade = new StationPrices(new int[StationPrices.KindCount], 2, 40);

            Assert.That(StationServices.SellConfirmed(false, wallet, chain, wagon, out _, out _),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(StationServices.ScrapConfirmed(false, wallet, chain, wagon, out _, out _),
                Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(StationServices.SellConfirmed(true, wallet, chain, wagon, out _, out _, noPassengerTrade),
                Is.EqualTo(StationServiceStatus.InvalidModule));

            Assert.That(wagon.Value.CurrentLoad, Is.EqualTo(4));
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
        }

        [TestCase(ModuleKind.BioCargo)]
        [TestCase(ModuleKind.Passenger)]
        [TestCase(ModuleKind.Freight)]
        [TestCase(ModuleKind.Turret)]
        [TestCase(ModuleKind.FuelCryo)]
        [TestCase(ModuleKind.Thruster)]
        public void SellAndScrapValue_ShownOnTheButton_IsWhatThePlayerGets(ModuleKind kind)
        {
            var prices = new StationPrices(new[] { 0, 333, 257, 201, 351, 299, 403 }, 2, 40);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> sold = chain.AddModuleLast(MakeSpec(kind));
            DLNode<ShipModuleState> scrapped = chain.AddModuleLast(MakeSpec(kind));
            var wallet = new CreditWallet(0);

            StationServices.SellConfirmed(true, wallet, chain, sold, out int sellEarned, out _, prices);
            StationServices.ScrapConfirmed(true, wallet, chain, scrapped, out int scrapEarned, out _, prices);

            Assert.That(sellEarned, Is.GreaterThan(scrapEarned));
            Assert.That(StationServices.GetSellValue(kind, prices), Is.EqualTo(sellEarned));
            Assert.That(StationServices.GetScrapValue(kind, prices), Is.EqualTo(scrapEarned));
        }

        [Test]
        public void IsIntact_IsFalse_WhenDamagedSpoiledOrPassengersLost()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = AddLoaded(chain, ModuleKind.BioCargo, 4);
            DLNode<ShipModuleState> freight = AddLoaded(chain, ModuleKind.Freight, 4);
            DLNode<ShipModuleState> passengers = AddLoaded(chain, ModuleKind.Passenger, 4);
            Assert.That(StationServices.IsIntact(in bio.Value), Is.True);
            Assert.That(StationServices.IsIntact(in freight.Value), Is.True);
            Assert.That(StationServices.IsIntact(in passengers.Value), Is.True);

            chain.TickCargoDecay(61f);
            chain.ApplyDamage(freight, 80f);
            passengers.Value.IsCriticalLost = true;

            Assert.That(bio.Value.IsSpoiled, Is.True);
            Assert.That(StationServices.IsIntact(in bio.Value), Is.False);
            Assert.That(StationServices.IsIntact(in freight.Value), Is.False);
            Assert.That(StationServices.IsIntact(in passengers.Value), Is.False);
        }

        [Test]
        public void ConfirmedTrade_ZeroGC_RejectedSellDoesNotAllocate()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddLoaded(chain, ModuleKind.Passenger, 4);
            chain.ApplyDamage(wagon, 80f);
            var wallet = new CreditWallet(100);
            StationServices.SellConfirmed(true, wallet, chain, wagon, out _, out _); // Warm-up (JIT)

            Assert.That(() =>
            {
                StationServices.SellConfirmed(true, wallet, chain, wagon, out _, out _);
                StationServices.GetSellValue(ModuleKind.Passenger);
                StationServices.GetScrapValue(ModuleKind.Passenger);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Düğme koşulları

        private static ShipFlightSimulation MakeFlight(float fuel) => new ShipFlightSimulation(
            ShipFlightSpec.Default,
            new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel, maxFuel: 100f));

        private static void AssertQuote(in ServiceQuote quote, bool needed, bool canBuy, bool partial, int cost)
        {
            Assert.That(quote.IsNeeded, Is.EqualTo(needed), "gerekli");
            Assert.That(quote.CanBuy, Is.EqualTo(canBuy), "alınabilir");
            Assert.That(quote.IsPartial, Is.EqualTo(partial), "kısmi");
            Assert.That(quote.Cost, Is.EqualTo(cost), "bedel");
        }

        // 50 eksik yakıt × 1 kr = 50 kr
        [TestCase(0, false, false, 50)]
        [TestCase(1, true, true, 1)]
        [TestCase(49, true, true, 49)]
        [TestCase(50, true, false, 50)]
        public void QuoteRefuel_ShowsWhatPressingTheButtonPays(int credits, bool canBuy, bool partial, int cost)
        {
            var rep = new ReputationModel(80f);
            ShipFlightSimulation flight = MakeFlight(50f);
            ServiceQuote quote = StationServices.QuoteRefuel(flight, credits, rep);
            AssertQuote(in quote, true, canBuy, partial, cost);

            var wallet = new CreditWallet(credits);
            StationServices.RefuelShip(true, wallet, flight, rep, out _, out int spent);
            Assert.That(spent, Is.EqualTo(canBuy ? cost : 0));
        }

        [Test]
        public void QuoteRefuel_FullTankOrNoFlight_IsNotNeeded()
        {
            var rep = new ReputationModel(80f);
            ServiceQuote full = StationServices.QuoteRefuel(MakeFlight(100f), 500, rep);
            ServiceQuote none = StationServices.QuoteRefuel(null, 500, rep);
            AssertQuote(in full, false, false, false, 0);
            AssertQuote(in none, false, false, false, 0);
        }

        // 10 eksik mermi × 1 kr
        [TestCase(0, false, false, 10)]
        [TestCase(1, true, true, 1)]
        [TestCase(9, true, true, 9)]
        [TestCase(10, true, false, 10)]
        public void QuoteAmmo_ShowsWhatPressingTheButtonPays(int credits, bool canBuy, bool partial, int cost)
        {
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> turret = chain.AddModuleLast(MakeSpec(ModuleKind.Turret));
            ServiceQuote loaded = StationServices.QuoteAmmo(chain, credits, rep);
            AssertQuote(in loaded, false, false, false, 0);

            turret.Value.ShotsFired = 10;
            ServiceQuote quote = StationServices.QuoteAmmo(chain, credits, rep);
            AssertQuote(in quote, true, canBuy, partial, cost);

            var wallet = new CreditWallet(credits);
            StationServices.RefillAmmo(true, wallet, chain, rep, out _, out int spent);
            Assert.That(spent, Is.EqualTo(canBuy ? cost : 0));
        }

        // 3 arızalı vagon × 40 kr
        [TestCase(39, 0, false, false, 120)]
        [TestCase(40, 1, true, true, 40)]
        [TestCase(119, 2, true, true, 80)]
        [TestCase(120, 3, true, false, 120)]
        public void QuoteRepair_ShowsWhatPressingTheButtonPays(int credits, int expected, bool canBuy, bool partial, int cost)
        {
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < 3; i++)
            {
                chain.ApplyDamage(chain.AddModuleLast(MakeSpec(ModuleKind.Freight)), 80f);
            }

            ServiceQuote quote = StationServices.QuoteRepair(chain, credits, rep, out int broken, out int affordable);
            AssertQuote(in quote, true, canBuy, partial, cost);
            Assert.That(broken, Is.EqualTo(3));
            Assert.That(affordable, Is.EqualTo(expected));

            var wallet = new CreditWallet(credits);
            StationServices.RepairAllMalfunctioning(true, wallet, chain, rep, out int repaired, out int spent);
            Assert.That(repaired, Is.EqualTo(expected));
            Assert.That(spent, Is.EqualTo(canBuy ? cost : 0));
        }

        [Test]
        public void QuoteRepair_HealthyTrain_IsNotNeeded()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            ServiceQuote quote = StationServices.QuoteRepair(chain, 500, new ReputationModel(80f), out int broken, out _);
            AssertQuote(in quote, false, false, false, 0);
            Assert.That(broken, Is.EqualTo(0));
        }

        [Test]
        public void CheckBuyModule_SaysWhyTheCardIsClosed_AndAgreesWithBuying()
        {
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            ModuleSpec spec = MakeSpec(ModuleKind.Freight); // 200 kr

            Assert.That(StationServices.CheckBuyModule(chain, 199, rep, ModuleKind.Freight, out int price),
                Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(price, Is.EqualTo(200));
            Assert.That(StationServices.CheckBuyModule(chain, 200, rep, ModuleKind.Freight, out _),
                Is.EqualTo(StationServiceStatus.Success));
            Assert.That(StationServices.CheckBuyModule(chain, 9999, rep, ModuleKind.Hull, out _),
                Is.EqualTo(StationServiceStatus.InvalidModule));

            var wallet = new CreditWallet(200);
            StationServices.BuyModule(true, wallet, chain, rep, in spec, out _, out int spent);
            Assert.That(spent, Is.EqualTo(price));

            while (chain.HasRoomForModule)
            {
                chain.AddModuleLast(in spec);
            }

            // Tren doluyken kredi de yetmese "tren dolu" yazılır; fiyat yine görünür
            Assert.That(StationServices.CheckBuyModule(chain, 0, rep, ModuleKind.Freight, out int fullPrice),
                Is.EqualTo(StationServiceStatus.ChainFull));
            Assert.That(fullPrice, Is.EqualTo(200));
        }

        [Test]
        public void CheckBuyRepairKit_AgreesWithBuying_UntilTheStockIsFull()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var wallet = new CreditWallet((ShipChain.MaxRepairKits + 1) * ShipChain.RepairKitPrice);
            Assert.That(StationServices.CheckBuyRepairKit(0, ShipChain.RepairKitPrice - 1),
                Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(StationServices.CheckBuyRepairKit(ShipChain.MaxRepairKits, 0),
                Is.EqualTo(StationServiceStatus.NothingToDo));

            for (int i = 0; i <= ShipChain.MaxRepairKits; i++)
            {
                StationServiceStatus shown = StationServices.CheckBuyRepairKit(chain.RepairKits, wallet.Balance);
                Assert.That(chain.TryBuyRepairKit(true, wallet), Is.EqualTo(shown));
            }

            Assert.That(chain.RepairKits, Is.EqualTo(ShipChain.MaxRepairKits));
        }

        [Test]
        public void ButtonChecks_ZeroGC_DoNotAllocateOrChangeAnything()
        {
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> turret = chain.AddModuleLast(MakeSpec(ModuleKind.Turret));
            turret.Value.ShotsFired = 10;
            chain.ApplyDamage(turret, 80f);
            ShipFlightSimulation flight = MakeFlight(50f);

            void CheckAll()
            {
                StationServices.QuoteRefuel(flight, 30, rep);
                StationServices.QuoteAmmo(chain, 5, rep);
                StationServices.QuoteRepair(chain, 500, rep, out _, out _);
                StationServices.CheckBuyModule(chain, 500, rep, ModuleKind.Freight, out _);
                StationServices.CheckBuyRepairKit(chain.RepairKits, 500);
            }

            CheckAll(); // Warm-up (JIT)
            Assert.That(() => { CheckAll(); }, Is.Not.AllocatingGCMemory());

            Assert.That(flight.State.Fuel, Is.EqualTo(50f));
            Assert.That(turret.Value.ShotsFired, Is.EqualTo(10));
            Assert.That(turret.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void StationServices_ZeroGC_DoesNotAllocate()
        {
            var wallet = new CreditWallet(10000);
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            var flight = new ShipFlightSimulation(
                ShipFlightSpec.Default,
                new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel: 50f, maxFuel: 100f));

            // Warm-up (JIT)
            StationServices.RefuelShip(true, wallet, flight, rep, out _, out _);
            chain.ApplyDamage(wagon, 80f);
            StationServices.RepairAllMalfunctioning(true, wallet, chain, rep, out _, out _);

            Assert.That(() =>
            {
                flight.Reset(new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel: 50f, maxFuel: 100f));
                StationServices.RefuelShip(true, wallet, flight, rep, out _, out _);
                chain.ApplyDamage(wagon, 80f);
                StationServices.RepairAllMalfunctioning(true, wallet, chain, rep, out _, out _);
                wallet.Earn(500);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Kokpit onarımı

        [TestCase(1f)]
        [TestCase(100000f)]
        public void Station_RepairsAnyHullDamage_AtTheNormalPrice(float damage)
        {
            var rep = new ReputationModel(80f);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            chain.ApplyDamage(wagon, 40f); // %60: vagon kuralı değişmedi, onarılmaz
            chain.ApplyDamage(chain.Hull, damage);
            Assert.That(chain.NeedsStationRepair(chain.Hull), Is.True);
            Assert.That(chain.NeedsStationRepair(wagon), Is.False);

            ServiceQuote quote = StationServices.QuoteRepair(chain, 500, rep, out int broken, out _);
            Assert.That(broken, Is.EqualTo(1));
            Assert.That(quote.Cost, Is.EqualTo(40));

            var wallet = new CreditWallet(500);
            Assert.That(StationServices.RepairAllMalfunctioning(true, wallet, chain, rep, out int repaired, out int spent),
                Is.EqualTo(StationServiceStatus.Success));
            Assert.That(repaired, Is.EqualTo(1));
            Assert.That(spent, Is.EqualTo(40));
            Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(chain.Hull.Value.MaxIntegrity));
            Assert.That(wagon.Value.Integrity, Is.EqualTo(60f).Within(0.01f));
            Assert.That(chain.NeedsStationRepair(chain.Hull), Is.False);
            Assert.That(chain.NeedsStationRepair(null), Is.False);
        }

        [Test]
        public void Station_RepairsTheHullFirst_WhenCreditsAreShort()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(MakeSpec(ModuleKind.Freight));
            chain.ApplyDamage(wagon, 80f);
            chain.ApplyDamage(chain.Hull, 100000f);
            Assert.That(StationServices.RepairAllMalfunctioning(
                true, new CreditWallet(50), chain, new ReputationModel(80f), out int repaired, out _),
                Is.EqualTo(StationServiceStatus.Partial));
            Assert.That(repaired, Is.EqualTo(1));
            Assert.That(chain.NeedsStationRepair(chain.Hull), Is.False);
            Assert.That(chain.NeedsStationRepair(wagon), Is.True);
        }

        // ------------------------------------------------------------------ Tek vagonu onar (RepairModule)

        private static ShipChain MakeBrokenTrain(params float[] damages)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < damages.Length; i++)
            {
                chain.ApplyDamage(chain.AddModuleLast(MakeSpec(ModuleKind.Freight)), damages[i]);
            }

            return chain;
        }

        [Test]
        public void RepairModule_RepairsOnlyThatWagon_AndRaisesItsEventOnce()
        {
            ShipChain chain = MakeBrokenTrain(80f, 80f, 80f);
            DLNode<ShipModuleState> middle = chain.Hull.Next.Next;
            int events = 0;
            DLNode<ShipModuleState> repaired = null;
            chain.ModuleRepaired += node =>
            {
                events++;
                repaired = node;
            };
            var wallet = new CreditWallet(100);

            Assert.That(StationServices.RepairModule(true, wallet, chain, middle, new ReputationModel(80f), out int spent),
                Is.EqualTo(StationServiceStatus.Success));
            Assert.That(spent, Is.EqualTo(40));
            Assert.That(wallet.Balance, Is.EqualTo(60));
            Assert.That(middle.Value.Integrity, Is.EqualTo(middle.Value.MaxIntegrity));
            Assert.That(chain.NeedsStationRepair(middle.Prev), Is.True);
            Assert.That(chain.NeedsStationRepair(middle.Next), Is.True);
            Assert.That(events, Is.EqualTo(1));
            Assert.That(repaired, Is.SameAs(middle));
        }

        [TestCase(0f)]
        [TestCase(33f)]
        [TestCase(80f)]
        public void RepairOneByOne_CostsTheSameAsRepairAll(float reputation)
        {
            var rep = new ReputationModel(reputation);
            var prices = new StationPrices(new[] { 0, 100, 100, 100, 100, 100, 100 }, 2, 37);
            ShipChain oneByOne = MakeBrokenTrain(80f, 10f, 75f, 90f);
            ShipChain together = MakeBrokenTrain(80f, 10f, 75f, 90f);
            int quoted = StationServices.QuoteRepair(together, 5000, rep, out _, out _, prices).Cost;

            var wallet = new CreditWallet(5000);
            int labels = 0;
            int total = 0;
            for (DLNode<ShipModuleState> n = oneByOne.Hull.Next; n != null; n = n.Next)
            {
                labels += StationServices.QuoteRepairModule(oneByOne, n, 5000, rep, prices).Cost;
                StationServices.RepairModule(true, wallet, oneByOne, n, rep, out int spent, prices);
                total += spent;
            }

            StationServices.RepairAllMalfunctioning(true, new CreditWallet(5000), together, rep, out _, out int all, prices);
            Assert.That(all, Is.GreaterThan(0));
            Assert.That(total, Is.EqualTo(all));
            Assert.That(labels, Is.EqualTo(all));
            Assert.That(quoted, Is.EqualTo(all));
            Assert.That(wallet.Balance, Is.EqualTo(5000 - all));
            Assert.That(StationServices.QuoteRepair(oneByOne, 5000, rep, out _, out _, prices).IsNeeded, Is.False);
        }

        [Test]
        public void RepairModule_TakesNoMoney_WhenItCannotRepair()
        {
            var rep = new ReputationModel(80f);
            ShipChain chain = MakeBrokenTrain(80f, 40f, 80f);
            DLNode<ShipModuleState> broken = chain.Hull.Next;
            var wallet = new CreditWallet(39);
            Assert.That(StationServices.RepairModule(true, wallet, chain, broken, rep, out int spent),
                Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(spent, Is.EqualTo(0));
            wallet.Earn(1);
            Assert.That(StationServices.RepairModule(false, wallet, chain, broken, rep, out _), Is.EqualTo(StationServiceStatus.NotDocked));

            // Arızalı sayılmayan hasar "Tümünü Onar"da da onarılmaz
            Assert.That(StationServices.RepairModule(true, wallet, chain, broken.Next, rep, out _), Is.EqualTo(StationServiceStatus.NothingToDo));

            DLNode<ShipModuleState> lost = chain.Attached.Tail;
            Assert.That(chain.TryBreakAfter(lost.Prev), Is.True);
            Assert.That(StationServices.RepairModule(true, wallet, chain, lost, rep, out _), Is.EqualTo(StationServiceStatus.InvalidModule));
            Assert.That(wallet.Balance, Is.EqualTo(40));
            Assert.That(chain.NeedsStationRepair(broken), Is.True);
        }

        [Test]
        public void RepairModule_AndItsQuote_AllocateNothing()
        {
            var rep = new ReputationModel(80f);
            ShipChain chain = MakeBrokenTrain(80f, 80f);
            var wallet = new CreditWallet(100000);
            DLNode<ShipModuleState> wagon = chain.Attached.Tail;
            Assert.That(() =>
            {
                StationServices.QuoteRepairModule(chain, wagon, wallet.Balance, rep);
                StationServices.RepairModule(true, wallet, chain, wagon, rep, out _);
                wagon.Value.Integrity = 10f;
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
