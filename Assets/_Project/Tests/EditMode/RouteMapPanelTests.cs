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
    /// Katman: <c>Game.Tests.EditMode</c>. Rota haritasının yazıları ve GÜZERGÂHI ONAYLA kuralı. Harita 6 istasyonlu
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
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), 0f, 0f);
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
                    FirstStormDelay = 10f, StormWarning = 10f, StormDuration = 1000f, StormGapMin = 10f, StormGapMax = 20f,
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
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("Önerilen Rota"));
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
            Plan(RouteEdgeKind.Safe, 2, 3, 4, 5, 6, 1); // bütün halka: fırtınalı hat da içinde
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.Info(2), Is.EqualTo("<color=#FF7A1F>Fırtına: yağmur riski %90</color>"));
            Assert.That(_texts.SelectionText, Is.EqualTo("<color=#FF7A1F>Rota fırtınalı hattan geçiyor.</color>"));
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
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("Sonraki Öneri"));

            _draft.Clear();
            _texts.Refresh(60f, 100f);
            Assert.That(_texts.SelectionText, Is.Empty);
            Assert.That(_texts.SuggestButtonText, Is.EqualTo("Önerilen Rota"));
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
            Assert.That(_texts.ConfirmText, Is.EqualTo("Güzergâh onaylandı: S1  ->  1. S2  ->  2. S3"));
        }

        // ------------------------------------------------------------------ Onay

        [Test]
        public void Confirm_ClosesTheMapAfterTheDelay_Once()
        {
            Plan(RouteEdgeKind.Safe, 2);
            var confirm = new RouteConfirm();
            Assert.That(confirm.Tick(_plan, true, 100f), Is.EqualTo(RouteConfirmStep.None));

            confirm.Confirm(_plan, 10f);
            Assert.That(confirm.IsConfirmed, Is.True);
            Assert.That(confirm.Tick(_plan, true, 11.4f), Is.EqualTo(RouteConfirmStep.None));
            Assert.That(confirm.Tick(_plan, true, 11.5f), Is.EqualTo(RouteConfirmStep.Finished));
            Assert.That(confirm.Tick(_plan, true, 12f), Is.EqualTo(RouteConfirmStep.None));
            Assert.That(confirm.IsConfirmed, Is.True, "Harita kapansa da rota onaylı kalır.");
        }

        [Test]
        public void Confirm_DoesNotWait_WhenTheMapIsAlreadyClosed()
        {
            Plan(RouteEdgeKind.Safe, 2);
            var confirm = new RouteConfirm();
            confirm.Confirm(_plan, 10f);
            Assert.That(confirm.Tick(_plan, false, 10.1f), Is.EqualTo(RouteConfirmStep.Finished));
        }

        [Test]
        public void Confirm_IsLost_WhenTheRouteChanges()
        {
            Plan(RouteEdgeKind.Safe, 2);
            var confirm = new RouteConfirm();
            confirm.Confirm(_plan, 10f);
            Plan(RouteEdgeKind.Safe, 3);
            Assert.That(confirm.Tick(_plan, true, 20f), Is.EqualTo(RouteConfirmStep.Cancelled));
            Assert.That(confirm.IsConfirmed, Is.False);
            Assert.That(confirm.Tick(_plan, true, 20f), Is.EqualTo(RouteConfirmStep.None));

            confirm.Confirm(_plan, 30f);
            confirm.Cancel();
            Assert.That(confirm.IsConfirmed, Is.False);
            Assert.That(confirm.Tick(_plan, true, 40f), Is.EqualTo(RouteConfirmStep.None));
            Assert.Throws<ArgumentNullException>(() => confirm.Confirm(null, 0f));
        }

        [Test]
        public void Confirm_DoesNotAllocate()
        {
            Plan(RouteEdgeKind.Safe, 2, 3);
            var confirm = new RouteConfirm();
            TestDelegate cycle = () =>
            {
                confirm.Confirm(_plan, 10f);
                confirm.Tick(_plan, true, 10.5f);
                confirm.Tick(_plan, true, 12f);
                confirm.Cancel();
            };

            cycle();
            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
