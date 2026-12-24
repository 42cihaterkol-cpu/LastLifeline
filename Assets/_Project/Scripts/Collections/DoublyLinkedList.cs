using System;
using System.Collections.Generic;

namespace Game.Collections
{
    /// <summary>
    /// <see cref="DoublyLinkedList{T}"/> düğümü. Katman: <c>Game.Collections</c> (saf C#).
    /// <para>
    /// <see cref="Value"/> bilerek public alan olarak tutulur: <c>T</c> bir <c>struct</c> olduğunda
    /// <c>node.Value.Distance = ...</c> gibi yerinde (kopyasız) güncelleme yapılabilir (<c>LateUpdate</c> modül takibi).
    /// </para>
    /// </summary>
    public sealed class DLNode<T>
    {
        /// <summary>Düğümün taşıdığı değer (yerinde güncellenebilir).</summary>
        public T Value;

        internal DLNode<T> _next;
        internal DLNode<T> _prev;
        internal bool _linked;

        public DLNode(T value)
        {
            Value = value;
        }

        /// <summary>Sonraki düğüm (kuyruk ise <c>null</c>). O(1).</summary>
        public DLNode<T> Next => _next;

        /// <summary>Önceki düğüm (baş ise <c>null</c>). O(1).</summary>
        public DLNode<T> Prev => _prev;

        /// <summary>Düğüm şu anda herhangi bir listeye bağlıysa <c>true</c>. O(1).</summary>
        public bool IsLinked => _linked;
    }

    /// <summary>
    /// Sıfırdan yazılmış çift yönlü bağlı liste. Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yeri: <c>ShipChain</c> (modüler mekik gövdesi: bölme ekleme, darbede kopma, yeniden kenetlenme, yön değiştirme).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>AddFirst</c> / <c>AddLast</c> / <c>InsertAfter</c> / <c>InsertBefore</c> / <c>Remove</c>: O(1).</item>
    /// <item><c>SplitAfter</c>: O(1) bağlantı yeniden düzenleme (kopan düğümler yürünmez).</item>
    /// <item><c>Concat</c>: O(1) bağlantı yeniden düzenleme.</item>
    /// <item><c>Reverse</c>: O(n) (her düğümün <c>Next</c>/<c>Prev</c> işaretçisi takas edilir).</item>
    /// <item><c>Clear</c> / <c>CopyTo</c>: O(n).</item>
    /// <item><c>SortInPlace</c>: O(n log n) zaman, O(1) ek alan (düğümler yeniden bağlanır).</item>
    /// <item><c>Count</c>: O(1); yalnızca <c>SplitAfter</c> (veya sayısı bilinmeyen bir listeyle <c>Concat</c>) sonrasındaki
    /// ilk erişimde O(n) yeniden sayım yapılır ve sonuç önbelleklenir (lazy count).</item>
    /// <item>Alan: O(n) (düğüm başına 1 nesne).</item>
    /// </list>
    /// </para>
    /// <para>
    /// Tasarım notu (O(1) bölme bedeli): Düğümler sahip liste işaretçisi tutmaz; aksi halde <c>SplitAfter</c>/<c>Concat</c>
    /// kopan/eklenen her düğümü güncellemek zorunda kalır (O(k)). Bu nedenle <c>Remove</c>/<c>InsertAfter</c>/<c>SplitAfter</c>
    /// düğümün bu listeye ait olduğunu yalnızca O(1) tutarlılık kontrolleriyle (bağlı mı, baş/kuyruk komşuluğu) doğrular;
    /// başka bir listenin ortasındaki bir düğümü vermek çağıranın sözleşme ihlalidir.
    /// </para>
    /// <para>
    /// Referans temizliği: <c>Remove</c> ve <c>Clear</c> çıkarılan düğümlerin <c>Next</c>/<c>Prev</c> bağlantılarını <c>null</c>
    /// yapar; <c>SplitAfter</c> kopma noktasındaki karşılıklı bağlantıları keser. <c>Value</c> korunur, böylece çıkarılan
    /// düğüm (örn. kopan bölme) yeniden tahsis edilmeden tekrar eklenebilir.
    /// </para>
    /// <para>
    /// Zero-GC: Yalnızca <c>T</c> alan <c>AddFirst</c>/<c>AddLast</c>/<c>InsertAfter</c>/<c>InsertBefore</c> ile dönüş değerli
    /// <c>SplitAfter(node)</c> tahsis yapar. Hazır düğüm alan aşırı yüklemeler, <c>SplitAfter(node, destination)</c>,
    /// <c>Concat</c>, <c>Remove</c> ve <c>Reverse</c> bellek tahsis etmez.
    /// </para>
    /// </summary>
    /// <typeparam name="T">Eleman tipi.</typeparam>
    public sealed class DoublyLinkedList<T>
    {
        private DLNode<T> _head;
        private DLNode<T> _tail;
        private int _count;
        private bool _countValid = true;

