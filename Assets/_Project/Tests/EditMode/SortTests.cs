using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="InsertionSort"/> ve <see cref="StableMergeSort"/>
    /// sınır durum testleri: boş, tek eleman, sıralı, ters, tekrarlı anahtarlarda kararlılık (stability),
    /// <c>count &lt; items.Length</c> kısmi sıralama, geçersiz argümanlar ve Zero-GC doğrulaması.
    /// </summary>
    public class SortTests
    {
        private readonly struct TaggedItem
        {
            public readonly int Key;
            public readonly int Order;

            public TaggedItem(int key, int order)
            {
                Key = key;
                Order = order;
            }
        }

        private sealed class IntAscComparer : IComparer<int>
        {
            public static readonly IntAscComparer Instance = new IntAscComparer();
            public int Compare(int x, int y) => x.CompareTo(y);
        }

        private sealed class TaggedKeyComparer : IComparer<TaggedItem>
        {
            public static readonly TaggedKeyComparer Instance = new TaggedKeyComparer();
            public int Compare(TaggedItem x, TaggedItem y) => x.Key.CompareTo(y.Key);
        }

        // ------------------------------------------------------------------ InsertionSort: Sınır Durumları

        [Test]
        public void InsertionSort_EmptyArray_DoesNothing()
        {
            int[] items = Array.Empty<int>();
            Assert.DoesNotThrow(() => InsertionSort.Sort(items, 0, IntAscComparer.Instance));
        }

        [Test]
        public void InsertionSort_ZeroCountOnNonEmpty_LeavesElementsUntouched()
        {
            int[] items = { 9, 4, 1 };
            InsertionSort.Sort(items, 0, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 9, 4, 1 }));
        }

        [Test]
        public void InsertionSort_SingleElement_Unchanged()
        {
            int[] items = { 42 };
            InsertionSort.Sort(items, 1, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 42 }));
        }

        [Test]
        public void InsertionSort_AlreadySorted_RemainsSorted()
        {
            int[] items = { -5, 0, 1, 2, 7, 13, 99 };
            InsertionSort.Sort(items, items.Length, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { -5, 0, 1, 2, 7, 13, 99 }));
        }

        [Test]
        public void InsertionSort_Reversed_SortsAscending()
        {
            int[] items = { 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
            InsertionSort.Sort(items, items.Length, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }));
        }

        [Test]
        public void InsertionSort_DuplicateKeys_PreservesRelativeOrder_IsStable()
        {
            TaggedItem[] items =
            {
                new TaggedItem(3, 0),
                new TaggedItem(1, 1),
                new TaggedItem(2, 2),
                new TaggedItem(1, 3),
                new TaggedItem(3, 4),
                new TaggedItem(2, 5),
                new TaggedItem(1, 6),
                new TaggedItem(3, 7),
            };

            InsertionSort.Sort(items, items.Length, TaggedKeyComparer.Instance);
            AssertSortedAndStable(items, items.Length);
        }

        [Test]
        public void InsertionSort_CountLessThanLength_OnlySortsPrefix()
        {
            int[] items = { 50, 10, 40, 20, 30, 999, -777, 123 };
            InsertionSort.Sort(items, 5, IntAscComparer.Instance);

            Assert.That(items, Is.EqualTo(new[] { 10, 20, 30, 40, 50, 999, -777, 123 }));
        }

        [Test]
        public void InsertionSort_InvalidArguments_Throws()
        {
            int[] items = { 3, 1, 2 };

            Assert.Throws<ArgumentNullException>(() => InsertionSort.Sort<int>(null, 0, IntAscComparer.Instance));
            Assert.Throws<ArgumentNullException>(() => InsertionSort.Sort(items, 3, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => InsertionSort.Sort(items, -1, IntAscComparer.Instance));
            Assert.Throws<ArgumentOutOfRangeException>(() => InsertionSort.Sort(items, 4, IntAscComparer.Instance));
        }

        [Test]
        public void InsertionSort_ZeroGC_DoesNotAllocate()
        {
            int[] source = BuildDeterministicInts(64, seed: 101);
            int[] work = new int[source.Length];
            var comparer = IntAscComparer.Instance;

            // Warm-up (JIT)
            Array.Copy(source, work, source.Length);
            InsertionSort.Sort(work, work.Length, comparer);

            Assert.That(() =>
            {
                Array.Copy(source, work, source.Length);
                InsertionSort.Sort(work, work.Length, comparer);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ StableMergeSort: Sınır Durumları

        [Test]
        public void StableMergeSort_EmptyArray_DoesNothing()
        {
            int[] items = Array.Empty<int>();
            int[] buffer = Array.Empty<int>();
            Assert.DoesNotThrow(() => StableMergeSort.Sort(items, buffer, 0, IntAscComparer.Instance));
        }

        [Test]
        public void StableMergeSort_ZeroCountOnNonEmpty_LeavesElementsUntouched()
        {
            int[] items = { 9, 4, 1 };
            int[] buffer = new int[3];
            StableMergeSort.Sort(items, buffer, 0, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 9, 4, 1 }));
        }

        [Test]
        public void StableMergeSort_SingleElement_Unchanged()
        {
            int[] items = { 42 };
            int[] buffer = new int[1];
            StableMergeSort.Sort(items, buffer, 1, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 42 }));
        }

        [Test]
        public void StableMergeSort_AlreadySorted_RemainsSorted()
        {
            int[] items = { -5, 0, 1, 2, 7, 13, 99 };
            int[] buffer = new int[items.Length];
            StableMergeSort.Sort(items, buffer, items.Length, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { -5, 0, 1, 2, 7, 13, 99 }));
        }

        [Test]
        public void StableMergeSort_Reversed_SortsAscending()
        {
            int[] items = { 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
            int[] buffer = new int[items.Length];
            StableMergeSort.Sort(items, buffer, items.Length, IntAscComparer.Instance);
            Assert.That(items, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [TestCase(16)]
        [TestCase(63)]
        [TestCase(128)]
        [TestCase(257)]
        public void StableMergeSort_VariousLengthsWithDuplicates_IsSortedAndStable(int length)
        {
            TaggedItem[] items = new TaggedItem[length];
            uint state = (uint)(7919 + length * 31);
            for (int i = 0; i < length; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                int key = (int)(state % 7u);
                items[i] = new TaggedItem(key, i);
            }

            TaggedItem[] buffer = new TaggedItem[length];
            StableMergeSort.Sort(items, buffer, length, TaggedKeyComparer.Instance);
            AssertSortedAndStable(items, length);
        }

        [Test]
        public void StableMergeSort_CountLessThanLength_OnlySortsPrefix()
        {
            int[] items = { 50, 10, 40, 20, 30, 999, -777, 123 };
            int[] buffer = new int[5];
            StableMergeSort.Sort(items, buffer, 5, IntAscComparer.Instance);

            Assert.That(items, Is.EqualTo(new[] { 10, 20, 30, 40, 50, 999, -777, 123 }));
        }

        [Test]
        public void StableMergeSort_InvalidArguments_Throws()
        {
            int[] items = { 3, 1, 2 };
            int[] buffer = new int[3];
            int[] smallBuffer = new int[2];

            Assert.Throws<ArgumentNullException>(() => StableMergeSort.Sort<int>(null, buffer, 0, IntAscComparer.Instance));
            Assert.Throws<ArgumentNullException>(() => StableMergeSort.Sort(items, null, 3, IntAscComparer.Instance));
            Assert.Throws<ArgumentNullException>(() => StableMergeSort.Sort(items, buffer, 3, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => StableMergeSort.Sort(items, buffer, -1, IntAscComparer.Instance));
            Assert.Throws<ArgumentOutOfRangeException>(() => StableMergeSort.Sort(items, buffer, 4, IntAscComparer.Instance));
            Assert.Throws<ArgumentException>(() => StableMergeSort.Sort(items, smallBuffer, 3, IntAscComparer.Instance));
            Assert.Throws<ArgumentException>(() => StableMergeSort.Sort(items, items, 3, IntAscComparer.Instance));
        }

        [Test]
        public void StableMergeSort_ZeroGC_DoesNotAllocate()
        {
            int[] source = BuildDeterministicInts(256, seed: 202);
            int[] work = new int[source.Length];
            int[] buffer = new int[source.Length];
            var comparer = IntAscComparer.Instance;

            // Warm-up (JIT)
            Array.Copy(source, work, source.Length);
            StableMergeSort.Sort(work, buffer, work.Length, comparer);

            Assert.That(() =>
            {
                Array.Copy(source, work, source.Length);
                StableMergeSort.Sort(work, buffer, work.Length, comparer);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ HybridQuickSort: Sınır & 10.000 Eleman Testleri

        [Test]
        public void HybridQuickSort_EmptyAndSingle_DoesNothing()
        {
            int[] empty = Array.Empty<int>();
            Assert.DoesNotThrow(() => HybridQuickSort.Sort(empty, 0, IntAscComparer.Instance));

            int[] single = { 42 };
            HybridQuickSort.Sort(single, 1, IntAscComparer.Instance);
            Assert.That(single, Is.EqualTo(new[] { 42 }));
        }

        [Test]
        public void HybridQuickSort_CountLessThanLength_OnlySortsPrefix()
        {
            int[] items = { 50, 10, 40, 20, 30, 999, -777, 123 };
            HybridQuickSort.Sort(items, 5, IntAscComparer.Instance);

            Assert.That(items, Is.EqualTo(new[] { 10, 20, 30, 40, 50, 999, -777, 123 }));
        }

        [Test]
        public void HybridQuickSort_InvalidArguments_Throws()
        {
            int[] items = { 3, 1, 2 };

            Assert.Throws<ArgumentNullException>(() => HybridQuickSort.Sort<int>(null, 0, IntAscComparer.Instance));
            Assert.Throws<ArgumentNullException>(() => HybridQuickSort.Sort(items, 3, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => HybridQuickSort.Sort(items, -1, IntAscComparer.Instance));
            Assert.Throws<ArgumentOutOfRangeException>(() => HybridQuickSort.Sort(items, 4, IntAscComparer.Instance));
        }

        [Test]
        public void HybridQuickSort_TenThousand_Random_SortsCorrectly()
        {
            const int n = 10000;
            int[] items = BuildDeterministicInts(n, seed: 303);
            long sumBefore = ComputeSum(items);

            HybridQuickSort.Sort(items, n, IntAscComparer.Instance);

            AssertSortedAscending(items, n);
            Assert.That(ComputeSum(items), Is.EqualTo(sumBefore));
        }

        [Test]
        public void HybridQuickSort_TenThousand_AlreadySorted_SortsCorrectly()
        {
            const int n = 10000;
            int[] items = new int[n];
            for (int i = 0; i < n; i++)
            {
                items[i] = i;
            }

            HybridQuickSort.Sort(items, n, IntAscComparer.Instance);

            AssertSortedAscending(items, n);
            Assert.That(items[0], Is.EqualTo(0));
            Assert.That(items[n - 1], Is.EqualTo(n - 1));
        }

        [Test]
        public void HybridQuickSort_TenThousand_Reversed_SortsCorrectly()
        {
            const int n = 10000;
            int[] items = new int[n];
            for (int i = 0; i < n; i++)
            {
                items[i] = n - 1 - i;
            }

            HybridQuickSort.Sort(items, n, IntAscComparer.Instance);

            AssertSortedAscending(items, n);
            Assert.That(items[0], Is.EqualTo(0));
            Assert.That(items[n - 1], Is.EqualTo(n - 1));
        }

        [Test]
        public void HybridQuickSort_TenThousand_AllEqual_SortsWithoutDegrading()
        {
            const int n = 10000;
            int[] items = new int[n];
            for (int i = 0; i < n; i++)
            {
                items[i] = 7;
            }

            HybridQuickSort.Sort(items, n, IntAscComparer.Instance);

            for (int i = 0; i < n; i++)
            {
                Assert.That(items[i], Is.EqualTo(7));
            }
        }

        [Test]
        public void HybridQuickSort_ZeroGC_DoesNotAllocate()
        {
            int[] source = BuildDeterministicInts(1024, seed: 404);
            int[] work = new int[source.Length];
            var comparer = IntAscComparer.Instance;

            // Warm-up (JIT)
            Array.Copy(source, work, source.Length);
            HybridQuickSort.Sort(work, work.Length, comparer);

            Assert.That(() =>
            {
                Array.Copy(source, work, source.Length);
                HybridQuickSort.Sort(work, work.Length, comparer);
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static long ComputeSum(int[] items)
        {
            long sum = 0;
            for (int i = 0; i < items.Length; i++)
            {
                sum += items[i];
            }

            return sum;
        }

        private static void AssertSortedAscending(int[] items, int count)
        {
            for (int i = 1; i < count; i++)
            {
                Assert.That(items[i - 1], Is.LessThanOrEqualTo(items[i]),
                    $"Sıralama bozuldu (indeks {i - 1} -> {i}: {items[i - 1]} > {items[i]}).");
            }
        }

        private static int[] BuildDeterministicInts(int length, uint seed)
        {
            int[] result = new int[length];
            uint state = seed == 0u ? 1u : seed;
            for (int i = 0; i < length; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                result[i] = (int)(state % 1000u) - 500;
            }

            return result;
        }

        private static void AssertSortedAndStable(TaggedItem[] items, int count)
        {
            for (int i = 1; i < count; i++)
            {
                Assert.That(items[i - 1].Key, Is.LessThanOrEqualTo(items[i].Key),
                    $"Anahtar sırası bozuldu (indeks {i - 1} -> {i}).");

                if (items[i - 1].Key == items[i].Key)
                {
                    Assert.That(items[i - 1].Order, Is.LessThan(items[i].Order),
                        $"Kararlılık (stability) bozuldu: Key={items[i].Key}, Order {items[i - 1].Order} -> {items[i].Order}.");
                }
            }
        }
    }
}
