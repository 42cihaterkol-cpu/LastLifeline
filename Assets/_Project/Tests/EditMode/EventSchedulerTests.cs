using System;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary><see cref="EventScheduler"/> sırası, erteleme/öne alma ve fırtına + VIP döngüsü testleri.</summary>
    public sealed class EventSchedulerTests
    {
        private static EventScheduler Recording(int[] log, Func<int> next)
        {
            var scheduler = new EventScheduler();
            scheduler.EventDue += e => log[next()] = e.Kind;
            return scheduler;
        }

        [Test]
        public void Events_RunInTimeOrder_OnlyWhenDue()
        {
            var log = new int[8];
            int count = 0;
            EventScheduler scheduler = Recording(log, () => count++);
            scheduler.Schedule(3, 30f);
            scheduler.Schedule(1, 10f);
            scheduler.Schedule(2, 20f);

            Assert.That(scheduler.Advance(9.9f), Is.EqualTo(0));
            Assert.That(scheduler.Advance(0.2f), Is.EqualTo(1));
            Assert.That(scheduler.Advance(100f), Is.EqualTo(2));
            Assert.That(new[] { log[0], log[1], log[2] }, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(scheduler.Count, Is.EqualTo(0));
        }

        [Test]
        public void SameTime_FirstScheduledRunsFirst()
        {
            var log = new int[20];
            int count = 0;
            EventScheduler scheduler = Recording(log, () => count++);
            for (int i = 0; i < 20; i++)
            {
                scheduler.Schedule(i, 5f);
            }

            scheduler.Advance(5f);
            for (int i = 0; i < 20; i++)
            {
                Assert.That(log[i], Is.EqualTo(i));
            }
        }

        [Test]
        public void Reschedule_PostponesAndBringsForward()
        {
            var log = new int[4];
            int count = 0;
            EventScheduler scheduler = Recording(log, () => count++);
            int first = scheduler.Schedule(1, 10f);
            int second = scheduler.Schedule(2, 20f);
            Assert.That(scheduler.TryReschedule(first, 50f), Is.True);
            Assert.That(scheduler.TryReschedule(second, 5f), Is.True);

            scheduler.Advance(5f);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(log[0], Is.EqualTo(2));
            scheduler.Advance(44f);
            Assert.That(count, Is.EqualTo(1));
            scheduler.Advance(1f);
            Assert.That(log[1], Is.EqualTo(1));
            Assert.That(scheduler.TryReschedule(first, 1f), Is.False);
        }

        [Test]
        public void Cancel_RemovesOnlyThatEvent()
        {
            var log = new int[4];
            int count = 0;
            EventScheduler scheduler = Recording(log, () => count++);
            int first = scheduler.Schedule(1, 1f);
            scheduler.Schedule(2, 2f);
            int third = scheduler.Schedule(3, 3f);
            Assert.That(scheduler.TryCancel(third), Is.True);
            Assert.That(scheduler.TryCancel(third), Is.False);
            Assert.That(scheduler.TryCancel(first), Is.True);
            scheduler.Advance(10f);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(log[0], Is.EqualTo(2));
        }

        [Test]
        public void HandlerCanScheduleFollowUp_ThatRunsInSameAdvance()
        {
            var scheduler = new EventScheduler();
            double secondAt = 0.0;
            scheduler.EventDue += e =>
            {
                if (e.Kind == 1)
                {
                    scheduler.Schedule(2, 3f, payload: 7);
                }
                else
                {
                    Assert.That(e.Payload, Is.EqualTo(7));
                    secondAt = scheduler.Now;
                }
            };
            scheduler.Schedule(1, 4f);
            Assert.That(scheduler.Advance(10f), Is.EqualTo(2));
            Assert.That(secondAt, Is.EqualTo(7.0).Within(0.001));
            Assert.That(scheduler.Now, Is.EqualTo(10.0).Within(0.001));
        }

        [Test]
        public void InvalidTimes_Throw()
        {
            var scheduler = new EventScheduler();
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Schedule(1, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Schedule(1, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Advance(-1f));
        }

        /// <summary>4 istasyonlu güvenli halka ve bir kestirme.</summary>
        private static StarMap Map()
        {
            var map = new StarMap(4, 10);
            for (int i = 1; i <= 4; i++)
            {
                map.AddNode(new StarNode(i, "S" + i, i == 2 || i == 3 ? 8f : -8f, i > 2 ? -6f : 6f));
            }

            for (int i = 1; i <= 4; i++)
            {
                int next = (i % 4) + 1;
                map.AddEdge(new RouteEdge((i * 10) + next, i, next, RouteEdgeKind.Safe, 100f));
                map.AddEdge(new RouteEdge((next * 10) + i, next, i, RouteEdgeKind.Safe, 100f));
            }

            map.AddEdge(new RouteEdge(13, 1, 3, RouteEdgeKind.Shortcut, 150f, 2.3f));
            map.AddEdge(new RouteEdge(31, 3, 1, RouteEdgeKind.Shortcut, 150f, 2.3f));
            return map;
        }

        private static WorldEventSettings Settings() => new WorldEventSettings
        {
            FirstStormDelay = 10f,
            StormWarning = 5f,
            StormDurationMin = 20f,
            StormDuration = 20f,
            StormRadius = 1.5f,
            StormSpeed = 0.1f,
            StormGapMin = 30f,
            StormGapMax = 30f,
            FirstVipDelay = 8f,
            VipStay = 15f,
            VipGapMin = 40f,
            VipGapMax = 40f,
        };

        [Test]
        public void Storm_WarnsThenStartsThenEnds_ThenRepeats()
        {
            var events = new WorldEvents(Map(), Settings(), 5u);
            int changes = 0;
            events.StormChanged += () => changes++;
            events.Tick(9f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.None));

            events.Tick(2f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Warning));
            Assert.That(events.StormSecondsLeft, Is.EqualTo(4f).Within(0.01f));

            events.Tick(4f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Active));

            events.Tick(20f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.None));
            Assert.That(CountStormLines(events), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(3));

            events.Tick(30f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Warning));
        }

        /// <summary>Fırtına kestirmelere de değer ve oyuncunun gittiği hatta da çıkar; ama bir hat mutlaka içindedir.</summary>
        [Test]
        public void Storm_CanMeetAnyLine_TheOneBeingFlownToo()
        {
            StarMap map = Map();
            int flown = 0;
            int shortcut = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                var events = new WorldEvents(map, Settings(), seed * 7919u);
                events.Tick(11f, 2);
                Assert.That(events.Storm, Is.EqualTo(StormPhase.Warning));
                Assert.That(CountStormLines(events), Is.GreaterThan(0));
                Assert.That(events.IsStormLine(1, 2), Is.EqualTo(events.IsStormLine(2, 1)));
                flown += events.IsStormLine(1, 2) ? 1 : 0;
                shortcut += events.IsStormLine(1, 3) ? 1 : 0;
            }

            Assert.That(flown, Is.GreaterThan(30));
            Assert.That(shortcut, Is.GreaterThan(5));
        }

        private static int CountStormLines(WorldEvents events)
            => (events.IsStormLine(1, 2) ? 1 : 0) + (events.IsStormLine(2, 3) ? 1 : 0) + (events.IsStormLine(3, 4) ? 1 : 0)
                + (events.IsStormLine(4, 1) ? 1 : 0) + (events.IsStormLine(1, 3) ? 1 : 0);

        [Test]
        public void Vip_ArrivesWherePlayerIs_AndLeavesWhenTimeRunsOut()
        {
            var events = new WorldEvents(Map(), Settings(), 9u);
            events.Tick(7f, 3);
            Assert.That(events.IsVipWaiting, Is.False);
            events.Tick(2f, 3);
            Assert.That(events.IsVipWaiting, Is.True);
            Assert.That(events.VipStationId, Is.EqualTo(3));
            Assert.That(events.VipDestinationId, Is.Not.EqualTo(3));
            Assert.That(events.VipDestinationId, Is.InRange(1, 4));
            Assert.That(events.VipSecondsLeft, Is.EqualTo(14f).Within(0.01f));

            events.Tick(13.9f, 1);
            Assert.That(events.IsVipWaiting, Is.True);
            Assert.That(events.VipStationId, Is.EqualTo(3));
            events.Tick(0.2f, 1);
            Assert.That(events.IsVipWaiting, Is.False);
        }

        [Test]
        public void TakeVip_RemovesAtOnce_AndNextComesAfterGap()
        {
            var events = new WorldEvents(Map(), Settings(), 9u);
            events.Tick(9f, 3);
            events.TakeVip();
            Assert.That(events.IsVipWaiting, Is.False);
            events.TakeVip(); // ikinci çağrı etkisiz
            events.Tick(39f, 2);
            Assert.That(events.IsVipWaiting, Is.False);
            events.Tick(1.5f, 2);
            Assert.That(events.IsVipWaiting, Is.True);
            Assert.That(events.VipStationId, Is.EqualTo(2));
        }

        [Test]
        public void LongRun_DoesNotAllocate()
        {
            var events = new WorldEvents(Map(), Settings(), 3u);
            TestDelegate run = () =>
            {
                for (int i = 0; i < 20000; i++)
                {
                    events.Tick(0.02f, 1 + (i % 4));
                    if (i % 5000 == 4999)
                    {
                        events.TakeVip();
                    }
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
