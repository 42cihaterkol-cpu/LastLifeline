using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="DockQueue"/> (iptal bayraklı istasyon yolcu kuyruğu)
    /// ve <see cref="RadioSignalChannel"/> (telsiz/sinyal akışı) sınır durum, event ve Zero-GC testleri.
    /// </summary>
    public class DockAndSignalTests
    {
        // ================================================================== DockQueue

        [Test]
        public void DockQueue_VipJumpsLine_AndVipsKeepArrivalOrder()
        {
            var dock = new DockQueue(8);
            PassengerTicket normal = dock.Enqueue(PassengerRole.Colonist, 60f);
            var first = new PassengerTicket(101, PassengerRole.Colonist, 60f);
            var second = new PassengerTicket(102, PassengerRole.Colonist, 60f);
            dock.Enqueue(first, priority: true);
            dock.Enqueue(second, priority: true);

            Assert.That(dock.TryBoardNext(out PassengerTicket a), Is.True);
            Assert.That(dock.TryBoardNext(out PassengerTicket b), Is.True);
            Assert.That(dock.TryBoardNext(out PassengerTicket c), Is.True);
            Assert.That(a, Is.SameAs(first));
            Assert.That(b, Is.SameAs(second));
            Assert.That(c, Is.SameAs(normal));
        }

        [Test]
        public void DockQueue_CanceledOrExpiredVip_LeavesHeap_AndTicketCanBeReused()
        {
            var dock = new DockQueue(8);
            var vip = new PassengerTicket(101, PassengerRole.Colonist, 5f);
            dock.Enqueue(vip, priority: true);
            Assert.That(dock.CancelPassenger(vip), Is.True);
            Assert.That(dock.BufferedCount, Is.EqualTo(0));

            vip.Reset(102, PassengerRole.Colonist, 5f);
            dock.Enqueue(vip, priority: true);
            Assert.That(dock.Tick(10f), Is.EqualTo(1));
            Assert.That(dock.BufferedCount, Is.EqualTo(0));
            Assert.That(dock.TryPeekNext(out _), Is.False);
        }

        [Test]
        public void DockQueue_BoardsPassengersInFifoOrder_AndFiresEvents()
        {
            var dock = new DockQueue(4);
            int arrivedCount = 0;
            int boardedCount = 0;
            dock.PassengerArrived += _ => arrivedCount++;
            dock.PassengerBoarded += _ => boardedCount++;

            PassengerTicket p1 = dock.Enqueue(PassengerRole.Colonist, 10f);
            PassengerTicket p2 = dock.Enqueue(PassengerRole.Engineer, 10f);
            PassengerTicket p3 = dock.Enqueue(PassengerRole.Scientist, 10f);

            Assert.That(dock.WaitingCount, Is.EqualTo(3));
            Assert.That(arrivedCount, Is.EqualTo(3));

            Assert.That(dock.TryPeekNext(out PassengerTicket peeked), Is.True);
            Assert.That(peeked, Is.SameAs(p1));

            Assert.That(dock.TryBoardNext(out PassengerTicket b1), Is.True);
            Assert.That(dock.TryBoardNext(out PassengerTicket b2), Is.True);
            Assert.That(dock.TryBoardNext(out PassengerTicket b3), Is.True);
            Assert.That(dock.TryBoardNext(out PassengerTicket empty), Is.False);

            Assert.That(b1, Is.SameAs(p1));
            Assert.That(b2, Is.SameAs(p2));
            Assert.That(b3, Is.SameAs(p3));
            Assert.That(b1.IsBoarded, Is.True);
            Assert.That(empty, Is.Null);
            Assert.That(boardedCount, Is.EqualTo(3));
            Assert.That(dock.IsEmpty, Is.True);
        }

        [Test]
        public void DockQueue_TickExpiresPatience_AndDequeueSkipsCanceledTickets()
        {
            var dock = new DockQueue(4);
            int canceledCount = 0;
            dock.PassengerCanceled += _ => canceledCount++;

            PassengerTicket p1 = dock.Enqueue(PassengerRole.Colonist, maxPatience: 2f);
            PassengerTicket p2 = dock.Enqueue(PassengerRole.Engineer, maxPatience: 8f);
            PassengerTicket p3 = dock.Enqueue(PassengerRole.Medic, maxPatience: 3f);
            PassengerTicket p4 = dock.Enqueue(PassengerRole.Scientist, maxPatience: 10f);

            // 3.5 sn ilerle -> p1 ve p3 sabır süresini doldurup iptal bayrağı alır
            int expired = dock.Tick(3.5f);

            Assert.That(expired, Is.EqualTo(2));
            Assert.That(canceledCount, Is.EqualTo(2));
            Assert.That(p1.IsCanceled, Is.True);
            Assert.That(p3.IsCanceled, Is.True);
            Assert.That(p2.IsCanceled, Is.False);
            Assert.That(p4.IsCanceled, Is.False);
            Assert.That(dock.WaitingCount, Is.EqualTo(2));
            Assert.That(dock.BufferedCount, Is.EqualTo(4), "İptalli biletler lazy olarak RingQueue içinde beklemeli.");

            // TryBoardNext, iptalli p1 ve p3'ü otomatik atlayıp sırayla p2 ve p4'ü almalı
            Assert.That(dock.TryBoardNext(out PassengerTicket first), Is.True);
            Assert.That(first, Is.SameAs(p2));

            Assert.That(dock.TryBoardNext(out PassengerTicket second), Is.True);
            Assert.That(second, Is.SameAs(p4));

            Assert.That(dock.TryBoardNext(out _), Is.False);
            Assert.That(dock.WaitingCount, Is.EqualTo(0));
            Assert.That(dock.BufferedCount, Is.EqualTo(0));
        }

        [Test]
        public void DockQueue_ManualCancelAndAllExpired_ReturnFalseOnBoard()
        {
            var dock = new DockQueue(4);
            PassengerTicket p1 = dock.Enqueue(PassengerRole.Colonist, 10f);
            PassengerTicket p2 = dock.Enqueue(PassengerRole.Engineer, 2f);

            Assert.That(dock.CancelPassenger(p1), Is.True);
            Assert.That(dock.CancelPassenger(p1), Is.False, "İkinci iptal false dönmeli.");
            Assert.That(dock.Tick(5f), Is.EqualTo(1));

            Assert.That(dock.WaitingCount, Is.EqualTo(0));
            Assert.That(dock.TryPeekNext(out _), Is.False);
            Assert.That(dock.TryBoardNext(out _), Is.False);
            Assert.That(dock.BufferedCount, Is.EqualTo(0));
        }

        [Test]
        public void DockQueue_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DockQueue(-1));
            var dock = new DockQueue(4);
            Assert.Throws<ArgumentNullException>(() => dock.Enqueue(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => dock.Enqueue(PassengerRole.Colonist, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => dock.Tick(-0.5f));

            PassengerTicket p = dock.Enqueue(PassengerRole.Colonist, 5f);
            Assert.Throws<InvalidOperationException>(() => dock.Enqueue(p), "Aynı aktif bilet iki kez eklenemez.");
        }

        [Test]
        public void DockQueue_WithPooledTickets_AllocatesZeroGCMemory()
        {
            int nextId = 1;
            var ticketPool = new ObjectPool<PassengerTicket>(
                factory: () => new PassengerTicket(nextId++, PassengerRole.Colonist, 5f),
                initialCapacity: 16);
            ticketPool.Prewarm(16);

            var dock = new DockQueue(16);
            var active = new PassengerTicket[8];

            TestDelegate cycle = () =>
            {
                for (int i = 0; i < active.Length; i++)
                {
                    PassengerTicket t = ticketPool.Rent();
                    t.Reset(i + 1, PassengerRole.Colonist, i % 2 == 0 ? 1f : 10f);
                    active[i] = t;
                    dock.Enqueue(t);
                }

                // Çift indeksli yolcuların sabrı dolar, tek indeksliler gemiye biner
                dock.Tick(2f);
                while (dock.TryBoardNext(out _))
                {
                }

                for (int i = 0; i < active.Length; i++)
                {
                    ticketPool.Return(active[i]);
                    active[i] = null;
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        // ================================================================== RadioSignalChannel

        [Test]
        public void RadioSignalChannel_DispatchesInFifoOrder_WithCadenceAndEvents()
        {
            var channel = new RadioSignalChannel(dispatchInterval: 1.5f, initialCapacity: 8);
            int queuedCount = 0;
            var receivedIds = new int[3];
            int receivedCount = 0;

            channel.SignalQueued += _ => queuedCount++;
            channel.SignalDispatched += s => receivedIds[receivedCount++] = s.SignalId;

            channel.Publish(new RadioSignal(101, SignalPriority.Routine, 1, 10, 0f));
            channel.Publish(new RadioSignal(102, SignalPriority.Hazard, 2, 20, 0.2f));
            channel.Publish(new RadioSignal(103, SignalPriority.Distress, 3, 30, 0.4f));

            Assert.That(queuedCount, Is.EqualTo(3));
            Assert.That(channel.PendingCount, Is.EqualTo(3));

            // İlk Step (0.02 sn) -> başlangıç cooldown 0 olduğu için ilk sinyal hemen yayınlanır
            Assert.That(channel.Step(0.02f), Is.EqualTo(1));
            Assert.That(receivedIds[0], Is.EqualTo(101));

            // 1.0 sn sonra -> henüz 1.5 sn dolmadı
            Assert.That(channel.Step(1.0f), Is.EqualTo(0));
            Assert.That(channel.PendingCount, Is.EqualTo(2));

            // 2.0 sn daha -> kalan 2 sinyalin ikisi de sırayla yayınlanır
            Assert.That(channel.Step(2.0f), Is.EqualTo(2));
            Assert.That(receivedIds, Is.EqualTo(new[] { 101, 102, 103 }));
            Assert.That(channel.HasPending, Is.False);
        }

        [Test]
        public void RadioSignalChannel_ZeroInterval_DispatchesAllImmediately_AndClearResets()
        {
            var channel = new RadioSignalChannel(dispatchInterval: 0f);
            int dispatched = 0;
            channel.SignalDispatched += _ => dispatched++;

            channel.Publish(new RadioSignal(1, SignalPriority.Trade, 1, 5, 1f));
            channel.Publish(new RadioSignal(2, SignalPriority.Routine, 1, 6, 2f));

            Assert.That(channel.Step(0.02f), Is.EqualTo(2));
            Assert.That(dispatched, Is.EqualTo(2));

            channel.Publish(new RadioSignal(3, SignalPriority.Hazard, 2, 7, 3f));
            channel.Clear();
            Assert.That(channel.HasPending, Is.False);
            Assert.That(channel.TryDispatchNext(out _), Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => new RadioSignalChannel(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => channel.Step(-0.1f));
        }

        [Test]
        public void RadioSignalChannel_PublishAndStepWithinCapacity_AllocatesZeroGCMemory()
        {
            var channel = new RadioSignalChannel(dispatchInterval: 0f, initialCapacity: 16);
            int lastSignalId = 0;
            channel.SignalDispatched += s => lastSignalId = s.SignalId;

            TestDelegate cycle = () =>
            {
                for (int i = 1; i <= 8; i++)
                {
                    var signal = new RadioSignal(i, SignalPriority.Routine, 1, i * 10, i * 0.1f);
                    channel.Publish(in signal);
                }

                channel.Step(0.02f);
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
            Assert.That(lastSignalId, Is.EqualTo(8));
        }
    }
}