        /// <summary>İlk düğüm (boşsa <c>null</c>). O(1).</summary>
        public DLNode<T> Head => _head;

        /// <summary>Son düğüm (boşsa <c>null</c>). O(1).</summary>
        public DLNode<T> Tail => _tail;

        /// <summary>Liste boşsa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _head == null;

        /// <summary>
        /// Düğüm sayısı. O(1); <c>SplitAfter</c> sonrasındaki ilk erişimde O(n) yeniden sayılıp önbelleklenir.
        /// </summary>
        public int Count
        {
            get
            {
                if (!_countValid)
                {
                    int count = 0;
                    for (DLNode<T> n = _head; n != null; n = n._next)
                    {
                        count++;
                    }

                    _count = count;
                    _countValid = true;
                }

                return _count;
            }
        }

        // ------------------------------------------------------------------ Ekleme

        /// <summary>Değeri yeni bir düğümle listenin başına ekler. O(1) (1 düğüm tahsisi).</summary>
        public DLNode<T> AddFirst(T value)
        {
            var node = new DLNode<T>(value);
            AddFirst(node);
            return node;
        }

        /// <summary>Bağlı olmayan hazır bir düğümü listenin başına ekler. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> zaten bir listeye bağlıysa.</exception>
        public void AddFirst(DLNode<T> node)
        {
            ValidateDetached(node, nameof(node));

            if (_head == null)
            {
                _head = node;
                _tail = node;
            }
            else
            {
                node._next = _head;
                _head._prev = node;
                _head = node;
            }

            node._linked = true;
            IncrementCount();
        }

        /// <summary>Değeri yeni bir düğümle listenin sonuna ekler. O(1) (1 düğüm tahsisi).</summary>
        public DLNode<T> AddLast(T value)
        {
            var node = new DLNode<T>(value);
            AddLast(node);
            return node;
        }

        /// <summary>Bağlı olmayan hazır bir düğümü listenin sonuna ekler. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> zaten bir listeye bağlıysa.</exception>
        public void AddLast(DLNode<T> node)
        {
            ValidateDetached(node, nameof(node));

            if (_tail == null)
            {
                _head = node;
                _tail = node;
            }
            else
            {
                node._prev = _tail;
                _tail._next = node;
                _tail = node;
            }

            node._linked = true;
            IncrementCount();
        }

        /// <summary>Değeri yeni bir düğümle <paramref name="node"/> sonrasına ekler (araya bölme ekleme). O(1) (1 düğüm tahsisi).</summary>
        public DLNode<T> InsertAfter(DLNode<T> node, T value)
        {
            var newNode = new DLNode<T>(value);
            InsertAfter(node, newNode);
            return newNode;
        }

        /// <summary>Bağlı olmayan hazır bir düğümü <paramref name="node"/> sonrasına ekler. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException">Düğümlerden biri null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> bu listeye ait değilse veya <paramref name="newNode"/> zaten bağlıysa.</exception>
        public void InsertAfter(DLNode<T> node, DLNode<T> newNode)
        {
            ValidateMember(node, nameof(node));
            ValidateDetached(newNode, nameof(newNode));

            DLNode<T> next = node._next;
            newNode._prev = node;
            newNode._next = next;
            node._next = newNode;

            if (next == null)
            {
                _tail = newNode;
            }
            else
            {
                next._prev = newNode;
            }

            newNode._linked = true;
            IncrementCount();
        }

        /// <summary>Değeri yeni bir düğümle <paramref name="node"/> öncesine ekler. O(1) (1 düğüm tahsisi).</summary>
        public DLNode<T> InsertBefore(DLNode<T> node, T value)
        {
            var newNode = new DLNode<T>(value);
            InsertBefore(node, newNode);
            return newNode;
        }

        /// <summary>Bağlı olmayan hazır bir düğümü <paramref name="node"/> öncesine ekler. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException">Düğümlerden biri null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> bu listeye ait değilse veya <paramref name="newNode"/> zaten bağlıysa.</exception>
        public void InsertBefore(DLNode<T> node, DLNode<T> newNode)
        {
            ValidateMember(node, nameof(node));
            ValidateDetached(newNode, nameof(newNode));

            DLNode<T> prev = node._prev;
            newNode._next = node;
            newNode._prev = prev;
            node._prev = newNode;

            if (prev == null)
            {
                _head = newNode;
            }
            else
            {
                prev._next = newNode;
            }

            newNode._linked = true;
            IncrementCount();
        }

