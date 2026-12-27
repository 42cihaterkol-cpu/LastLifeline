using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Kilitli istasyonlar: hat satın alma, ilk varışta açılma, rota ve önerinin kilidi
    /// tanıması. Harita oyundaki gibi 6 istasyonlu halkadır; 3, 4 ve 5 kilitli başlar.
    /// </summary>
    public sealed class TrackNetworkTests
    {
        private const int Helios = StationContracts.HeliosBioLab;
        private const int Kepler = StationContracts.KeplerRefinery;
        private const int Vega = StationContracts.VegaColony;
        private const int Titan = StationContracts.TitanRelay;

        private static readonly RouteCostModel Costs = new RouteCostModel(0.1f, 0f, 0.1f, 1000f);

        private StarMap _map;
        private TrackNetwork _tracks;
        private CreditWallet _wallet;
        private RoutePlan _plan;
        private RouteEditHistory _history;
        private RouteDraft _draft;
        private RoutePlanner _planner;
        private RouteAdvisor _advisor;
        private ReputationModel _reputation;
        private ShipChain _chain;

        [SetUp]
        public void SetUp()
        {
            _map = BuildMap();
            _tracks = new TrackNetwork(_map, Locks(Helios, Kepler, Vega), startNodeId: 1);
            _wallet = new CreditWallet(5000);
            _plan = new RoutePlan(_map, startNodeId: 1);
            _history = new RouteEditHistory(8);
            _draft = new RouteDraft(_plan, _history, _tracks);
            _planner = new RoutePlanner(_map, null, _tracks);
            _advisor = new RouteAdvisor(_plan, _draft, _history, _planner, 8f);
            _reputation = new ReputationModel(100f);
            _chain = new ShipChain(ModuleSpec.CreateHull());
        }

        private static StarMap BuildMap() => StarMap.CreateRing(
            new[]
            {
                new StarNode(1, "A", -8f, 0.5f), new StarNode(2, "B", -5.5f, 6f), new StarNode(3, "C", 3.5f, 6.8f),
                new StarNode(4, "D", 7.8f, 3f), new StarNode(5, "E", 2.5f, -2f), new StarNode(6, "F", -4f, -5f),
            }, 22f, 2.3f);

        private static bool[] Locks(params int[] nodeIds)
        {
            var locks = new bool[StationContracts.StationCount];
            foreach (int id in nodeIds)
            {
                locks[id - 1] = true;
            }

            return locks;
        }

        private void Buy(int nodeId)
            => Assert.That(_tracks.TryBuy(nodeId, true, _wallet), Is.EqualTo(TrackPurchaseResult.Success));

        private void Select(params int[] nodeIds)
        {
            foreach (int id in nodeIds)
            {
                Assert.That(_draft.Toggle(id), Is.EqualTo(RouteDraftResult.Done));
            }
        }

        private void AssertRoute(params int[] stops)
        {
            Assert.That(_plan.StopCount, Is.EqualTo(stops.Length));
            for (int i = 0; i < stops.Length; i++)
            {
                Assert.That(_plan.GetStopAt(i), Is.EqualTo(stops[i]), "durak " + i);
            }
        }

        private void AddLoad(int destination, float value)
        {
            DLNode<ShipModuleState> node = _chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 20f, 30, 140f));
            _chain.LoadPayload(node, 10);
            node.Value.CargoValue = value;
            node.Value.CargoDestinationId = destination;
        }

        private RouteAdviceResult Suggest() => _advisor.Suggest(_chain, _reputation, in Costs);

        // ------------------------------------------------------------------ Satın alma

        [Test]
        public void Start_LocksOnlyTheGivenStations()
        {
            for (int id = 1; id <= 6; id++)
            {
                bool locked = id == Helios || id == Kepler || id == Vega;
                Assert.That(_tracks.StateOf(id), Is.EqualTo(locked ? TrackState.Locked : TrackState.Open));
                Assert.That(_tracks.IsOpen(id), Is.EqualTo(!locked));
                Assert.That(_tracks.CanVisit(id), Is.EqualTo(!locked));
            }
        }

        [Test]
        public void Prices_Rise400_700_1000_ByPurchaseOrder()
        {
            Assert.That(_tracks.NextPrice, Is.EqualTo(400));
            Buy(Vega); // sıra alınma sırasıdır, istasyona bağlı değildir
            Assert.That(_wallet.Balance, Is.EqualTo(4600));
            Assert.That(_tracks.NextPrice, Is.EqualTo(700));
            Buy(Helios);
            Assert.That(_wallet.Balance, Is.EqualTo(3900));
            Assert.That(_tracks.Arrive(Helios), Is.True);
            Assert.That(_tracks.NextPrice, Is.EqualTo(1000));
            Buy(Kepler);
            Assert.That(_wallet.Balance, Is.EqualTo(2900));
            Assert.That(_tracks.BoughtCount, Is.EqualTo(3));
        }

        [Test]
        public void Prices_ComeFromTheGivenRules()
        {
            var rules = new EconomyRules(150, 300, 60, 15, 40, 25, 10, 20, 30);
            var tracks = new TrackNetwork(_map, Locks(Helios, Kepler, Vega), 1, rules);
            Assert.That(tracks.NextPrice, Is.EqualTo(10));
            Assert.That(tracks.TryBuy(Helios, true, _wallet), Is.EqualTo(TrackPurchaseResult.Success));
            Assert.That(_wallet.Balance, Is.EqualTo(4990));
            Assert.That(tracks.NextPrice, Is.EqualTo(20));
            Assert.That(rules.TrackPrice(2), Is.EqualTo(30));
            Assert.That(rules.TrackPrice(9), Is.EqualTo(30));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 60, 15, 40, 25, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 60, 15, 40, 25, 400, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyRules(150, 300, 60, 15, 40, 25, 400, 700, -1));
        }

        [Test]
        public void MiddleStation_NeedsAnOpenNeighbour_NotJustABoughtLine()
        {
            Assert.That(_tracks.TryBuy(Kepler, true, _wallet), Is.EqualTo(TrackPurchaseResult.NoOpenNeighbour));
            Buy(Helios);
            Assert.That(_tracks.TryBuy(Kepler, true, _wallet), Is.EqualTo(TrackPurchaseResult.NoOpenNeighbour));
            _tracks.Arrive(Helios);
            Assert.That(_tracks.Check(Kepler, true, 700), Is.EqualTo(TrackPurchaseResult.Success));
        }

        [Test]
        public void FailedPurchase_ChangesNothing()
        {
            var poor = new CreditWallet(399);
            Assert.That(_tracks.TryBuy(Helios, true, poor), Is.EqualTo(TrackPurchaseResult.NotEnoughCredits));
            Assert.That(_tracks.TryBuy(Helios, false, _wallet), Is.EqualTo(TrackPurchaseResult.NotDocked));
            Assert.That(_tracks.TryBuy(Titan, true, _wallet), Is.EqualTo(TrackPurchaseResult.NotLocked));
            Assert.That(poor.Balance, Is.EqualTo(399));
            Assert.That(_wallet.Balance, Is.EqualTo(5000));
            Assert.That(_tracks.BoughtCount, Is.EqualTo(0));
            Assert.That(_tracks.StateOf(Helios), Is.EqualTo(TrackState.Locked));

            Buy(Helios);
            Assert.That(_tracks.TryBuy(Helios, true, _wallet), Is.EqualTo(TrackPurchaseResult.NotLocked));
            Assert.That(_wallet.Balance, Is.EqualTo(4600), "Aynı hat ikinci kez ödenmemeli.");
        }

        // ------------------------------------------------------------------ İlk varış

        [Test]
        public void Station_OpensOnFirstArrivalOnly_AndTheLineStays()
        {
            Assert.That(_tracks.Arrive(Helios), Is.False, "Hattı olmayan istasyon açılmamalı.");
            Buy(Helios);
            Assert.That(_tracks.StateOf(Helios), Is.EqualTo(TrackState.Connected));

            // Başka istasyona gidildi: kilit sürer, ödenen hat durur
            Assert.That(_tracks.Arrive(2), Is.False);
            Assert.That(_tracks.IsOpen(Helios), Is.False);
            Assert.That(_tracks.CanVisit(Helios), Is.True);

            Assert.That(_tracks.Arrive(Helios), Is.True);
            Assert.That(_tracks.StateOf(Helios), Is.EqualTo(TrackState.Open));
            Assert.That(_tracks.Arrive(Helios), Is.False);
        }

        [Test]
        public void BadSetup_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new TrackNetwork(null, Locks(), 1));
            Assert.Throws<ArgumentNullException>(() => new TrackNetwork(_map, null, 1));
            Assert.Throws<ArgumentException>(() => new TrackNetwork(_map, new bool[5], 1));
            Assert.Throws<ArgumentException>(() => new TrackNetwork(_map, Locks(1), 1));
            Assert.Throws<ArgumentNullException>(() => _tracks.TryBuy(Helios, true, null));
        }

        // ------------------------------------------------------------------ Elle kurulan rota

        [Test]
        public void LockedStation_CannotBeSelected()
        {
            Select(2);
            Assert.That(_draft.Toggle(Helios), Is.EqualTo(RouteDraftResult.StationLocked));
            Assert.That(_draft.Count, Is.EqualTo(1));
        }

        [Test]
        public void SafeRoute_GoesAroundLockedStations()
        {
            Select(2);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(Titan);
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(1, 2, 1, 6);
        }

        [TestCase(RouteEdgeKind.Safe, new[] { 1, 2, 3 })]
        [TestCase(RouteEdgeKind.Shortcut, new[] { 1, 3 })]
        public void Expedition_ReachesTheBoughtStation(RouteEdgeKind kind, int[] stops)
        {
            Buy(Helios);
            Select(Helios);
            Assert.That(_draft.Plan(kind), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(stops);
        }

        [Test]
        public void Expedition_CannotContinuePastTheNewStation()
        {
            Buy(Helios);
            Select(Helios);
            Assert.That(_draft.Toggle(2), Is.EqualTo(RouteDraftResult.ExpeditionEndsHere));
            Assert.That(_draft.Count, Is.EqualTo(1));
            Assert.That(_draft.Toggle(Helios), Is.EqualTo(RouteDraftResult.Done), "Tekrar tıklayınca seçim kalkmalı.");
            Assert.That(_draft.Count, Is.EqualTo(0));

            Select(Helios);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(2);
            Assert.That(_draft.BuildTour(RouteEdgeKind.Safe, new int[8]), Is.EqualTo(0), "Önizleme de yol göstermemeli.");
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.ExpeditionEndsHere));
            Assert.That(_draft.Plan(RouteEdgeKind.Shortcut), Is.EqualTo(RouteDraftResult.ExpeditionEndsHere));
            AssertRoute(1, 2, 3);
        }

        [Test]
        public void Expedition_LastStopCanStillBeChanged_AndUndone()
        {
            Buy(Helios);
            Select(Helios);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(1);
            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(1, 2, 1);
            _draft.Undo();
            AssertRoute(1, 2, 3);
        }

        [Test]
        public void SafeRoute_DoesNotPassThroughABoughtButUnvisitedStation()
        {
            Buy(Helios);
            _tracks.Arrive(Helios);
            Buy(Kepler);
            Buy(Vega);
            var finder = new SafePathFinder(_map, _tracks);
            var edges = new int[8];
            Assert.That(finder.Find(Helios, Vega, edges), Is.EqualTo(4), "3-2-1-6-5: Kepler'den geçmemeli.");
            _tracks.Arrive(Kepler);
            Assert.That(finder.Find(Helios, Vega, edges), Is.EqualTo(2));
        }

        [Test]
        public void HopCounts_StopAtLockedStations()
        {
            var hops = new int[6];
            _planner.ComputeHops(1, hops);
            Assert.That(hops, Is.EqualTo(new[] { 0, 1, -1, -1, -1, 1 }));
            Buy(Helios);
            _planner.ComputeHops(1, hops);
            Assert.That(hops, Is.EqualTo(new[] { 0, 1, 2, -1, -1, 1 }));
            Assert.That(_planner.ComputeHops(1, hops, safeOnly: false), Is.EqualTo(4));

            // Helios'un hattı var ama keşfedilmedi: Ceres'ten Kepler'e onun içinden değil, 1-6-5 üzerinden gidilir
            Buy(Vega);
            _tracks.Arrive(Vega);
            Buy(Kepler);
            _planner.ComputeHops(2, hops);
            Assert.That(hops, Is.EqualTo(new[] { 1, 0, 1, 4, 3, 2 }));
        }

        // ------------------------------------------------------------------ Önerilen rota

        [Test]
        public void Suggestion_IgnoresCargoForLockedStations_EvenWithTheLineBought()
        {
            AddLoad(Helios, 9000f);
            AddLoad(2, 900f);
            Buy(Helios);
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));
            AssertRoute(1, 2);
            Assert.That(_advisor.Count, Is.EqualTo(1));

            _tracks.Arrive(Helios);
            _advisor.Forget();
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));
            Assert.That(_plan.CurrentEndNodeId, Is.EqualTo(Helios));
        }

        [Test]
        public void Suggestion_WithOnlyLockedCargo_SaysSo_AndKeepsTheRoute()
        {
            Select(2);
            _draft.Plan(RouteEdgeKind.Safe);
            AddLoad(Kepler, 9000f);
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.OnlyLockedCargo));
            AssertRoute(1, 2);
        }

        [Test]
        public void Suggestion_ForAnEmptyTrain_UsesOpenStationsOnly()
        {
            Assert.That(Suggest(), Is.EqualTo(RouteAdviceResult.Shown));
            Assert.That(_advisor.Count, Is.EqualTo(2)); // Ceres ve Titan
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_tracks.IsOpen(_plan.CurrentEndNodeId), Is.True);
                Suggest();
            }
        }

        /// <summary>Rastgele kilit, yük ve seçimlerde kurulan hiçbir rota kilide uymayan bir durak içermez.</summary>
        [Test]
        public void RandomRoutes_NeverBreakTheLocks()
        {
            var rng = new XorShift32(77u);
            var edges = new int[RouteDraft.MaxTourEdges];
            int routes = 0;
            for (int round = 0; round < 400; round++)
            {
                var locks = new bool[6];
                for (int i = 1; i < 6; i++)
                {
                    locks[i] = rng.NextFloat01() < 0.5f;
                }

                _tracks = new TrackNetwork(_map, locks, 1);
                _wallet = new CreditWallet(100000);
                for (int i = 0; i < 4; i++)
                {
                    int id = 1 + (int)(rng.NextFloat01() * 6f);
                    if (_tracks.TryBuy(id, true, _wallet) == TrackPurchaseResult.Success && rng.NextFloat01() < 0.5f)
                    {
                        _tracks.Arrive(id);
                    }
                }

                _draft = new RouteDraft(_plan, _history, _tracks);
                for (int i = 0; i < 6; i++)
                {
                    _draft.Toggle(1 + (int)(rng.NextFloat01() * 6f));
                }

                routes += CheckRoute(edges, _draft.BuildTour(RouteEdgeKind.Safe, edges), mustEndOpen: false);
                routes += CheckRoute(edges, _draft.BuildTour(RouteEdgeKind.Shortcut, edges), mustEndOpen: false);

                _chain = new ShipChain(ModuleSpec.CreateHull());
                for (int i = 0; i < 5; i++)
                {
                    AddLoad(1 + (int)(rng.NextFloat01() * 6f), 500f);
                }

                _planner = new RoutePlanner(_map, null, _tracks);
                int found = _planner.FindTopRoutes(1, _chain, _reputation, in Costs);
                for (int rank = 0; rank < found; rank++)
                {
                    routes += CheckRoute(edges, _planner.CopySuggestionEdges(rank, edges), mustEndOpen: true);
                }

                found = _planner.FindEmptyTrainRoutes(1, _reputation, in Costs);
                for (int rank = 0; rank < found; rank++)
                {
                    routes += CheckRoute(edges, _planner.CopySuggestionEdges(rank, edges), mustEndOpen: true);
                }
            }

            Assert.That(routes, Is.GreaterThan(1000));
        }

        private int CheckRoute(int[] edges, int count, bool mustEndOpen)
        {
            for (int i = 0; i < count; i++)
            {
                _map.TryGetEdge(edges[i], out RouteEdge edge);
                bool last = i == count - 1;
                Assert.That(last && !mustEndOpen ? _tracks.CanVisit(edge.ToNodeId) : _tracks.IsOpen(edge.ToNodeId), Is.True);
            }

            return count > 0 ? 1 : 0;
        }

        [Test]
        public void EverythingOpen_GivesTheSameSuggestionsAsWithoutLocks()
        {
            var open = new RoutePlanner(_map, null, new TrackNetwork(_map, Locks(), 1));
            var plain = new RoutePlanner(_map);
            AddLoad(Helios, 700f);
            AddLoad(Vega, 900f);
            AddLoad(Kepler, 300f);
            int count = plain.FindTopRoutes(1, _chain, _reputation, in Costs);
            Assert.That(open.FindTopRoutes(1, _chain, _reputation, in Costs), Is.EqualTo(count));
            var a = new int[RouteDraft.MaxTourEdges];
            var b = new int[RouteDraft.MaxTourEdges];
            for (int rank = 0; rank < count; rank++)
            {
                plain.CopySuggestionEdges(rank, a);
                open.CopySuggestionEdges(rank, b);
                Assert.That(b, Is.EqualTo(a));
            }
        }

        // ------------------------------------------------------------------ Zero-GC ve asset'ler

        [Test]
        public void ChecksAndSearches_DoNotAllocate()
        {
            AddLoad(2, 500f);
            AddLoad(Helios, 500f);
            Select(2, Titan);
            var edges = new int[RouteDraft.MaxTourEdges];
            var hops = new int[6];
            TestDelegate work = () =>
            {
                _tracks.Check(Kepler, true, 100);
                if (_tracks.TryBuy(Helios, true, _wallet) == TrackPurchaseResult.Success)
                {
                    _tracks.Arrive(Helios);
                }

                _tracks.TryBuy(Helios, true, _wallet);
                _tracks.Arrive(Helios);
                _draft.BuildTour(RouteEdgeKind.Safe, edges);
                _planner.ComputeHops(1, hops);
                _planner.FindTopRoutes(1, _chain, _reputation, in Costs);
                _planner.FindEmptyTrainRoutes(1, _reputation, in Costs);
            };

            work();
            Assert.That(work, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void EconomyAsset_HoldsTheTrackPrices()
        {
            var asset = AssetDatabase.LoadAssetAtPath<EconomyDefinition>("Assets/_Project/Data/Economy.asset");
            Assert.That(asset != null, Is.True);
            EconomyRules rules = asset.ToRules();
            Assert.That(new[] { rules.TrackPrice(0), rules.TrackPrice(1), rules.TrackPrice(2) }, Is.EqualTo(new[] { 800, 1200, 1600 }));
        }

        [Test]
        public void StationAssets_LockHeliosKeplerVega_AndEveryStationCanBeOpened()
        {
            string[] names = { "AlphaDock", "CeresOutpost", "HeliosBioLab", "KeplerRefinery", "VegaColony", "TitanRelay" };
            var stations = new StationDefinition[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                stations[i] = AssetDatabase.LoadAssetAtPath<StationDefinition>(
                    "Assets/_Project/Data/Stations/Station_" + names[i] + ".asset");
                Assert.That(stations[i] != null, Is.True, names[i] + " bulunamadı");
            }

            bool[] locks = StationDefinition.BuildLocks(stations);
            Assert.That(locks, Is.EqualTo(Locks(Helios, Kepler, Vega)));

            StarMap map = StarMap.CreateRing(StationDefinition.BuildNodes(stations), 22f, 2.3f);
            var tracks = new TrackNetwork(map, locks, StationContracts.AlphaDock);
            Assert.That(new SafePathFinder(map, tracks).Find(1, 2, new int[8]), Is.EqualTo(1));
            Assert.That(new SafePathFinder(map, tracks).Find(1, Titan, new int[8]), Is.EqualTo(1));
            foreach (int id in new[] { Helios, Kepler, Vega })
            {
                Assert.That(tracks.TryBuy(id, true, _wallet), Is.EqualTo(TrackPurchaseResult.Success));
                Assert.That(tracks.Arrive(id), Is.True);
            }
        }

        [Test]
        public void BuildLocks_TreatsEmptySlotsAsOpen()
        {
            Assert.That(StationDefinition.BuildLocks(null), Is.EqualTo(new bool[6]));
            Assert.That(StationDefinition.BuildLocks(new StationDefinition[2]), Is.EqualTo(new bool[6]));
        }
    }
}
