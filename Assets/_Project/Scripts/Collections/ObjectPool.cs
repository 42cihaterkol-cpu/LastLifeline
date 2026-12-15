using System;

namespace Game.Collections
{
    /// <summary>
    /// <see cref="ArrayStack{T}"/> tabanlı, sıfırdan yazılmış Zero-GC nesne havuzu. Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yerleri: mermi, asteroid, efekt ve çalışma zamanı bilet/paket nesnelerinin sık <c>Instantiate</c>/<c>Destroy</c>
    /// veya <c>new</c> tahsisi olmadan yeniden kullanımı.
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Prewarm(k)</c>: O(k) zaman ve alan.</item>
    /// <item><c>Rent</c> / <c>TryRent</c>: O(1) (havuzda hazır nesne varsa 0 GC).</item>
    /// <item><c>Return</c>: amortize O(1) (kapasite içinde 0 GC; <c>MaxSize</c> aşılırsa atılır).</item>
    /// <item><c>Clear</c>: O(n) (boşta bekleyen tüm nesne referansları temizlenir).</item>
    /// <item>Alan: O(n), <c>MaxSize &gt; 0</c> ise en fazla <c>MaxSize</c>.</item>
    /// </list>
    /// </para>
    /// </summary>
    /// <typeparam name="T">Havuzlanacak referans tipi.</typeparam>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly ArrayStack<T> _pool;
        private readonly Func<T> _factory;
        private readonly Action<T> _onRent;
        private readonly Action<T> _onReturn;
        private readonly Action<T> _onDiscard;
        private readonly int _maxSize;
        private int _activeCount;

        /// <summary>Verilen üretici ve geri çağrılarla nesne havuzu oluşturur. O(initialCapacity) alan.</summary>
        /// <param name="factory">Havuz boşken yeni nesne üreten fonksiyon.</param>
        /// <param name="onRent">Nesne havuzdan çekildiğinde çağrılan isteğe bağlı kanca.</param>
        /// <param name="onReturn">Nesne havuza iade edildiğinde çağrılan isteğe bağlı kanca.</param>
        /// <param name="initialCapacity">İç <see cref="ArrayStack{T}"/> başlangıç kapasitesi.</param>
        /// <param name="maxSize">Havuzda tutulacak azami boşta nesne sayısı (<c>0</c> = sınırsız).</param>
        /// <param name="onDiscard">Kapasite aşımı veya <see cref="Clear"/> sırasında atılan nesneler için isteğe bağlı temizlik kancası.</param>
        /// <exception cref="ArgumentNullException"><paramref name="factory"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="initialCapacity"/> veya <paramref name="maxSize"/> negatifse.</exception>
        public ObjectPool(
            Func<T> factory,
            Action<T> onRent = null,
            Action<T> onReturn = null,
            int initialCapacity = 16,
            int maxSize = 0,
            Action<T> onDiscard = null)
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "Başlangıç kapasitesi negatif olamaz.");
            }

            if (maxSize < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSize), maxSize, "Azami havuz boyutu negatif olamaz.");
            }

            _factory = factory;
            _onRent = onRent;
            _onReturn = onReturn;
            _onDiscard = onDiscard;
            _maxSize = maxSize;

            int stackCapacity = maxSize > 0 && initialCapacity > maxSize ? maxSize : initialCapacity;
            _pool = new ArrayStack<T>(stackCapacity);
        }

        /// <summary>Havuzda çekilmeyi bekleyen hazır nesne sayısı. O(1).</summary>
        public int AvailableCount => _pool.Count;

        /// <summary>Şu anda kullanımda (çekilmiş) olan nesne sayısı. O(1).</summary>
        public int ActiveCount => _activeCount;

        /// <summary>Havuzun azami tutma sınırı (<c>0</c> = sınırsız). O(1).</summary>
        public int MaxSize => _maxSize;

        /// <summary>
        /// Havuzu sıcak döngü öncesi <paramref name="count"/> adet nesne üreterek önceden ısıtır. O(count).
        /// <see cref="MaxSize"/> tanımlıysa toplam boşta nesne sayısı <see cref="MaxSize"/> değerini aşmaz.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> negatifse.</exception>
        public void Prewarm(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Prewarm sayısı negatif olamaz.");
            }

            int targetAdd = count;
            if (_maxSize > 0)
            {
                int remainingRoom = _maxSize - _pool.Count;
                if (remainingRoom <= 0)
                {
                    return;
                }

                if (targetAdd > remainingRoom)
                {
                    targetAdd = remainingRoom;
                }
            }

            if (targetAdd == 0)
            {
                return;
            }

            _pool.EnsureCapacity(_pool.Count + targetAdd);
            for (int i = 0; i < targetAdd; i++)
            {
                T item = _factory();
                if (item == null)
                {
                    throw new InvalidOperationException("ObjectPool factory null nesne döndürdü.");
                }

                _pool.Push(item);
            }
        }

        /// <summary>
        /// Havuzdan bir nesne çeker; havuz boşsa üreticiyi (<c>factory</c>) çağırır.
        /// Havuz doluysa O(1) ve 0 GC.
        /// </summary>
        public T Rent()
        {
            if (!_pool.TryPop(out T item))
            {
                item = _factory();
                if (item == null)
                {
                    throw new InvalidOperationException("ObjectPool factory null nesne döndürdü.");
                }
            }

            _activeCount++;
            _onRent?.Invoke(item);
            return item;
        }

        /// <summary>
        /// Havuzda hazır nesne varsa yeni üretim yapmadan çeker ve <c>true</c> döner; boşsa <c>false</c>. O(1), 0 GC.
        /// </summary>
        public bool TryRent(out T item)
        {
            if (!_pool.TryPop(out item))
            {
                return false;
            }

            _activeCount++;
            _onRent?.Invoke(item);
            return true;
        }

        /// <summary>
        /// Nesneyi havuza geri bırakır. <see cref="MaxSize"/> doluysa nesneyi havuza almaz ve varsa <c>onDiscard</c> çağırır.
        /// Kapasite içinde O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> null ise.</exception>
        public void Return(T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (_activeCount > 0)
            {
                _activeCount--;
            }

            _onReturn?.Invoke(item);

            if (_maxSize == 0 || _pool.Count < _maxSize)
            {
                _pool.Push(item);
            }
            else
            {
                _onDiscard?.Invoke(item);
            }
        }

        /// <summary>
        /// Havuzda boşta bekleyen tüm nesneleri temizler (referanslar <c>default</c> yapılır);
        /// varsa her biri için <c>onDiscard</c> çağırır. O(n).
        /// </summary>
        public void Clear()
        {
            if (_onDiscard != null)
            {
                while (_pool.TryPop(out T item))
                {
                    _onDiscard(item);
                }
            }
            else
            {
                _pool.Clear();
            }
        }
    }
}
