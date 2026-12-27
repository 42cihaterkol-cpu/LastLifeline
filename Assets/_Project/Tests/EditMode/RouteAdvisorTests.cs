using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="RouteAdvisor"/>: yüke göre öneri, sıradaki öneri, fırtına, yakıt
    /// uyarısı ve Zero-GC. Harita 6 istasyonlu güvenli halka ve 1-3 arasında kestirmedir.
    /// </summary>
    public sealed class RouteAdvisorTests
    {
        private const float StormFactor = 8f;

        // 100 birimlik etap: 10 sn, 10 yakıt, 10 kr
        private static readonly RouteCostModel Costs = new RouteCostModel(0.1f, 0f, 1f, 100f);

        private RoutePlan _plan;
        private RouteEditHistory _history;
        private RouteDraft _draft;
        private RouteAdvisor _advisor;
        private ReputationModel _reputation;
        private ShipChain _chain;
        private StormField _storm;

        [SetUp]
        public void SetUp()
        {
            var map = new StarMap(6, 14);
            for (int i = 1; i <= 6; i++)
            {
                // Düzgün altıgen: fırtına alanı istasyonların gerçek yerine bakar
                float angle = i * MathF.PI / 3f;
                map.AddNode(new StarNode(i, "S" + i, 8f * MathF.Cos(angle), 8f * MathF.Sin(angle)));
            }

            for (int i = 1; i <= 6; i++)
            {
                AddBoth(map, i, (i % 6) + 1, RouteEdgeKind.Safe, 100f, 1f);
            }

            AddBoth(map, 1, 3, RouteEdgeKind.Shortcut, 150f, 2.3f);

            // Yalnızca 1-2 hattına değen alan
            _storm = new StormField(map, null, 2f, 0f);
            map.TryGetNode(1, out StarNode one);
            map.TryGetNode(2, out StarNode two);
            float x = (one.MapX + two.MapX) * 0.5f;
            float y = (one.MapY + two.MapY) * 0.5f;
            _storm.Restore(x, y, x, y);

            _plan = new RoutePlan(map, startNodeId: 1);
            _history = new RouteEditHistory(8);
            _draft = new RouteDraft(_plan, _history);
            _advisor = new RouteAdvisor(_plan, _draft, _history, new RoutePlanner(map), StormFactor);
            _reputation = new ReputationModel(100f);
            _chain = new ShipChain(ModuleSpec.CreateHull());
        }

        private static void AddBoth(StarMap map, int a, int b, RouteEdgeKind kind, float distance, float hazard)
        {
            map.AddEdge(new RouteEdge((a * 1000) + b, a, b, kind, distance, hazard));
            map.AddEdge(new RouteEdge((b * 1000) + a, b, a, kind, distance, hazard));
        }

        private void AddLoad(int destination, float value)
        {
            var node = _chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 20f, 30, 140f));
            _chain.LoadPayload(node, 10);
            node.Value.CargoValue = value;
            node.Value.CargoDestinationId = destination;
        }

        private RouteAdviceResult Suggest() => _advisor.Suggest(_chain, _reputation, in Costs);

        private void AssertRoute(params int[] stops)
        {
            Assert.That(_plan.StopCount, Is.EqualTo(stops.Length));
            for (int i = 0; i < stops.Length; i++)
            {
                Assert.That(_plan.GetStopAt(i), Is.EqualTo(stops[i]), "durak " + i);
            }
        }

        // ------------------------------------------------------------------ Öneri

        [Test]
        public void Suggest_WithCargo_GoesToTheCargosDestination()
        {
            AddLoad(destination: 2, value: 500f);

            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));

            AssertRoute(1, 2);
            Assert.That(_advisor.IsForCargo, Is.True);
            Assert.That(_advisor.IsShown, Is.True);
            Assert.That(_advisor.Rank, Is.EqualTo(0));
            Assert.That(_advisor.Suggestion.Income, Is.GreaterThan(0f));
            Assert.That(_advisor.Suggestion.FuelCost, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void Suggest_EmptyTrain_OffersCheapTrips_AndWalksThroughThem()
        {
            Suggest();
            Assert.That(_advisor.IsForCargo, Is.False);
            Assert.That(_advisor.Count, Is.GreaterThan(1));
            int count = _advisor.Count;
            int first = RouteAdvisor.HashOf(_plan);

            for (int rank = 1; rank < count; rank++)
            {
                Suggest();
                Assert.That(_advisor.Rank, Is.EqualTo(rank));
                Assert.That(RouteAdvisor.HashOf(_plan), Is.Not.EqualTo(first));
            }

            Suggest(); // sonuncudan sonra başa döner
            Assert.That(_advisor.Rank, Is.EqualTo(0));
            Assert.That(RouteAdvisor.HashOf(_plan), Is.EqualTo(first));
        }

        [Test]
        public void Suggest_CargoWithoutDestination_CountsAsEmptyTrain()
        {
            AddLoad(destination: 0, value: 500f);
            Suggest();
            Assert.That(_advisor.IsForCargo, Is.False);
        }

        [Test]
        public void Suggest_ReplacesTheRouteInOneUndoStep_AndClearsTheSelection()
        {
            AddLoad(destination: 2, value: 500f);
            _draft.Toggle(5);
            _draft.Plan(RouteEdgeKind.Safe);
            AssertRoute(1, 6, 5);
            _draft.Toggle(4);

            Suggest();
            AssertRoute(1, 2);
            Assert.That(_draft.Count, Is.EqualTo(0));

            _draft.Undo();
            AssertRoute(1, 6, 5);
            Assert.That(_advisor.IsShown, Is.False);
        }

        [Test]
        public void Suggest_SameSingleSuggestion_DoesNotFillTheHistory()
        {
            AddLoad(destination: 2, value: 500f);
            Suggest();
            Assert.That(_advisor.Count, Is.EqualTo(1));

            Suggest();
            Assert.That(_history.UndoCount, Is.EqualTo(1));
            AssertRoute(1, 2);
        }

        [Test]
        public void Suggest_WhenTheCargosDestinationChanges_UpdatesTheRoute_InOneUndoStep()
        {
            AddLoad(destination: 2, value: 500f);
            Suggest();
            AssertRoute(1, 2);

            _chain.Attached.Tail.Value.CargoDestinationId = 6;
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));
            Assert.That(_advisor.Count, Is.EqualTo(1));
            AssertRoute(1, 6);
            Assert.That(_advisor.IsShown, Is.True);
            Assert.That(_history.UndoCount, Is.EqualTo(2));

            Suggest(); // hedef aynı kaldı: geçmişe yeni adım eklenmez
            Assert.That(_history.UndoCount, Is.EqualTo(2));

            _draft.Undo();
            AssertRoute(1, 2);
        }

        [Test]
        public void Suggest_WhenTheCargosDestinationChanges_UpdatesALongRoute_AndBack()
        {
            AddLoad(destination: 4, value: 900f);
            Suggest();
            int stops = _plan.StopCount;

            _chain.Attached.Tail.Value.CargoDestinationId = 5;
            Suggest();
            Assert.That(_plan.GetStopAt(_plan.StopCount - 1), Is.EqualTo(5));

            _chain.Attached.Tail.Value.CargoDestinationId = 4;
            Suggest();
            Assert.That(_plan.StopCount, Is.EqualTo(stops));
            Assert.That(_plan.GetStopAt(stops - 1), Is.EqualTo(4));
        }

        [Test]
        public void Suggest_StartsOver_AfterTheRouteChangesOrIsForgotten()
        {
            Suggest();
            Suggest();
            Assert.That(_advisor.Rank, Is.EqualTo(1));
            _draft.Clear();
            Suggest();
            Assert.That(_advisor.Rank, Is.EqualTo(0));

            Suggest();
            _advisor.Forget();
            Suggest();
            Assert.That(_advisor.Rank, Is.EqualTo(0));
        }

        [Test]
        public void Suggest_WhenNothingFits_SaysWhy_AndKeepsTheRoute()
        {
            var tinyTank = new RouteCostModel(0.1f, 0f, 1f, 5f);
            Assert.That(_advisor.Suggest(_chain, _reputation, in tinyTank), Is.EqualTo(RouteAdviceResult.TankTooSmall));

            AddLoad(destination: 2, value: 1f); // gelir yakıtı karşılamaz
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.NoProfitableRoute));
            AssertRoute(1);
            Assert.That(_history.CanUndo, Is.False);
            Assert.That(_advisor.IsShown, Is.False);
        }

        // ------------------------------------------------------------------ Fırtına

        [Test]
        public void Storm_SuggestionGoesAround_AndReturnsWhenItEnds()
        {
            AddLoad(destination: 3, value: 900f);
            Suggest();
            AssertRoute(1, 2, 3);

            _advisor.SetStorm(_storm);
            Assert.That(_advisor.IsShown, Is.False, "Eski öneri geçersiz sayılmalı");
            Suggest();
            AssertRoute(1, 3); // güvenli yol fırtınalı: kestirme

            _advisor.ClearStorm();
            Suggest();
            AssertRoute(1, 2, 3);
        }

        [Test]
        public void Storm_WhenGoingAroundLosesMoney_SuggestsTheStormyLine_AndStormStays()
        {
            // 1 -> 2 doğrudan 10 kr yakıt; dolaşmak en az 25 kr
            AddLoad(destination: 2, value: 15f);
            _advisor.SetStorm(_storm);

            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));
            AssertRoute(1, 2);

            // İkinci arama fırtınayı kalıcı olarak kaldırmamalı
            _advisor.Forget();
            _chain = new ShipChain(ModuleSpec.CreateHull());
            AddLoad(destination: 3, value: 900f);
            Suggest();
            AssertRoute(1, 3);
        }

        // ------------------------------------------------------------------ Yakıt

        [Test]
        public void FuelWarning_StopsTheFirstTry_AndLetsTheSecondGo()
        {
            Assert.That(_advisor.ShouldWarnFuel(needed: 50f, tank: 50f, now: 10f), Is.False);
            Assert.That(_advisor.ShouldWarnFuel(50f, 49f, 10f), Is.True);
            Assert.That(_advisor.ShouldWarnFuel(50f, 49f, 11f), Is.False);
            Assert.That(_advisor.ShouldWarnFuel(50f, 49f, 10f + RouteAdvisor.FuelWarningSeconds), Is.False);
        }

        [Test]
        public void FuelWarning_ComesBack_AfterTheTimeIsUpOrAfterDeparture()
        {
            _advisor.ShouldWarnFuel(50f, 49f, 10f);
            Assert.That(_advisor.ShouldWarnFuel(50f, 49f, 10.1f + RouteAdvisor.FuelWarningSeconds), Is.True);

            _advisor.ResetFuelWarning();
            Assert.That(_advisor.ShouldWarnFuel(50f, 49f, 15f), Is.True);
        }

        [TestCase(101f, 101f, 101f, RouteFuelVerdict.LegTooLong)]
        [TestCase(100f, 61f, 161f, RouteFuelVerdict.NotEnoughForFirstLeg)]
        [TestCase(100f, 60f, 160f, RouteFuelVerdict.RefuelOnTheWay)]
        [TestCase(40f, 20f, 60f, RouteFuelVerdict.Enough)]
        public void CheckFuel_NamesTheWorstProblem(float longest, float first, float total, RouteFuelVerdict expected)
        {
            Assert.That(RouteAdvisor.CheckFuel(longest, first, total, tank: 60f, capacity: 100f), Is.EqualTo(expected));
        }

        [TestCase("AlphaDock")]
        [TestCase("CeresOutpost")]
        [TestCase("HeliosBioLab")]
        [TestCase("KeplerRefinery")]
        [TestCase("VegaColony")]
        [TestCase("TitanRelay")]
        public void SuggestionFuelCost_EqualsTheStationsPumpPrice(string station)
        {
            StationDefinition asset = AssetDatabase.LoadAssetAtPath<StationDefinition>(
                "Assets/_Project/Data/Stations/Station_" + station + ".asset");
            Assert.That(asset != null, Is.True, station + " bulunamadı");
            Assert.That(asset.FuelPricePerUnit, Is.EqualTo(1));

            // Öneri 100 birimlik tek etap: 10 yakıt
            AddLoad(destination: 2, value: 500f);
            RouteCostModel costs = RouteAdvisor.BuildCosts(10f, 10f, 20f, 100f, asset.FuelPricePerUnit);
            Assert.That(_advisor.Suggest(_chain, _reputation, in costs), Is.EqualTo(RouteAdviceResult.Shown));

            // Aynı 10 yakıtın istasyondaki bedeli
            var flight = new ShipFlightSimulation(
                ShipFlightSpec.Default, new ShipFlightState(FlightVector2.Zero, FlightVector2.Zero, 0f, 0f, fuel: 90f, maxFuel: 100f));
            var prices = new StationPrices(new int[StationPrices.KindCount], asset.FuelPricePerUnit, 40);
            Assert.That(_advisor.Suggestion.FuelCost,
                Is.EqualTo((float)StationServices.GetRefuelCost(flight, _reputation, prices)).Within(0.01f));
        }

        [Test]
        public void BuildCosts_MatchesTheFlightEstimate_AtAnyDistance()
        {
            ShipFlightSpec spec = ShipFlightSpec.Default;
            float fuel = TravelEstimator.Estimate(in spec, RouteAdvisor.SampleDistance, 60f, 1.2f, 1.1f, 1.3f, out float seconds);
            TravelEstimator.Estimate(in spec, RouteAdvisor.SampleDistance * 2f, 60f, 1.2f, 1.1f, 1.3f, out float doubleSeconds);
            RouteCostModel costs = RouteAdvisor.BuildCosts(fuel, seconds, doubleSeconds, 80f, 3f);

            float expected = TravelEstimator.Estimate(in spec, 317f, 60f, 1.2f, 1.1f, 1.3f, out float expectedSeconds);
            Assert.That(costs.LegSeconds(317f), Is.EqualTo(expectedSeconds).Within(0.01f));
            Assert.That(costs.LegFuel(317f), Is.EqualTo(expected).Within(0.01f));
            Assert.That(costs.TankCapacity, Is.EqualTo(80f));
            Assert.That(costs.FuelPrice, Is.EqualTo(3f));
        }

        [Test]
        public void ZeroGC_ChecksDoNotAllocate()
        {
            Suggest();

            void Check()
            {
                _ = _advisor.IsShown;
                RouteAdvisor.HashOf(_plan);
                RouteAdvisor.CheckFuel(50f, 20f, 80f, 60f, 100f);
                RouteAdvisor.BuildCosts(10f, 10f, 20f, 100f, 2f);
                _advisor.ShouldWarnFuel(50f, 49f, 10f);
                _advisor.ResetFuelWarning();
                _advisor.SetStorm(_storm);
                _advisor.ClearStorm();
            }

            Check(); // Warm-up (JIT)
            Assert.That(() => { Check(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
