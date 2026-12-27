using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Rota haritasının yazıları ve güzergâhın kilidi. Harita 6 istasyonlu
    /// halkadır; yazılar ekran sınıfından taşınmadan önceki yazılarla aynı olmalıdır.
    /// </summary>
    public class RouteMapPanelTests
    {
        private const int Safe = 20;
        private const int Shortcut = 70;
        private const int Storm = 90;

        private StarMap _map;
        private RoutePlan _plan;
        private RouteEditHistory _history;
        private RouteDraft _draft;
        private TrackNetwork _tracks;
        private RouteAdvisor _advisor;
        private WorldEvents _events;
        private RouteMapTexts _texts;
        private float _fuelPerUnit;

        [SetUp]
        public void SetUp() => Build(new bool[StationContracts.StationCount]);

        private void Build(bool[] locks)
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                float angle = i * MathF.PI / 3f;
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), 8f * MathF.Cos(angle), 8f * MathF.Sin(angle));
            }

            // Her hat 100 birim: 10 yakıt, 5 saniye
            _map = new StarMap(6, 14);
            foreach (StarNode node in nodes)
            {
                _map.AddNode(node);
            }

            int id = 1;
            for (int i = 1; i <= 6; i++)
            {
                AddBoth(ref id, i, (i % 6) + 1, RouteEdgeKind.Safe, 100f);
            }

            AddBoth(ref id, 1, 3, RouteEdgeKind.Shortcut, 150f);

            _fuelPerUnit = 0.1f;
            _tracks = new TrackNetwork(_map, locks, 1);
            _plan = new RoutePlan(_map, startNodeId: 1, initialCapacity: 32, isDocked: true);
            _history = new RouteEditHistory(initialCapacity: 64);
            _draft = new RouteDraft(_plan, _history, _tracks);
            var planner = new RoutePlanner(_map, EconomyRules.Default, _tracks);
            _advisor = new RouteAdvisor(_plan, _draft, _history, planner, 8f);
            _events = new WorldEvents(
                _map,
                new WorldEventSettings
                {
                    FirstStormDelay = 10f, StormWarning = 10f, StormDurationMin = 1000f, StormDuration = 1000f, StormRadius = 1f, StormSpeed = 0f, StormGapMin = 10f, StormGapMax = 20f,
                    FirstVipDelay = 1000f, VipStay = 10f, VipGapMin = 10f, VipGapMax = 20f,
                },
                3u, _tracks);
            _texts = new RouteMapTexts(
                _map, _plan, _draft, _tracks, planner, _advisor, _events, new ReputationModel(100f), EconomyRules.Default,
                Estimate, Shower);
        }

        private void AddBoth(ref int id, int a, int b, RouteEdgeKind kind, float distance)
        {
            float hazard = kind == RouteEdgeKind.Shortcut ? 2.3f : 1f;
            _map.AddEdge(new RouteEdge(id++, a, b, kind, distance, hazard));
            _map.AddEdge(new RouteEdge(id++, b, a, kind, distance, hazard));
        }

        private float Estimate(float distance, out float seconds)
        {
            seconds = distance * 0.05f;
            return distance * _fuelPerUnit;
        }

        private static int Shower(bool shortcut, bool storm) => storm ? Storm : shortcut ? Shortcut : Safe;

        private void Plan(RouteEdgeKind kind, params int[] stations)
        {
            foreach (int station in stations)
            {
                _draft.Toggle(station);
            }

            Assert.That(_draft.Plan(kind), Is.EqualTo(RouteDraftResult.Done));
        }

        private string[] Info() => new[] { _texts.Info(0), _texts.Info(1), _texts.Info(2), _texts.Info(3) };

        // ------------------------------------------------------------------ Yazılar

        [Test]
        public void EmptyRoute_TellsWhatToDo()
        {
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.RouteText, Is.EqualTo("Rota: S1   (0 birim)"));
            Assert.That(_texts.FuelText,
                Is.EqualTo("Depo: 60/100 yakıt. İstasyonları sırayla tıkla, sonra Güvenli veya Kestirme."));
            Assert.That(Info(), Is.EqualTo(new[] { "Seç...", "-", "-", "-" }));
            Assert.That(_texts.SelectionText, Is.Empty);
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("ÖNERİLEN ROTA"));
            Assert.That(_texts.IsRouteTooLong, Is.False);
            Assert.That(_texts.StationLabel(0), Is.EqualTo("S1"));
            Assert.That(_texts.StationLabel(1), Is.EqualTo("S2 (1 durak)"));
            Assert.That(_texts.StationLabel(3), Is.EqualTo("S4 (3 durak)"));
        }

        [Test]
        public void Selection_ComparesSafeAndShortcut()
        {
            _draft.Toggle(3);
            _texts.Refresh(60f, 100f);
            Assert.That(Info(), Is.EqualTo(new[]
            {
                "S3",
                "<color=#40F0C0>200</color> / <color=#FF6060>150</color>",
                "<color=#40F0C0>Risk %20</color> / <color=#FF6060>%70</color>",
                "<color=#40F0C0>10s</color> / <color=#FF6060>8s</color>",
            }));
            Assert.That(_texts.SelectionText, Is.EqualTo("Seçim: 1. S3  | Yakıt: Güvenli ~20 / Kestirme: ~15"));
            Assert.That(_texts.StationLabel(2), Is.EqualTo("[1] S3 (2 durak)"));

            _draft.Toggle(4);
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.Info(0), Is.EqualTo("2 durak"));
            Assert.That(_texts.SelectionText, Does.StartWith("Seçim: 1. S3  2. S4  |"));
        }

        [Test]
        public void PlannedRoute_ShowsTotalsAndOrder()
        {
            Plan(RouteEdgeKind.Safe, 3);
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.RouteText, Is.EqualTo("Rota: S1 -> S2 -> S3   (200 birim)"));
            Assert.That(Info(), Is.EqualTo(new[] { "2 durak", "200", "<color=#40F0C0>Yağmur riski %20</color>", "10s" }));
            Assert.That(_texts.StationLabel(1), Is.EqualTo("[1] S2 (1 durak)"));
            Assert.That(_texts.StationLabel(2), Is.EqualTo("[2] S3 (2 durak)"));
        }

        [Test]
        public void ShortcutRoute_ShowsItsRisk()
        {
            Plan(RouteEdgeKind.Shortcut, 3);
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.RouteText, Is.EqualTo("Rota: S1 =[KESTİRME]=> S3   (150 birim)"));
            Assert.That(_texts.Info(2), Is.EqualTo("<color=#FF6060>Yağmur riski %70</color>"));
        }

        [TestCase(60f, 100f, "<color=#40F0C0>Yakıt tüm rotaya yeter.</color>", false)]
        [TestCase(15f, 100f, "<color=#FFA050>İlk etap yeter; yolda ikmal gerekecek.</color>", false)]
        [TestCase(5f, 100f, "<color=#FF6060>YETMEZ: T ile yakıt al.</color>", false)]
        [TestCase(5f, 9f, "<color=#FF6060>Bir etap depoya sığmıyor: yakıt vagonu ekle veya rotayı değiştir.</color>", true)]
        public void FuelLine_KeepsItsFourAnswers(float tank, float capacity, string verdict, bool tooLong)
        {
            Plan(RouteEdgeKind.Safe, 3);
            _texts.Refresh(tank, capacity);
            Assert.That(_texts.FuelText,
                Is.EqualTo($"Depo: {tank:F0}/{capacity:F0} | İlk etap: ~10 | Tüm rota: ~20 | {verdict}"));
            Assert.That(_texts.IsRouteTooLong, Is.EqualTo(tooLong));
        }

        [Test]
        public void StormyRoute_IsMarked()
        {
            _events.Tick(15f, 1);
            Assert.That(_events.Storm, Is.Not.EqualTo(StormPhase.None));
            _events.Field.Restore(6f, 3.46f, 6f, 3.46f); // S1 - S2 hattının ortası
            Plan(RouteEdgeKind.Safe, 2, 3, 4, 5, 6, 1); // bütün halka: fırtınalı hat da içinde
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.Info(2), Is.EqualTo("<color=#FF6154>Fırtına: yağmur riski %90</color>"));
            Assert.That(_texts.SelectionText, Is.EqualTo("<color=#FF6154>Rota fırtına alanından geçiyor.</color>"));
        }

        [Test]
        public void LockedAndUnexploredStations_KeepTheirLabels()
        {
            Build(new[] { false, false, true, true, false, false });
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.StationLabel(2), Is.Empty, "Kilitli istasyonun adı görünmez.");
            _tracks.TryBuy(3, true, new CreditWallet(5000));
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.StationLabel(2), Does.StartWith("S3"));
            Assert.That(_texts.StationLabel(2), Does.EndWith(" - keşfedilmedi"));
        }

        [Test]
        public void Suggestion_IsShownUntilTheRouteChanges()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int station = 2; station <= 4; station++)
            {
                DLNode<ShipModuleState> wagon = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f));
                chain.LoadPayload(wagon, 10);
                wagon.Value.CargoValue = 800f;
                wagon.Value.CargoDestinationId = station;
            }

            RouteCostModel costs = RouteAdvisor.BuildCosts(10f, 5f, 10f, 100f, 2f);
            Assert.That(_advisor.Suggest(chain, new ReputationModel(100f), in costs), Is.EqualTo(RouteAdviceResult.Shown));

            _texts.ShowSuggestion();
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.SelectionText, Does.StartWith("Öneri 1/" + _advisor.Count + ": net +"));
            Assert.That(_texts.SelectionText, Does.EndWith(" sn. Hasar hesaba katılmaz."));
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("SONRAKİ ÖNERİ"));

            _draft.Clear();
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.SelectionText, Is.Empty);
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("ÖNERİLEN ROTA"));
        }

        [Test]
        public void CargoLabels_SumTheWagonsOfEachStation()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < 2; i++)
            {
                DLNode<ShipModuleState> wagon = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f));
                chain.LoadPayload(wagon, 10);
                wagon.Value.CargoValue = 200f;
                wagon.Value.CargoDestinationId = 4;
            }

            _texts.RefreshCargo(chain);
            Assert.That(_texts.CargoLabel(3), Is.EqualTo("Teslim: 2 vagon, 400 kr"));
            Assert.That(_texts.CargoLabel(1), Is.Null);

            chain.Attached.Tail.Value.Integrity = 50f; // hasar geliri düşürür
            _texts.RefreshCargo(chain);
            Assert.That(_texts.CargoLabel(3), Is.EqualTo("Teslim: 2 vagon, 300 kr"));

            TestDelegate unchanged = () => _texts.RefreshCargo(chain);
            unchanged();
            Assert.That(unchanged, Is.Not.AllocatingGCMemory());
            _texts.RefreshCargo(null);
            Assert.That(_texts.CargoLabel(3), Is.Null);
        }

        [Test]
        public void ConfirmText_ListsTheStops()
        {
            Plan(RouteEdgeKind.Safe, 3);
            _texts.ShowConfirmation();
            Assert.That(_texts.ConfirmText, Is.EqualTo("Güzergâh kilitli: S1  ->  1. S2  ->  2. S3"));
        }

        [Test]
        public void ConfirmText_KeepsTheProfitOfTheSuggestion()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f));
            chain.LoadPayload(wagon, 10);
            wagon.Value.CargoValue = 800f;
            wagon.Value.CargoDestinationId = 2;
            RouteCostModel costs = RouteAdvisor.BuildCosts(10f, 5f, 10f, 100f, 2f);
            Assert.That(_advisor.Suggest(chain, new ReputationModel(100f), in costs), Is.EqualTo(RouteAdviceResult.Shown));
            _texts.ShowSuggestion();
            _texts.Refresh(60f, 100f);
            _texts.ShowConfirmation();
            Assert.That(_texts.ConfirmText, Does.StartWith("Güzergâh kilitli: S1  ->  1. S2\nÖneri 1/"));
        }

        // ------------------------------------------------------------------ Kilit

        [Test]
        public void Lock_KeepsTheMapOpen_AndGivesTheHintOnce_WhenItCloses()
        {
            Plan(RouteEdgeKind.Safe, 2);
            var route = new RouteConfirm();
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.None));

            route.Confirm(_plan);
            Assert.That(route.IsConfirmed, Is.True);
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(route.Tick(_plan, true), Is.EqualTo(RouteConfirmStep.None), "Harita kendiliğinden kapanmamalı.");
            }

            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.Finished));
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.None));
            Assert.That(route.IsConfirmed, Is.True, "Harita kapansa da rota kilitli kalır.");
        }

        [Test]
        public void Lock_MovesToTheNewRoute_AndIsLostWhenTheRouteChangesOutsideTheMap()
        {
            Plan(RouteEdgeKind.Safe, 3);
            var route = new RouteConfirm();
            route.Confirm(_plan);
            _draft.Plan(RouteEdgeKind.Shortcut);
            Assert.That(route.Tick(_plan, true), Is.EqualTo(RouteConfirmStep.None));
            route.Confirm(_plan);
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.Finished));

            _draft.Undo(); // harita kapalıyken Ctrl+Z
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.Cancelled));
            Assert.That(route.IsConfirmed, Is.False);
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.None));

            route.Confirm(_plan);
            route.Cancel();
            Assert.That(route.IsConfirmed, Is.False);
            Assert.That(route.Tick(_plan, false), Is.EqualTo(RouteConfirmStep.None));
            Assert.Throws<ArgumentNullException>(() => route.Confirm(null));
        }

        [Test]
        public void Lock_DoesNotAllocate()
        {
            Plan(RouteEdgeKind.Safe, 2, 3);
            var route = new RouteConfirm();
            TestDelegate cycle = () =>
            {
                route.Confirm(_plan);
                route.Tick(_plan, true);
                route.Tick(_plan, false);
                route.Cancel();
            };

            cycle();
            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
