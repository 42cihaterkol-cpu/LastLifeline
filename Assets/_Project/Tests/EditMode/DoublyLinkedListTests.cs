using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="DoublyLinkedList{T}"/> sınır durum testleri:
    /// boş liste, tek eleman, ekleme/çıkarma, baştan/ortadan/sondan bölme, iki zinciri birleştirme,
    /// ters çevirme, düğüm referans temizliği, lazy count ve Zero-GC doğrulaması.
    /// Her zincir doğrulamasında hem ileri (<c>Next</c>) hem geri (<c>Prev</c>) yönde bütünlük kontrol edilir.
    /// </summary>
    public class DoublyLinkedListTests
    {
        private struct ModuleState
        {
            public float Distance;
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static DoublyLinkedList<int> Build(params int[] values)
        {
            var list = new DoublyLinkedList<int>();
            for (int i = 0; i < values.Length; i++)
            {
                list.AddLast(values[i]);
            }

            return list;
        }

        private static DLNode<int> NodeAt(DoublyLinkedList<int> list, int index)
        {
            DLNode<int> node = list.Head;
            for (int i = 0; i < index; i++)
            {
                node = node.Next;
            }

            return node;
        }

        /// <summary>İleri ve geri yönde zincir bütünlüğünü, baş/kuyruk uçlarını ve Count'u doğrular.</summary>
        private static void AssertChain(DoublyLinkedList<int> list, params int[] expected)
        {
            Assert.That(list.Count, Is.EqualTo(expected.Length), "Count");
            Assert.That(list.IsEmpty, Is.EqualTo(expected.Length == 0), "IsEmpty");

            if (expected.Length == 0)
            {
                Assert.That(list.Head, Is.Null, "Boş listede Head null olmalı.");
                Assert.That(list.Tail, Is.Null, "Boş listede Tail null olmalı.");
                return;
            }

            Assert.That(list.Head.Prev, Is.Null, "Head.Prev null olmalı.");
            Assert.That(list.Tail.Next, Is.Null, "Tail.Next null olmalı.");

            // İleri yön
            int i = 0;
            DLNode<int> last = null;
            for (DLNode<int> n = list.Head; n != null; n = n.Next)
            {
                Assert.That(i, Is.LessThan(expected.Length), "İleri yönde fazla düğüm.");
                Assert.That(n.Value, Is.EqualTo(expected[i]), $"İleri yön, indeks {i}");
                Assert.That(n.IsLinked, Is.True, $"İndeks {i} bağlı olmalı.");
                if (n.Prev != null)
                {
                    Assert.That(n.Prev.Next, Is.SameAs(n), $"İndeks {i}: Prev.Next tutarsız.");
                }

                last = n;
                i++;
            }

            Assert.That(i, Is.EqualTo(expected.Length), "İleri yönde eksik düğüm.");
            Assert.That(last, Is.SameAs(list.Tail), "Son düğüm Tail olmalı.");

            // Geri yön
            int j = expected.Length - 1;
            for (DLNode<int> n = list.Tail; n != null; n = n.Prev)
            {
                Assert.That(j, Is.GreaterThanOrEqualTo(0), "Geri yönde fazla düğüm.");
                Assert.That(n.Value, Is.EqualTo(expected[j]), $"Geri yön, indeks {j}");
                j--;
            }

            Assert.That(j, Is.EqualTo(-1), "Geri yönde eksik düğüm.");
        }

        private static void AssertDetached(DLNode<int> node)
        {
            Assert.That(node.IsLinked, Is.False);
            Assert.That(node.Next, Is.Null, "Çıkarılan düğümün Next bağlantısı temizlenmeli.");
            Assert.That(node.Prev, Is.Null, "Çıkarılan düğümün Prev bağlantısı temizlenmeli.");
        }

        // ------------------------------------------------------------------ Boş liste

        [Test]
        public void Empty_HasNullEndsAndZeroCount()
        {
            AssertChain(new DoublyLinkedList<int>());
        }

        [Test]
        public void Empty_ReverseClearConcat_AreNoOps()
        {
            var list = new DoublyLinkedList<int>();
            list.Reverse();
            list.Clear();
            list.Concat(new DoublyLinkedList<int>());

            AssertChain(list);
        }

        [Test]
        public void Empty_CopyTo_CopiesNothing()
        {
            var array = new int[2];
            new DoublyLinkedList<int>().CopyTo(array, 2);
            Assert.That(array, Is.EqualTo(new[] { 0, 0 }));
        }

        [Test]
        public void NullArguments_Throw()
        {
            var list = Build(1);
            Assert.Throws<ArgumentNullException>(() => list.Remove(null));
            Assert.Throws<ArgumentNullException>(() => list.InsertAfter(null, 5));
            Assert.Throws<ArgumentNullException>(() => list.InsertAfter(list.Head, (DLNode<int>)null));
            Assert.Throws<ArgumentNullException>(() => list.AddLast((DLNode<int>)null));
            Assert.Throws<ArgumentNullException>(() => list.SplitAfter(null));
            Assert.Throws<ArgumentNullException>(() => list.SplitAfter(list.Head, null));
            Assert.Throws<ArgumentNullException>(() => list.Concat(null));
        }

        // ------------------------------------------------------------------ Tek eleman

        [Test]
        public void SingleElement_HeadEqualsTail()
        {
            var list = new DoublyLinkedList<int>();
            DLNode<int> node = list.AddLast(7);

            Assert.That(list.Head, Is.SameAs(node));
            Assert.That(list.Tail, Is.SameAs(node));
            AssertChain(list, 7);
        }

        [Test]
        public void SingleElement_Remove_LeavesEmptyListAndKeepsValue()
        {
            var list = new DoublyLinkedList<int>();
            DLNode<int> node = list.AddLast(7);

            list.Remove(node);

            AssertChain(list);
            AssertDetached(node);
            Assert.That(node.Value, Is.EqualTo(7), "Value yeniden kullanım için korunmalı.");
        }

        [Test]
        public void SingleElement_ReverseAndSplitAfter_AreNoOps()
        {
            var list = Build(7);
            list.Reverse();
            DoublyLinkedList<int> detached = list.SplitAfter(list.Head);

            AssertChain(list, 7);
            AssertChain(detached);
        }

        // ------------------------------------------------------------------ Ekleme

        [Test]
        public void AddFirstAndAddLast_BuildCorrectOrder()
        {
            var list = new DoublyLinkedList<int>();
            list.AddLast(2);
            list.AddFirst(1);
            list.AddLast(3);

            AssertChain(list, 1, 2, 3);
        }

        [Test]
        public void InsertAfter_Middle_And_Tail_UpdatesLinksAndTail()
        {
            var list = Build(1, 3);
            list.InsertAfter(list.Head, 2);       // ortaya
            DLNode<int> tail = list.InsertAfter(list.Tail, 4); // sona

            Assert.That(list.Tail, Is.SameAs(tail));
            AssertChain(list, 1, 2, 3, 4);
        }

        [Test]
        public void InsertBefore_Head_And_Middle_UpdatesLinksAndHead()
        {
            var list = Build(2, 4);
            DLNode<int> head = list.InsertBefore(list.Head, 1); // başa
            list.InsertBefore(list.Tail, 3);                    // ortaya

            Assert.That(list.Head, Is.SameAs(head));
            AssertChain(list, 1, 2, 3, 4);
        }

        [Test]
        public void AddLast_AlreadyLinkedNode_Throws()
        {
            var a = Build(1);
            var b = new DoublyLinkedList<int>();

            Assert.Throws<InvalidOperationException>(() => b.AddLast(a.Head));
            Assert.Throws<InvalidOperationException>(() => a.InsertAfter(a.Head, a.Head));
        }

        [Test]
        public void RemovedNode_CanBeReinsertedWithoutAllocation()
        {
            var list = Build(1, 2, 3);
            DLNode<int> middle = NodeAt(list, 1);

            list.Remove(middle);
            list.AddLast(middle);

            AssertChain(list, 1, 3, 2);
        }

        // ------------------------------------------------------------------ Çıkarma

        [Test]
        public void Remove_Head_UpdatesHead()
        {
            var list = Build(1, 2, 3);
            DLNode<int> head = list.Head;

            list.Remove(head);

            AssertChain(list, 2, 3);
            AssertDetached(head);
        }

        [Test]
        public void Remove_Middle_RelinksNeighbours()
        {
            var list = Build(1, 2, 3);
            DLNode<int> middle = NodeAt(list, 1);

            list.Remove(middle);

            AssertChain(list, 1, 3);
            AssertDetached(middle);
        }

        [Test]
        public void Remove_Tail_UpdatesTail()
        {
            var list = Build(1, 2, 3);
            DLNode<int> tail = list.Tail;

            list.Remove(tail);

            AssertChain(list, 1, 2);
            AssertDetached(tail);
        }

        [Test]
        public void Remove_DetachedNodeOrForeignEndNode_Throws()
        {
            var a = Build(1, 2);
            var b = Build(3, 4);
            var detached = new DLNode<int>(9);

            Assert.Throws<InvalidOperationException>(() => a.Remove(detached));
            Assert.Throws<InvalidOperationException>(() => a.Remove(b.Head));
            Assert.Throws<InvalidOperationException>(() => a.Remove(b.Tail));

            AssertChain(a, 1, 2);
            AssertChain(b, 3, 4);
        }

        [Test]
        public void Remove_SameNodeTwice_Throws()
        {
            var list = Build(1, 2);
            DLNode<int> head = list.Head;
            list.Remove(head);

            Assert.Throws<InvalidOperationException>(() => list.Remove(head));
            AssertChain(list, 2);
        }

        [Test]
        public void Clear_UnlinksEveryNode()
        {
            var list = Build(1, 2, 3);
            DLNode<int> n0 = NodeAt(list, 0);
            DLNode<int> n1 = NodeAt(list, 1);
            DLNode<int> n2 = NodeAt(list, 2);

            list.Clear();

            AssertChain(list);
            AssertDetached(n0);
            AssertDetached(n1);
            AssertDetached(n2);

            list.AddLast(n1); // temizlenen düğüm tekrar kullanılabilir
            AssertChain(list, 2);
        }

        // ------------------------------------------------------------------ Bölme (SplitAfter)

        [Test]
        public void SplitAfter_Head_DetachesEverythingButHead()
        {
            var list = Build(1, 2, 3, 4, 5);

            DoublyLinkedList<int> detached = list.SplitAfter(list.Head);

            AssertChain(list, 1);
            AssertChain(detached, 2, 3, 4, 5);
        }

        [Test]
        public void SplitAfter_Middle_CutsLinksAtBreakPoint()
        {
            var list = Build(1, 2, 3, 4, 5);
            DLNode<int> breakPoint = NodeAt(list, 2);
            DLNode<int> firstDetached = breakPoint.Next;

            DoublyLinkedList<int> detached = list.SplitAfter(breakPoint);

            Assert.That(breakPoint.Next, Is.Null, "Kopma noktasının Next bağlantısı kesilmeli.");
            Assert.That(firstDetached.Prev, Is.Null, "Kopan ilk düğümün Prev bağlantısı kesilmeli.");
            AssertChain(list, 1, 2, 3);
            AssertChain(detached, 4, 5);
        }

        [Test]
        public void SplitAfter_BeforeTail_DetachesOnlyTail()
        {
            var list = Build(1, 2, 3);

            DoublyLinkedList<int> detached = list.SplitAfter(NodeAt(list, 1));

            AssertChain(list, 1, 2);
            AssertChain(detached, 3);
        }

        [Test]
        public void SplitAfter_Tail_IsNoOp()
        {
            var list = Build(1, 2, 3);

            DoublyLinkedList<int> detached = list.SplitAfter(list.Tail);

            AssertChain(list, 1, 2, 3);
            AssertChain(detached);
        }

        [Test]
        public void SplitAfter_InvalidArguments_Throw()
        {
            var list = Build(1, 2, 3);
            var other = Build(9);

            Assert.Throws<InvalidOperationException>(() => list.SplitAfter(list.Head, other), "Hedef boş olmalı.");
            Assert.Throws<InvalidOperationException>(() => list.SplitAfter(list.Head, list), "Kendine bölünemez.");
            Assert.Throws<InvalidOperationException>(() => list.SplitAfter(other.Head), "Yabancı düğüm.");
            AssertChain(list, 1, 2, 3);
        }

        [Test]
        public void SplitAfter_DetachedPart_SupportsFurtherOperations()
        {
            var list = Build(1, 2, 3, 4, 5);
            DoublyLinkedList<int> detached = list.SplitAfter(NodeAt(list, 1));
            DLNode<int> four = NodeAt(detached, 1);

            detached.Remove(four);
            detached.AddFirst(0);
            list.AddLast(6);

            Assert.Throws<InvalidOperationException>(() => list.Remove(detached.Head),
                "Kopan parçanın başı artık asıl listeye ait değil.");
            AssertChain(list, 1, 2, 6);
            AssertChain(detached, 0, 3, 5);
        }

        [Test]
        public void SplitAfter_LazyCount_IsRecomputedAndThenMaintained()
        {
            var list = Build(1, 2, 3, 4, 5, 6);
            DoublyLinkedList<int> detached = list.SplitAfter(NodeAt(list, 3));

            Assert.That(list.Count, Is.EqualTo(4));
            Assert.That(detached.Count, Is.EqualTo(2));

            list.AddLast(7);
            detached.Remove(detached.Head);

            Assert.That(list.Count, Is.EqualTo(5));
            Assert.That(detached.Count, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ Birleştirme (Concat)

        [Test]
        public void Concat_TwoChains_LinksTailToHeadAndEmptiesSource()
        {
            var front = Build(1, 2);
            var back = Build(3, 4);

            front.Concat(back);

            AssertChain(front, 1, 2, 3, 4);
            AssertChain(back);
        }

        [Test]
        public void Concat_IntoEmpty_TakesOverAllNodes()
        {
            var empty = new DoublyLinkedList<int>();
            var source = Build(1, 2);

            empty.Concat(source);

            AssertChain(empty, 1, 2);
            AssertChain(source);
        }

        [Test]
        public void Concat_EmptySource_IsNoOp()
        {
            var list = Build(1, 2);
            list.Concat(new DoublyLinkedList<int>());
            AssertChain(list, 1, 2);
        }

        [Test]
        public void Concat_Self_Throws()
        {
            var list = Build(1, 2);
            Assert.Throws<InvalidOperationException>(() => list.Concat(list));
            AssertChain(list, 1, 2);
        }

        [Test]
        public void SplitThenConcat_RestoresOriginalChain()
        {
            // Darbede bölme kopması → aynı hatta geri gidip yeniden kenetlenme
            var ship = Build(1, 2, 3, 4, 5);
            DoublyLinkedList<int> broken = ship.SplitAfter(NodeAt(ship, 1));

            ship.Concat(broken);

            AssertChain(ship, 1, 2, 3, 4, 5);
            AssertChain(broken);
        }

        [Test]
        public void ConcatedSourceList_IsReusable()
        {
            var a = Build(1);
            var b = Build(2);
            a.Concat(b);

            b.AddLast(9);

            AssertChain(a, 1, 2);
            AssertChain(b, 9);
        }

        // ------------------------------------------------------------------ Ters çevirme (Reverse)

        [Test]
        public void Reverse_MultipleElements_ReversesBothDirections()
        {
            var list = Build(1, 2, 3, 4, 5);
            DLNode<int> oldHead = list.Head;
            DLNode<int> oldTail = list.Tail;

            list.Reverse();

            Assert.That(list.Head, Is.SameAs(oldTail));
            Assert.That(list.Tail, Is.SameAs(oldHead));
            AssertChain(list, 5, 4, 3, 2, 1);
        }

        [Test]
        public void Reverse_TwoElements_SwapsEnds()
        {
            var list = Build(1, 2);
            list.Reverse();
            AssertChain(list, 2, 1);
        }

        [Test]
        public void Reverse_Twice_RestoresOriginal()
        {
            var list = Build(1, 2, 3, 4);
            list.Reverse();
            list.Reverse();
            AssertChain(list, 1, 2, 3, 4);
        }

        [Test]
        public void Reverse_ThenInsertSplitConcat_StayConsistent()
        {
            var list = Build(1, 2, 3, 4);
            list.Reverse();                                   // 4 3 2 1
            list.InsertAfter(list.Head, 9);                   // 4 9 3 2 1
            DoublyLinkedList<int> tail = list.SplitAfter(NodeAt(list, 2)); // 4 9 3 | 2 1
            tail.Reverse();                                   // 1 2
            list.Concat(tail);                                // 4 9 3 1 2

            AssertChain(list, 4, 9, 3, 1, 2);
        }

        // ------------------------------------------------------------------ CopyTo ve değer güncelleme

        [Test]
        public void CopyTo_CopiesInOrderAndValidatesBounds()
        {
            var list = Build(1, 2, 3);
            var array = new int[5];

            list.CopyTo(array, 1);

            Assert.That(array, Is.EqualTo(new[] { 0, 1, 2, 3, 0 }));
            Assert.Throws<ArgumentNullException>(() => list.CopyTo(null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => list.CopyTo(array, -1));
            Assert.Throws<ArgumentException>(() => list.CopyTo(array, 3));
        }

        [Test]
        public void StructValue_CanBeUpdatedInPlace_ForFollowLogic()
        {
            // LateUpdate modül takibi: her bölme öndekini Prev bağlantısıyla izler
            var chain = new DoublyLinkedList<ModuleState>();
            chain.AddLast(new ModuleState { Distance = 100f });
            chain.AddLast(new ModuleState());
            chain.AddLast(new ModuleState());
            const float spacing = 2.5f;

            for (DLNode<ModuleState> n = chain.Head.Next; n != null; n = n.Next)
            {
                n.Value.Distance = n.Prev.Value.Distance - spacing;
            }

            Assert.That(chain.Head.Next.Value.Distance, Is.EqualTo(97.5f));
            Assert.That(chain.Tail.Value.Distance, Is.EqualTo(95f));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void SplitConcatReverseRemoveReinsert_DoNotAllocate()
        {
            var list = new DoublyLinkedList<int>();
            for (int i = 0; i < 16; i++)
            {
                list.AddLast(i);
            }

            var detached = new DoublyLinkedList<int>(); // önceden ayrılmış hedef liste
            DLNode<int> breakPoint = NodeAt(list, 7);
            DLNode<int> module = NodeAt(list, 3);

            TestDelegate cycle = () =>
            {
                for (int round = 0; round < 50; round++)
                {
                    list.SplitAfter(breakPoint, detached); // darbede kopma
                    detached.Reverse();
                    detached.Reverse();
                    list.Concat(detached);                 // yeniden kenetlenme
                    list.Remove(module);
                    list.InsertAfter(list.Head, module);   // bölmeyi yeniden yerleştir
                    list.Reverse();                        // yön değiştirme
                    _ = list.Count;                        // lazy count yeniden sayımı
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
            Assert.That(list.Count, Is.EqualTo(16));
        }

        [Test]
        public void FollowLoop_OverStructNodes_DoesNotAllocate()
        {
            var chain = new DoublyLinkedList<ModuleState>();
            for (int i = 0; i < 32; i++)
            {
                chain.AddLast(new ModuleState { Distance = 0f });
            }

            TestDelegate follow = () =>
            {
                chain.Head.Value.Distance += 1f;
                for (DLNode<ModuleState> n = chain.Head.Next; n != null; n = n.Next)
                {
                    n.Value.Distance = n.Prev.Value.Distance - 2f;
                }
            };
            follow(); // JIT ısınması

            Assert.That(follow, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ SortInPlace

        private sealed class IntComparer : IComparer<int>
        {
            public int Compare(int x, int y) => x.CompareTo(y);
        }

        /// <summary>Yalnızca onlar basamağını karşılaştırır; birler basamağı kararlılığı gösterir.</summary>
        private sealed class TensComparer : IComparer<int>
        {
            public int Compare(int x, int y) => (x / 10).CompareTo(y / 10);
        }

        [Test]
        public void SortInPlace_EmptySingleAndNull()
        {
            DoublyLinkedList<int> empty = Build();
            empty.SortInPlace(new IntComparer());
            AssertChain(empty);

            DoublyLinkedList<int> single = Build(7);
            single.SortInPlace(new IntComparer());
            AssertChain(single, 7);

            Assert.Throws<ArgumentNullException>(() => single.SortInPlace(null));
        }

        [Test]
        public void SortInPlace_OddLengthReversedAndSorted()
        {
            DoublyLinkedList<int> list = Build(7, 6, 5, 4, 3, 2, 1);
            list.SortInPlace(new IntComparer());
            AssertChain(list, 1, 2, 3, 4, 5, 6, 7);

            list.SortInPlace(new IntComparer());
            AssertChain(list, 1, 2, 3, 4, 5, 6, 7);
        }

        [Test]
        public void SortInPlace_EqualKeys_IsStable()
        {
            DoublyLinkedList<int> list = Build(31, 11, 21, 12, 32, 22, 13);
            list.SortInPlace(new TensComparer());
            AssertChain(list, 11, 12, 13, 21, 22, 31, 32);
        }

        [Test]
        public void SortInPlace_RelinksSameNodeObjects()
        {
            DoublyLinkedList<int> list = Build(3, 1, 2);
            DLNode<int> three = NodeAt(list, 0);
            DLNode<int> one = NodeAt(list, 1);
            DLNode<int> two = NodeAt(list, 2);

            list.SortInPlace(new IntComparer());

            Assert.That(list.Head, Is.SameAs(one));
            Assert.That(one.Next, Is.SameAs(two));
            Assert.That(list.Tail, Is.SameAs(three));
        }

        [Test]
        public void SortInPlace_AfterSplitAndConcat_KeepsCountAndLinks()
        {
            DoublyLinkedList<int> list = Build(5, 4, 3, 2, 1);
            var detached = new DoublyLinkedList<int>();
            list.SplitAfter(NodeAt(list, 1), detached); // Count tembel yeniden sayıma düşer
            list.SortInPlace(new IntComparer());
            AssertChain(list, 4, 5);

            list.Concat(detached);
            list.SortInPlace(new IntComparer());
            AssertChain(list, 1, 2, 3, 4, 5);
        }

        [Test]
        public void SortInPlace_DoesNotAllocate()
        {
            DoublyLinkedList<int> list = Build(9, 2, 7, 4, 5, 6, 3, 8, 1, 0, 11, 10);
            var comparer = new IntComparer();
            TestDelegate sort = () =>
            {
                list.Reverse();
                list.SortInPlace(comparer);
            };
            sort(); // JIT ısınması

            Assert.That(sort, Is.Not.AllocatingGCMemory());
        }
    }
}
