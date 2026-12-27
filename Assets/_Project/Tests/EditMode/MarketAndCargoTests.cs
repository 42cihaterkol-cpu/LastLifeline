using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="MarketBoard"/>, <see cref="GreedyCargoLoader"/> ve
    /// <see cref="CargoDefinition"/> sınır durum, kararlılık (stability), kapasite/tip uyumu ve Zero-GC testleri.
    /// </summary>
    public class MarketAndCargoTests
    {
        // ------------------------------------------------------------------ MarketBoard: Çoklu Sütun & Kararlılık

        [Test]
        public void MarketBoard_SequentialSorts_PreserveStabilityAcrossColumns()
        {
            var board = new MarketBoard(8);
            board.TryAddOfferUnsorted(new CargoOffer(1, "Serum-B", 200f, 4f, 4, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));
            board.TryAddOfferUnsorted(new CargoOffer(2, "Steel-A", 150f, 10f, 8, ModuleKind.Freight, ColonyCrisisTag.ConstructionDrive));
            board.TryAddOfferUnsorted(new CargoOffer(3, "Serum-A", 300f, 4f, 4, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));
            board.TryAddOfferUnsorted(new CargoOffer(4, "Steel-B", 250f, 10f, 8, ModuleKind.Freight, ColonyCrisisTag.ConstructionDrive));
            board.TryAddOfferUnsorted(new CargoOffer(5, "Serum-C", 300f, 6f, 5, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));

            // Önce azalan değer, ardından kriz etiketine göre kararlı sıralama:
            // Aynı kriz etiketi içindeki azalan değer sırası ve eşit değerli tekliflerin giriş sırası (3 -> 5) korunmalıdır.
            board.SortBy(MarketSortColumn.Value, descending: true);
            board.SortBy(MarketSortColumn.CrisisTag, descending: false);

            Assert.That(board[0].OfferId, Is.EqualTo(3)); // OutbreakAlert, 300
            Assert.That(board[1].OfferId, Is.EqualTo(5)); // OutbreakAlert, 300 (3'ten sonra eklendi -> kararlı)
            Assert.That(board[2].OfferId, Is.EqualTo(1)); // OutbreakAlert, 200
            Assert.That(board[3].OfferId, Is.EqualTo(4)); // ConstructionDrive, 250
            Assert.That(board[4].OfferId, Is.EqualTo(2)); // ConstructionDrive, 150
        }

        [Test]
        public void MarketBoard_MultiColumnSort_PrimaryAndSecondaryColumns()
        {
            var board = new MarketBoard(6);
            board.TryAddOfferUnsorted(new CargoOffer(1, "A", 100f, 5f, 2, ModuleKind.Freight, ColonyCrisisTag.ConstructionDrive));
            board.TryAddOfferUnsorted(new CargoOffer(2, "B", 250f, 5f, 2, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));
            board.TryAddOfferUnsorted(new CargoOffer(3, "C", 250f, 2f, 2, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));
            board.TryAddOfferUnsorted(new CargoOffer(4, "D", 180f, 4f, 2, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert));

            board.SortBy(
                primary: MarketSortColumn.CrisisTag, primaryDescending: false,
                secondary: MarketSortColumn.Value, secondaryDescending: true);

            Assert.That(board[0].OfferId, Is.EqualTo(2)); // OutbreakAlert, 250 (2 < 3 giriş sırası korunur)
            Assert.That(board[1].OfferId, Is.EqualTo(3)); // OutbreakAlert, 250
            Assert.That(board[2].OfferId, Is.EqualTo(4)); // OutbreakAlert, 180
            Assert.That(board[3].OfferId, Is.EqualTo(1)); // ConstructionDrive, 100
        }

        [Test]
        public void MarketBoard_SingleInsert_UsesInsertionSortAndPreservesStability()
        {
            var board = new MarketBoard(5);
            board.SortBy(MarketSortColumn.Value, descending: true);

            Assert.That(board.TryAddOffer(new CargoOffer(1, "Med-1", 100f, 2f)), Is.True);
            Assert.That(board.TryAddOffer(new CargoOffer(2, "Med-2", 300f, 2f)), Is.True);
            Assert.That(board.TryAddOffer(new CargoOffer(3, "Med-3", 200f, 2f)), Is.True);
            Assert.That(board.TryAddOffer(new CargoOffer(4, "Med-4", 200f, 4f)), Is.True); // 3 ile aynı değer -> 3'ün arkasında kalmalı
            Assert.That(board.TryAddOffer(new CargoOffer(5, "Med-5", 50f, 1f)), Is.True);
            Assert.That(board.TryAddOffer(new CargoOffer(6, "Overflow", 999f, 1f)), Is.False); // Kapasite dolu

            Assert.That(board.Count, Is.EqualTo(5));
            Assert.That(board[0].OfferId, Is.EqualTo(2));
            Assert.That(board[1].OfferId, Is.EqualTo(3));
            Assert.That(board[2].OfferId, Is.EqualTo(4));
            Assert.That(board[3].OfferId, Is.EqualTo(1));
            Assert.That(board[4].OfferId, Is.EqualTo(5));
        }

        [Test]
        public void MarketBoard_ZeroGC_SortAndInsertDoNotAllocate()
        {
            var board = new MarketBoard(32);
            var sampleOffers = new CargoOffer[16];
            for (int i = 0; i < sampleOffers.Length; i++)
            {
                sampleOffers[i] = new CargoOffer(
                    i + 1,
                    "Cargo",
                    value: ((i * 37) % 100) + 50f,
                    mass: (i % 5) + 1f,
                    volume: 2,
                    requiredModuleKind: ModuleKind.Freight,
                    crisisTag: (ColonyCrisisTag)(i % 5));
            }

            var extra = new CargoOffer(99, "Extra", 120f, 3f, 2, ModuleKind.BioCargo, ColonyCrisisTag.OutbreakAlert);

            // Warm-up (JIT)
            board.Clear();
            for (int i = 0; i < sampleOffers.Length; i++)
            {
                board.TryAddOfferUnsorted(sampleOffers[i]);
            }

            board.SortBy(MarketSortColumn.CrisisTag, false, MarketSortColumn.ValuePerMass, true);
            board.TryAddOffer(in extra);

            Assert.That(() =>
            {
                board.Clear();
                for (int i = 0; i < sampleOffers.Length; i++)
                {
                    board.TryAddOfferUnsorted(sampleOffers[i]);
                }

                board.SortBy(MarketSortColumn.CrisisTag, false, MarketSortColumn.ValuePerMass, true);
                board.TryAddOffer(in extra);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ GreedyCargoLoader: Oran, Tip & Kapasite

        [Test]
        public void GreedyCargoLoader_LoadsHighestValuePerMassFirst_RespectingTypeAndCapacity()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 10, maxIntegrity: 100f, baseDecaySeconds: 60f));
            DLNode<ShipModuleState> freight = chain.AddModuleLast(new ModuleSpec(
                2, ModuleKind.Freight, mass: 18f, cargoCapacity: 12, maxIntegrity: 100f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(
                3, ModuleKind.Turret, mass: 12f, cargoCapacity: 0, maxIntegrity: 100f));

            var board = new MarketBoard(8);
            // BioCargo teklifleri (kapasite 10):
            board.TryAddOfferUnsorted(new CargoOffer(1, "LowBio", 60f, 6f, volume: 6, ModuleKind.BioCargo));      // oran: 10
            board.TryAddOfferUnsorted(new CargoOffer(2, "HighBio", 300f, 6f, volume: 6, ModuleKind.BioCargo));    // oran: 50 -> yüklenir (kalan 4)
            board.TryAddOfferUnsorted(new CargoOffer(3, "TooBigBio", 200f, 5f, volume: 5, ModuleKind.BioCargo));  // oran: 40 -> sığmaz (5 > 4)
            board.TryAddOfferUnsorted(new CargoOffer(4, "FitBio", 120f, 4f, volume: 4, ModuleKind.BioCargo));     // oran: 30 -> sığar (kalan 0)
            // Freight teklifi (kapasite 12):
            board.TryAddOfferUnsorted(new CargoOffer(5, "Ore", 240f, 8f, volume: 8, ModuleKind.Freight));         // oran: 30 -> yüklenir (kalan 4)
            // Passenger teklifi (uygun vagon yok -> atlanır):
            board.TryAddOfferUnsorted(new CargoOffer(6, "Colonists", 500f, 2f, volume: 2, ModuleKind.Passenger)); // oran: 250 -> vagon yok

            var loader = new GreedyCargoLoader(8);
            var loadedOut = new CargoOffer[8];
            GreedyLoadResult result = loader.AutoLoad(chain, board, loadedOut);

            Assert.That(result.LoadedOfferCount, Is.EqualTo(3));
            Assert.That(result.TotalLoadedUnits, Is.EqualTo(18)); // 6 + 4 + 8
            Assert.That(result.TotalLoadedValue, Is.EqualTo(660f).Within(0.001f)); // 300 + 120 + 240
            Assert.That(result.TotalLoadedMass, Is.EqualTo(18f).Within(0.001f));

            // Yüklenen teklif sırası: HighBio (50), FitBio (30) & Ore (30)
            Assert.That(loadedOut[0].OfferId, Is.EqualTo(2));
            Assert.That(loadedOut[1].OfferId, Is.EqualTo(4));
            Assert.That(loadedOut[2].OfferId, Is.EqualTo(5));

            // ShipChain.LoadPayload üzerinden HasPayload aktifleşti
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(10));
            Assert.That(bio.Value.HasPayload, Is.True);
            Assert.That(freight.Value.CurrentLoad, Is.EqualTo(8));
            Assert.That(freight.Value.HasPayload, Is.True);
            Assert.That(turret.Value.CurrentLoad, Is.EqualTo(0));

            // Yüklenen teklifler tahtadan düştü, kalanların sırası korundu
            Assert.That(board.Count, Is.EqualTo(3));
            Assert.That(board[0].OfferId, Is.EqualTo(1));
            Assert.That(board[1].OfferId, Is.EqualTo(3));
            Assert.That(board[2].OfferId, Is.EqualTo(6));
        }

        [Test]
        public void GreedyCargoLoader_SkipsMalfunctioningWagons()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> brokenBio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 10, maxIntegrity: 100f, baseDecaySeconds: 60f));
            chain.ApplyDamage(brokenBio, 75f); // %25 -> Malfunctioning

            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(new CargoOffer(1, "Vaccine", 400f, 4f, volume: 4, ModuleKind.BioCargo));

            var loader = new GreedyCargoLoader(4);
            GreedyLoadResult result = loader.AutoLoad(chain, board);

            Assert.That(result.LoadedOfferCount, Is.EqualTo(0));
            Assert.That(brokenBio.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(brokenBio.Value.HasPayload, Is.False);
        }

        [Test]
        public void LoadOffer_KeepsOneDestinationPerWagon()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 10, maxIntegrity: 100f, baseDecaySeconds: 60f));

            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(new CargoOffer(1, "A", 100f, 4f, 4, ModuleKind.BioCargo, ColonyCrisisTag.None, 3, 1));
            board.TryAddOfferUnsorted(new CargoOffer(2, "B", 100f, 4f, 4, ModuleKind.BioCargo, ColonyCrisisTag.None, 6, 1));
            board.TryAddOfferUnsorted(new CargoOffer(3, "C", 100f, 4f, 4, ModuleKind.BioCargo, ColonyCrisisTag.None, 3, 1));
            board.TryAddOfferUnsorted(new CargoOffer(4, "D", 100f, 4f, 4, ModuleKind.Passenger, ColonyCrisisTag.None, 3, 1));

            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 1), Is.EqualTo(CargoFit.Ok));
            Assert.That(bio.Value.CargoDestinationId, Is.EqualTo(3));
            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 2), Is.EqualTo(CargoFit.OtherDestination));
            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 4), Is.EqualTo(CargoFit.NoWagon));
            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 3), Is.EqualTo(CargoFit.Ok));
            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 2), Is.EqualTo(CargoFit.NoRoom));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(8));
            Assert.That(bio.Value.CargoOriginValue, Is.EqualTo(200f).Within(0.001f));
            Assert.That(board.Count, Is.EqualTo(2));
        }

        // ------------------------------------------------------------------ Seçili vagona yükleme

        private static DLNode<ShipModuleState> AddWagon(ShipChain chain, int id, ModuleKind kind, int capacity = 10)
            => chain.AddModuleLast(new ModuleSpec(
                id, kind, mass: 10f, cargoCapacity: capacity, maxIntegrity: 100f, baseDecaySeconds: 1f));

        private static CargoOffer Offer(int id, ModuleKind kind, int volume = 4, int destination = 3, int origin = 1, float value = 100f)
            => new CargoOffer(id, "Lot", value, 4f, volume, kind, ColonyCrisisTag.None, destination, origin);

        [Test]
        public void CheckWagonFit_ReportsWhyTheWagonCannotTakeTheOffer()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = AddWagon(chain, 1, ModuleKind.BioCargo);
            DLNode<ShipModuleState> broken = AddWagon(chain, 2, ModuleKind.BioCargo);
            chain.ApplyDamage(broken, 75f); // %25 -> Malfunctioning
            CargoOffer offer = Offer(1, ModuleKind.BioCargo);
            CargoOffer otherDestination = Offer(2, ModuleKind.BioCargo, destination: 6);
            CargoOffer tooBig = Offer(3, ModuleKind.BioCargo, volume: 11);
            CargoOffer exact = Offer(4, ModuleKind.BioCargo, volume: 10);
            CargoOffer freight = Offer(5, ModuleKind.Freight);

            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in offer), Is.EqualTo(CargoFit.Ok));
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in exact), Is.EqualTo(CargoFit.Ok));
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in tooBig), Is.EqualTo(CargoFit.NoRoom));
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in freight), Is.EqualTo(CargoFit.NoWagon));
            Assert.That(GreedyCargoLoader.CheckWagonFit(in broken.Value, in offer), Is.EqualTo(CargoFit.NoWagon));

            chain.LoadPayload(bio, 4);
            bio.Value.CargoDestinationId = 3;
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in offer), Is.EqualTo(CargoFit.Ok));
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in otherDestination), Is.EqualTo(CargoFit.OtherDestination));

            // Hem dolu hem başka hedefli vagonda önce yer nedeni söylenir
            chain.LoadPayload(bio, 4);
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in otherDestination), Is.EqualTo(CargoFit.NoRoom));

            chain.TickCargoDecay(5f);
            Assert.That(bio.Value.IsSpoiled, Is.True);
            Assert.That(GreedyCargoLoader.CheckWagonFit(in bio.Value, in offer), Is.EqualTo(CargoFit.NoWagon));
        }

        [Test]
        public void LoadOfferInto_UsesOnlyTheChosenWagon_AndRecordsTheLoad()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> first = AddWagon(chain, 1, ModuleKind.Freight);
            DLNode<ShipModuleState> chosen = AddWagon(chain, 2, ModuleKind.Freight);
            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(Offer(1, ModuleKind.Freight, value: 100f));
            board.TryAddOfferUnsorted(Offer(2, ModuleKind.Freight, value: 150f));

            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, chosen, board, 1), Is.EqualTo(CargoFit.Ok));
            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, chosen, board, 2), Is.EqualTo(CargoFit.Ok));

            Assert.That(first.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(chosen.Value.CurrentLoad, Is.EqualTo(8));
            Assert.That(chosen.Value.CargoValue, Is.EqualTo(250f));
            Assert.That(chosen.Value.CargoOriginValue, Is.EqualTo(250f));
            Assert.That(chosen.Value.CargoOriginId, Is.EqualTo(1));
            Assert.That(chosen.Value.CargoDestinationId, Is.EqualTo(3));
            Assert.That(board.Count, Is.EqualTo(0));
        }

        [Test]
        public void LoadOfferInto_FromAnotherStation_RestartsOnlyTheOriginShare()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddWagon(chain, 1, ModuleKind.Freight);
            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(Offer(1, ModuleKind.Freight, origin: 1, value: 100f));
            board.TryAddOfferUnsorted(Offer(2, ModuleKind.Freight, origin: 2, value: 150f));

            GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 1);
            GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 2);

            Assert.That(wagon.Value.CargoValue, Is.EqualTo(250f));
            Assert.That(wagon.Value.CargoOriginId, Is.EqualTo(2));
            Assert.That(wagon.Value.CargoOriginValue, Is.EqualTo(150f));
        }

        [Test]
        public void LoadOfferInto_WhenRejected_ChangesNothing_EvenIfAnotherWagonFits()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> empty = AddWagon(chain, 1, ModuleKind.Freight);
            DLNode<ShipModuleState> chosen = AddWagon(chain, 2, ModuleKind.Freight);
            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(Offer(1, ModuleKind.Freight));
            board.TryAddOfferUnsorted(Offer(2, ModuleKind.Freight, destination: 6));
            GreedyCargoLoader.LoadOfferInto(chain, chosen, board, 1);

            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, chosen, board, 2), Is.EqualTo(CargoFit.OtherDestination));

            Assert.That(empty.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(chosen.Value.CurrentLoad, Is.EqualTo(4));
            Assert.That(chosen.Value.CargoValue, Is.EqualTo(100f));
            Assert.That(chosen.Value.CargoDestinationId, Is.EqualTo(3));
            Assert.That(board.TryGetOffer(2, out _), Is.True);
        }

        [Test]
        public void LoadOfferInto_PassengersBoardInPlatformOrder()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddWagon(chain, 1, ModuleKind.Passenger);
            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(Offer(1, ModuleKind.Passenger));
            board.TryAddOfferUnsorted(Offer(2, ModuleKind.Passenger));
            var platform = new DockQueue(4);
            platform.Enqueue(new PassengerTicket(1, PassengerRole.Colonist, 60f));
            platform.Enqueue(new PassengerTicket(2, PassengerRole.Colonist, 60f));

            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 2, platform), Is.EqualTo(CargoFit.Waiting));
            Assert.That(wagon.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(platform.IsNext(1), Is.True);

            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 1, platform), Is.EqualTo(CargoFit.Ok));
            Assert.That(platform.IsNext(2), Is.True);
            Assert.That(GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 2, platform), Is.EqualTo(CargoFit.Ok));
            Assert.That(board.Count, Is.EqualTo(0));
        }

        [Test]
        public void LoadOfferInto_ZeroGC_DoesNotAllocate()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = AddWagon(chain, 1, ModuleKind.Freight);
            var board = new MarketBoard(4);
            CargoOffer offer = Offer(1, ModuleKind.Freight);

            // Warm-up (JIT)
            board.TryAddOfferUnsorted(offer);
            GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 1);
            chain.UnloadPayload(wagon, wagon.Value.CurrentLoad);

            Assert.That(() =>
            {
                board.TryAddOfferUnsorted(offer);
                GreedyCargoLoader.LoadOfferInto(chain, wagon, board, 1);
                chain.UnloadPayload(wagon, wagon.Value.CurrentLoad);
            }, Is.Not.AllocatingGCMemory());
        }

        private static StationContractBook Book => StationAssetTests.LoadBook();

        [Test]
        public void StationContracts_AreValid_AndSpecialtiesPayMore()
        {
            for (int station = 1; station <= StationContracts.StationCount; station++)
            {
                Assert.That(Book.GetCount(station), Is.GreaterThan(0));
                for (int i = 0; i < Book.GetCount(station); i++)
                {
                    int destination = Book.Get(station, i).DestinationNodeId;
                    Assert.That(destination, Is.GreaterThan(0));
                    Assert.That(destination, Is.LessThanOrEqualTo(StationContracts.StationCount));
                    Assert.That(destination == station, Is.False);
                }
            }

            Assert.That(StationContracts.GetReward(StationContracts.VegaColony, ModuleKind.Passenger, 200f), Is.EqualTo(250f));
            Assert.That(StationContracts.GetReward(StationContracts.HeliosBioLab, ModuleKind.BioCargo, 200f), Is.EqualTo(250f));
            Assert.That(StationContracts.GetReward(StationContracts.VegaColony, ModuleKind.BioCargo, 200f), Is.EqualTo(200f));
        }

        private static readonly string[] AllCargoKeys =
        {
            "Cargo_BioVaccine", "Cargo_BioOrgans", "Cargo_BioSeeds", "Cargo_FreightAlloy",
            "Cargo_FreightReactor", "Cargo_FreightTools", "Cargo_PassengerMedics", "Cargo_PassengerEvac",
            "Cargo_PassengerCivil", "Cargo_PassengerEngineers", "Cargo_PassengerScientists", "Cargo_PassengerBiologists",
            "Cargo_PassengerMiners", "Cargo_PassengerDiplomats", "Cargo_BioStemCells", "Cargo_BioSkin",
            "Cargo_BioBlood", "Cargo_BioEmbryos", "Cargo_BioBees", "Cargo_BioFishEggs",
            "Cargo_FreightRepairKit", "Cargo_FreightFuelCells", "Cargo_FreightWaterTanks", "Cargo_FreightMining",
            "Cargo_FreightSolar", "Cargo_FreightFood",
        };

        [Test]
        public void StationContracts_EveryStationSellsSix_AndEveryCargoIsSoldSomewhere()
        {
            Assert.That(AllCargoKeys.Length, Is.EqualTo(26));
            var sold = new bool[AllCargoKeys.Length];
            for (int station = 1; station <= StationContracts.StationCount; station++)
            {
                Assert.That(Book.GetCount(station), Is.EqualTo(6));
                for (int i = 0; i < Book.GetCount(station); i++)
                {
                    int key = Array.IndexOf(AllCargoKeys, Book.Get(station, i).CargoKey);
                    Assert.That(key, Is.GreaterThanOrEqualTo(0));
                    sold[key] = true;
                }
            }

            for (int key = 0; key < sold.Length; key++)
            {
                Assert.That(sold[key], Is.True, AllCargoKeys[key]);
            }
        }

        [Test]
        public void StationContracts_StationsKeepTheirSpecialty()
        {
            Assert.That(CountOffers(StationContracts.VegaColony, "Cargo_Passenger"), Is.GreaterThanOrEqualTo(4));
            Assert.That(CountOffers(StationContracts.HeliosBioLab, "Cargo_Bio"), Is.GreaterThanOrEqualTo(4));
            Assert.That(CountOffers(StationContracts.CeresOutpost, "Cargo_Freight"), Is.GreaterThanOrEqualTo(4));
            Assert.That(CountOffers(StationContracts.KeplerRefinery, "Cargo_Freight"), Is.GreaterThanOrEqualTo(4));
            foreach (int mixed in new[] { StationContracts.AlphaDock, StationContracts.TitanRelay })
            {
                Assert.That(CountOffers(mixed, "Cargo_Passenger"), Is.EqualTo(2));
                Assert.That(CountOffers(mixed, "Cargo_Bio"), Is.EqualTo(2));
                Assert.That(CountOffers(mixed, "Cargo_Freight"), Is.EqualTo(2));
            }
        }

        [Test]
        public void StationContracts_BioCargoNeverGoesToTheOppositeStation()
        {
            for (int station = 1; station <= StationContracts.StationCount; station++)
            {
                for (int i = 0; i < Book.GetCount(station); i++)
                {
                    StationContract contract = Book.Get(station, i);
                    if (contract.CargoKey.StartsWith("Cargo_Bio", StringComparison.Ordinal))
                    {
                        Assert.That(Math.Abs(contract.DestinationNodeId - station), Is.Not.EqualTo(3), contract.CargoKey);
                    }
                }
            }
        }

        private static int CountOffers(int station, string keyPrefix)
        {
            int count = 0;
            for (int i = 0; i < Book.GetCount(station); i++)
            {
                if (Book.Get(station, i).CargoKey.StartsWith(keyPrefix, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        [Test]
        public void GreedyCargoLoader_DoesNotLoadSameOfferTwice()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 10, maxIntegrity: 100f, baseDecaySeconds: 60f));

            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(new CargoOffer(1, "Vaccine", 400f, 4f, volume: 4, ModuleKind.BioCargo));

            var loader = new GreedyCargoLoader(4);
            loader.AutoLoad(chain, board);
            GreedyLoadResult second = loader.AutoLoad(chain, board);

            Assert.That(second.LoadedOfferCount, Is.EqualTo(0));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(4));
            Assert.That(board.Count, Is.EqualTo(0));
        }

        [Test]
        public void GreedyCargoLoader_SkipsSpoiledWagons()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 10, maxIntegrity: 100f, baseDecaySeconds: 1f));
            chain.LoadPayload(bio, 1);
            chain.TickCargoDecay(5f);

            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(new CargoOffer(1, "Vaccine", 400f, 4f, volume: 4, ModuleKind.BioCargo));

            GreedyLoadResult result = new GreedyCargoLoader(4).AutoLoad(chain, board);

            Assert.That(bio.Value.IsSpoiled, Is.True);
            Assert.That(result.LoadedOfferCount, Is.EqualTo(0));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(1));
            Assert.That(board.Count, Is.EqualTo(1));
        }

        [Test]
        public void GreedyCargoLoader_ZeroGC_AutoLoadDoesNotAllocate()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, mass: 10f, cargoCapacity: 20, maxIntegrity: 100f, baseDecaySeconds: 60f));
            DLNode<ShipModuleState> freight = chain.AddModuleLast(new ModuleSpec(
                2, ModuleKind.Freight, mass: 18f, cargoCapacity: 20, maxIntegrity: 100f));

            var board = new MarketBoard(16);
            var offers = new CargoOffer[12];
            for (int i = 0; i < offers.Length; i++)
            {
                ModuleKind kind = (i % 2 == 0) ? ModuleKind.BioCargo : ModuleKind.Freight;
                offers[i] = new CargoOffer(i + 1, "Lot", 100f + i * 25f, (i % 4) + 1f, volume: 4, kind);
                board.TryAddOfferUnsorted(offers[i]);
            }

            var loader = new GreedyCargoLoader(16);
            var loadedOut = new CargoOffer[16];

            // Warm-up (JIT)
            loader.AutoLoad(chain, board, loadedOut);
            chain.UnloadPayload(bio, bio.Value.CurrentLoad);
            chain.UnloadPayload(freight, freight.Value.CurrentLoad);

            Assert.That(() =>
            {
                board.Clear();
                for (int i = 0; i < offers.Length; i++)
                {
                    board.TryAddOfferUnsorted(offers[i]);
                }

                loader.AutoLoad(chain, board, loadedOut);
                chain.UnloadPayload(bio, bio.Value.CurrentLoad);
                chain.UnloadPayload(freight, freight.Value.CurrentLoad);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ CargoDefinition (Runtime SO -> Struct)

        [Test]
        public void CargoDefinition_ToOffer_ProducesPureStructWithoutMutatingAsset()
        {
            CargoDefinition def = ScriptableObject.CreateInstance<CargoDefinition>();
            try
            {
                CargoOffer offer = def.ToOffer(offerId: 42);
                Assert.That(offer.OfferId, Is.EqualTo(42));
                Assert.That(offer.Name, Is.EqualTo(def.DisplayName));
                Assert.That(offer.Value, Is.EqualTo(def.BaseValue));
                Assert.That(offer.Mass, Is.EqualTo(def.Mass));
                Assert.That(offer.Volume, Is.EqualTo(def.Volume));
                Assert.That(offer.RequiredModuleKind, Is.EqualTo(def.RequiredModuleKind));
                Assert.That(offer.CrisisTag, Is.EqualTo(def.CrisisTag));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
            }
        }
    }
}
