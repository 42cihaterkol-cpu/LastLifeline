# S5-03: HybridQuickSort
Model: Gemini

## Dosyalar
- `Scripts/Collections/HybridQuickSort.cs`, testler `SortTests.cs` içine

## Sözleşme
- `Sort<T>(T[] items, int count, IComparer<T> comparer)`, in-place
- Median-of-three pivot, küçük aralıkta (<= 16) InsertionSort
- Yığın taşmasın: küçük parçaya özyineleme, büyük parçada döngü

## Kabul
- [ ] 10.000 elemanda rastgele, sıralı, ters ve hepsi eşit veri testleri
- [ ] 0 GC testi

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
