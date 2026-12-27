using System;
using NUnit.Framework;
using UnityEditor;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Asset'lerdeki sayılarla oyunun başı: küçük tren yalnızca açık üç istasyonla
    /// büyüyebiliyor ve ilk hattı alabiliyor mu.
    /// </summary>
    public class StartEconomyTests
    {
        private const string Data = "Assets/_Project/Data/";
        private const int Alpha = StationContracts.AlphaDock;
        private const int Ceres = StationContracts.CeresOutpost;
        private const int Titan = StationContracts.TitanRelay;

        private static T Load<T>(string name) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(Data + name + ".asset");
            Assert.That(asset != null, Is.True, name + " bulunamadı");
            return asset;
        }

        // Açık istasyonlar arasındaki yük vagonu işleri; listeler Data/Stations asset'lerindedir
        private static readonly (int From, int To, string Cargo)[] Jobs =
        {
            (Alpha, Ceres, "Cargo_FreightTools"),
            (Ceres, Alpha, "Cargo_FreightMining"),
            (Ceres, Titan, "Cargo_FreightRepairKit"),
            (Titan, Alpha, "Cargo_FreightSolar"),
        };

        [Test]
        public void Assets_HoldTheStartValues()
        {
            GameRulesDefinition rules = Load<GameRulesDefinition>("GameRules");
            Assert.That(rules.Growth, Is.EqualTo(GrowthTuning.Default));
            Assert.That(rules.Sound, Is.EqualTo(SoundTuning.Default));
            Assert.That(rules.StartingCredits, Is.EqualTo(300));
            Assert.That(rules.BrokeHelpFuel, Is.EqualTo(60f));
            Assert.That(
                rules.StartingCredits, Is.LessThan(Load<ModuleDefinition>("FreightModuleDef").BasePrice),
                "İlk seferde vagonunu kaybeden oyuncuya istasyon vagon vermeli.");
        }

        [Test]
        public void SmallTrain_BuysASecondWagon_ThenTheFirstTrack_OnTheOpenStations()
        {
            GameRulesDefinition rules = Load<GameRulesDefinition>("GameRules");
            EconomyRules economy = Load<EconomyDefinition>("Economy").ToRules();
            ShipFlightConfig flight = Load<ShipFlightConfig>("DefaultShipFlightConfig");
            ModuleDefinition turret = Load<ModuleDefinition>("TurretModuleDef");
            ModuleDefinition freight = Load<ModuleDefinition>("FreightModuleDef");
            ShipFlightSpec spec = flight.ToSpec();
            GrowthTuning tuning = rules.Growth;

            var chain = new ShipChain(flight.ToHullSpec());
            chain.AddModuleLast(turret.ToSpec(1));
            DLNode<ShipModuleState> first = chain.AddModuleLast(freight.ToSpec(2));
            chain.LoadPayload(first, tuning.StartCargoUnits);
            first.Value.CargoValue = tuning.StartCargoUnits * economy.FallbackValuePerUnit;
            first.Value.CargoDestinationId = Ceres;

            var wallet = new CreditWallet(rules.StartingCredits);
            var growth = new JourneyGrowth(in tuning, economy);
            var missions = new VictoryRules(rules.GoalStations, rules.GoalEarnings, rules.GoalOpenedStations, rules.GoalWrecks);
            var market = new StationMarket(economy: economy);
            int[] route = { Alpha, Ceres, Alpha, Titan };
            float[] legs = { 133f, 133f, 149f, 149f }; // Alpha-Ceres ve Alpha-Titan güvenli hatları
            int secondWagonLeg = 0;
            int trackLeg = 0;
            for (int leg = 1; leg <= 20 && trackLeg == 0; leg++)
            {
                int from = route[(leg - 1) % 4];
                int to = route[leg % 4];
                market.PayPercent = growth.PayPercent;
                market.Open(from);
                for (int i = 0; i < Jobs.Length; i++)
                {
                    // Oyuncu yalnızca bir sonraki durağa veya onun ardından uğrayacağı durağa giden yükü alır
                    if (Jobs[i].From == from)
                    {
                        CargoOffer cargo = Load<CargoDefinition>("Cargo/" + Jobs[i].Cargo).ToOffer(i + 1);
                        market.AddContract(new StationContract(Jobs[i].Cargo, Jobs[i].To), in cargo);
                        GreedyCargoLoader.LoadOffer(chain, market.Board, i + 1);
                    }
                }

                ShipPropulsionBonuses mass = chain.CalculatePropulsionBonuses();
                float fuel = TravelEstimator.Estimate(in spec, legs[(leg - 1) % 4], mass.TotalMass, 1f, 1f, mass.TotalFuelBurnMultiplier, out _);
                Assert.That(fuel, Is.LessThan(flight.ToHullSpec().FuelCapacity), "Küçük deponun yetmediği hat.");

                int pay = TripEconomy.Deliver(chain, wallet, new ReputationModel(), to, economy);
                if (pay > 0)
                {
                    missions.RecordDelivery(to, pay);
                }

                Assert.That(wallet.TrySpend((int)MathF.Ceiling(fuel)), Is.True, "Yakıt parası bitti, etap " + leg);
                growth.RecordArrival(chain.AttachedCount - 1, missions.AverageProgress);
                if (secondWagonLeg == 0 && wallet.Balance >= freight.BasePrice + 60)
                {
                    wallet.TrySpend(freight.BasePrice);
                    chain.AddModuleLast(freight.ToSpec(2));
                    secondWagonLeg = leg;
                }
                else if (secondWagonLeg > 0 && wallet.Balance >= economy.TrackPrice(0))
                {
                    trackLeg = leg;
                }
            }

            Assert.That(secondWagonLeg, Is.InRange(1, 5), "İkinci vagon çok geç geliyor.");
            Assert.That(trackLeg, Is.InRange(5, 16), "İlk hat çok erken veya çok geç alınıyor.");
        }
    }
}
