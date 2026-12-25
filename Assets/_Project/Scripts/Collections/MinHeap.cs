using System;
using System.Collections.Generic;

namespace Game.Collections
{
    /// <summary>
    /// Sıfırdan yazılmış ikili min-heap (öncelik kuyruğu). En küçük öncelik önce çıkar; eşit öncelikte ilk gelen önce çıkar.
    /// Katman: <c>Game.Collections</c> (saf C#). Kullanım: <c>RoutePlanner</c> (Dijkstra ve en kârlı rotalar).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Push</c>: O(log n); kapasite dolduğunda 2x büyüme ile O(n).</item>
    /// <item><c>Pop</c> / <c>TryPop</c>: O(log n).</item>
    /// <item><c>TryUpdatePriority</c> (decrease-key): eleman ortalama O(1) bulunur, toplam O(log n).</item>
    /// <item><c>Peek</c> / <c>TryPeek</c> / <c>Count</c>: O(1). <c>Contains</c>: ortalama O(1).</item>
    /// <item><c>Clear</c>: O(kapasite). Alan: O(n).</item>
    /// </list>
    /// </para>
    /// <para>
    /// Her eleman kuyrukta en fazla bir kez bulunur; yerini bulmak için küçük bir zincirli hash tablosu tutulur.
    /// Zero-GC: Kapasite yettiği sürece hiçbir işlem bellek ayırmaz (değer tipi elemanlar <c>IEquatable</c> olmalıdır).
    /// </para>
    /// </summary>
    /// <typeparam name="TItem">Eleman tipi.</typeparam>
    /// <typeparam name="TPriority">Öncelik tipi; küçük olan önce çıkar.</typeparam>
    public sealed class MinHeap<TItem, TPriority>
    {
        private const int DefaultCapacity = 4;
        private const int None = -1;

        private struct Node
        {
            public TItem Item;
            public TPriority Priority;
            public long Sequence;
            public int Hash;
            public int HeapIndex;

            /// <summary>Aynı kovadaki (veya boş listedeki) sonraki düğüm.</summary>
            public int Next;
        }

        private readonly IComparer<TPriority> _priorityComparer;
        private readonly IEqualityComparer<TItem> _itemComparer;

        private Node[] _nodes;
        private int[] _heap;
        private int[] _buckets;
        private int _count;
        private int _firstFree;
        private long _nextSequence;

