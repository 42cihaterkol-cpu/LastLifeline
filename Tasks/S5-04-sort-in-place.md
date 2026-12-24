# S5-04: DoublyLinkedList<T>.SortInPlace
Model: Claude

## Yapılacak
`SortInPlace(IComparer<T> comparer)`: düğümleri yeniden bağlayan, aşağıdan yukarı (özyinelemesiz)
merge sort. Değer kopyalanmaz, düğüm tahsis edilmez, kararlıdır. O(n log n) zaman, O(1) ek alan.

## Kabul
- [ ] `Head`, `Tail`, `Prev`, `Next`, `Count` her iki yönde tutarlı
- [ ] Düğüm kimlikleri korunuyor (aynı nesneler), 0 GC testi

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
