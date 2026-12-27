using System;

namespace Game.Collections
{
    /// <summary>
    /// Dairesel tampon (circular buffer) tabanlı, sıfırdan yazılmış FIFO kuyruk. Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yerleri: <c>DockQueue</c> (istasyon yolcu sırası), telsiz mesajları, asteroid/düşman dalgaları ve BFS.
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Enqueue</c>: amortize O(1); kapasite dolduğunda 2x <c>Grow</c> ile O(n) kopya (wrap-around sırası korunur).</item>
    /// <item><c>Dequeue</c> / <c>TryDequeue</c> / <c>Peek</c> / <c>TryPeek</c>: iptal bayrağı yoksa O(1); iptal edilen elemanlar atlanırken amortize O(1) (her eleman en fazla bir kez atlanır).</item>
    /// <item><c>Count</c> / <c>Capacity</c> / <c>IsEmpty</c>: O(1).</item>
    /// <item><c>Clear</c>: O(n) (yalnızca dolu slotlar temizlenir).</item>
    /// <item><c>EnsureCapacity</c>: O(n) (genişleme gerekirse).</item>
    /// <item>Alan: O(n); kapasite asla otomatik küçülmez.</item>
    /// </list>
    /// </para>
    /// <para>
    /// İptal bayrağıyla atlama (lazy cancellation): İsteğe bağlı <c>isCanceled</c> yüklemi verilirse
    /// <see cref="Dequeue"/>, <see cref="TryDequeue"/>, <see cref="Peek"/> ve <see cref="TryPeek"/> kuyruk başındaki
    /// iptal edilmiş elemanları otomatik atlar ve boşalan slotları <c>default</c> ile temizler.
    /// </para>
    /// <para>
    /// Zero-GC: Kapasite yeterli olduğu sürece <c>Enqueue</c>/<c>Dequeue</c> bellek tahsis etmez;
    /// <c>isCanceled</c> olarak statik/önbelleklenmiş delegate verildiğinde değer tiplerinde de boxing yapılmaz.
    /// </para>
    /// </summary>
    /// <typeparam name="T">Eleman tipi.</typeparam>
    public sealed class RingQueue<T>
    {
        private const int DefaultCapacity = 4;

        private T[] _buffer;
        private int _head;
        private int _tail;
        private int _count;
        private readonly Func<T, bool> _isCanceled;

        /// <summary>Varsayılan kapasite (4) ile boş dairesel kuyruk oluşturur. O(1).</summary>
        /// <param name="isCanceled">İsteğe bağlı iptal kontrolü; <c>true</c> dönen elemanlar çıkışta atlanır.</param>
        public RingQueue(Func<T, bool> isCanceled = null) : this(DefaultCapacity, isCanceled)
        {
        }

        /// <summary>Verilen başlangıç kapasitesiyle boş dairesel kuyruk oluşturur. O(capacity) alan.</summary>
        /// <param name="capacity">Başlangıç tampon kapasitesi.</param>
        /// <param name="isCanceled">İsteğe bağlı iptal kontrolü; <c>true</c> dönen elemanlar çıkışta atlanır.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public RingQueue(int capacity, Func<T, bool> isCanceled = null)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite negatif olamaz.");
            }

