using System;
using System.Diagnostics;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>BFS durak sayısı, tehlike ağırlıklı Dijkstra, en kârlı rotalar ve 200/600 hız testi.</summary>
    public sealed class RoutePlannerTests
    {
        private const int BigStations = 200;
        private const int BigLines = 600;

        private static void AddBoth(StarMap map, int a, int b, RouteEdgeKind kind, float distance, float hazard = 1f)
        {
            map.AddEdge(new RouteEdge((a * 1000) + b, a, b, kind, distance, hazard));
            map.AddEdge(new RouteEdge((b * 1000) + a, b, a, kind, distance, hazard));
        }

        /// <summary>6 istasyonluk güvenli halka ve 1-3 arasında kestirme.</summary>
        private static StarMap Ring(float shortcutHazard = 2.3f)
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
                AddBoth(map, i, (i % 6) + 1, RouteEdgeKind.Safe, 100f);
            }

            AddBoth(map, 1, 3, RouteEdgeKind.Shortcut, 150f, shortcutHazard);
            return map;
        }

        /// <summary>İki istasyonun ortasında, yalnızca aralarındaki hatta değen fırtına alanı.</summary>
        private static StormField StormBetween(StarMap map, int a, int b)
        {
            map.TryGetNode(a, out StarNode from);
            map.TryGetNode(b, out StarNode to);
            var field = new StormField(map, null, 2f, 0f);
            float x = (from.MapX + to.MapX) * 0.5f;
            float y = (from.MapY + to.MapY) * 0.5f;
            field.Restore(x, y, x, y);
            return field;
        }

        private static StarMap BigMap(int seed)
        {
            var random = new Random(seed);
            var map = new StarMap(BigStations, BigLines * 2);
            for (int i = 1; i <= BigStations; i++)
            {
                map.AddNode(new StarNode(i, "S", 0f, 0f));
            }

            // Önce tüm istasyonlar bağlanır, sonra rastgele hatlar; 600 hat iki yönlüdür (1200 kayıt)
            int id = 1;
            for (int line = 0; line < BigLines; line++)
            {
                int a = line < BigStations - 1 ? line + 2 : random.Next(1, BigStations + 1);
                int b = line < BigStations - 1 ? random.Next(1, a) : random.Next(1, BigStations + 1);
                float distance = random.Next(50, 400);
                bool risky = random.Next(3) == 0;
                RouteEdgeKind kind = risky ? RouteEdgeKind.Shortcut : RouteEdgeKind.Safe;
                map.AddEdge(new RouteEdge(id++, a, b, kind, distance, risky ? 2.3f : 1f));
                map.AddEdge(new RouteEdge(id++, b, a, kind, distance, risky ? 2.3f : 1f));
            }

            return map;
        }

        /// <summary>Kokpit + hedefli yük vagonları; her yük (hedef, değer).</summary>
        private static ShipChain Train(params (int destination, float value)[] loads)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            foreach ((int destination, float value) in loads)
            {
                AddLoaded(chain, new ModuleSpec(1, ModuleKind.Freight, 20f, 30, 140f), destination, value);
            }

            return chain;
        }

        private static void AddLoaded(ShipChain chain, in ModuleSpec spec, int destination, float value)
        {
            var node = chain.AddModuleLast(in spec);
            chain.LoadPayload(node, 10);
            node.Value.CargoValue = value;
            node.Value.CargoDestinationId = destination;
        }

        // 100 birimlik etap: 10 sn, 10 yakıt, 10 kr
        private static readonly RouteCostModel Costs = new RouteCostModel(0.1f, 0f, 1f, 100f);

        // Ödül çarpanı 1.25, fiyat çarpanı 1.0
        private static ReputationModel FullReputation() => new ReputationModel(100f);

        [Test]
        public void Hops_CountSafeStopsOnRing()
        {
            var hops = new int[6];
            int reached = new RoutePlanner(Ring()).ComputeHops(1, hops);
            Assert.That(reached, Is.EqualTo(6));
            Assert.That(hops, Is.EqualTo(new[] { 0, 1, 2, 3, 2, 1 }));
        }

        [Test]
        public void Hops_CanUseShortcuts_AndMarkUnreachable()
        {
            StarMap map = Ring();
            map.AddNode(new StarNode(7, "Yalnız", 0f, 0f));
            var hops = new int[7];
            int reached = new RoutePlanner(map).ComputeHops(1, hops, safeOnly: false);
            Assert.That(reached, Is.EqualTo(6));
            Assert.That(hops, Is.EqualTo(new[] { 0, 1, 1, 2, 2, 1, -1 }));
        }

        [Test]
        public void FastestPath_AvoidsRiskyLine_WhenHazardMakesItMoreExpensive()
        {
            var buffer = new int[6];
            int count = new RoutePlanner(Ring(shortcutHazard: 2.3f)).FindFastestPath(1, 3, buffer, out float cost);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(buffer[0], Is.EqualTo(1002));
            Assert.That(buffer[1], Is.EqualTo(2003));
            Assert.That(cost, Is.EqualTo(200f));
        }

        [Test]
        public void FastestPath_TakesShortcut_WhenStillCheaper()
        {
            var buffer = new int[6];
            int count = new RoutePlanner(Ring(shortcutHazard: 1.1f)).FindFastestPath(1, 3, buffer, out _);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(buffer[0], Is.EqualTo(1003));
        }

        [Test]
        public void Storm_MakesPathGoAround_InBothDirections_AndClearRestores()
        {
            StarMap map = Ring();
            var planner = new RoutePlanner(map);
            var buffer = new int[6];
            planner.SetStorm(StormBetween(map, 1, 2), 8f);

            // 1-2 fırtınalı (800); 1-3 kestirme + 3-2 daha ucuz (345 + 100)
            Assert.That(planner.FindFastestPath(1, 2, buffer, out float cost), Is.EqualTo(2));
            Assert.That(buffer[0], Is.EqualTo(1003));
            Assert.That(cost, Is.EqualTo(445f).Within(0.01f));
            Assert.That(planner.FindFastestPath(2, 1, buffer, out _), Is.EqualTo(2));

            planner.ClearStorm();
            Assert.That(planner.FindFastestPath(1, 2, buffer, out cost), Is.EqualTo(1));
            Assert.That(cost, Is.EqualTo(100f));
            Assert.Throws<ArgumentOutOfRangeException>(() => planner.SetStorm(StormBetween(map, 1, 2), 0.5f));
            Assert.Throws<ArgumentNullException>(() => planner.SetStorm(null, 8f));
        }

        /// <summary>Alan gezdikçe arama yeni yerine bakar; yeniden kurmak gerekmez, kestirme de fırtınalı olabilir.</summary>
        [Test]
        public void Storm_IsReadWhereItIsNow_AndShortcutsCountToo()
        {
            StarMap map = Ring(shortcutHazard: 1.1f);
            var planner = new RoutePlanner(map);
            var buffer = new int[6];
            StormField storm = StormBetween(map, 4, 5);
            planner.SetStorm(storm, 8f);
            Assert.That(planner.FindFastestPath(1, 3, buffer, out _), Is.EqualTo(1));
            Assert.That(buffer[0], Is.EqualTo(1003));

            StormField onShortcut = StormBetween(map, 1, 3);
            storm.Restore(onShortcut.X, onShortcut.Y, onShortcut.X, onShortcut.Y);
            Assert.That(planner.FindFastestPath(1, 3, buffer, out _), Is.EqualTo(2), "Kestirmede fırtına varken güvenli hat seçilmeli.");
        }

        [Test]
        public void Storm_SuggestedRouteAvoidsLine_ButUsesItWhenNoOtherWayFitsTank()
        {
            StarMap map = Ring();
            var planner = new RoutePlanner(map);
            StormField storm = StormBetween(map, 2, 1);
            planner.SetStorm(storm, 8f);
            ShipChain chain = Train((2, 500f));
            var buffer = new int[16];
            planner.FindTopRoutes(1, chain, FullReputation(), in Costs);
            Assert.That(planner.CopySuggestionEdges(0, buffer), Is.EqualTo(2));
            Assert.That(buffer[0], Is.EqualTo(1003));

            // Kestirme (15 yakıt) 12'lik depoya sığmaz; halkanın öbür yanı (500) fırtınadan (400) pahalıdır
            var smallTank = new RouteCostModel(0.1f, 0f, 1f, 12f);
            planner.SetStorm(storm, 4f);
            planner.FindTopRoutes(1, chain, FullReputation(), in smallTank);
            Assert.That(planner.CopySuggestionEdges(0, buffer), Is.EqualTo(1));
            Assert.That(buffer[0], Is.EqualTo(1002));
        }

        [Test]
        public void FastestPath_ReturnsZero_ForSameUnknownUnreachableOrShortBuffer()
        {
            StarMap map = Ring();
            map.AddNode(new StarNode(7, "Yalnız", 0f, 0f));
            var planner = new RoutePlanner(map);
            var buffer = new int[6];
            Assert.That(planner.FindFastestPath(1, 1, buffer, out _), Is.EqualTo(0));
            Assert.That(planner.FindFastestPath(1, 99, buffer, out _), Is.EqualTo(0));
            Assert.That(planner.FindFastestPath(1, 7, buffer, out _), Is.EqualTo(0));
            Assert.That(planner.FindFastestPath(1, 4, new int[1], out _), Is.EqualTo(0));
        }

        [Test]
        public void Planner_SeesLinesAddedLater()
        {
            StarMap map = Ring();
            var planner = new RoutePlanner(map);
            AddBoth(map, 1, 4, RouteEdgeKind.Safe, 50f);
            Assert.That(planner.FindFastestPath(1, 4, new int[6], out float cost), Is.EqualTo(1));
            Assert.That(cost, Is.EqualTo(50f));
        }

        [Test]
        public void FastestPath_MatchesBellmanFord_OnBigMap()
        {
            StarMap map = BigMap(7);
            var planner = new RoutePlanner(map);
            var expected = new float[BigStations + 1];
            for (int i = 0; i < expected.Length; i++)
            {
                expected[i] = float.MaxValue;
            }

            expected[1] = 0f;
            for (int round = 0; round < BigStations; round++)
            {
                for (int e = 0; e < map.EdgeCount; e++)
                {
                    RouteEdge edge = map.GetEdgeAt(e);
                    if (expected[edge.FromNodeId] < float.MaxValue)
                    {
                        expected[edge.ToNodeId] = Math.Min(expected[edge.ToNodeId], expected[edge.FromNodeId] + edge.EffectiveCost);
                    }
                }
            }

            var buffer = new int[BigStations];
            for (int to = 2; to <= BigStations; to++)
            {
                int count = planner.FindFastestPath(1, to, buffer, out float cost);
                Assert.That(cost, Is.EqualTo(expected[to]).Within(0.5f));

                int at = 1;
                for (int i = 0; i < count; i++)
                {
                    map.TryGetEdge(buffer[i], out RouteEdge edge);
                    Assert.That(edge.FromNodeId, Is.EqualTo(at));
                    at = edge.ToNodeId;
                }

                Assert.That(at, Is.EqualTo(to));
            }
        }

        [Test]
        public void FastestPath_On200Stations600Lines_TakesUnderOneMillisecond()
        {
            var planner = new RoutePlanner(BigMap(42));
            var buffer = new int[BigStations];
            for (int i = 2; i <= BigStations; i++)
            {
                planner.FindFastestPath(1, i, buffer, out _); // JIT ısınması
            }

            // Bilgisayardaki anlık takılmalar sonucu bozmasın diye 5 turun en iyisi alınır
            double best = double.MaxValue;
            for (int round = 0; round < 5; round++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 2; i <= BigStations; i++)
                {
                    planner.FindFastestPath(1, i, buffer, out _);
                }

                double average = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / (BigStations - 1);
                best = Math.Min(best, average);
            }

            TestContext.WriteLine($"200 istasyon / 600 hat: arama başına {best:F4} ms");
            Assert.That(best, Is.LessThan(1.0));
        }

        [Test]
        public void TopRoutes_SortedByNetProfit_AndLimitedToFive()
        {
            var planner = new RoutePlanner(Ring());
            ShipChain chain = Train((2, 400f), (3, 300f), (5, 200f), (6, 100f));
            int count = planner.FindTopRoutes(1, chain, FullReputation(), in Costs);
            Assert.That(count, Is.EqualTo(RoutePlanner.MaxSuggestions));
            Assert.That(planner.CandidateCount, Is.GreaterThan(RoutePlanner.MaxSuggestions));
            for (int i = 1; i < count; i++)
            {
                Assert.That(planner.GetSuggestion(i - 1).NetProfit, Is.GreaterThanOrEqualTo(planner.GetSuggestion(i).NetProfit));
            }

            // Hepsini teslim etmek en kârlısı: 1000 × 1.0 = 1000 kr gelir
            Assert.That(planner.GetSuggestion(0).Income, Is.EqualTo(1000f).Within(0.01f));
        }

        [Test]
        public void TopRoute_EdgesFormValidPlan_AndUndoRestoresOldPlan()
        {
            StarMap map = Ring();
            var planner = new RoutePlanner(map);
            planner.FindTopRoutes(1, Train((3, 500f)), FullReputation(), in Costs);
            RouteSuggestion best = planner.GetSuggestion(0);
            Assert.That(best.FuelCost, Is.EqualTo(20f).Within(0.01f));
            Assert.That(best.NetProfit, Is.EqualTo(480f).Within(0.01f));

            var buffer = new int[16];
            int count = planner.CopySuggestionEdges(0, buffer);
            var plan = new RoutePlan(map, 1);
            plan.AddStop(1006);
            var history = new RouteEditHistory(8);
            history.Do(new ReplaceRouteCommand(plan, buffer, count));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(3));
            Assert.That(plan.EdgeCount, Is.EqualTo(2));
            history.Undo();
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(6));
            history.Redo();
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(3));
        }

        [Test]
        public void TopRoutes_SkipLegsThatDoNotFitTank()
        {
            var planner = new RoutePlanner(Ring());
            var smallTank = new RouteCostModel(0.1f, 0f, 1f, 9f);
            Assert.That(planner.FindTopRoutes(1, Train((2, 500f)), FullReputation(), in smallTank), Is.EqualTo(0));
        }

        [Test]
        public void TopRoutes_EmptyTrainOrLosingTrip_SuggestsNothing()
        {
            var planner = new RoutePlanner(Ring());
            Assert.That(planner.FindTopRoutes(1, Train(), FullReputation(), in Costs), Is.EqualTo(0));
            Assert.That(planner.FindTopRoutes(1, Train((2, 5f)), FullReputation(), in Costs), Is.EqualTo(0));
        }

        [Test]
        public void EmptyTrainRoutes_SuggestsCheapestReachable_RespectsTankLimit_AndCanDepart()
        {
            StarMap map = Ring();
            var planner = new RoutePlanner(map);
            ReputationModel rep = FullReputation();

            int count = planner.FindEmptyTrainRoutes(1, rep, in Costs);
            Assert.That(count, Is.EqualTo(RoutePlanner.MaxSuggestions));
            for (int i = 0; i < count; i++)
            {
                Assert.That(planner.GetSuggestion(i).Income, Is.EqualTo(0f));
                if (i > 0)
                {
                    Assert.That(planner.GetSuggestion(i - 1).FuelCost, Is.LessThanOrEqualTo(planner.GetSuggestion(i).FuelCost));
                }
            }

            // En ucuz rota doğrudan komşu (1 etap) ve boş trenle sefere çıkabilir
            var buffer = new int[16];
            int edges = planner.CopySuggestionEdges(0, buffer);
            Assert.That(edges, Is.EqualTo(1));

            var plan = new RoutePlan(map, startNodeId: 1, isDocked: true);
            for (int i = 0; i < edges; i++)
            {
                plan.AddStop(buffer[i]);
            }

            var voyage = new Voyage(plan);
            Assert.That(voyage.TryDepart(), Is.True);
            Assert.That(voyage.IsActive, Is.True);

            // Yakıt yetmeme kuralı: depoya sığmayan etaplar önerilmez
            var smallTank = new RouteCostModel(0.1f, 0f, 1f, 9f);
            Assert.That(planner.FindEmptyTrainRoutes(1, rep, in smallTank), Is.EqualTo(0));

            // 0 GC doğrulaması
            TestDelegate emptyQuery = () =>
            {
                planner.FindEmptyTrainRoutes(1, rep, in Costs);
                planner.CopySuggestionEdges(0, buffer);
            };
            emptyQuery();
            Assert.That(emptyQuery, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void TopRoutes_DeliverFreshBioFirst()
        {
            // Biyo 25 sn dayanır: önce 3'e (20 sn) gidilirse tam, önce 5'e gidilirse bozuk teslim edilir
            var chain = Train((5, 300f));
            var bio = new ModuleSpec(2, ModuleKind.BioCargo, 12f, 20, 100f, baseDecaySeconds: 25f);
            AddLoaded(chain, in bio, 3, 300f);
            var planner = new RoutePlanner(Ring());
            planner.FindTopRoutes(1, chain, FullReputation(), in Costs);
            Assert.That(planner.GetSuggestion(0).Income, Is.EqualTo(600f).Within(0.01f));
            var buffer = new int[16];
            planner.CopySuggestionEdges(0, buffer);
            Assert.That(buffer[0], Is.EqualTo(1002));
        }

        [Test]
        public void AllQueries_DoNotAllocate()
        {
            var planner = new RoutePlanner(Ring());
            ShipChain chain = Train((2, 400f), (3, 300f), (4, 300f), (5, 200f), (6, 100f));
            ReputationModel reputation = FullReputation();
            var hops = new int[6];
            var buffer = new int[32];
            TestDelegate run = () =>
            {
                planner.ComputeHops(1, hops);
                planner.FindFastestPath(1, 4, buffer, out _);
                planner.FindTopRoutes(1, chain, reputation, in Costs);
                planner.CopySuggestionEdges(0, buffer);
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
