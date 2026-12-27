using System;
using Game.Collections;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary><see cref="MinHeap{TItem, TPriority}"/> sınır durumları, decrease-key, geliş sırası ve Zero-GC testleri.</summary>
    public sealed class MinHeapTests
    {
        private static int[] Drain(MinHeap<int, float> heap)
        {
            var result = new int[heap.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = heap.Pop();
            }

            return result;
        }

        [Test]
        public void Empty_PopAndPeekThrow_TryVariantsReturnFalse()
        {
            var heap = new MinHeap<int, float>();
            Assert.That(heap.IsEmpty, Is.True);
            Assert.Throws<InvalidOperationException>(() => heap.Pop());
            Assert.Throws<InvalidOperationException>(() => heap.Peek());
            Assert.That(heap.TryPop(out _, out _), Is.False);
            Assert.That(heap.TryPeek(out _, out _), Is.False);
            Assert.That(heap.TryUpdatePriority(1, 0f), Is.False);
        }

        [Test]
        public void SingleItem_PeekKeepsIt_PopRemovesIt()
        {
            var heap = new MinHeap<int, float>();
            heap.Push(7, 3f);
            Assert.That(heap.Peek(), Is.EqualTo(7));
            Assert.That(heap.Count, Is.EqualTo(1));
            Assert.That(heap.Pop(), Is.EqualTo(7));
            Assert.That(heap.Contains(7), Is.False);
            Assert.That(heap.IsEmpty, Is.True);
        }

        [Test]
        public void Pop_ReturnsSmallestPriorityFirst()
        {
            var heap = new MinHeap<int, float>();
            heap.Push(1, 5f);
            heap.Push(2, 1f);
            heap.Push(3, 4f);
            heap.Push(4, 2f);
            heap.Push(5, 3f);
            Assert.That(Drain(heap), Is.EqualTo(new[] { 2, 4, 5, 3, 1 }));
        }

        [Test]
        public void EqualPriority_FirstInFirstOut_EvenAfterGrow()
        {
            var heap = new MinHeap<int, float>(2);
            for (int i = 0; i < 50; i++)
            {
                heap.Push(i, 1f);
            }

            int[] order = Drain(heap);
            for (int i = 0; i < order.Length; i++)
            {
                Assert.That(order[i], Is.EqualTo(i));
            }
        }

        [Test]
        public void DecreaseKey_MovesItemToFront_AndKeepsArrivalOrderOnTie()
        {
            var heap = new MinHeap<int, float>();
            heap.Push(1, 10f);
            heap.Push(2, 5f);
            heap.Push(3, 20f);
            Assert.That(heap.TryUpdatePriority(3, 1f), Is.True);
            Assert.That(heap.Peek(), Is.EqualTo(3));

            // 1, 2'den önce geldiği için eşitlenince öne geçer
            Assert.That(heap.TryUpdatePriority(1, 5f), Is.True);
            Assert.That(Drain(heap), Is.EqualTo(new[] { 3, 1, 2 }));
        }

        [Test]
        public void UpdatePriority_CanAlsoIncrease()
        {
            var heap = new MinHeap<int, float>();
            heap.Push(1, 1f);
            heap.Push(2, 2f);
            heap.Push(3, 3f);
            heap.TryUpdatePriority(1, 9f);
            Assert.That(Drain(heap), Is.EqualTo(new[] { 2, 3, 1 }));
        }

        [Test]
        public void Push_DuplicateItem_Throws_ButAllowedAfterPop()
        {
            var heap = new MinHeap<int, float>();
            heap.Push(1, 1f);
            Assert.Throws<InvalidOperationException>(() => heap.Push(1, 2f));
            heap.Pop();
            heap.Push(1, 2f);
            Assert.That(heap.Count, Is.EqualTo(1));
        }

        [Test]
        public void ZeroCapacity_Grows_AndNegativeThrows()
        {
            var heap = new MinHeap<int, float>(0);
            Assert.That(heap.Contains(1), Is.False);
            heap.Push(1, 1f);
            Assert.That(heap.Pop(), Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MinHeap<int, float>(-1));
        }

        [Test]
        public void PopAndClear_ReleaseReferences()
        {
            var heap = new MinHeap<string, int>(4);
            heap.Push("a", 1);
            heap.Push("b", 2);
            heap.Push("c", 3);
            heap.Pop();
            heap.Pop();
            int held = 0;
            for (int i = 0; i < heap.Capacity; i++)
            {
                held += heap.GetRawItem(i) != null ? 1 : 0;
            }

            Assert.That(held, Is.EqualTo(1));
            heap.Clear();
            for (int i = 0; i < heap.Capacity; i++)
            {
                Assert.That(heap.GetRawItem(i), Is.Null);
            }

            heap.Push("c", 1);
            Assert.That(heap.Pop(), Is.EqualTo("c"));
        }

        [Test]
        public void RandomOperations_MatchSimpleReference()
        {
            // Çok tekrarlı öncelikle, basit doğrusal aramaya karşı denenir
            const int Items = 64;
            var random = new Random(12345);
            var heap = new MinHeap<int, int>(3);
            var priority = new int[Items];
            var arrival = new int[Items];
            var present = new bool[Items];
            int clock = 0;

            for (int step = 0; step < 20000; step++)
            {
                int item = random.Next(Items);
                int value = random.Next(12);
                if (random.Next(3) == 0)
                {
                    int best = -1;
                    for (int i = 0; i < Items; i++)
                    {
                        if (present[i] && (best < 0 || priority[i] < priority[best]
                            || (priority[i] == priority[best] && arrival[i] < arrival[best])))
                        {
                            best = i;
                        }
                    }

                    bool popped = heap.TryPop(out int actual, out _);
                    Assert.That(popped, Is.EqualTo(best >= 0));
                    if (popped)
                    {
                        Assert.That(actual, Is.EqualTo(best));
                        present[best] = false;
                    }
                }
                else if (present[item])
                {
                    Assert.That(heap.TryUpdatePriority(item, value), Is.True);
                    priority[item] = value;
                }
                else
                {
                    heap.Push(item, value);
                    Assert.That(heap.Contains(item), Is.True);
                    present[item] = true;
                    priority[item] = value;
                    arrival[item] = clock++;
                }
            }
        }

        [Test]
        public void WithinCapacity_DoesNotAllocate()
        {
            var heap = new MinHeap<int, float>(64);
            TestDelegate cycle = () =>
            {
                for (int i = 0; i < 64; i++)
                {
                    heap.Push(i, 64 - i);
                }

                heap.TryUpdatePriority(0, -1f);
                while (heap.TryPop(out _, out _))
                {
                }
            };

            cycle(); // JIT ısınması
            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
