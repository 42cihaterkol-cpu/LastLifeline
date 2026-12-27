using System;
using System.Collections.Generic;

namespace Game.Collections
{
    /// <summary>
    /// Sıfırdan yazılmış, özyinelemesiz (bottom-up iterative), önceden ayrılmış tamponlu ve
    /// kararlı (stable) birleştirme sıralaması (Merge Sort). Katman: <c>Game.Collections</c> (saf C#).
    /// Kullanım yeri: Çoklu sütunlu, koloni kriz etiketli Galaktik Pazar tablosu (<c>MarketBoard</c>).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item>Zaman (en iyi / ortalama / en kötü): O(n log n).</item>
    /// <item>Alan: O(n) çağıran tarafından önceden ayrılmış <c>buffer</c>; O(1) çağrı yığını alanı.</item>
    /// </list>
    /// </para>
    /// <para>
    /// Kararlılık (Stability): Birleştirme sırasında sol ve sağ elemanlar eşitse sol eleman öncelikli
    /// kopyalanır (<c>Compare(src[i], src[j]) &lt;= 0</c>); böylece eşit anahtarların göreli sırası korunur.
    /// </para>
    /// <para>
    /// Zero-GC: Yardımcı tampon (<c>buffer</c>) çağıran tarafından verilir; içeride hiçbir bellek
    /// tahsisi yapılmaz.
    /// </para>
    /// </summary>
    public static class StableMergeSort
    {
        /// <summary>
        /// <paramref name="items"/> dizisinin ilk <paramref name="count"/> elemanını,
        /// önceden ayrılmış <paramref name="buffer"/> tamponunu kullanarak kararlı biçimde sıralar.
        /// O(n log n) zaman; O(n) harici tampon; 0 GC.
        /// </summary>
        /// <typeparam name="T">Eleman tipi.</typeparam>
        /// <param name="items">Sıralanacak dizi.</param>
        /// <param name="buffer">En az <paramref name="count"/> uzunluğunda, <paramref name="items"/>'dan farklı yardımcı tampon.</param>
        /// <param name="count">Sıralanacak eleman sayısı (<c>0 &lt;= count &lt;= items.Length</c>).</param>
        /// <param name="comparer">Karşılaştırıcı.</param>
        /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="buffer"/> veya <paramref name="comparer"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> geçerli aralık dışındaysa.</exception>
        /// <exception cref="ArgumentException"><paramref name="buffer"/> yetersiz uzunluktaysa veya <paramref name="items"/> ile aynı referanssa.</exception>
        public static void Sort<T>(T[] items, T[] buffer, int count, IComparer<T> comparer)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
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

            if (buffer.Length < count)
            {
                throw new ArgumentException(
                    $"Yardımcı tampon uzunluğu ({buffer.Length}) count ({count}) değerinden küçük olamaz.",
                    nameof(buffer));
            }

            if (count > 1 && ReferenceEquals(items, buffer))
            {
                throw new ArgumentException(
                    "buffer parametresi items ile aynı dizi referansı olamaz.",
                    nameof(buffer));
            }

            if (count <= 1)
            {
                return;
            }

            T[] src = items;
            T[] dst = buffer;

            for (int width = 1; width < count; width <<= 1)
            {
                int step = width << 1;

                for (int left = 0; left < count; left += step)
                {
                    int mid = left + width;
                    if (mid >= count)
                    {
                        Array.Copy(src, left, dst, left, count - left);
                        break;
                    }

                    int right = left + step;
                    if (right > count)
                    {
                        right = count;
                    }

                    // İki alt dizi zaten sıralıysa karşılaştırmasız doğrudan kopyala.
                    if (comparer.Compare(src[mid - 1], src[mid]) <= 0)
                    {
                        Array.Copy(src, left, dst, left, right - left);
                        continue;
                    }

                    int i = left;
                    int j = mid;
                    int k = left;

                    while (i < mid && j < right)
                    {
                        // '<=' koşulu eşit anahtarlarda sol yarıdaki elemanı öne alarak kararlılığı korur.
                        if (comparer.Compare(src[i], src[j]) <= 0)
                        {
                            dst[k++] = src[i++];
                        }
                        else
                        {
                            dst[k++] = src[j++];
                        }
                    }

                    if (i < mid)
                    {
                        Array.Copy(src, i, dst, k, mid - i);
                    }
                    else if (j < right)
                    {
                        Array.Copy(src, j, dst, k, right - j);
                    }
                }

                // Geçiş sonunda kaynak ve hedef tamponları değiştir (ek kopyayı yarıya indirir).
                T[] swap = src;
                src = dst;
                dst = swap;

                if (width > int.MaxValue / 2)
                {
                    break;
                }
            }

            if (!ReferenceEquals(src, items))
            {
                Array.Copy(src, 0, items, 0, count);
            }
        }
    }
}