        // ------------------------------------------------------------------ Çıkarma

        /// <summary>
        /// Düğümü listeden çıkarır ve <c>Next</c>/<c>Prev</c> bağlantılarını temizler; <c>Value</c> korunur. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> bu listeye ait değilse.</exception>
        public void Remove(DLNode<T> node)
        {
            ValidateMember(node, nameof(node));

            DLNode<T> prev = node._prev;
            DLNode<T> next = node._next;

            if (prev == null)
            {
                _head = next;
            }
            else
            {
                prev._next = next;
            }

            if (next == null)
            {
                _tail = prev;
            }
            else
            {
                next._prev = prev;
            }

            node._next = null; // referans temizliği
            node._prev = null;
            node._linked = false;

            if (_countValid)
            {
                _count--;
            }
        }

        /// <summary>
        /// Tüm düğümleri çıkarır; her düğümün bağlantılarını temizleyip bağlı değil olarak işaretler. O(n), 0 GC.
        /// </summary>
        public void Clear()
        {
            DLNode<T> node = _head;
            while (node != null)
            {
                DLNode<T> next = node._next;
                node._next = null;
                node._prev = null;
                node._linked = false;
                node = next;
            }

            _head = null;
            _tail = null;
            _count = 0;
            _countValid = true;
        }

        // ------------------------------------------------------------------ Bölme / Birleştirme / Ters çevirme

        /// <summary>
        /// <paramref name="node"/> sonrasındaki tüm düğümleri yeni bir listeye ayırır (darbede bölme kopması).
        /// O(1) bağlantı düzenleme + 1 liste tahsisi. Sıcak döngüde <see cref="SplitAfter(DLNode{T}, DoublyLinkedList{T})"/> tercih edin.
        /// </summary>
        public DoublyLinkedList<T> SplitAfter(DLNode<T> node)
        {
            var detached = new DoublyLinkedList<T>();
            SplitAfter(node, detached);
            return detached;
        }

        /// <summary>
        /// <paramref name="node"/> sonrasındaki tüm düğümleri boş <paramref name="destination"/> listesine taşır. O(1), 0 GC.
        /// <paramref name="node"/> kuyruksa hiçbir şey taşınmaz.
        /// </summary>
        /// <exception cref="ArgumentNullException">Parametrelerden biri null ise.</exception>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="node"/> bu listeye ait değilse, <paramref name="destination"/> boş değilse veya bu listenin kendisiyse.
        /// </exception>
        public void SplitAfter(DLNode<T> node, DoublyLinkedList<T> destination)
        {
            ValidateMember(node, nameof(node));
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (ReferenceEquals(destination, this))
            {
                throw new InvalidOperationException("Liste kendi içine bölünemez.");
            }

            if (!destination.IsEmpty)
            {
                throw new InvalidOperationException("Hedef liste boş olmalıdır.");
            }

            DLNode<T> first = node._next;
            if (first == null)
            {
                return; // kuyruktan sonra kopacak düğüm yok
            }

            // Kopma noktasındaki karşılıklı bağlantıları kes
            node._next = null;
            first._prev = null;

            destination._head = first;
            destination._tail = _tail;
            destination._countValid = false;

            _tail = node;
            _countValid = false;
        }

        /// <summary>
        /// <paramref name="other"/> listesinin tüm düğümlerini bu listenin sonuna taşır (yeniden kenetlenme);
        /// <paramref name="other"/> boş kalır. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="other"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="other"/> bu listenin kendisiyse.</exception>
        public void Concat(DoublyLinkedList<T> other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            if (ReferenceEquals(other, this))
            {
                throw new InvalidOperationException("Liste kendisiyle birleştirilemez.");
            }

            if (other._head == null)
            {
                return;
            }

            if (_head == null)
            {
                _head = other._head;
                _tail = other._tail;
                _count = other._count;
                _countValid = other._countValid;
            }
            else
            {
                _tail._next = other._head;
                other._head._prev = _tail;
                _tail = other._tail;

                if (_countValid && other._countValid)
                {
                    _count += other._count;
                }
                else
                {
                    _countValid = false;
                }
            }

            // Kaynağı boşalt (düğümler artık bu listeye ait)
            other._head = null;
            other._tail = null;
            other._count = 0;
            other._countValid = true;
        }

