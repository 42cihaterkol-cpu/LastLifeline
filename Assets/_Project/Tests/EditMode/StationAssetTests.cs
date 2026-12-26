using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="StationDefinition"/> asset'leri: iş listeleri koddaki eski tabloyla
    /// birebir aynı mı, sahneye bağlı mı ve <see cref="StationContractBook"/> hatalı veriyi reddediyor mu.
    /// </summary>
    public class StationAssetTests
    {
        private const string Folder = "Assets/_Project/Data/Stations/";
        private const string ScenePath = "Assets/_Project/Scenes/SectorFlight.unity";

        private static readonly string[] AssetNames =
        {
            "Station_AlphaDock", "Station_CeresOutpost", "Station_HeliosBioLab",
            "Station_KeplerRefinery", "Station_VegaColony", "Station_TitanRelay",
        };

        internal static StationDefinition[] LoadStations()
        {
            var stations = new StationDefinition[AssetNames.Length];
            for (int i = 0; i < stations.Length; i++)
            {
                stations[i] = AssetDatabase.LoadAssetAtPath<StationDefinition>(Folder + AssetNames[i] + ".asset");
                Assert.That(stations[i] != null, Is.True, AssetNames[i] + " bulunamadı");
            }

            return stations;
        }

        /// <summary>Oyunun kullandığı iş defterini gerçek asset'lerden kurar.</summary>
        internal static StationContractBook LoadBook() => StationDefinition.BuildBook(LoadStations());

        [Test]
        public void Assets_GiveSameOffersInSameOrder_AsTheOldTable()
        {
            // Koddan taşınan tablo: "yük>hedef istasyon"
            string[] expected =
            {
                "FreightTools>2,FreightFood>4,BioVaccine>3,BioSeeds>6,PassengerMedics>5,PassengerCivil>3",
                "FreightAlloy>4,FreightMining>1,FreightRepairKit>6,FreightSolar>5,BioOrgans>1,PassengerMiners>4",
                "BioOrgans>4,BioVaccine>5,BioStemCells>1,BioBlood>2,FreightWaterTanks>6,PassengerBiologists>1",
                "FreightReactor>6,FreightAlloy>5,FreightFuelCells>2,FreightWaterTanks>3,BioEmbryos>5,PassengerEngineers>1",
                "PassengerEvac>1,PassengerScientists>3,PassengerDiplomats>2,PassengerCivil>4,BioBees>6,FreightFood>1",
                "FreightSolar>1,FreightRepairKit>4,BioSkin>5,BioFishEggs>1,PassengerEvac>2,PassengerMedics>3",
            };
            StationContractBook book = LoadBook();
            for (int station = 1; station <= StationContracts.StationCount; station++)
            {
                string[] rows = expected[station - 1].Split(',');
                Assert.That(book.GetCount(station), Is.EqualTo(rows.Length));
                for (int i = 0; i < rows.Length; i++)
                {
                    StationContract contract = book.Get(station, i);
                    Assert.That(contract.CargoKey + ">" + contract.DestinationNodeId, Is.EqualTo("Cargo_" + rows[i]));
                }
            }
        }

        [Test]
        public void Assets_HaveOwnIdsAndNames()
        {
            string[] names = { "Alpha Dock", "Ceres Outpost", "Helios BioLab", "Kepler Refinery", "Vega Colony", "Titan Relay" };
            StationDefinition[] stations = LoadStations();
            for (int i = 0; i < stations.Length; i++)
            {
                Assert.That(stations[i].NodeId, Is.EqualTo(i + 1));
                Assert.That(stations[i].StationName, Is.EqualTo(names[i]));
            }
        }

        [Test]
        public void Assets_GiveSameMapPositions_AsTheOldCode()
        {
            float[] x = { -8f, -5.5f, 3.5f, 7.8f, 2.5f, -4f };
            float[] y = { 0.5f, 6f, 6.8f, 3f, -2f, -5f };
            StarNode[] nodes = StationDefinition.BuildNodes(LoadStations());
            for (int i = 0; i < nodes.Length; i++)
            {
                Assert.That(nodes[i].NodeId, Is.EqualTo(i + 1));
                Assert.That(nodes[i].MapX, Is.EqualTo(x[i]));
                Assert.That(nodes[i].MapY, Is.EqualTo(y[i]));
                Assert.That(nodes[i].HasDerelictSignal, Is.EqualTo(i == 2 || i == 4));
            }

            Assert.Throws<InvalidOperationException>(() => StationDefinition.BuildNodes(new StationDefinition[0]));
        }

        [Test]
        public void Assets_GiveTheGamePrices()
        {
            string[] files = { "CargoModuleDef", "PassengerModuleDef", "FreightModuleDef", "TurretModuleDef", "FuelCryoModuleDef", "ThrusterModuleDef" };
            var wagons = new ModuleDefinition[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                wagons[i] = AssetDatabase.LoadAssetAtPath<ModuleDefinition>("Assets/_Project/Data/" + files[i] + ".asset");
                Assert.That(wagons[i] != null, Is.True, files[i] + " bulunamadı");
            }

            // Sıra ModuleKind: kokpit, biyo, yolcu, yük, taret, yakıt, itici
            int[] expected = { 0, 450, 400, 350, 500, 450, 600 };
            StationPrices[] prices = StationDefinition.BuildPrices(LoadStations(), wagons);
            for (int station = 1; station <= StationContracts.StationCount; station++)
            {
                Assert.That(prices[station].FuelPricePerUnit, Is.EqualTo(StationPriceList.BaseFuelPricePerUnit));
                Assert.That(prices[station].RepairPricePerModule, Is.EqualTo(StationPriceList.BaseRepairPricePerModule));
                for (int kind = 0; kind < StationPrices.KindCount; kind++)
                {
                    prices[station].TryGetBaseValue((ModuleKind)kind, out int actual);
                    Assert.That(actual, Is.EqualTo(expected[kind]));
                }
            }
        }

        [Test]
        public void Scene_ReferencesAllStationAssets()
        {
            string scene = File.ReadAllText(ScenePath);
            for (int i = 0; i < AssetNames.Length; i++)
            {
                string guid = AssetDatabase.AssetPathToGUID(Folder + AssetNames[i] + ".asset");
                Assert.That(guid.Length, Is.EqualTo(32));
                Assert.That(scene.Contains(guid), Is.True, AssetNames[i] + " sahneye bağlı değil");
            }
        }

        [Test]
        public void Cargo_FreightRepairKit_HasUpdatedDisplayName()
        {
            CargoDefinition cargo = AssetDatabase.LoadAssetAtPath<CargoDefinition>(
                "Assets/_Project/Data/Cargo/Cargo_FreightRepairKit.asset");
            Assert.That(cargo != null, Is.True);
            Assert.That(cargo.DisplayName, Is.EqualTo("Yedek Parça Sandığı"));
        }

        [Test]
        public void Book_UnknownStationIsEmpty_AndBadDataIsRejected()
        {
            var book = new StationContractBook();
            Assert.That(book.GetCount(1), Is.EqualTo(0));
            Assert.That(book.GetCount(99), Is.EqualTo(0));

            var good = new[] { new StationContract("Cargo_BioBees", 2) };
            book.SetStation(1, good);
            Assert.That(book.GetCount(1), Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => book.SetStation(1, good));
            Assert.Throws<ArgumentException>(() => book.SetStation(2, good));
            Assert.Throws<ArgumentException>(() => book.SetStation(3, new[] { new StationContract("", 2) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => book.SetStation(3, new[] { new StationContract("Cargo_BioBees", 7) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => book.SetStation(0, good));
            Assert.Throws<ArgumentNullException>(() => book.SetStation(3, null));
        }
    }
}
