using System;

namespace Game.Collections
{
    /// <summary>
    /// Dizi tabanlı, sıfırdan yazılmış LIFO yığın (stack). Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yerleri: <c>RouteEditHistory</c> (Undo/Redo), <c>UIScreenStack</c>, <c>ObjectPool</c>.
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Push</c>: amortize O(1); kapasite dolduğunda 2x <c>Grow</c> ile O(n) kopya.</item>
    /// <item><c>Pop</c> / <c>TryPop</c> / <c>Peek</c> / <c>TryPeek</c> / <c>Count</c>: O(1).</item>
    /// <item><c>Clear</c>: O(n) (yalnızca dolu slotlar temizlenir).</item>
    /// <item><c>EnsureCapacity</c>: O(n) (genişleme gerekirse).</item>
    /// <item>Alan: O(n); kapasite asla otomatik küçülmez.</item>
    /// </list>
    /// </para>
    /// <para>
    /// Zero-GC: Kapasite yeterli olduğu sürece <c>Push</c>/<c>Pop</c> bellek tahsis etmez.
    /// Sıcak döngülerde kullanmadan önce yapıcıda veya <see cref="EnsureCapacity"/> ile kapasite ayırın.
    /// </para>
    /// <para>
    /// Referans temizliği: <c>Pop</c>, <c>TryPop</c> ve <c>Clear</c> boşalan slotlara <c>default</c> yazar;
    /// böylece yığından çıkarılan nesneler GC tarafından toplanabilir.
    /// </para>
    /// </summary>
    /// <typeparam name="T">Eleman tipi.</typeparam>
    public sealed class ArrayStack<T>
    {
        private const int DefaultCapacity = 4;

        private T[] _items;
        private int _count;

        /// <summary>Varsayılan kapasite (4) ile boş yığın oluşturur. O(1).</summary>
        public ArrayStack() : this(DefaultCapacity)
        {
        }

        /// <summary>Verilen başlangıç kapasitesiyle boş yığın oluşturur. O(capacity) alan.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public ArrayStack(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite negatif olamaz.");
            }

            _items = capacity == 0 ? Array.Empty<T>() : new T[capacity];
            _count = 0;
        }

        /// <summary>Yığındaki eleman sayısı. O(1).</summary>
        public int Count => _count;

        /// <summary>Ayrılmış dizi kapasitesi. O(1).</summary>
        public int Capacity => _items.Length;

        /// <summary>Yığın boşsa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _count == 0;

        /// <summary>Elemanı yığının tepesine ekler. Amortize O(1); genişleme gerekirse O(n).</summary>
        public void Push(T item)
        {
            if (_count == _items.Length)
            {
                Grow(_count + 1);
            }

            _items[_count] = item;
            _count++;
        }

        /// <summary>Tepedeki elemanı çıkarır ve döndürür; slotu <c>default</c> ile temizler. O(1).</summary>
        /// <exception cref="InvalidOperationException">Yığın boşsa.</exception>
        public T Pop()
        {
            if (_count == 0)
            {
                throw new InvalidOperationException("Boş yığından Pop yapılamaz.");
            }

            _count--;
            T item = _items[_count];
            _items[_count] = default; // referansı serbest bırak
            return item;
        }

        /// <summary>Yığın boş değilse tepedeki elemanı çıkarır; boşsa <c>false</c> döner. O(1), istisna fırlatmaz.</summary>
        public bool TryPop(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }

            _count--;
            item = _items[_count];
            _items[_count] = default; // referansı serbest bırak
            return true;
        }

        /// <summary>Tepedeki elemanı çıkarmadan döndürür. O(1).</summary>
        /// <exception cref="InvalidOperationException">Yığın boşsa.</exception>
        public T Peek()
        {
            if (_count == 0)
            {
                throw new InvalidOperationException("Boş yığında Peek yapılamaz.");
            }

            return _items[_count - 1];
        }

        /// <summary>Yığın boş değilse tepedeki elemanı çıkarmadan döndürür. O(1), istisna fırlatmaz.</summary>
        public bool TryPeek(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }

            item = _items[_count - 1];
            return true;
        }

        /// <summary>Tüm elemanları kaldırır ve dolu slotları <c>default</c> ile temizler. Kapasite korunur. O(n).</summary>
        public void Clear()
        {
            if (_count > 0)
            {
                Array.Clear(_items, 0, _count);
                _count = 0;
            }
        }

        /// <summary>Kapasitenin en az <paramref name="capacity"/> olmasını garanti eder. Genişleme gerekirse O(n).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public void EnsureCapacity(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite negatif olamaz.");
            }

            if (capacity > _items.Length)
            {
                Grow(capacity);
            }
        }

        /// <summary>
        /// Test amaçlı ham slot erişimi (referans temizliğini doğrulamak için). Yalnızca
        /// <c>Game.Tests.EditMode</c> görebilir (<c>InternalsVisibleTo</c>). O(1).
        /// </summary>
        internal T GetRawSlot(int index) => _items[index];

        /// <summary>Kapasiteyi 2x (en az <paramref name="min"/>) büyütür. O(n) kopya.</summary>
        private void Grow(int min)
        {
            int newCapacity = _items.Length == 0 ? DefaultCapacity : _items.Length * 2;
            if (newCapacity < min)
            {
                newCapacity = min;
            }

            var newItems = new T[newCapacity];
            Array.Copy(_items, newItems, _count);
            _items = newItems;
        }
    }
}