        /// <summary>Listenin yönünü tersine çevirir (yön değiştirme / turntable). O(n), 0 GC.</summary>
        public void Reverse()
        {
            DLNode<T> node = _head;
            while (node != null)
            {
                DLNode<T> next = node._next;
                node._next = node._prev;
                node._prev = next;
                node = next;
            }

            DLNode<T> oldHead = _head;
            _head = _tail;
            _tail = oldHead;
        }

        // ------------------------------------------------------------------ Sıralama

        /// <summary>
        /// Listeyi <paramref name="comparer"/> sırasına göre, düğümlerin <c>Next</c>/<c>Prev</c> bağlantılarını
        /// yeniden kurarak sıralar (aşağıdan yukarı, özyinelemesiz Merge Sort). Değerler kopyalanarak yer
        /// değiştirmez, düğüm tahsis edilmez; düğüm referansları geçerli kalır. Kararlıdır (stable).
        /// O(n log n) zaman, O(1) ek alan, 0 GC.
        /// <para>
        /// <paramref name="comparer"/> sıralama sırasında exception fırlatmamalıdır; fırlatırsa liste tutarsız kalır.
        /// Sıcak döngülerde 0 GC için karşılaştırıcıyı bir kez oluşturup yeniden kullanın.
        /// </para>
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="comparer"/> null ise.</exception>
        public void SortInPlace(IComparer<T> comparer)
        {
            if (comparer == null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }

            if (_head == _tail)
            {
                return;
            }

            // Her geçişte 'width' uzunluklu ardışık sıralı parçalar ikişer ikişer birleştirilir.
            int width = 1;
            while (true)
            {
                DLNode<T> left = _head;
                DLNode<T> mergedHead = null;
                DLNode<T> mergedTail = null;
                int merges = 0;

                while (left != null)
                {
                    merges++;

                    DLNode<T> right = left;
                    int leftSize = 0;
                    while (leftSize < width && right != null)
                    {
                        leftSize++;
                        right = right._next;
                    }

                    int rightSize = width;
                    while (leftSize > 0 || (rightSize > 0 && right != null))
                    {
                        DLNode<T> picked;

                        // Eşitlikte sol parça önce gelir: kararlılık buradan gelir.
                        if (leftSize > 0 && (rightSize == 0 || right == null || comparer.Compare(left.Value, right.Value) <= 0))
                        {
                            picked = left;
                            left = left._next;
                            leftSize--;
                        }
                        else
                        {
                            picked = right;
                            right = right._next;
                            rightSize--;
                        }

                        picked._prev = mergedTail;
                        if (mergedTail == null)
                        {
                            mergedHead = picked;
                        }
                        else
                        {
                            mergedTail._next = picked;
                        }

                        mergedTail = picked;
                    }

                    left = right;
                }

                mergedTail._next = null;
                _head = mergedHead;
                _tail = mergedTail;

                if (merges <= 1)
                {
                    return;
                }

                width *= 2;
            }
        }

        /// <summary>Değerleri baştan sona <paramref name="array"/> içine kopyalar. O(n), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="array"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> geçersizse.</exception>
        /// <exception cref="ArgumentException">Dizide yeterli yer yoksa.</exception>
        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }

            if (arrayIndex < 0 || arrayIndex > array.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            }

            if (array.Length - arrayIndex < Count)
            {
                throw new ArgumentException("Hedef dizide yeterli yer yok.", nameof(array));
            }

            int i = arrayIndex;
            for (DLNode<T> n = _head; n != null; n = n._next)
            {
                array[i++] = n.Value;
            }
        }

        // ------------------------------------------------------------------ Yardımcılar

        private void IncrementCount()
        {
            if (_countValid)
            {
                _count++;
            }
        }

        private static void ValidateDetached(DLNode<T> node, string paramName)
        {
            if (node == null)
            {
                throw new ArgumentNullException(paramName);
            }

            if (node._linked)
            {
                throw new InvalidOperationException("Düğüm zaten bir listeye bağlı; önce Remove ile çıkarın.");
            }
        }

        /// <summary>O(1) üyelik tutarlılık kontrolü (bkz. sınıf tasarım notu).</summary>
        private void ValidateMember(DLNode<T> node, string paramName)
        {
            if (node == null)
            {
                throw new ArgumentNullException(paramName);
            }

            bool consistent = node._linked
                && (node._prev == null ? ReferenceEquals(node, _head) : ReferenceEquals(node._prev._next, node))
                && (node._next == null ? ReferenceEquals(node, _tail) : ReferenceEquals(node._next._prev, node));

            if (!consistent)
            {
                throw new InvalidOperationException("Düğüm bu listeye ait değil.");
            }
        }
    }
}
