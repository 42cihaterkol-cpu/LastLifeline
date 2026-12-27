using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Zaman Pusulası: <see cref="Deque{T}"/>, <see cref="BlackBoxRecorder"/>,
    /// <see cref="RewindCharge"/> ve <see cref="Voyage.RestoreProgress"/> testleri.
    /// </summary>
    public class BlackBoxRecorderTests
    {
        private static ModuleSpec Freight(float integrity = 100f)
            => new ModuleSpec(3, ModuleKind.Freight, 20f, 50, integrity, 0f, 0f, 0f, 2.5f);

        private static ShipChain CreateTrain(int wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < wagons; i++)
            {
                DLNode<ShipModuleState> node = chain.AddModuleLast(Freight());
                chain.LoadPayload(node, 10 + i);
                node.Value.CargoValue = 100f + i;
                node.Value.CargoDestinationId = 2;
            }

            return chain;
        }

        private static ShipFlightState Flight(float x, float fuel)
            => new ShipFlightState(new FlightVector2(x, 0f), new FlightVector2(5f, 0f), 1.5f, x, fuel, 100f);

        // ------------------------------------------------------------------ Deque

        [Test]
        public void Deque_WhenFull_OverwritesOldest_AndPopsNewestFirst()
        {
            var deque = new Deque<int>(3);
            Assert.That(deque.PushBack(1), Is.False);
            deque.PushBack(2);
            deque.PushBack(3);
            Assert.That(deque.IsFull, Is.True);
            Assert.That(deque.PushBack(4), Is.True);
            Assert.That(deque.Count, Is.EqualTo(3));

            Assert.That(deque.TryPeekFront(out int oldest), Is.True);
            Assert.That(oldest, Is.EqualTo(2));
            for (int expected = 4; expected >= 2; expected--)
            {
                Assert.That(deque.TryPopBack(out int value), Is.True);
                Assert.That(value, Is.EqualTo(expected));
            }

            Assert.That(deque.TryPopBack(out _), Is.False);
        }

        [Test]
        public void Deque_MixedEnds_MatchReferenceModel()
        {
            var deque = new Deque<int>(7);
            var model = new System.Collections.Generic.List<int>();
            var rng = new XorShift32(12345u);
            for (int i = 0; i < 5000; i++)
            {
                float roll = rng.NextFloat01();
                if (roll < 0.55f)
                {
                    deque.PushBack(i);
                    model.Add(i);
                    if (model.Count > 7)
                    {
                        model.RemoveAt(0);
                    }
                }
                else
                {
                    bool back = roll < 0.8f;
                    bool popped = back ? deque.TryPopBack(out int value) : deque.TryPopFront(out value);
                    Assert.That(popped, Is.EqualTo(model.Count > 0));
                    if (popped)
                    {
                        int index = back ? model.Count - 1 : 0;
                        Assert.That(value, Is.EqualTo(model[index]));
                        model.RemoveAt(index);
                    }
                }

                Assert.That(deque.Count, Is.EqualTo(model.Count));
            }
        }

        [Test]
        public void Deque_RejectsNonPositiveCapacity_AndClearEmpties()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Deque<int>(0));
            var deque = new Deque<string>(2);
            deque.PushBack("a");
            deque.Clear();
            Assert.That(deque.IsEmpty, Is.True);
            Assert.That(deque.TryPeekBack(out _), Is.False);
        }

        // ------------------------------------------------------------------ BlackBoxRecorder

        [Test]
        public void Recorder_Holds500Records_Under4Megabytes()
        {
            long frameBytes = MemoryMarshal.AsBytes(new Span<BlackBoxFrame>(new BlackBoxFrame[1])).Length;
            Assert.That(BlackBoxRecorder.Capacity, Is.EqualTo(500));
            Assert.That(frameBytes * BlackBoxRecorder.Capacity, Is.LessThan(4L * 1024 * 1024));
        }

        [Test]
        public void Recorder_KeepsOnlyLastTenSeconds()
        {
            ShipChain chain = CreateTrain(1);
            var recorder = new BlackBoxRecorder();
            for (int i = 0; i < 620; i++)
            {
                recorder.Record(chain, Flight(i, 100f), i);
            }

            Assert.That(recorder.Count, Is.EqualTo(500));
            Assert.That(recorder.SecondsRecorded, Is.EqualTo(10f).Within(1e-4f));

            // Kalandan çok istenirse eldeki en eski kayda gider
            Assert.That(recorder.TryRewind(chain, 9999, out ShipFlightState flight, out float progress), Is.True);
            Assert.That(flight.Position.X, Is.EqualTo(120f).Within(1e-4f));
            Assert.That(progress, Is.EqualTo(120f).Within(1e-4f));
            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.False);
        }

        [Test]
        public void Rewind_RestoresDetachedWagons_Damage_Cargo_AndFuel()
        {
            ShipChain chain = CreateTrain(4);
            DLNode<ShipModuleState> second = chain.Hull.Next.Next;
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, Flight(50f, 80f), 50f);

            chain.ApplyDamage(second, 40f);
            chain.UnloadPayload(second, 5);
            chain.TryBreakAfter(second);
            Assert.That(chain.AttachedCount, Is.EqualTo(3));

            Assert.That(recorder.TryRewind(chain, 1, out ShipFlightState flight, out _), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(5));
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.Hull.Next.Next, Is.SameAs(second));
            Assert.That(second.Value.Integrity, Is.EqualTo(100f).Within(1e-4f));
            Assert.That(second.Value.CurrentLoad, Is.EqualTo(11));
            Assert.That(second.Value.CargoValue, Is.EqualTo(101f).Within(1e-4f));
            Assert.That(second.Value.CargoDestinationId, Is.EqualTo(2));
            Assert.That(flight.Fuel, Is.EqualTo(80f).Within(1e-4f));
        }

        [Test]
        public void Rewind_RestoresRepairKitCount_AlongWithWagonDamage()
        {
            ShipChain chain = CreateTrain(2);
            DLNode<ShipModuleState> wagon = chain.Hull.Next;
            Assert.That(chain.TryAddRepairKit(2), Is.True);
            chain.ApplyDamage(wagon, 40f); // 60/100

            var recorder = new BlackBoxRecorder();
            ShipFlightState state = Flight(20f, 75f);
            Assert.That(recorder.Record(chain, in state, 20f), Is.True);

            Assert.That(chain.TryStartRepair(currentSpeed: 0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(ShipChain.RepairDurationSeconds, currentSpeed: 0f, out RepairResult repaired), Is.True);
            Assert.That(repaired.Succeeded, Is.True);
            Assert.That(chain.RepairKits, Is.EqualTo(1));
            Assert.That(wagon.Value.Integrity, Is.EqualTo(100f).Within(1e-4f));

            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.RepairKits, Is.EqualTo(2));
            Assert.That(wagon.Value.Integrity, Is.EqualTo(60f).Within(1e-4f));
            Assert.That(chain.Hull.Value.SpareParts, Is.EqualTo(0));

            TestDelegate zeroGcCycle = () =>
            {
                recorder.Record(chain, in state, 20f);
                chain.TryStartRepair(0f);
                chain.StepRepair(ShipChain.RepairDurationSeconds, 0f, out _);
                recorder.TryRewind(chain, 1, out _, out _);
            };
            zeroGcCycle();
            Assert.That(zeroGcCycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Rewind_CancelsInProgressRepair_WithoutSpendingKit()
        {
            ShipChain chain = CreateTrain(2);
            DLNode<ShipModuleState> wagon = chain.Hull.Next;
            Assert.That(chain.TryAddRepairKit(2), Is.True);
            chain.ApplyDamage(wagon, 40f); // 60/100

            var recorder = new BlackBoxRecorder();
            ShipFlightState state = Flight(20f, 75f);
            Assert.That(recorder.Record(chain, in state, 20f), Is.True);

            Assert.That(chain.TryStartRepair(0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(2f, 0f, out _), Is.False);
            Assert.That(chain.IsRepairing, Is.True);
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(3f).Within(1e-4f));

            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairingModuleId, Is.EqualTo(-1));
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(0f));
            Assert.That(chain.RepairKits, Is.EqualTo(2));
            Assert.That(wagon.Value.Integrity, Is.EqualTo(60f).Within(1e-4f));
        }

        [Test]
        public void Rewind_BringsBackDestroyedWagon_InItsOldPlace()
        {
            ShipChain chain = CreateTrain(3);
            int destroyedId = chain.Hull.Next.Next.Value.ModuleId;
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, Flight(0f, 90f), 0f);

            chain.ApplyDamage(chain.Hull.Next.Next, 1000f);
            Assert.That(chain.ContainsModule(destroyedId), Is.False);

            recorder.TryRewind(chain, 1, out _, out _);
            Assert.That(chain.ContainsModule(destroyedId), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            int expectedId = 0;
            for (DLNode<ShipModuleState> n = chain.Hull; n != null; n = n.Next)
            {
                Assert.That(n.Value.ModuleId, Is.EqualTo(expectedId++));
            }

            Assert.That(chain.Attached.Tail.Value.CurrentLoad, Is.EqualTo(12));
        }

        [Test]
        public void Rewind_ToMomentWithDetachedPart_KeepsSlotAndRemovesNewcomers()
        {
            ShipChain chain = CreateTrain(3);
            chain.TryBreakAfter(chain.Hull.Next);
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, Flight(0f, 90f), 0f);

            DLNode<ShipModuleState> derelict = chain.SpawnDerelictWagon(
                Freight(), new FlightVector2(-20f, 0f), 0f, DerelictRevealOutcome.None);
            float cooldown = chain.RecoupleCooldownRemaining;
            chain.StepDetached(0.5f);

            recorder.TryRewind(chain, 1, out _, out _);
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(chain.TotalDetachedModuleCount, Is.EqualTo(2));
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(chain.RecoupleCooldownRemaining, Is.EqualTo(cooldown).Within(1e-4f));
            Assert.That(chain.ContainsModule(derelict.Value.ModuleId), Is.False);
        }

        [Test]
        public void Record_WhenTooManyWagons_DropsRecordsInsteadOfLosingWagons()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, Flight(0f, 90f), 0f);
            for (int part = 0; part < 3; part++)
            {
                for (int i = 0; i < 11; i++)
                {
                    chain.AddModuleLast(Freight());
                }

                chain.TryBreakAfter(chain.Hull);
            }

            Assert.That(recorder.Record(chain, Flight(0f, 90f), 0f), Is.False);
            Assert.That(recorder.Count, Is.EqualTo(0));
            Assert.That(chain.TotalDetachedModuleCount, Is.EqualTo(33));
        }

        [Test]
        public void RecordAndRewind_DoNotAllocate_EvenWhenWagonsExplode()
        {
            ShipChain chain = CreateTrain(6);
            var recorder = new BlackBoxRecorder();
            ShipFlightState flight = Flight(0f, 90f);
            for (int i = 0; i < 500; i++)
            {
                recorder.Record(chain, in flight, 0f);
            }

            TestDelegate run = () =>
            {
                // Hazır düğüm sayısından (32) fazla patlama: düğümler geri kazanılmazsa burada bellek ayrılır
                for (int i = 0; i < 100; i++)
                {
                    recorder.Record(chain, in flight, 0f);
                    chain.ApplyDamage(chain.Hull.Next.Next, 1000f);
                    recorder.TryRewind(chain, 1, out _, out _);
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
            Assert.That(chain.AttachedCount, Is.EqualTo(7));
        }

        // ------------------------------------------------------------------ Olay saati (fırtına, VIP) ve yük süreleri

        private const float Step = 1f / BlackBoxRecorder.RecordsPerSecond;

        private static StarMap TriangleMap()
        {
            var map = new StarMap(3, 3);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 10f, 0f));
            map.AddNode(new StarNode(3, "C", 5f, 9f));
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(201, 2, 3, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(301, 3, 1, RouteEdgeKind.Safe, 100f));
            return map;
        }

        // İlk 10 saniyede: VIP 2'de gelir 5'te gider, fırtına uyarısı 3'te, başlangıcı 6'da, bitişi 8'de
        private static WorldEvents CreateBusyEvents(uint seed = 11u)
        {
            var settings = new WorldEventSettings
            {
                FirstStormDelay = 3f,
                StormWarning = 3f,
                StormDurationMin = 2f,
                StormDuration = 2f,
                StormRadius = 2f,
                StormSpeed = 0.5f,
                StormGapMin = 5f,
                StormGapMax = 9f,
                FirstVipDelay = 2f,
                VipStay = 3f,
                VipGapMin = 4f,
                VipGapMax = 9f,
            };
            return new WorldEvents(TriangleMap(), in settings, seed);
        }

        // Alanın yeri ve hedefi: milimetre farkı bile sayıyı değiştirir
        private static int PlaceKey(float x, float y, float targetX, float targetY)
            => (int)((x * 1000f) + (y * 7000f) + (targetX * 31000f) + (targetY * 57000f)) % 20000;

        private static int StateKey(WorldEvents e)
            => ((int)e.Storm * 10000)
                + (e.Storm != StormPhase.None ? PlaceKey(e.Field.X, e.Field.Y, e.Field.TargetX, e.Field.TargetY) * 100000 : 0)
                + (e.IsVipWaiting ? (e.VipStationId * 10) + e.VipDestinationId : 0);

        [Test]
        public void Scheduler_Restore_RunsReplayedEventsOnce_InOriginalOrder()
        {
            var scheduler = new EventScheduler();
            var log = new int[16];
            int count = 0;
            scheduler.EventDue += e =>
            {
                log[count++] = e.Kind;
                if (e.Kind == 1)
                {
                    scheduler.Schedule(9, 1f);
                }
            };
            scheduler.Schedule(1, 2f);
            scheduler.Schedule(2, 5f);
            scheduler.Schedule(3, 5f);
            scheduler.Schedule(4, 5f);

            var state = new EventSchedulerState();
            Assert.That(scheduler.TryCapture(ref state), Is.True);
            scheduler.Advance(10f);
            Assert.That(count, Is.EqualTo(5));

            count = 0;
            scheduler.Restore(ref state);
            Assert.That(scheduler.Now, Is.EqualTo(0.0).Within(1e-9));
            Assert.That(scheduler.Count, Is.EqualTo(4));
            scheduler.Advance(10f);
            Assert.That(count, Is.EqualTo(5));
            Assert.That(new[] { log[0], log[1], log[2], log[3], log[4] }, Is.EqualTo(new[] { 1, 9, 2, 3, 4 }));
            Assert.That(scheduler.Count, Is.EqualTo(0));
        }

        [Test]
        public void Scheduler_Capture_RefusesMoreEventsThanItHolds()
        {
            var scheduler = new EventScheduler();
            for (int i = 0; i <= EventSchedulerState.MaxEvents; i++)
            {
                scheduler.Schedule(i, 1f);
            }

            var state = new EventSchedulerState();
            Assert.That(scheduler.TryCapture(ref state), Is.False);
        }

        [Test]
        public void Rewind_MovesEventClockBack_AndCountdownsRunBackwards()
        {
            ShipChain chain = CreateTrain(1);
            WorldEvents events = CreateBusyEvents();
            var recorder = new BlackBoxRecorder();
            events.Tick(3.1f, 1);
            for (int i = 0; i < 50; i++)
            {
                recorder.Record(chain, Flight(0f, 90f), 0f, events);
                events.Tick(Step, 1);
            }

            float vip = events.VipSecondsLeft;
            float storm = events.StormSecondsLeft;
            float vipBefore = vip;
            for (int i = 0; i < 50; i++)
            {
                Assert.That(recorder.TryRewind(chain, 1, out _, out _, events), Is.True);
                Assert.That(events.VipSecondsLeft, Is.GreaterThan(vipBefore));
                vipBefore = events.VipSecondsLeft;
            }

            Assert.That(events.VipSecondsLeft, Is.EqualTo(vip + 1f).Within(0.01f));
            Assert.That(events.StormSecondsLeft, Is.EqualTo(storm + 1f).Within(0.01f));
        }

        [Test]
        public void Rewind_UndoesEventsThatStartedOrEnded_ThenReplaysThemExactlyOnce()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                ShipChain chain = CreateTrain(1);
                WorldEvents events = CreateBusyEvents(seed * 7919u);
                int stormChanges = 0;
                events.StormChanged += () => stormChanges++;
                var recorder = new BlackBoxRecorder();
                var trace = new int[BlackBoxRecorder.Capacity];
                for (int i = 0; i < trace.Length; i++)
                {
                    recorder.Record(chain, Flight(0f, 90f), 0f, events);
                    trace[i] = StateKey(events);
                    events.Tick(Step, 1);
                }

                Assert.That(stormChanges, Is.EqualTo(3)); // uyarı, başlangıç, bitiş

                // Geriye doğru her an, kaydedildiği andaki hâliyle görünür
                for (int i = trace.Length - 1; i >= 0; i--)
                {
                    recorder.TryRewind(chain, 1, out _, out _, events);
                    Assert.That(StateKey(events), Is.EqualTo(trace[i]));
                }

                Assert.That(stormChanges, Is.EqualTo(6));
                Assert.That(events.Storm, Is.EqualTo(StormPhase.None));
                Assert.That(events.IsVipWaiting, Is.False);

                // Aynı olaylar aynı anda, birer kez daha çalışır
                for (int i = 0; i < trace.Length; i++)
                {
                    Assert.That(StateKey(events), Is.EqualTo(trace[i]));
                    events.Tick(Step, 1);
                }

                Assert.That(stormChanges, Is.EqualTo(9));
            }
        }

        [Test]
        public void Rewind_RestoresSpoilAndCriticalTimers_AndTheyExpireOnceMore()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(
                new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, 80f, 0f, 8f, 0f, 2.5f));
            DLNode<ShipModuleState> passenger = chain.AddModuleLast(
                new ModuleSpec(2, ModuleKind.Passenger, 10f, 20, 100f, 0f, 0f, 0f, 2.5f, criticalCountdownSeconds: 6f));
            chain.LoadPayload(bio, 10);
            chain.LoadPayload(passenger, 10);
            chain.ApplyDamage(passenger, 80f);
            int spoiled = 0;
            int lost = 0;
            chain.BioCargoSpoiled += _ => spoiled++;
            chain.ModuleCriticalLoss += _ => lost++;

            var recorder = new BlackBoxRecorder();
            for (int pass = 1; pass <= 2; pass++)
            {
                for (int i = 0; i < 499; i++)
                {
                    recorder.Record(chain, Flight(0f, 90f), 0f);
                    chain.TickCargoDecay(Step);
                }

                Assert.That(bio.Value.IsSpoiled, Is.True);
                Assert.That(passenger.Value.IsCriticalLost, Is.True);
                Assert.That(spoiled, Is.EqualTo(pass));
                Assert.That(lost, Is.EqualTo(pass));

                recorder.TryRewind(chain, 499, out _, out _);
                Assert.That(bio.Value.IsSpoiled, Is.False);
                Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(8f).Within(1e-3f));
                Assert.That(passenger.Value.IsCriticalLost, Is.False);
                Assert.That(passenger.Value.RemainingCriticalSeconds, Is.EqualTo(6f).Within(1e-3f));
            }
        }

        [Test]
        public void RecordAndRewind_WithEvents_DoNotAllocate()
        {
            ShipChain chain = CreateTrain(3);
            WorldEvents events = CreateBusyEvents();
            var recorder = new BlackBoxRecorder();
            ShipFlightState flight = Flight(0f, 90f);
            TestDelegate run = () =>
            {
                for (int i = 0; i < 500; i++)
                {
                    recorder.Record(chain, in flight, 0f, events);
                    events.Tick(Step, 1);
                }

                while (recorder.TryRewind(chain, 3, out _, out _, events))
                {
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Hak ve ücret

        [Test]
        public void Charge_CostsOnce_AndRenewsAtStation()
        {
            var wallet = new CreditWallet(700);
            var charge = new RewindCharge();
            Assert.That(charge.TryUse(false, false, 500, wallet), Is.EqualTo(RewindBlock.None));
            Assert.That(wallet.Balance, Is.EqualTo(400));
            Assert.That(charge.TryUse(false, false, 500, wallet), Is.EqualTo(RewindBlock.AlreadyUsed));
            Assert.That(wallet.Balance, Is.EqualTo(400));

            charge.Renew();
            Assert.That(charge.TryUse(false, false, 500, wallet), Is.EqualTo(RewindBlock.None));
            Assert.That(wallet.Balance, Is.EqualTo(100));

            charge.Renew();
            Assert.That(charge.TryUse(false, false, 500, wallet), Is.EqualTo(RewindBlock.NotEnoughCredits));
            Assert.That(charge.IsReady, Is.True);
        }

        [TestCase(true, false, 500, RewindBlock.GameOver)]
        [TestCase(false, true, 500, RewindBlock.Docked)]
        [TestCase(false, false, 49, RewindBlock.TooShort)]
        public void Charge_WhenBlocked_SpendsNothing(bool gameOver, bool docked, int records, RewindBlock expected)
        {
            var wallet = new CreditWallet(1000);
            var charge = new RewindCharge();
            Assert.That(charge.TryUse(gameOver, docked, records, wallet), Is.EqualTo(expected));
            Assert.That(wallet.Balance, Is.EqualTo(1000));
            Assert.That(charge.IsReady, Is.True);
        }

        [Test]
        public void Voyage_RestoreProgress_ClampsToLeg_AndIgnoresWhenDocked()
        {
            var map = new StarMap(4, 4);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 10f, 0f));
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 100f));
            var plan = new RoutePlan(map, startNodeId: 1, initialCapacity: 8, isDocked: true);
            plan.AddStop(101);
            var voyage = new Voyage(plan);
            voyage.RestoreProgress(40f);
            Assert.That(voyage.Progress, Is.EqualTo(0f));

            voyage.TryDepart();
            voyage.Advance(80f);
            voyage.RestoreProgress(30f);
            Assert.That(voyage.Remaining, Is.EqualTo(70f).Within(1e-4f));
            voyage.RestoreProgress(-5f);
            Assert.That(voyage.Progress, Is.EqualTo(0f));
        }
    }
}