            _buffer = capacity == 0 ? Array.Empty<T>() : new T[capacity];
            _head = 0;
            _tail = 0;
            _count = 0;
            _isCanceled = isCanceled;
        }

        /// <summary>Tamponda bekleyen (henüz atlanmamış iptalli elemanlar dahil) eleman sayısı. O(1).</summary>
        public int Count => _count;

        /// <summary>Ayrılmış dairesel tampon kapasitesi. O(1).</summary>
        public int Capacity => _buffer.Length;

        /// <summary>Tampon boşsa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _count == 0;

        /// <summary>Elemanı kuyruğun sonuna ekler. Amortize O(1); genişleme gerekirse O(n).</summary>
        public void Enqueue(T item)
        {
            if (_count == _buffer.Length)
            {
                Grow(_count + 1);
            }

            _buffer[_tail] = item;
            _tail = (_tail + 1) % _buffer.Length;
            _count++;
        }

        /// <summary>
        /// Kuyruk başındaki ilk geçerli (iptal edilmemiş) elemanı çıkarır ve döndürür;
        /// boşalan tüm slotları <c>default</c> ile temizler. Amortize O(1).
        /// </summary>
        /// <exception cref="InvalidOperationException">Kuyruk boşsa veya kalan tüm elemanlar iptal edilmişse.</exception>
        public T Dequeue()
        {
            if (!TryDequeue(out T item))
            {
                throw new InvalidOperationException("Boş kuyruktan Dequeue yapılamaz.");
            }

            return item;
        }

        /// <summary>
        /// Kuyruk başındaki iptal edilmiş elemanları atlar; geçerli bir eleman varsa çıkarıp <c>true</c> döner.
        /// Boşalan tüm slotları <c>default</c> ile temizler. Amortize O(1), istisna fırlatmaz.
        /// </summary>
        public bool TryDequeue(out T item)
        {
            SkipCanceledAtHead();

            if (_count == 0)
            {
                item = default;
                return false;
            }

            item = _buffer[_head];
            _buffer[_head] = default; // referansı serbest bırak
            _head = (_head + 1) % _buffer.Length;
            _count--;
            return true;
        }

        /// <summary>
        /// Kuyruk başındaki ilk geçerli (iptal edilmemiş) elemanı çıkarmadan döndürür. Amortize O(1).
        /// </summary>
        /// <exception cref="InvalidOperationException">Kuyruk boşsa veya kalan tüm elemanlar iptal edilmişse.</exception>
        public T Peek()
        {
            if (!TryPeek(out T item))
            {
                throw new InvalidOperationException("Boş kuyrukta Peek yapılamaz.");
            }

            return item;
        }

        /// <summary>
        /// Kuyruk başındaki iptal edilmiş elemanları atlar; geçerli bir eleman varsa çıkarmadan döndürür.
        /// Amortize O(1), istisna fırlatmaz.
        /// </summary>
        public bool TryPeek(out T item)
        {
            SkipCanceledAtHead();

            if (_count == 0)
            {
                item = default;
                return false;
            }

            item = _buffer[_head];
            return true;
        }

        /// <summary>Tüm elemanları kaldırır ve dolu slotları <c>default</c> ile temizler. Kapasite korunur. O(n).</summary>
        public void Clear()
        {
            if (_count > 0)
            {
                if (_head < _tail)
                {
                    Array.Clear(_buffer, _head, _count);
                }
                else
                {
                    Array.Clear(_buffer, _head, _buffer.Length - _head);
                    Array.Clear(_buffer, 0, _tail);
                }

                _head = 0;
                _tail = 0;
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

            if (capacity > _buffer.Length)
            {
                Grow(capacity);
            }
        }

        /// <summary>
        /// Test amaçlı ham slot erişimi (referans temizliğini doğrulamak için). Yalnızca
        /// <c>Game.Tests.EditMode</c> görebilir (<c>InternalsVisibleTo</c>). O(1).
        /// </summary>
        internal T GetRawSlot(int index) => _buffer[index];

        /// <summary>Kuyruk başındaki iptal edilmiş elemanları atlar ve slotlarını <c>default</c> ile temizler. Amortize O(1).</summary>
        private void SkipCanceledAtHead()
        {
            if (_isCanceled == null)
            {
                return;
            }

            while (_count > 0 && _isCanceled(_buffer[_head]))
            {
                _buffer[_head] = default; // referansı serbest bırak
                _head = (_head + 1) % _buffer.Length;
                _count--;
            }
        }

        /// <summary>Kapasiteyi 2x (en az <paramref name="min"/>) büyütür ve wrap-around sırasını koruyarak kopyalar. O(n).</summary>
        private void Grow(int min)
        {
            int newCapacity = _buffer.Length == 0 ? DefaultCapacity : _buffer.Length * 2;
            if (newCapacity < min)
            {
                newCapacity = min;
            }

            var newBuffer = new T[newCapacity];
            if (_count > 0)
            {
                if (_head < _tail)
                {
                    Array.Copy(_buffer, _head, newBuffer, 0, _count);
                }
                else
                {
                    int rightLength = _buffer.Length - _head;
                    Array.Copy(_buffer, _head, newBuffer, 0, rightLength);
                    Array.Copy(_buffer, 0, newBuffer, rightLength, _tail);
                }
            }

            _buffer = newBuffer;
            _head = 0;
            _tail = _count;
        }
    }
}
