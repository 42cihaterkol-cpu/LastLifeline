using System;
using System.Collections.Generic;

namespace Game.Collections
{
    /// <summary>
    /// Sıfırdan yazılmış, yerinde (in-place) ve kararlı (stable) eklemeli sıralama (Insertion Sort).
    /// Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yerleri: Envantere tek tek kargo ekleme (neredeyse sıralı veriler) ve küçük alt diziler.
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item>En iyi durum (sıralı / neredeyse sıralı): O(n).</item>
    /// <item>Ortalama ve en kötü durum (ters sıralı): O(n^2).</item>
    /// <item>Alan: O(1) (yerinde, ek tampon gerektirmez).</item>
    /// </list>
    /// </para>
    /// <para>
    /// Kararlılık (Stability): Eşit anahtarlı elemanlar yer değiştirmez (<c>Compare(items[j], key) &gt; 0</c>),
    /// dolayısıyla göreli sıra korunur.
    /// </para>
    /// <para>
    /// Zero-GC: Hiçbir bellek tahsisi yapmaz.
    /// </para>
    /// </summary>
    public static class InsertionSort
    {
        /// <summary>
        /// <paramref name="items"/> dizisinin ilk <paramref name="count"/> elemanını
        /// <paramref name="comparer"/> sırasına göre yerinde ve kararlı biçimde sıralar.
        /// En iyi O(n), en kötü O(n^2) zaman; O(1) alan; 0 GC.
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

            SortRangeUnchecked(items, 0, count, comparer);
        }

        /// <summary>
        /// <paramref name="items"/> dizisinin <c>[startIndex, startIndex + count)</c> alt aralığını
        /// yerinde ve kararlı biçimde sıralar. En iyi O(n), en kötü O(n^2) zaman; O(1) alan; 0 GC.
        /// </summary>
        /// <typeparam name="T">Eleman tipi.</typeparam>
        /// <param name="items">Sıralanacak dizi.</param>
        /// <param name="startIndex">Başlangıç indeksi.</param>
        /// <param name="count">Sıralanacak eleman sayısı.</param>
        /// <param name="comparer">Karşılaştırıcı.</param>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> veya <paramref name="comparer"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Aralık dizi sınırları dışındaysa.</exception>
        public static void SortRange<T>(T[] items, int startIndex, int count, IComparer<T> comparer)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            if (comparer == null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }

            if (startIndex < 0 || startIndex > items.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex,
                    $"startIndex 0 ile items.Length ({items.Length}) arasında olmalıdır.");
            }

            if (count < 0 || count > items.Length - startIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count,
                    "count negatif olamaz ve dizi sınırını aşamaz.");
            }

            if (count <= 1)
            {
                return;
            }

            SortRangeUnchecked(items, startIndex, count, comparer);
        }

        private static void SortRangeUnchecked<T>(T[] items, int startIndex, int count, IComparer<T> comparer)
        {
            int end = startIndex + count;
            for (int i = startIndex + 1; i < end; i++)
            {
                T key = items[i];
                int j = i - 1;

                // Kesin '>' karşılaştırması eşit anahtarlı elemanların sırasını korur (kararlı / stable).
                while (j >= startIndex && comparer.Compare(items[j], key) > 0)
                {
                    items[j + 1] = items[j];
                    j--;
                }

                items[j + 1] = key;
            }
        }
    }
}
