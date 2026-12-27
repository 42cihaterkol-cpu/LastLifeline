using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="StarMap"/>, <see cref="RoutePlan"/> ve
    /// <see cref="RouteEditHistory"/> (<c>INavigationCommand</c>) birim testleri:
    /// güvenli/kestirme hat seçimi, Undo/Redo, yeni <c>Do</c> sonrası <c>_redo</c> temizliği,
    /// 200 adımlık tam geri alma hedefi ve Zero-GC doğrulaması.
    /// </summary>
    public class RouteEditHistoryTests
    {
        private static StarMap CreateSampleMap()
        {
            var map = new StarMap(8, 16);
            map.AddNode(new StarNode(1, "Alpha Dock", 0f, 0f));
            map.AddNode(new StarNode(2, "Ceres Outpost", 10f, 4f));
            map.AddNode(new StarNode(3, "Helios BioLab", 22f, -3f));
            map.AddNode(new StarNode(4, "Vega Colony", 35f, 2f));

            // 1 -> 2: Güvenli (uzun, düşük risk) ve Kestirme (kısa, yüksek tehlike + enkaz sinyali)
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, distance: 120f, hazardFactor: 1.0f));
            map.AddEdge(new RouteEdge(102, 1, 2, RouteEdgeKind.Shortcut, distance: 70f, hazardFactor: 2.2f, hasDerelictSignal: true));

            // 2 -> 3
            map.AddEdge(new RouteEdge(201, 2, 3, RouteEdgeKind.Safe, distance: 150f, hazardFactor: 1.1f));
            map.AddEdge(new RouteEdge(202, 2, 3, RouteEdgeKind.Shortcut, distance: 85f, hazardFactor: 2.5f));

            // 3 -> 4
            map.AddEdge(new RouteEdge(301, 3, 4, RouteEdgeKind.Safe, distance: 110f, hazardFactor: 1.0f));
            map.AddEdge(new RouteEdge(302, 3, 4, RouteEdgeKind.Shortcut, distance: 65f, hazardFactor: 2.0f));

            // 4 -> 1 (döngüsel 200 adım testi için dönüş hattı)
            map.AddEdge(new RouteEdge(401, 4, 1, RouteEdgeKind.Safe, distance: 140f, hazardFactor: 1.0f));
            map.AddEdge(new RouteEdge(402, 4, 1, RouteEdgeKind.Shortcut, distance: 80f, hazardFactor: 2.3f));

            return map;
        }

        [Test]
        public void StarMap_FindsSafeAndShortcutEdges_AndComputesEffectiveCost()
        {
            StarMap map = CreateSampleMap();

            Assert.That(map.TryFindEdge(1, 2, RouteEdgeKind.Safe, out RouteEdge safe), Is.True);
            Assert.That(map.TryFindEdge(1, 2, RouteEdgeKind.Shortcut, out RouteEdge shortcut), Is.True);
            Assert.That(safe.Distance, Is.GreaterThan(shortcut.Distance));
            Assert.That(safe.HasDerelictSignal, Is.False);
            Assert.That(shortcut.HasDerelictSignal, Is.True);
            Assert.That(shortcut.EffectiveCost, Is.EqualTo(70f * 2.2f).Within(1e-3f));

            Assert.That(map.TryFindAlternateEdge(1, 2, safe.EdgeId, out RouteEdge alt), Is.True);
            Assert.That(alt.EdgeId, Is.EqualTo(shortcut.EdgeId));

            var outgoing = new RouteEdge[4];
            Assert.That(map.GetOutgoingEdges(1, outgoing), Is.EqualTo(2));
        }

        [Test]
        public void DoUndoRedo_AddSwitchRemove_AndNewDoClearsRedo()
        {
            StarMap map = CreateSampleMap();
            var plan = new RoutePlan(map, startNodeId: 1);
            var history = new RouteEditHistory();

            history.Do(new AddStopCommand(plan, 101)); // 1 --safe--> 2
            history.Do(new AddStopCommand(plan, 201)); // 2 --safe--> 3
            history.Do(new SwitchRouteEdgeCommand(plan, legIndex: 0, newEdgeId: 102)); // 1 --shortcut--> 2

            Assert.That(plan.StopCount, Is.EqualTo(3));
            Assert.That(plan.GetEdgeIdAt(0), Is.EqualTo(102));
            Assert.That(plan.CalculateTotalDistance(), Is.EqualTo(70f + 150f).Within(1e-3f));

            // Undo: kestirmeden güvenliye dön
            Assert.That(history.Undo(), Is.True);
            Assert.That(plan.GetEdgeIdAt(0), Is.EqualTo(101));
            Assert.That(history.CanRedo, Is.True);

            // Yeni bir Do çağrısı Redo yığınını temizlemeli
            history.Do(new RemoveLastStopCommand(plan));
            Assert.That(history.RedoCount, Is.EqualTo(0));
            Assert.That(history.CanRedo, Is.False);
            Assert.That(plan.StopCount, Is.EqualTo(2));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(2));

            // Undo: çıkarılan durağı aynı hatla (201) geri getir
            Assert.That(history.Undo(), Is.True);
            Assert.That(plan.StopCount, Is.EqualTo(3));
            Assert.That(plan.GetEdgeIdAt(1), Is.EqualTo(201));

            // Redo: tekrar çıkar
            Assert.That(history.Redo(), Is.True);
            Assert.That(plan.StopCount, Is.EqualTo(2));
        }

        [Test]
        public void TwoHundredSteps_UndoRestoresInitialMapStateIdentically_AndRedoRestoresFinal()
        {
            // Ders dokümanı (Slayt 15) ve GEMINI.md hedefi: 200 adım geri alma haritayı başlangıç haline birebir döndürmeli
            StarMap map = CreateSampleMap();
            var plan = new RoutePlan(map, startNodeId: 1, initialCapacity: 256);
            var history = new RouteEditHistory(initialCapacity: 256);

            int[] cycleSafeEdges = { 101, 201, 301, 401 };
            int[] cycleShortcutEdges = { 102, 202, 302, 402 };

            // 200 karışık hamle: durak ekleme, güvenli<->kestirme değişimi ve son durak çıkarma
            for (int step = 0; step < 200; step++)
            {
                int mod = step % 5;
                if (mod == 3 && plan.EdgeCount > 0)
                {
                    int lastLeg = plan.EdgeCount - 1;
                    int from = plan.GetStopAt(lastLeg);
                    int to = plan.GetStopAt(lastLeg + 1);
                    int currentEdge = plan.GetEdgeIdAt(lastLeg);
                    Assert.That(map.TryFindAlternateEdge(from, to, currentEdge, out RouteEdge alt), Is.True);
                    history.Do(new SwitchRouteEdgeCommand(plan, lastLeg, alt.EdgeId));
                }
                else if (mod == 4 && plan.EdgeCount > 1)
                {
                    history.Do(new RemoveLastStopCommand(plan));
                }
                else
                {
                    int fromIdx = plan.CurrentEndNodeId - 1;
                    int edgeId = (step % 2 == 0) ? cycleSafeEdges[fromIdx] : cycleShortcutEdges[fromIdx];
                    history.Do(new AddStopCommand(plan, edgeId));
                }
            }

            Assert.That(history.UndoCount, Is.EqualTo(200));

            int finalStopCount = plan.StopCount;
            int finalEdgeCount = plan.EdgeCount;
            var expectedStops = new int[finalStopCount];
            var expectedEdges = new int[finalEdgeCount];
            plan.CopyStopsTo(expectedStops);
            plan.CopyEdgesTo(expectedEdges);

            // 200 adımın tamamını geri al
            int undone = 0;
            while (history.Undo())
            {
                undone++;
            }

            Assert.That(undone, Is.EqualTo(200));
            Assert.That(plan.StopCount, Is.EqualTo(1));
            Assert.That(plan.EdgeCount, Is.EqualTo(0));
            Assert.That(plan.StartNodeId, Is.EqualTo(1));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(1));
            Assert.That(plan.CalculateTotalDistance(), Is.EqualTo(0f));

            // 200 adımı yeniden uygula -> son durumla birebir aynı olmalı
            int redone = 0;
            while (history.Redo())
            {
                redone++;
            }

            Assert.That(redone, Is.EqualTo(200));
            Assert.That(plan.StopCount, Is.EqualTo(finalStopCount));
            Assert.That(plan.EdgeCount, Is.EqualTo(finalEdgeCount));

            var actualStops = new int[finalStopCount];
            var actualEdges = new int[finalEdgeCount];
            plan.CopyStopsTo(actualStops);
            plan.CopyEdgesTo(actualEdges);
            Assert.That(actualStops, Is.EqualTo(expectedStops));
            Assert.That(actualEdges, Is.EqualTo(expectedEdges));
        }

        [Test]
        public void RouteEditing_LockedInFlight()
        {
            StarMap map = CreateSampleMap();
            var plan = new RoutePlan(map, startNodeId: 1, isDocked: true);
            plan.AddStop(101); // 1 -> 2
            plan.AddStop(202); // 2 -> 3 (Kestirme)

            // Sefere çık -> rota düzenleme kilitlenmeli
            plan.SetDocked(false);
            Assert.Throws<InvalidOperationException>(() => plan.AddStop(301));
            Assert.Throws<InvalidOperationException>(() => plan.RemoveLastStop(out _, out _));
            Assert.Throws<InvalidOperationException>(() => plan.SetLegEdge(0, 102, out _));
        }

        [Test]
        public void UndoRedoLoop_WithinPreallocatedCommands_AllocatesZeroGCMemory()
        {
            StarMap map = CreateSampleMap();
            var plan = new RoutePlan(map, startNodeId: 1, initialCapacity: 16);
            var history = new RouteEditHistory(initialCapacity: 16);

            history.Do(new AddStopCommand(plan, 101));
            history.Do(new SwitchRouteEdgeCommand(plan, 0, 102));
            history.Do(new AddStopCommand(plan, 201));

            TestDelegate cycle = () =>
            {
                while (history.Undo())
                {
                }

                while (history.Redo())
                {
                }

                _ = plan.CalculateTotalDistance();
                _ = plan.CalculateTotalHazardCost();
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void ClearRouteCommand_ClearsAllStops_RestoresOnUndo_AndRejectsInFlight()
        {
            StarMap map = CreateSampleMap();
            var plan = new RoutePlan(map, startNodeId: 1, initialCapacity: 16, isDocked: true);
            var history = new RouteEditHistory(initialCapacity: 16);

            history.Do(new AddStopCommand(plan, 101));
            history.Do(new AddStopCommand(plan, 202));
            history.Do(new AddStopCommand(plan, 301));
            Assert.That(plan.EdgeCount, Is.EqualTo(3));

            history.Do(new ClearRouteCommand(plan));
            Assert.That(plan.EdgeCount, Is.EqualTo(0));
            Assert.That(plan.StopCount, Is.EqualTo(1));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(1));

            // Geri Al: tüm duraklar ve hatlar birebir geri gelmeli
            Assert.That(history.Undo(), Is.True);
            Assert.That(plan.EdgeCount, Is.EqualTo(3));
            Assert.That(plan.GetEdgeIdAt(0), Is.EqualTo(101));
            Assert.That(plan.GetEdgeIdAt(1), Is.EqualTo(202));
            Assert.That(plan.GetEdgeIdAt(2), Is.EqualTo(301));

            // İleri Al: tekrar temizlemeli
            Assert.That(history.Redo(), Is.True);
            Assert.That(plan.EdgeCount, Is.EqualTo(0));

            // Undo/Redo döngüsü 0 GC olmalı
            TestDelegate undoRedoCycle = () =>
            {
                history.Undo();
                history.Redo();
            };
            undoRedoCycle();
            Assert.That(undoRedoCycle, Is.Not.AllocatingGCMemory());

            // Seferde (istasyon dışında) rota temizlenememeli
            history.Undo();
            plan.SetDocked(false);
            var inFlightClear = new ClearRouteCommand(plan);
            Assert.Throws<InvalidOperationException>(() => inFlightClear.Execute());
            Assert.That(plan.EdgeCount, Is.EqualTo(3));
        }
    }
}
