using System;
using System.Collections.Generic;

namespace Game.Collections
{
    /// <summary>
    /// Sıfırdan yazılmış, yerinde (in-place) Hibrit Hızlı Sıralama (Hybrid Quick Sort).
    /// Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yeri: 10.000+ satırlı büyük veri/liderlik tabloları (kararlılık gerekmeyen senaryolar).
    /// <para>
    /// Tasarım:
    /// <list type="bullet">
    /// <item>Pivot seçimi: Median-of-three (<c>lo</c>, <c>mid</c>, <c>hi</c>) + Hoare iki yönlü bölümleme (hepsi eşit veride dengeli bölünme).</item>
    /// <item>Küçük alt diziler (<c>&lt;= 16</c> eleman): <see cref="InsertionSort.SortRange{T}"/> ile tamamlanır.</item>
    /// <item>Yığın koruması: Her adımda küçük parçaya özyineleme, büyük parçada döngü (tail-call elimination); maksimum çağrı derinliği O(log n).</item>
    /// </list>
    /// </para>
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item>Ortalama zaman: O(n log n); en kötü durum teorik O(n^2) (median-of-three + Hoare ile sıralı/ters/hepsi-eşit veride O(n log n)).</item>
    /// <item>Alan: O(log n) çağrı yığını, O(1) heap (0 GC).</item>
    /// </list>
    /// </para>
    /// </summary>
    public static class HybridQuickSort
    {
        private const int InsertionThreshold = 16;

        /// <summary>
        /// <paramref name="items"/> dizisinin ilk <paramref name="count"/> elemanını
        /// <paramref name="comparer"/> sırasına göre yerinde sıralar.
        /// Ortalama O(n log n) zaman; O(log n) yığın alanı; 0 GC.
        /// </summary>
        /// <typeparam name="T">Eleman tipi.</typeparam>
        /// <param name="items">Sıralanacak dizi.</param>
        /// <param name="count">Sıralanacak eleman sayısı (<c>0 &lt;= count &lt;= items.Length</c>).</param>
        /// <param name="comparer">Karşılaştırıcı.</param>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> veya <paramref name="comparer"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> geçerli aralık dışındaysa.</exception>
        public static void Sort<T>(T[] items, int count, IComparer<T> comparer)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            if (comparer == null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }

            if (count < 0 || count > items.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count,
                    $"count 0 ile items.Length ({items.Length}) arasında olmalıdır.");
            }

            if (count <= 1)
            {
                return;
            }

            SortPartition(items, 0, count - 1, comparer);
        }

        private static void SortPartition<T>(T[] items, int lo, int hi, IComparer<T> comparer)
        {
            while (lo < hi)
            {
                int length = hi - lo + 1;
                if (length <= InsertionThreshold)
                {
                    InsertionSort.SortRange(items, lo, length, comparer);
                    return;
                }

                // Median-of-three: items[lo] <= items[mid] <= items[hi] değişmezini kurar.
                // Bu sayede items[lo] ve items[hi] Hoare döngüsünde doğal sınır bekçisi (sentinel) görevi görür.
                int mid = lo + ((hi - lo) >> 1);
                if (comparer.Compare(items[mid], items[lo]) < 0)
                {
                    Swap(items, lo, mid);
                }

                if (comparer.Compare(items[hi], items[lo]) < 0)
                {
                    Swap(items, lo, hi);
                }

                if (comparer.Compare(items[hi], items[mid]) < 0)
                {
                    Swap(items, mid, hi);
                }

                T pivot = items[mid];
                int i = lo;
                int j = hi;

                while (true)
                {
                    do
                    {
                        i++;
                    } while (comparer.Compare(items[i], pivot) < 0);

                    do
                    {
                        j--;
                    } while (comparer.Compare(items[j], pivot) > 0);

                    if (i >= j)
                    {
                        break;
                    }

                    Swap(items, i, j);
                }

                // Küçük parçaya özyineleme, büyük parçada döngü -> O(log n) maksimum çağrı yığını.
                int leftLen = j - lo + 1;
                int rightLen = hi - j;
                if (leftLen < rightLen)
                {
                    SortPartition(items, lo, j, comparer);
                    lo = j + 1;
                }
                else
                {
                    SortPartition(items, j + 1, hi, comparer);
                    hi = j;
                }
            }
        }

        private static void Swap<T>(T[] items, int a, int b)
        {
            T tmp = items[a];
            items[a] = items[b];
            items[b] = tmp;
        }
    }
}
