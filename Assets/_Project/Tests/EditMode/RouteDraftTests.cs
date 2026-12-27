using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="RouteDraft"/>: istasyon seçme, güvenli/kestirme yol kurma, son durağı
    /// değiştirme, temizleme, geri alma sırası ve Zero-GC. Harita oyundaki gibi 6 istasyonlu halkadır: komşular güvenli,
    /// diğerleri kestirme hatla bağlıdır.
    /// </summary>
    public class RouteDraftTests
    {
        private RoutePlan _plan;
        private RouteEditHistory _history;
        private RouteDraft _draft;

        [SetUp]
        public void SetUp()
        {
            var ring = new[]
            {
                new StarNode(1, "A", -8f, 0.5f), new StarNode(2, "B", -5.5f, 6f), new StarNode(3, "C", 3.5f, 6.8f),
                new StarNode(4, "D", 7.8f, 3f), new StarNode(5, "E", 2.5f, -2f), new StarNode(6, "F", -4f, -5f),
            };
            _plan = new RoutePlan(StarMap.CreateRing(ring, 22f, 2.3f), startNodeId: 1);
            _history = new RouteEditHistory(8);
            _draft = new RouteDraft(_plan, _history);
        }

        private void Select(params int[] nodeIds)
        {
            foreach (int id in nodeIds)
            {
                Assert.That(_draft.Toggle(id), Is.EqualTo(RouteDraftResult.Done));
            }
        }

        private void AssertSelection(params int[] nodeIds)
        {
            Assert.That(_draft.Count, Is.EqualTo(nodeIds.Length));
            for (int i = 0; i < nodeIds.Length; i++)
            {
                Assert.That(_draft[i], Is.EqualTo(nodeIds[i]), "sıra " + i);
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

        // ------------------------------------------------------------------ Seçme

        [Test]
        public void Toggle_KeepsClickOrder_AndSecondClickOnTheLastRemovesIt()
        {
            Select(3, 5, 2);
            AssertSelection(3, 5, 2);

            Select(2);
            AssertSelection(3, 5);

            // Son olmayan istasyona tıklamak onu çıkarmaz, yeniden uğranacak durak yapar
            Select(3);
            AssertSelection(3, 5, 3);
        }

        [Test]
        public void Toggle_WhereTheRouteAlreadyEnds_IsRefusedOnlyAsTheFirstStop()
        {
            Assert.That(_draft.Toggle(1), Is.EqualTo(RouteDraftResult.AlreadyThere));
            AssertSelection();

            Select(2, 1);
            AssertSelection(2, 1);
        }

        [Test]
        public void Toggle_BeyondTheLimit_ChangesNothing()
        {
            for (int i = 0; i < RouteDraft.MaxWaypoints; i++)
            {
                Select(i % 2 == 0 ? 2 : 3);
            }

            Select(5);
            Assert.That(_draft.Count, Is.EqualTo(RouteDraft.MaxWaypoints));
            Assert.That(_draft[RouteDraft.MaxWaypoints - 1], Is.EqualTo(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = _draft[RouteDraft.MaxWaypoints]; });
        }

        // ------------------------------------------------------------------ Rota kurma

        [Test]
        public void Plan_Safe_GoesThroughNeighbours_AndIsOneUndoStep()
        {
            Select(3, 5);

            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.Done));

            AssertRoute(1, 2, 3, 4, 5);
            AssertSelection();
            Assert.That(_history.UndoCount, Is.EqualTo(1));
            Assert.That(_draft.Undo(), Is.True);
            AssertRoute(1);
            _history.Redo();
            AssertRoute(1, 2, 3, 4, 5);
        }

        [Test]
        public void Plan_Shortcut_GoesDirect_ButUsesTheSafeLineBetweenNeighbours()
        {
            Select(3, 4);
            _draft.Plan(RouteEdgeKind.Shortcut);

            AssertRoute(1, 3, 4);
            _plan.Map.TryGetEdge(_plan.GetEdgeIdAt(0), out RouteEdge first);
            _plan.Map.TryGetEdge(_plan.GetEdgeIdAt(1), out RouteEdge second);
            Assert.That(first.Kind, Is.EqualTo(RouteEdgeKind.Shortcut));
            Assert.That(second.Kind, Is.EqualTo(RouteEdgeKind.Safe));
        }

        [Test]
        public void Plan_ContinuesFromTheEndOfTheRoute()
        {
            Select(2);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(3);
            _draft.Plan(RouteEdgeKind.Safe);

            AssertRoute(1, 2, 3);
            Assert.That(_history.UndoCount, Is.EqualTo(2));
        }

        [Test]
        public void Plan_WithoutSelection_ChangesNothing()
        {
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.NothingSelected));
            AssertRoute(1);
            Assert.That(_history.CanUndo, Is.False);
        }

        [Test]
        public void Plan_WithoutAnyPath_KeepsTheSelection()
        {
            var map = new StarMap(3, 1);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 1f, 0f));
            map.AddNode(new StarNode(3, "C", 2f, 0f));
            map.AddEdge(new RouteEdge(12, 1, 2, RouteEdgeKind.Safe, 100f));
            _plan = new RoutePlan(map, startNodeId: 1);
            _draft = new RouteDraft(_plan, _history);
            Select(2, 3);

            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.NoPath));
            AssertSelection(2, 3);
            AssertRoute(1);
        }

        [Test]
        public void BuildTour_IsOnlyAPreview()
        {
            var buffer = new int[RouteDraft.MaxTourEdges];
            Assert.That(_draft.BuildTour(RouteEdgeKind.Safe, buffer), Is.EqualTo(0));

            Select(3);
            Assert.That(_draft.BuildTour(RouteEdgeKind.Safe, buffer), Is.EqualTo(2));
            Assert.That(_draft.BuildTour(RouteEdgeKind.Shortcut, buffer), Is.EqualTo(1));
            Assert.That(_draft.BuildTour(RouteEdgeKind.Safe, new int[1]), Is.EqualTo(0), "diziye sığmayan yol");
            AssertSelection(3);
            AssertRoute(1);
        }

        // ------------------------------------------------------------------ Kilitli rotanın türünü değiştirme

        [Test]
        public void OtherKind_WithoutANewSelection_RebuildsTheSameStops_InOneUndoStep()
        {
            Select(3, 5);
            _draft.Plan(RouteEdgeKind.Safe);
            Assert.That(_draft.Plan(RouteEdgeKind.Shortcut), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(1, 3, 5);
            Assert.That(_history.UndoCount, Is.EqualTo(2));

            _draft.Undo();
            AssertRoute(1, 2, 3, 4, 5);
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 3, 5);
            _draft.Plan(RouteEdgeKind.Safe);
            AssertRoute(1, 2, 3, 4, 5);
            _draft.Undo();
            _draft.Undo();
            _draft.Undo();
            AssertRoute(1);
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.NothingSelected), "Geri alınan seçim unutulmalı.");
        }

        [Test]
        public void SameKind_PressedAgain_AddsNoUndoStep()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Safe);
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(1, 2, 3);
            Assert.That(_history.UndoCount, Is.EqualTo(1));
        }

        [Test]
        public void OtherKind_RebuildsTheWholeRoute_AfterItWasExtended()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(5);
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 2, 3, 5);
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 3, 5);
            _draft.Undo();
            AssertRoute(1, 2, 3, 5);
            _draft.Undo();
            AssertRoute(1, 2, 3);
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 3);
        }

        [Test]
        public void AfterASuggestion_TheOwnSelectionComesBack_AndNewStopsExtendTheSuggestion()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Shortcut);
            Assert.That(_plan.Map.TryFindEdge(1, 6, RouteEdgeKind.Safe, out RouteEdge suggested), Is.True);
            _history.Do(new ReplaceRouteCommand(_plan, new[] { suggested.EdgeId }, 1)); // önerinin yaptığı
            AssertRoute(1, 6);
            _draft.Plan(RouteEdgeKind.Safe);
            AssertRoute(1, 2, 3);

            _draft.Undo();
            AssertRoute(1, 6);
            Select(4);
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 6, 4);
            _draft.Plan(RouteEdgeKind.Safe);
            AssertRoute(1, 6, 5, 4);
        }

        [Test]
        public void OtherKind_FollowsTheChangedLastStop_ButNotAClearedOrFinishedRoute()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Shortcut);
            Select(5);
            _draft.ChangeLastStop();
            _draft.Plan(RouteEdgeKind.Safe);
            AssertRoute(1, 6, 5);

            _draft.Clear();
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.NothingSelected));
            _draft.Undo();
            _draft.Plan(RouteEdgeKind.Shortcut);
            AssertRoute(1, 5);

            _draft.ForgetChoice(); // kalkış
            Assert.That(_draft.Plan(RouteEdgeKind.Safe), Is.EqualTo(RouteDraftResult.NothingSelected));
            AssertRoute(1, 5);
        }

        // ------------------------------------------------------------------ Son durağı değiştirme

        [Test]
        public void ChangeLastStop_ReplacesOnlyTheLastStop_AndUndoBringsItBack()
        {
            Select(2, 3);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(1);

            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.Done));
            AssertRoute(1, 2, 1);
            AssertSelection();

            _draft.Undo();
            AssertRoute(1, 2, 3);
        }

        [Test]
        public void ChangeLastStop_KeepsTheKindOfTheOldLeg()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Shortcut);
            Select(5);
            _draft.ChangeLastStop();
            AssertRoute(1, 5);

            _draft.Clear();
            Select(2);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(3);
            _draft.ChangeLastStop();
            AssertRoute(1, 2, 3); // güvenli etabın yerine güvenli yol
        }

        [Test]
        public void ChangeLastStop_WithoutRouteOrNewTarget_IsRefused()
        {
            Select(3);
            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.NoStopToChange));

            _draft.Plan(RouteEdgeKind.Shortcut);
            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.NothingSelected));
            Select(1); // etabın çıktığı istasyon
            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.NothingSelected));
            Select(3); // zaten son durak
            Assert.That(_draft.ChangeLastStop(), Is.EqualTo(RouteDraftResult.NothingSelected));
            AssertRoute(1, 3);
        }

        // ------------------------------------------------------------------ Temizleme ve geri alma sırası

        [Test]
        public void Clear_SelectionOnly_ComesBackWithOneUndo()
        {
            Select(3, 5);
            Assert.That(_draft.Clear(), Is.True);
            AssertSelection();
            Assert.That(_history.CanUndo, Is.False);

            Assert.That(_draft.Undo(), Is.True);
            AssertSelection(3, 5);
        }

        [Test]
        public void Clear_Route_ComesBackWithOneUndo()
        {
            Select(3);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(5);

            Assert.That(_draft.Clear(), Is.True);
            AssertRoute(1);
            AssertSelection();

            _draft.Undo();
            AssertRoute(1, 2, 3);
            AssertSelection();
        }

        [Test]
        public void Clear_IsClosed_WhenEmptyOrInFlight()
        {
            Assert.That(_draft.CanClear, Is.False);
            Assert.That(_draft.Clear(), Is.False);

            Select(3);
            Assert.That(_draft.CanClear, Is.True);
            _plan.SetDocked(false);
            Assert.That(_draft.CanClear, Is.False);
            Assert.That(_draft.Clear(), Is.False);
            AssertSelection(3);
        }

        [Test]
        public void Undo_TakesBackTheSelectionFirst_ThenTheRoute()
        {
            Select(2);
            _draft.Plan(RouteEdgeKind.Safe);
            Select(3, 4);

            _draft.Undo();
            AssertSelection(3);
            AssertRoute(1, 2);
            _draft.Undo();
            AssertSelection();
            AssertRoute(1, 2);
            _draft.Undo();
            AssertRoute(1);
            Assert.That(_draft.Undo(), Is.False);
        }

        [Test]
        public void ClearedSelection_IsForgotten_AfterANewClickOrReset()
        {
            Select(3, 5);
            _draft.Clear();
            Select(4);
            _draft.Undo();
            Assert.That(_draft.Undo(), Is.False);
            AssertSelection();

            Select(3, 5);
            _draft.Clear();
            _draft.Reset(); // harita kapandı
            Assert.That(_draft.Undo(), Is.False);
            AssertSelection();
        }

        [Test]
        public void ZeroGC_SelectingPreviewingAndUndoingDoNotAllocate()
        {
            var buffer = new int[RouteDraft.MaxTourEdges];

            void Edit()
            {
                _draft.Toggle(3);
                _draft.Toggle(5);
                _draft.BuildTour(RouteEdgeKind.Safe, buffer);
                _draft.BuildTour(RouteEdgeKind.Shortcut, buffer);
                _draft.Undo();
                _draft.Clear();
                _draft.Undo();
                _draft.Reset();
            }

            Edit(); // Warm-up (JIT)
            Assert.That(() => { Edit(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
