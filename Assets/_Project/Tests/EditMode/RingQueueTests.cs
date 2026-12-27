using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="RingQueue{T}"/> sınır durum testleri:
    /// boş/dolu kapasite, tek eleman, dairesel wrap-around + 2x grow sıra koruması,
    /// referans temizliği (<c>= default</c>), iptal bayrağıyla atlama ve Zero-GC doğrulaması.
    /// </summary>
    public class RingQueueTests
    {
        private sealed class Passenger
        {
            public readonly int Id;
            public bool IsCanceled;

            public Passenger(int id, bool isCanceled = false)
            {
                Id = id;
                IsCanceled = isCanceled;
            }
        }

        private static readonly Func<Passenger, bool> IsPassengerCanceled = p => p != null && p.IsCanceled;

        private static T[] Drain<T>(RingQueue<T> queue)
        {
            var result = new T[queue.Count];
            int count = 0;
            while (queue.TryDequeue(out T item))
            {
                result[count++] = item;
            }

            if (count == result.Length)
            {
                return result;
            }

            var trimmed = new T[count];
            Array.Copy(result, trimmed, count);
            return trimmed;
        }

        // ------------------------------------------------------------------ Yapıcı

        [Test]
        public void Constructor_Default_IsEmptyWithDefaultCapacity()
        {
            var queue = new RingQueue<int>();

            Assert.That(queue.Count, Is.EqualTo(0));
            Assert.That(queue.IsEmpty, Is.True);
            Assert.That(queue.Capacity, Is.EqualTo(4));
        }

        [Test]
        public void Constructor_WithCapacity_AllocatesExactCapacity()
        {
            var queue = new RingQueue<int>(16);

            Assert.That(queue.Capacity, Is.EqualTo(16));
            Assert.That(queue.Count, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_NegativeCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RingQueue<int>(-1));
        }

        [Test]
        public void Constructor_ZeroCapacity_FirstEnqueueGrowsToDefault()
        {
            var queue = new RingQueue<int>(0);
            Assert.That(queue.Capacity, Is.EqualTo(0));

            queue.Enqueue(42);

            Assert.That(queue.Capacity, Is.EqualTo(4));
            Assert.That(queue.Dequeue(), Is.EqualTo(42));
        }

        // ------------------------------------------------------------------ Boş kuyruk

        [Test]
        public void Dequeue_OnEmpty_ThrowsInvalidOperation()
        {
            var queue = new RingQueue<int>();
            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
        }

        [Test]
        public void Peek_OnEmpty_ThrowsInvalidOperation()
        {
            var queue = new RingQueue<int>();
            Assert.Throws<InvalidOperationException>(() => queue.Peek());
        }

        [Test]
        public void TryDequeue_OnEmpty_ReturnsFalseAndDefault()
        {
            var queue = new RingQueue<string>();

            bool result = queue.TryDequeue(out string item);

            Assert.That(result, Is.False);
            Assert.That(item, Is.Null);
        }

        [Test]
        public void TryPeek_OnEmpty_ReturnsFalseAndDefault()
        {
            var queue = new RingQueue<int>();

            bool result = queue.TryPeek(out int item);

            Assert.That(result, Is.False);
            Assert.That(item, Is.EqualTo(0));
        }

        [Test]
        public void Dequeue_AfterDrained_ThrowsAgain()
        {
            var queue = new RingQueue<int>();
            queue.Enqueue(1);
            queue.Dequeue();

            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
            Assert.That(queue.Count, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ Tek eleman

        [Test]
        public void SingleElement_EnqueuePeekDequeue_RoundTrips()
        {
            var queue = new RingQueue<int>();
            queue.Enqueue(7);

            Assert.That(queue.Count, Is.EqualTo(1));
            Assert.That(queue.IsEmpty, Is.False);
            Assert.That(queue.Peek(), Is.EqualTo(7));
            Assert.That(queue.Count, Is.EqualTo(1), "Peek eleman çıkarmamalı.");

            Assert.That(queue.Dequeue(), Is.EqualTo(7));
            Assert.That(queue.IsEmpty, Is.True);
        }

        [Test]
        public void SingleElement_TryPeekAndTryDequeue_ReturnTrue()
        {
            var queue = new RingQueue<int>();
            queue.Enqueue(9);

            Assert.That(queue.TryPeek(out int peeked), Is.True);
            Assert.That(peeked, Is.EqualTo(9));
            Assert.That(queue.TryDequeue(out int dequeued), Is.True);
            Assert.That(dequeued, Is.EqualTo(9));
            Assert.That(queue.IsEmpty, Is.True);
        }

        // ------------------------------------------------------------------ FIFO + Wrap-around + Grow

        [Test]
        public void EnqueueDequeue_PreservesFifoOrder()
        {
            var queue = new RingQueue<int>(4);
            for (int i = 1; i <= 4; i++)
            {
                queue.Enqueue(i);
            }

            Assert.That(queue.Capacity, Is.EqualTo(4), "Tam kapasitede büyümemeli.");
            Assert.That(Drain(queue), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        }

        [Test]
        public void EnqueueDequeue_WrapAroundWithoutGrow_KeepsFifoOrder()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Enqueue(3);

            Assert.That(queue.Dequeue(), Is.EqualTo(1));
            Assert.That(queue.Dequeue(), Is.EqualTo(2));

            queue.Enqueue(4);
            queue.Enqueue(5); // wrap-around
            queue.Enqueue(6); // tam dolu, büyüme yok

            Assert.That(queue.Capacity, Is.EqualTo(4));
            Assert.That(Drain(queue), Is.EqualTo(new[] { 3, 4, 5, 6 }));
        }

        [Test]
        public void Enqueue_AfterWrap_GrowKeepsOrder()
        {
            // Ders dokümanı (Slayt 19) referans testi
            var q = new RingQueue<int>(capacity: 4);
            q.Enqueue(1);
            q.Enqueue(2);
            q.Enqueue(3);
            q.Dequeue();
            q.Dequeue(); // head ilerledi
            for (int i = 4; i <= 7; i++)
            {
                q.Enqueue(i); // wrap + grow
            }

            Assert.That(q.Capacity, Is.EqualTo(8));
            Assert.That(Drain(q), Is.EqualTo(new[] { 3, 4, 5, 6, 7 }));
        }

        [Test]
        public void Enqueue_BeyondNonWrappedFullCapacity_DoublesAndKeepsOrder()
        {
            var queue = new RingQueue<int>(4);
            for (int i = 1; i <= 5; i++)
            {
                queue.Enqueue(i); // _head == 0 iken grow
            }

            Assert.That(queue.Capacity, Is.EqualTo(8));
            Assert.That(Drain(queue), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void MultipleWrapsAndGrows_KeepsFifoOrder()
        {
            var queue = new RingQueue<int>(2);
            int nextEnqueue = 0;
            int nextExpected = 0;

            for (int round = 0; round < 200; round++)
            {
                queue.Enqueue(nextEnqueue++);
                queue.Enqueue(nextEnqueue++);
                queue.Enqueue(nextEnqueue++);
                Assert.That(queue.Dequeue(), Is.EqualTo(nextExpected++));
            }

            while (!queue.IsEmpty)
            {
                Assert.That(queue.Dequeue(), Is.EqualTo(nextExpected++));
            }

            Assert.That(nextExpected, Is.EqualTo(nextEnqueue));
        }

        [Test]
        public void EnsureCapacity_WhileWrapped_PreservesOrderAndNeverShrinks()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Enqueue(3);
            queue.Dequeue();
            queue.Dequeue(); // head = 2
            queue.Enqueue(4);
            queue.Enqueue(5); // tail = 1 (wrapped, tam dolu değil)

            queue.EnsureCapacity(16);
            Assert.That(queue.Capacity, Is.GreaterThanOrEqualTo(16));

            int grown = queue.Capacity;
            queue.EnsureCapacity(4);
            Assert.That(queue.Capacity, Is.EqualTo(grown));

            Assert.That(Drain(queue), Is.EqualTo(new[] { 3, 4, 5 }));
        }

        [Test]
        public void EnsureCapacity_Negative_Throws()
        {
            var queue = new RingQueue<int>();
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.EnsureCapacity(-3));
        }

        // ------------------------------------------------------------------ Referans temizliği

        [Test]
        public void Dequeue_ReleasesReferenceInVacatedSlot()
        {
            var queue = new RingQueue<Passenger>(4);
            queue.Enqueue(new Passenger(1));
            queue.Enqueue(new Passenger(2));

            Passenger first = queue.Dequeue();

            Assert.That(first.Id, Is.EqualTo(1));
            Assert.That(queue.GetRawSlot(0), Is.Null, "Dequeue sonrası boşalan slot default olmalı.");
            Assert.That(queue.GetRawSlot(1), Is.Not.Null);
        }

        [Test]
        public void Clear_WhileWrapped_ReleasesAllReferencesAndKeepsCapacity()
        {
            var queue = new RingQueue<Passenger>(4);
            queue.Enqueue(new Passenger(1));
            queue.Enqueue(new Passenger(2));
            queue.Enqueue(new Passenger(3));
            queue.Dequeue();
            queue.Dequeue(); // head = 2
            queue.Enqueue(new Passenger(4));
            queue.Enqueue(new Passenger(5)); // tail = 1 (wrapped)

            queue.Clear();

            Assert.That(queue.Count, Is.EqualTo(0));
            Assert.That(queue.IsEmpty, Is.True);
            Assert.That(queue.Capacity, Is.EqualTo(4));
            for (int i = 0; i < queue.Capacity; i++)
            {
                Assert.That(queue.GetRawSlot(i), Is.Null, $"Slot {i} Clear sonrası temizlenmeli.");
            }
        }

        [Test]
        public void Clear_ThenReuse_WorksNormally()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Clear();

            queue.Enqueue(10);
            queue.Enqueue(20);

            Assert.That(Drain(queue), Is.EqualTo(new[] { 10, 20 }));
        }

        // ------------------------------------------------------------------ İptal bayrağıyla atlama

        [Test]
        public void Dequeue_SkipsCanceledItemsAndReleasesReferences()
        {
            var queue = new RingQueue<Passenger>(4, IsPassengerCanceled);
            var p1 = new Passenger(1);
            var p2 = new Passenger(2);
            var p3 = new Passenger(3);
            var p4 = new Passenger(4);

            queue.Enqueue(p1);
            queue.Enqueue(p2);
            queue.Enqueue(p3);
            queue.Enqueue(p4);

            // Bekleme süresi dolan yolcular iptal bayrağı alır
            p1.IsCanceled = true;
            p3.IsCanceled = true;

            Passenger first = queue.Dequeue();
            Assert.That(first.Id, Is.EqualTo(2));
            Assert.That(queue.GetRawSlot(0), Is.Null, "Atlanan p1 slotu temizlenmeli.");
            Assert.That(queue.GetRawSlot(1), Is.Null, "Çıkarılan p2 slotu temizlenmeli.");

            Passenger second = queue.Dequeue();
            Assert.That(second.Id, Is.EqualTo(4));
            Assert.That(queue.GetRawSlot(2), Is.Null, "Atlanan p3 slotu temizlenmeli.");
            Assert.That(queue.GetRawSlot(3), Is.Null, "Çıkarılan p4 slotu temizlenmeli.");
            Assert.That(queue.IsEmpty, Is.True);
        }

        [Test]
        public void Peek_SkipsCanceledItemsAtHead()
        {
            var queue = new RingQueue<Passenger>(4, IsPassengerCanceled);
            var p1 = new Passenger(1, isCanceled: true);
            var p2 = new Passenger(2);
            queue.Enqueue(p1);
            queue.Enqueue(p2);

            Assert.That(queue.Peek().Id, Is.EqualTo(2));
            Assert.That(queue.Count, Is.EqualTo(1));
            Assert.That(queue.GetRawSlot(0), Is.Null);
            Assert.That(queue.Dequeue().Id, Is.EqualTo(2));
        }

        [Test]
        public void AllItemsCanceled_TryDequeueAndTryPeekReturnFalse_AndDequeueThrows()
        {
            var queue = new RingQueue<Passenger>(4, IsPassengerCanceled);
            queue.Enqueue(new Passenger(1, isCanceled: true));
            queue.Enqueue(new Passenger(2, isCanceled: true));

            Assert.That(queue.TryPeek(out Passenger peeked), Is.False);
            Assert.That(peeked, Is.Null);
            Assert.That(queue.IsEmpty, Is.True);
            Assert.That(queue.GetRawSlot(0), Is.Null);
            Assert.That(queue.GetRawSlot(1), Is.Null);

            queue.Enqueue(new Passenger(3, isCanceled: true));
            Assert.That(queue.TryDequeue(out Passenger dequeued), Is.False);
            Assert.That(dequeued, Is.Null);

            queue.Enqueue(new Passenger(4, isCanceled: true));
            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
        }

        [Test]
        public void CanceledItems_AcrossWrapAndGrow_AreSkippedInOrder()
        {
            var queue = new RingQueue<Passenger>(4, IsPassengerCanceled);
            var p1 = new Passenger(1);
            var p2 = new Passenger(2);
            var p3 = new Passenger(3);
            var p4 = new Passenger(4);
            var p5 = new Passenger(5);
            var p6 = new Passenger(6);

            queue.Enqueue(p1);
            queue.Enqueue(p2);
            queue.Dequeue(); // head = 1

            queue.Enqueue(p3);
            queue.Enqueue(p4);
            queue.Enqueue(p5); // wrap
            queue.Enqueue(p6); // grow (capacity -> 8)

            p2.IsCanceled = true;
            p4.IsCanceled = true;
            p6.IsCanceled = true;

            Passenger[] remaining = Drain(queue);
            Assert.That(remaining.Length, Is.EqualTo(2));
            Assert.That(remaining[0].Id, Is.EqualTo(3));
            Assert.That(remaining[1].Id, Is.EqualTo(5));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void EnqueueDequeue_WrapAroundWithinCapacity_DoesNotAllocate_ValueType()
        {
            var queue = new RingQueue<int>(32);
            TestDelegate cycle = () =>
            {
                for (int round = 0; round < 10; round++)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        queue.Enqueue(i);
                    }

                    for (int i = 0; i < 16; i++)
                    {
                        queue.Dequeue();
                    }
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void EnqueueDequeue_WithCancelPredicate_WithinCapacity_DoesNotAllocate()
        {
            var queue = new RingQueue<Passenger>(16, IsPassengerCanceled);
            var passengers = new Passenger[8];
            for (int i = 0; i < passengers.Length; i++)
            {
                passengers[i] = new Passenger(i, isCanceled: i % 2 == 0);
            }

            TestDelegate cycle = () =>
            {
                for (int i = 0; i < passengers.Length; i++)
                {
                    queue.Enqueue(passengers[i]);
                }

                while (queue.TryDequeue(out _))
                {
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
