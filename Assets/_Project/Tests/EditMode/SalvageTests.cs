using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Enkaz avcılığı: çıkma sıklığı, hizada durup çekme, dolu tren, geri sarma,
    /// istasyonda açılan içerik, satış ve 0 GC testleri.
    /// </summary>
    public class SalvageTests
    {
        private const float Dt = 0.02f;
        private const float East = 1.5707964f;

        private static ModuleSpec Spec(ModuleKind kind) => new ModuleSpec(
            1, kind, 10f, 12, 100f, baseDecaySeconds: kind == ModuleKind.BioCargo ? 40f : 0f, spacing: 2f);

        private static ShipChain Train(int wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), 3.5f, 0f, new FlightVector2(0f, 0f), East);
            for (int i = 0; i < wagons; i++)
            {
                chain.AddModuleLast(Spec(ModuleKind.Freight));
            }

            MoveTo(chain, 0f);
            return chain;
        }

        private static void MoveTo(ShipChain chain, float x) => chain.UpdateFollow(new FlightVector2(x, 0f), East, x);

        private static DLNode<ShipModuleState> Drop(
            ShipChain chain, float ahead, DerelictRevealOutcome outcome = DerelictRevealOutcome.SparePartsFreight)
        {
            float x = chain.Hull.Value.Position.X;
            return chain.SpawnWreckInLane(
                Spec(WreckSchedule.KindOf(outcome)), new FlightVector2(x, 0f), East, ahead, outcome, WreckSchedule.HintOf(outcome));
        }

        private static SalvageStep Pull(ShipChain chain, float seconds, float speed = 0f)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                chain.StepDetached(Dt);
                SalvageStep step = chain.StepSalvage(Dt, speed);
                if (step != SalvageStep.None)
                {
                    return step;
                }
            }

            return SalvageStep.None;
        }

        [Test]
        public void Schedule_ShortcutHasMoreWrecks_AndEdgeChancesHold()
        {
            var schedule = new WreckSchedule(7u);
            int Count(float chance)
            {
                int found = 0;
                for (int i = 0; i < 2000; i++)
                {
                    schedule.BeginLeg(chance, 300f);
                    found += schedule.HasWreck ? 1 : 0;
                }

                return found;
            }

            Assert.That(Count(0f), Is.Zero);
            Assert.That(Count(1f), Is.EqualTo(2000));
            Assert.That(Count(0.2f), Is.InRange(320, 480));
            Assert.That(Count(0.6f), Is.InRange(1100, 1300));
        }

        [Test]
        public void Schedule_SpawnsOncePerLeg_AwayFromStations()
        {
            var schedule = new WreckSchedule(3u);
            for (int leg = 0; leg < 200; leg++)
            {
                schedule.BeginLeg(1f, 300f);
                int spawned = 0;
                for (float progress = 0f; progress < 300f; progress += 0.5f)
                {
                    if (schedule.TrySpawn(progress, out float ahead))
                    {
                        spawned++;
                        Assert.That(ahead, Is.InRange(WreckSchedule.SpawnAhead - 0.51f, WreckSchedule.SpawnAhead));
                        Assert.That(progress + ahead, Is.InRange(WreckSchedule.StationMargin, 300f - WreckSchedule.StationMargin));
                    }
                }

                Assert.That(spawned, Is.EqualTo(1));
            }

            schedule.BeginLeg(1f, WreckSchedule.StationMargin);
            Assert.That(schedule.HasWreck, Is.False);
        }

        [Test]
        public void Wreck_StaysInSideLane_AndNeverCouplesByItself()
        {
            ShipChain chain = Train(3);
            DLNode<ShipModuleState> wreck = Drop(chain, 40f);

            Assert.That(wreck.Value.Position.Z, Is.EqualTo(-ShipChain.SalvageLaneOffset).Within(1e-3f));
            Assert.That(Drop(chain, 45f), Is.Null, "Sahada aynı anda tek enkaz olur.");
            for (float x = 0f; x < 70f; x += 0.3f)
            {
                MoveTo(chain, x);
                Pull(chain, Dt, 15f);
                Assert.That(chain.TryRecouple(), Is.False);
            }

            Assert.That(wreck.Value.Position.X, Is.EqualTo(40f).Within(1e-3f));
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
        }

        /// <summary>Üstteki enkaz alttakiyle aynı sürede bağlanır; yarıda kalan çekmede kendi şeridine döner.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Wreck_OnEitherSide_IsPulledTheSameWay(bool isTop)
        {
            ShipChain chain = Train(3);
            float lane = isTop ? ShipChain.SalvageLaneOffset : -ShipChain.SalvageLaneOffset;
            DLNode<ShipModuleState> wreck = chain.SpawnWreckInLane(
                Spec(ModuleKind.Freight), new FlightVector2(0f, 0f), East, 1f, DerelictRevealOutcome.SparePartsFreight,
                DerelictHintKind.HeavyMetal, isTop);
            Assert.That(wreck.Value.Position.Z, Is.EqualTo(lane).Within(1e-3f));
            Assert.That(chain.TryGetWreckPlace(out float ahead, out bool shownOnTop), Is.True);
            Assert.That(ahead, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(shownOnTop, Is.EqualTo(isTop));

            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.None));
            Pull(chain, 2.7f);
            Assert.That(Pull(chain, Dt, 2f), Is.EqualTo(SalvageStep.Cancelled));
            Pull(chain, 2f);
            Assert.That(wreck.Value.Position.Z, Is.EqualTo(lane).Within(1e-3f), "Kendi şeridine dönmeli.");

            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.None));
            Assert.That(Pull(chain, ShipChain.SalvageSeconds - 0.1f), Is.EqualTo(SalvageStep.None));
            Assert.That(Pull(chain, 0.2f), Is.EqualTo(SalvageStep.Attached));
            Assert.That(chain.Attached.Tail, Is.SameAs(wreck));
            Assert.That(wreck.Value.Position.Z, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(chain.TryGetWreckPlace(out _, out _), Is.False);
        }

        [Test]
        public void Schedule_MixesBothSides_AndEdgePercentsHold()
        {
            int CountTop(int percent)
            {
                WreckTuning tuning = WreckTuning.Default;
                tuning.TopLanePercent = percent;
                var schedule = new WreckSchedule(11u, in tuning);
                int top = 0;
                for (int i = 0; i < 2000; i++)
                {
                    schedule.BeginLeg(1f, 300f);
                    top += schedule.IsTopLane ? 1 : 0;
                }

                return top;
            }

            Assert.That(CountTop(WreckTuning.Default.TopLanePercent), Is.InRange(900, 1100));
            Assert.That(CountTop(0), Is.EqualTo(0));
            Assert.That(CountTop(100), Is.EqualTo(2000));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CountTop(101));
        }

        [Test]
        public void Rewind_BringsTheWreckBack_ToItsOwnSide()
        {
            ShipChain chain = Train(2);
            chain.SpawnWreckInLane(
                Spec(ModuleKind.Freight), new FlightVector2(0f, 0f), East, 0f, DerelictRevealOutcome.None, DerelictHintKind.HeavyMetal,
                isTop: true);
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), default, East, 0f, 50f, 100f);
            recorder.Record(chain, in flight, 0f);
            chain.TryStartSalvage(0f);
            Assert.That(Pull(chain, 3.2f), Is.EqualTo(SalvageStep.Attached));

            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.TryGetWreckPlace(out _, out bool isTop), Is.True);
            Assert.That(isTop, Is.True);
            Pull(chain, 1f);
            Assert.That(chain.FreeWreck.Value.Position.Z, Is.EqualTo(ShipChain.SalvageLaneOffset).Within(1e-3f));
        }

        [Test]
        public void Salvage_NeedsAlignedAndStoppedTrain()
        {
            ShipChain chain = Train(3);
            Assert.That(chain.CheckSalvage(0f), Is.EqualTo(SalvageBlock.NoWreck));
            Drop(chain, 20f);

            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.NotAligned));
            MoveTo(chain, 21f);
            Assert.That(chain.TryStartSalvage(5f), Is.EqualTo(SalvageBlock.ShipMoving));
            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.None));
            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.InProgress));
        }

        [Test]
        public void Salvage_AttachesBehindTail_InThreeSeconds()
        {
            ShipChain chain = Train(3);
            DLNode<ShipModuleState> wreck = Drop(chain, 1f);
            chain.TryStartSalvage(0f);

            Assert.That(Pull(chain, ShipChain.SalvageSeconds - 0.1f), Is.EqualTo(SalvageStep.None));
            Assert.That(Pull(chain, 0.2f), Is.EqualTo(SalvageStep.Attached));

            Assert.That(chain.Attached.Tail, Is.SameAs(wreck));
            Assert.That(chain.FreeWreck, Is.Null);
            Assert.That(wreck.Value.IsUninspectedDerelict, Is.True);
            Assert.That(wreck.Value.Position.X, Is.EqualTo(wreck.Prev.Value.Position.X - 2f).Within(1e-3f));
            Assert.That(wreck.Value.Position.Z, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Salvage_CancelledWhenTrainMoves_WreckReturnsToLane_AndCanBeRetried()
        {
            ShipChain chain = Train(3);
            DLNode<ShipModuleState> wreck = Drop(chain, 0f);
            chain.TryStartSalvage(0f);
            Pull(chain, 2.7f);
            Assert.That(wreck.Value.Position.Z, Is.GreaterThan(-ShipChain.SalvageLaneOffset + 1f));

            Assert.That(Pull(chain, Dt, 2f), Is.EqualTo(SalvageStep.Cancelled));
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Pull(chain, 2f);
            Assert.That(wreck.Value.Position.Z, Is.EqualTo(-ShipChain.SalvageLaneOffset).Within(1e-3f));
            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.None));
            Assert.That(Pull(chain, 3.1f), Is.EqualTo(SalvageStep.Attached));
        }

        [Test]
        public void Salvage_BlockedWhenTrainIsFull()
        {
            ShipChain chain = Train(ShipChain.MaxChainLength - 1);
            Drop(chain, 0f);
            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.TrainFull));
            Assert.That(Pull(chain, 4f), Is.EqualTo(SalvageStep.None));
            Assert.That(chain.AttachedCount, Is.EqualTo(ShipChain.MaxChainLength));
        }

        [Test]
        public void Wreck_RemovedWhenLeftFarBehind()
        {
            ShipChain chain = Train(2);
            int removedId = -1;
            chain.ModuleRemoved += n => removedId = n.Value.ModuleId;
            int id = Drop(chain, 10f).Value.ModuleId;

            MoveTo(chain, 10f + ShipChain.WreckLeaveDistance);
            Pull(chain, Dt, 10f);
            Assert.That(chain.FreeWreck, Is.Not.Null);
            MoveTo(chain, 30f + ShipChain.WreckLeaveDistance);
            Pull(chain, Dt, 10f);
            Assert.That(chain.FreeWreck, Is.Null);
            Assert.That(removedId, Is.EqualTo(id));
        }

        [Test]
        public void Rewind_UndoesAttach_AndResumesHalfFinishedPull()
        {
            ShipChain chain = Train(3);
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), default, East, 0f, 50f, 100f);
            DLNode<ShipModuleState> wreck = Drop(chain, 0f);
            int id = wreck.Value.ModuleId;
            chain.TryStartSalvage(0f);
            Pull(chain, 1f);
            recorder.Record(chain, in flight, 100f);
            float left = wreck.Value.SalvageRemaining;
            Assert.That(Pull(chain, 3f), Is.EqualTo(SalvageStep.Attached));

            recorder.TryRewind(chain, 1, out _, out _);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(chain.FreeWreck.Value.ModuleId, Is.EqualTo(id));
            Assert.That(chain.FreeWreck.Value.SalvageRemaining, Is.EqualTo(left).Within(1e-4f));
            Assert.That(chain.TryRecouple(), Is.False);
            Assert.That(Pull(chain, 3f), Is.EqualTo(SalvageStep.Attached));
            Assert.That(chain.AttachedCount, Is.EqualTo(5));
        }

        [Test]
        public void ScheduleRewind_WreckComesBack_OnlyIfRewoundBeforeSpawn()
        {
            var schedule = new WreckSchedule(5u);
            schedule.BeginLeg(1f, 300f);
            DerelictRevealOutcome outcome = schedule.Outcome;
            float progress = 0f;
            while (!schedule.TrySpawn(progress, out _))
            {
                progress += 0.2f;
            }

            schedule.Rewind(progress, wreckPresent: true);
            Assert.That(schedule.TrySpawn(progress, out _), Is.False, "Sahadaki enkazın ikincisi çıkmaz.");
            schedule.Rewind(progress + 20f, wreckPresent: false);
            Assert.That(schedule.TrySpawn(progress + 20f, out _), Is.False, "Yok edilen enkaz geri gelmez.");
            schedule.Rewind(progress - 10f, wreckPresent: false);
            Assert.That(schedule.TrySpawn(progress - 10f, out _), Is.False);
            Assert.That(schedule.TrySpawn(progress, out _), Is.True);
            Assert.That(schedule.Outcome, Is.EqualTo(outcome));
        }

        [Test]
        public void HealthBar_ShowsWreckOnlyWhileAttached_AndFollowsRewind()
        {
            ShipChain chain = Train(2);
            var bar = new WagonTelemetryEntry[16];
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), default, East, 0f, 50f, 100f);
            Drop(chain, 0f, DerelictRevealOutcome.SurvivingPassengers);
            chain.TryStartSalvage(0f);
            Pull(chain, 2.9f);
            Assert.That(chain.FillTelemetryOrder(bar), Is.EqualTo(3));
            recorder.Record(chain, in flight, 0f);

            Pull(chain, 0.3f);
            Assert.That(chain.FillTelemetryOrder(bar), Is.EqualTo(4));
            Assert.That(bar[3].Kind, Is.EqualTo(ModuleKind.Passenger));
            Assert.That(bar[3].IsDetached, Is.False);
            Assert.That(bar[3].IsUninspectedDerelict, Is.True, "İçerik istasyona kadar gizli kalır.");

            recorder.TryRewind(chain, 1, out _, out _);
            Assert.That(chain.FillTelemetryOrder(bar), Is.EqualTo(3));
        }

        [Test]
        public void HealthBar_StillShowsPartsBrokenFromTrain_NextToWreck()
        {
            ShipChain chain = Train(3);
            var bar = new WagonTelemetryEntry[16];
            Drop(chain, 10f);
            chain.TryBreakAfter(chain.Hull.Next);

            Assert.That(chain.FillTelemetryOrder(bar), Is.EqualTo(4));
            Assert.That(bar[2].IsDetached, Is.True);
            Assert.That(bar[3].IsDetached, Is.True);
            Assert.That(bar[3].IsUninspectedDerelict, Is.False);
        }

        [TestCase(DerelictRevealOutcome.IntactBioCargo, DerelictHintKind.CoolingLeak, true)]
        [TestCase(DerelictRevealOutcome.SpoiledBioCargo, DerelictHintKind.CoolingLeak, true)]
        [TestCase(DerelictRevealOutcome.SurvivingPassengers, DerelictHintKind.FaintLifeSign, true)]
        [TestCase(DerelictRevealOutcome.SparePartsFreight, DerelictHintKind.HeavyMetal, false)]
        [TestCase(DerelictRevealOutcome.None, DerelictHintKind.HeavyMetal, false)]
        public void Station_RevealsContent_PaysCargo_ThenWagonCanBeSoldOrScrapped(
            DerelictRevealOutcome outcome, DerelictHintKind hint, bool paysCargo)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                ShipChain chain = Train(1);
                DLNode<ShipModuleState> wreck = Drop(chain, 0f, outcome);
                Assert.That(wreck.Value.DerelictHint, Is.EqualTo(hint));
                chain.TryStartSalvage(0f);
                Pull(chain, 3.1f);
                var wallet = new CreditWallet(0);
                var reputation = new ReputationModel(100f);

                Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(1));
                Assert.That(wreck.Value.RevealedDerelictOutcome, Is.EqualTo(outcome));
                Assert.That(chain.RepairKits,
                    Is.EqualTo(outcome == DerelictRevealOutcome.SparePartsFreight ? ShipChain.WreckRepairKits : 0));
                Assert.That(TripEconomy.Deliver(chain, wallet, reputation, 2) > 0, Is.EqualTo(paysCargo));

                ModuleTradeResult trade = pass == 0
                    ? chain.TrySellModule(wreck, true, 1000, out int credits)
                    : chain.TryScrapModule(wreck, true, 1000, out credits);
                Assert.That(trade, Is.EqualTo(ModuleTradeResult.Success));
                Assert.That(credits, Is.EqualTo(pass == 0 ? 600 : 150));
            }
        }

        [Test]
        public void FlyingBesideWreck_AndPulling_DoNotAllocate()
        {
            ShipChain chain = Train(4);
            Drop(chain, 0f);
            TestDelegate run = () =>
            {
                chain.TryStartSalvage(0f);
                Pull(chain, 2f);
                chain.StepSalvage(Dt, 5f);
                Pull(chain, 1f);
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
