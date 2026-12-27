using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ObjectPool{T}"/> sınır durum testleri:
    /// yapıcı doğrulama, <c>Prewarm</c>, LIFO <c>Rent</c>/<c>Return</c>, <c>TryRent</c>,
    /// <c>MaxSize</c> sınırı + <c>onDiscard</c>, <c>Clear</c> ve Zero-GC doğrulaması.
    /// </summary>
    public class ObjectPoolTests
    {
        private sealed class PooledBullet
        {
            public readonly int Serial;
            public bool IsActive;

            public PooledBullet(int serial) => Serial = serial;
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new ObjectPool<PooledBullet>(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ObjectPool<PooledBullet>(() => new PooledBullet(1), initialCapacity: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ObjectPool<PooledBullet>(() => new PooledBullet(1), maxSize: -1));
        }

        [Test]
        public void Prewarm_PopulatesPoolAndRespectsMaxSize()
        {
            int created = 0;
            var pool = new ObjectPool<PooledBullet>(() => new PooledBullet(++created), initialCapacity: 4, maxSize: 3);

            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Prewarm(-1));

            pool.Prewarm(5); // MaxSize = 3 olduğu için en fazla 3 üretilmeli

            Assert.That(created, Is.EqualTo(3));
            Assert.That(pool.AvailableCount, Is.EqualTo(3));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));
            Assert.That(pool.MaxSize, Is.EqualTo(3));
        }

        [Test]
        public void RentAndReturn_FollowLifoAndInvokeCallbacks()
        {
            int created = 0;
            var pool = new ObjectPool<PooledBullet>(
                factory: () => new PooledBullet(++created),
                onRent: b => b.IsActive = true,
                onReturn: b => b.IsActive = false,
                initialCapacity: 4);

            pool.Prewarm(2); // stack: [1, 2]
            PooledBullet first = pool.Rent();  // LIFO -> 2
            PooledBullet second = pool.Rent(); // LIFO -> 1
            PooledBullet third = pool.Rent();  // havuz boş -> factory -> 3

            Assert.That(first.Serial, Is.EqualTo(2));
            Assert.That(second.Serial, Is.EqualTo(1));
            Assert.That(third.Serial, Is.EqualTo(3));
            Assert.That(first.IsActive, Is.True);
            Assert.That(pool.AvailableCount, Is.EqualTo(0));
            Assert.That(pool.ActiveCount, Is.EqualTo(3));

            pool.Return(first);
            Assert.That(first.IsActive, Is.False);
            Assert.That(pool.AvailableCount, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(2));

            // Tekrar çekildiğinde yeni tahsis yapmadan iade edilen 2 gelmeli
            PooledBullet reused = pool.Rent();
            Assert.That(reused, Is.SameAs(first));
            Assert.That(created, Is.EqualTo(3));
        }

        [Test]
        public void TryRent_OnEmpty_ReturnsFalseWithoutCallingFactory()
        {
            int created = 0;
            var pool = new ObjectPool<PooledBullet>(() => new PooledBullet(++created));

            bool rented = pool.TryRent(out PooledBullet bullet);

            Assert.That(rented, Is.False);
            Assert.That(bullet, Is.Null);
            Assert.That(created, Is.EqualTo(0));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));

            pool.Prewarm(1);
            Assert.That(pool.TryRent(out bullet), Is.True);
            Assert.That(bullet.Serial, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void Return_WhenFull_InvokesOnDiscardAndCapsPoolSize()
        {
            int created = 0;
            int discarded = 0;
            var pool = new ObjectPool<PooledBullet>(
                factory: () => new PooledBullet(++created),
                maxSize: 2,
                onDiscard: _ => discarded++);

            PooledBullet a = pool.Rent();
            PooledBullet b = pool.Rent();
            PooledBullet c = pool.Rent();

            pool.Return(a);
            pool.Return(b);
            pool.Return(c); // MaxSize dolu -> onDiscard çağrılmalı

            Assert.That(pool.AvailableCount, Is.EqualTo(2));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));
            Assert.That(discarded, Is.EqualTo(1));
            Assert.Throws<ArgumentNullException>(() => pool.Return(null));
        }

        [Test]
        public void Clear_EmptiesAvailableItemsAndInvokesOnDiscard()
        {
            int created = 0;
            int discarded = 0;
            var pool = new ObjectPool<PooledBullet>(
                factory: () => new PooledBullet(++created),
                onDiscard: _ => discarded++);

            pool.Prewarm(4);
            PooledBullet active = pool.Rent(); // 1 aktif, 3 boşta

            pool.Clear();

            Assert.That(pool.AvailableCount, Is.EqualTo(0));
            Assert.That(pool.ActiveCount, Is.EqualTo(1));
            Assert.That(discarded, Is.EqualTo(3));

            pool.Return(active);
            Assert.That(pool.AvailableCount, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void RentAndReturn_AfterPrewarm_AllocatesZeroGCMemory()
        {
            int created = 0;
            var pool = new ObjectPool<PooledBullet>(
                factory: () => new PooledBullet(++created),
                onRent: static b => b.IsActive = true,
                onReturn: static b => b.IsActive = false,
                initialCapacity: 32);

            pool.Prewarm(32);
            var rented = new PooledBullet[32];

            TestDelegate cycle = () =>
            {
                for (int i = 0; i < rented.Length; i++)
                {
                    rented[i] = pool.Rent();
                }

                for (int i = 0; i < rented.Length; i++)
                {
                    pool.Return(rented[i]);
                    rented[i] = null;
                }
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
