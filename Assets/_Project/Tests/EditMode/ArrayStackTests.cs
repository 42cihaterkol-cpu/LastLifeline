using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ArrayStack{T}"/> sınır durum testleri:
    /// boş/dolu kapasite, genişleme (grow) + LIFO sıra koruması, tek eleman, referans temizliği,
    /// 200 adımlık undo senaryosu ve Zero-GC doğrulaması.
    /// </summary>
    public class ArrayStackTests
    {
        private sealed class Payload
        {
            public readonly int Id;
            public Payload(int id) => Id = id;
        }

        // ------------------------------------------------------------------ Yapıcı

        [Test]
        public void Constructor_Default_IsEmptyWithDefaultCapacity()
        {
            var stack = new ArrayStack<int>();

            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.IsEmpty, Is.True);
            Assert.That(stack.Capacity, Is.EqualTo(4));
        }

        [Test]
        public void Constructor_WithCapacity_AllocatesExactCapacity()
        {
            var stack = new ArrayStack<int>(16);

            Assert.That(stack.Capacity, Is.EqualTo(16));
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_NegativeCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ArrayStack<int>(-1));
        }

        [Test]
        public void Constructor_ZeroCapacity_FirstPushGrowsToDefault()
        {
            var stack = new ArrayStack<int>(0);
            Assert.That(stack.Capacity, Is.EqualTo(0));

            stack.Push(42);

            Assert.That(stack.Capacity, Is.EqualTo(4));
            Assert.That(stack.Pop(), Is.EqualTo(42));
        }

        // ------------------------------------------------------------------ Boş yığın

        [Test]
        public void Pop_OnEmpty_ThrowsInvalidOperation()
        {
            var stack = new ArrayStack<int>();
            Assert.Throws<InvalidOperationException>(() => stack.Pop());
        }

        [Test]
        public void Peek_OnEmpty_ThrowsInvalidOperation()
        {
            var stack = new ArrayStack<int>();
            Assert.Throws<InvalidOperationException>(() => stack.Peek());
        }

        [Test]
        public void TryPop_OnEmpty_ReturnsFalseAndDefault()
        {
            var stack = new ArrayStack<string>();

            bool result = stack.TryPop(out string item);

            Assert.That(result, Is.False);
            Assert.That(item, Is.Null);
        }

        [Test]
        public void TryPeek_OnEmpty_ReturnsFalseAndDefault()
        {
            var stack = new ArrayStack<int>();

            bool result = stack.TryPeek(out int item);

            Assert.That(result, Is.False);
            Assert.That(item, Is.EqualTo(0));
        }

        [Test]
        public void Pop_AfterDrained_ThrowsAgain()
        {
            var stack = new ArrayStack<int>();
            stack.Push(1);
            stack.Pop();

            Assert.Throws<InvalidOperationException>(() => stack.Pop());
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ Tek eleman

        [Test]
        public void SingleElement_PushPeekPop_RoundTrips()
        {
            var stack = new ArrayStack<int>();
            stack.Push(7);

            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.IsEmpty, Is.False);
            Assert.That(stack.Peek(), Is.EqualTo(7));
            Assert.That(stack.Count, Is.EqualTo(1), "Peek eleman çıkarmamalı.");

            Assert.That(stack.Pop(), Is.EqualTo(7));
            Assert.That(stack.IsEmpty, Is.True);
        }

        [Test]
        public void SingleElement_TryPeekAndTryPop_ReturnTrue()
        {
            var stack = new ArrayStack<int>();
            stack.Push(9);

            Assert.That(stack.TryPeek(out int peeked), Is.True);
            Assert.That(peeked, Is.EqualTo(9));
            Assert.That(stack.TryPop(out int popped), Is.True);
            Assert.That(popped, Is.EqualTo(9));
            Assert.That(stack.IsEmpty, Is.True);
        }

        // ------------------------------------------------------------------ LIFO + kapasite

        [Test]
        public void PushPop_PreservesLifoOrder()
        {
            var stack = new ArrayStack<int>();
            for (int i = 1; i <= 4; i++)
            {
                stack.Push(i);
            }

            Assert.That(stack.Pop(), Is.EqualTo(4));
            Assert.That(stack.Pop(), Is.EqualTo(3));
            Assert.That(stack.Pop(), Is.EqualTo(2));
            Assert.That(stack.Pop(), Is.EqualTo(1));
        }

        [Test]
        public void Push_ToExactCapacity_DoesNotGrow()
        {
            var stack = new ArrayStack<int>(4);
            for (int i = 0; i < 4; i++)
            {
                stack.Push(i);
            }

            Assert.That(stack.Count, Is.EqualTo(4));
            Assert.That(stack.Capacity, Is.EqualTo(4));
        }

        [Test]
        public void Push_BeyondCapacity_DoublesAndKeepsOrder()
        {
            var stack = new ArrayStack<int>(4);
            for (int i = 1; i <= 5; i++)
            {
                stack.Push(i);
            }

            Assert.That(stack.Capacity, Is.EqualTo(8));
            Assert.That(stack.Count, Is.EqualTo(5));
            for (int expected = 5; expected >= 1; expected--)
            {
                Assert.That(stack.Pop(), Is.EqualTo(expected));
            }
        }

        [Test]
        public void Push_MultipleGrows_KeepsOrder()
        {
            var stack = new ArrayStack<int>(1);
            for (int i = 0; i < 1000; i++)
            {
                stack.Push(i);
            }

            Assert.That(stack.Capacity, Is.EqualTo(1024));
            for (int expected = 999; expected >= 0; expected--)
            {
                Assert.That(stack.Pop(), Is.EqualTo(expected));
            }
        }

        [Test]
        public void InterleavedPushPop_AcrossGrowBoundary_KeepsOrder()
        {
            var stack = new ArrayStack<int>(2);
            stack.Push(1);
            stack.Push(2);
            Assert.That(stack.Pop(), Is.EqualTo(2));
            stack.Push(3);
            stack.Push(4); // grow
            stack.Push(5);

            Assert.That(stack.Pop(), Is.EqualTo(5));
            Assert.That(stack.Pop(), Is.EqualTo(4));
            Assert.That(stack.Pop(), Is.EqualTo(3));
            Assert.That(stack.Pop(), Is.EqualTo(1));
            Assert.That(stack.IsEmpty, Is.True);
        }

        [Test]
        public void Pop_DoesNotShrinkCapacity()
        {
            var stack = new ArrayStack<int>(4);
            for (int i = 0; i < 5; i++)
            {
                stack.Push(i);
            }

            while (stack.TryPop(out _))
            {
            }

            Assert.That(stack.Capacity, Is.EqualTo(8));
        }

        [Test]
        public void EnsureCapacity_GrowsButNeverShrinks()
        {
            var stack = new ArrayStack<int>(4);
            stack.Push(1);
            stack.Push(2);

            stack.EnsureCapacity(100);
            Assert.That(stack.Capacity, Is.GreaterThanOrEqualTo(100));

            int grown = stack.Capacity;
            stack.EnsureCapacity(10);
            Assert.That(stack.Capacity, Is.EqualTo(grown));

            Assert.That(stack.Pop(), Is.EqualTo(2));
            Assert.That(stack.Pop(), Is.EqualTo(1));
        }

        [Test]
        public void EnsureCapacity_Negative_Throws()
        {
            var stack = new ArrayStack<int>();
            Assert.Throws<ArgumentOutOfRangeException>(() => stack.EnsureCapacity(-5));
        }

        // ------------------------------------------------------------------ Referans temizliği

        [Test]
        public void Pop_ReleasesReferenceInVacatedSlot()
        {
            var stack = new ArrayStack<Payload>(4);
            stack.Push(new Payload(1));
            stack.Push(new Payload(2));

            Payload popped = stack.Pop();

            Assert.That(popped.Id, Is.EqualTo(2));
            Assert.That(stack.GetRawSlot(1), Is.Null, "Pop sonrası boşalan slot default olmalı.");
            Assert.That(stack.GetRawSlot(0), Is.Not.Null);
        }

        [Test]
        public void TryPop_ReleasesReferenceInVacatedSlot()
        {
            var stack = new ArrayStack<Payload>(4);
            stack.Push(new Payload(1));

            Assert.That(stack.TryPop(out Payload popped), Is.True);
            Assert.That(popped.Id, Is.EqualTo(1));
            Assert.That(stack.GetRawSlot(0), Is.Null);
        }

        [Test]
        public void Clear_ReleasesAllReferencesAndKeepsCapacity()
        {
            var stack = new ArrayStack<Payload>(4);
            for (int i = 0; i < 6; i++)
            {
                stack.Push(new Payload(i)); // grow → 8
            }

            stack.Clear();

            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.IsEmpty, Is.True);
            Assert.That(stack.Capacity, Is.EqualTo(8));
            for (int i = 0; i < stack.Capacity; i++)
            {
                Assert.That(stack.GetRawSlot(i), Is.Null, $"Slot {i} Clear sonrası temizlenmeli.");
            }
        }

        [Test]
        public void Clear_OnEmpty_IsNoOp()
        {
            var stack = new ArrayStack<int>();
            stack.Clear();

            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.Capacity, Is.EqualTo(4));
        }

        [Test]
        public void Clear_ThenReuse_WorksNormally()
        {
            var stack = new ArrayStack<int>();
            stack.Push(1);
            stack.Push(2);
            stack.Clear();

            stack.Push(3);

            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.Pop(), Is.EqualTo(3));
        }

        [Test]
        public void Push_NullReference_IsAllowed()
        {
            var stack = new ArrayStack<Payload>();
            stack.Push(null);

            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.Pop(), Is.Null);
        }

        // ------------------------------------------------------------------ Oyun senaryosu

        [Test]
        public void TwoHundredSteps_UndoRedoStyle_RestoresInitialState()
        {
            // RouteEditHistory hedefi: 200 adım geri alma başlangıç durumuna birebir döner.
            var undo = new ArrayStack<int>(64);
            var redo = new ArrayStack<int>(64);
            int state = 0;

            for (int step = 1; step <= 200; step++)
            {
                state += step;
                undo.Push(step);
                redo.Clear();
            }

            while (undo.TryPop(out int step))
            {
                state -= step;
                redo.Push(step);
            }

            Assert.That(state, Is.EqualTo(0));
            Assert.That(undo.IsEmpty, Is.True);
            Assert.That(redo.Count, Is.EqualTo(200));
            Assert.That(redo.Peek(), Is.EqualTo(1), "İlk geri alınacak redo, ilk adım olmalı.");
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void PushPop_WithinCapacity_DoesNotAllocate_ValueType()
        {
            var stack = new ArrayStack<int>(64);
            NUnit.Framework.TestDelegate cycle = () =>
            {
                for (int i = 0; i < 64; i++)
                {
                    stack.Push(i);
                }

                while (stack.TryPop(out _))
                {
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, UnityEngine.TestTools.Constraints.Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void PushPopPeekClear_WithinCapacity_DoesNotAllocate_ReferenceType()
        {
            var stack = new ArrayStack<Payload>(32);
            var payloads = new Payload[32];
            for (int i = 0; i < payloads.Length; i++)
            {
                payloads[i] = new Payload(i);
            }

            NUnit.Framework.TestDelegate cycle = () =>
            {
                for (int i = 0; i < payloads.Length; i++)
                {
                    stack.Push(payloads[i]);
                }

                stack.Peek();
                stack.Pop();
                stack.TryPeek(out _);
                stack.Clear();
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, UnityEngine.TestTools.Constraints.Is.Not.AllocatingGCMemory());
        }
    }
}
