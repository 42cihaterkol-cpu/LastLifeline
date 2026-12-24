# S5-04: DoublyLinkedList<T>.SortInPlace
Model: Claude

## Yapılacak
`SortInPlace(IComparer<T> comparer)`: düğümleri yeniden bağlayan, aşağıdan yukarı (özyinelemesiz)
merge sort. Değer kopyalanmaz, düğüm tahsis edilmez, kararlıdır. O(n log n) zaman, O(1) ek alan.

## Kabul
- [ ] `Head`, `Tail`, `Prev`, `Next`, `Count` her iki yönde tutarlı
- [ ] Düğüm kimlikleri korunuyor (aynı nesneler), 0 GC testi

## Rapor
- Değişen: DoublyLinkedList.cs (`SortInPlace`), DoublyLinkedListTests.cs (6 test).
- Aşağıdan yukarı, kararlı merge sort; düğümler yeniden bağlanır, tahsis yok.
- Karşılaştırıcı exception fırlatmamalı (XML notunda).
- Unity EditMode testi bekleniyor.