        /// <summary>Boş kuyruk oluşturur. O(capacity) alan.</summary>
        /// <param name="capacity">Başlangıç kapasitesi.</param>
        /// <param name="priorityComparer">İsteğe bağlı öncelik karşılaştırıcısı.</param>
        /// <param name="itemComparer">İsteğe bağlı eleman eşitliği.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public MinHeap(
            int capacity = DefaultCapacity,
            IComparer<TPriority> priorityComparer = null,
            IEqualityComparer<TItem> itemComparer = null)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite negatif olamaz.");
            }

            _priorityComparer = priorityComparer ?? Comparer<TPriority>.Default;
            _itemComparer = itemComparer ?? EqualityComparer<TItem>.Default;
            _nodes = new Node[capacity];
            _heap = new int[capacity];
            _buckets = new int[capacity];
            ResetLinks(0);
        }

        /// <summary>Kuyruktaki eleman sayısı. O(1).</summary>
        public int Count => _count;

        /// <summary>Ayrılmış kapasite. O(1).</summary>
        public int Capacity => _nodes.Length;

        /// <summary>Kuyruk boşsa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _count == 0;

        /// <summary>Elemanı verilen öncelikle ekler. O(log n); büyüme gerekirse O(n).</summary>
        /// <exception cref="InvalidOperationException">Eleman zaten kuyruktaysa.</exception>
        public void Push(TItem item, TPriority priority)
        {
            int hash = HashOf(item);
            if (FindNode(item, hash) != None)
            {
                throw new InvalidOperationException("Eleman zaten kuyrukta; önceliği TryUpdatePriority ile değiştirin.");
            }

            if (_count == _nodes.Length)
            {
                Grow();
            }

            int id = _firstFree;
            ref Node node = ref _nodes[id];
            _firstFree = node.Next;

            int bucket = hash % _buckets.Length;
            node.Item = item;
            node.Priority = priority;
            node.Sequence = _nextSequence++;
            node.Hash = hash;
            node.Next = _buckets[bucket];
            _buckets[bucket] = id;

            SiftUp(_count++, id);
        }

        /// <summary>En küçük öncelikli elemanı çıkarır. O(log n).</summary>
        /// <exception cref="InvalidOperationException">Kuyruk boşsa.</exception>
        public TItem Pop()
        {
            if (!TryPop(out TItem item, out _))
            {
                throw new InvalidOperationException("Boş kuyruktan Pop yapılamaz.");
            }

            return item;
        }

        /// <summary>En küçük öncelikli elemanı önceliğiyle çıkarır; kuyruk boşsa <c>false</c>. O(log n).</summary>
        public bool TryPop(out TItem item, out TPriority priority)
        {
            if (_count == 0)
            {
                item = default;
                priority = default;
                return false;
            }

            int id = _heap[0];
            item = _nodes[id].Item;
            priority = _nodes[id].Priority;

            Unlink(id);
            _nodes[id] = default; // referansı serbest bırak
            _nodes[id].Next = _firstFree;
            _firstFree = id;

            _count--;
            if (_count > 0)
            {
                SiftDown(0, _heap[_count]);
            }

            return true;
        }

        /// <summary>Sıradaki elemanı çıkarmadan döndürür. O(1).</summary>
        /// <exception cref="InvalidOperationException">Kuyruk boşsa.</exception>
        public TItem Peek()
        {
            if (!TryPeek(out TItem item, out _))
            {
                throw new InvalidOperationException("Boş kuyrukta Peek yapılamaz.");
            }

            return item;
        }

        /// <summary>Sıradaki elemanı ve önceliğini çıkarmadan verir; kuyruk boşsa <c>false</c>. O(1).</summary>
        public bool TryPeek(out TItem item, out TPriority priority)
        {
            if (_count == 0)
            {
                item = default;
                priority = default;
                return false;
            }

            ref readonly Node node = ref _nodes[_heap[0]];
            item = node.Item;
            priority = node.Priority;
            return true;
        }

        /// <summary>
        /// Elemanı çıkarmadan okur (ör. anlık görüntü almak için). <paramref name="index"/> <c>0 .. Count - 1</c>
        /// arasıdır; yığın sırasıdır, öncelik sırası değildir. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> aralık dışındaysa.</exception>
        public void GetAt(int index, out TItem item, out TPriority priority)
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "İndeks kuyruk dışında.");
            }

            ref readonly Node node = ref _nodes[_heap[index]];
            item = node.Item;
            priority = node.Priority;
        }

        /// <summary>Eleman kuyruktaysa <c>true</c>. Ortalama O(1).</summary>
        public bool Contains(TItem item) => FindNode(item, HashOf(item)) != None;

        /// <summary>
        /// Kuyruktaki elemanın önceliğini değiştirir (decrease-key; yükseltme de desteklenir). Geliş sırası korunur.
        /// O(log n).
        /// </summary>
        /// <returns>Eleman kuyrukta yoksa <c>false</c>.</returns>
        public bool TryUpdatePriority(TItem item, TPriority priority)
        {
            int id = FindNode(item, HashOf(item));
            if (id == None)
            {
                return false;
            }

            int change = _priorityComparer.Compare(priority, _nodes[id].Priority);
            _nodes[id].Priority = priority;
            if (change < 0)
            {
                SiftUp(_nodes[id].HeapIndex, id);
            }
            else if (change > 0)
            {
                SiftDown(_nodes[id].HeapIndex, id);
            }

            return true;
        }

        /// <summary>Tüm elemanları kaldırır, kapasiteyi korur. O(kapasite).</summary>
        public void Clear()
        {
            if (_count == 0)
            {
                return;
            }

            Array.Clear(_nodes, 0, _nodes.Length);
            _count = 0;
            ResetLinks(0);
        }

        /// <summary>Test amaçlı: serbest düğümlerde referans kalmadığını doğrular. O(1).</summary>
        internal TItem GetRawItem(int index) => _nodes[index].Item;

        private int HashOf(TItem item) => item == null ? 0 : _itemComparer.GetHashCode(item) & 0x7FFFFFFF;

        private int FindNode(TItem item, int hash)
        {
            if (_count == 0)
            {
                return None;
            }

            for (int id = _buckets[hash % _buckets.Length]; id != None; id = _nodes[id].Next)
            {
                if (_nodes[id].Hash == hash && _itemComparer.Equals(_nodes[id].Item, item))
                {
                    return id;
                }
            }

            return None;
        }

        private void Unlink(int id)
        {
            int bucket = _nodes[id].Hash % _buckets.Length;
            int next = _nodes[id].Next;
            if (_buckets[bucket] == id)
            {
                _buckets[bucket] = next;
                return;
            }

            int current = _buckets[bucket];
            while (_nodes[current].Next != id)
            {
                current = _nodes[current].Next;
            }

            _nodes[current].Next = next;
        }

        private bool ComesBefore(int a, int b)
        {
            int order = _priorityComparer.Compare(_nodes[a].Priority, _nodes[b].Priority);
            return order != 0 ? order < 0 : _nodes[a].Sequence < _nodes[b].Sequence;
        }

        private void SiftUp(int index, int id)
        {
            while (index > 0)
            {
                int parent = (index - 1) >> 1;
                if (!ComesBefore(id, _heap[parent]))
                {
                    break;
                }

                Place(index, _heap[parent]);
                index = parent;
            }

            Place(index, id);
        }

        private void SiftDown(int index, int id)
        {
            int half = _count >> 1;
            while (index < half)
            {
                int child = (index << 1) + 1;
                if (child + 1 < _count && ComesBefore(_heap[child + 1], _heap[child]))
                {
                    child++;
                }

                if (!ComesBefore(_heap[child], id))
                {
                    break;
                }

                Place(index, _heap[child]);
                index = child;
            }

            Place(index, id);
        }

        private void Place(int index, int id)
        {
            _heap[index] = id;
            _nodes[id].HeapIndex = index;
        }

        /// <summary>Kovaları boşaltır ve <paramref name="firstFree"/> sonrasını boş listeye bağlar. O(kapasite).</summary>
        private void ResetLinks(int firstFree)
        {
            for (int i = 0; i < _buckets.Length; i++)
            {
                _buckets[i] = None;
            }

            for (int i = firstFree; i < _nodes.Length; i++)
            {
                _nodes[i].Next = i + 1 < _nodes.Length ? i + 1 : None;
            }

            _firstFree = firstFree < _nodes.Length ? firstFree : None;
        }

        /// <summary>Kapasiteyi 2x büyütür; kuyruk doluyken çağrıldığı için tüm düğümler kullanımdadır. O(n).</summary>
        private void Grow()
        {
            int capacity = _nodes.Length == 0 ? DefaultCapacity : _nodes.Length * 2;
            Array.Resize(ref _nodes, capacity);
            Array.Resize(ref _heap, capacity);
            _buckets = new int[capacity];
            ResetLinks(_count);

            for (int id = 0; id < _count; id++)
            {
                int bucket = _nodes[id].Hash % capacity;
                _nodes[id].Next = _buckets[bucket];
                _buckets[bucket] = id;
            }
        }
    }
}
