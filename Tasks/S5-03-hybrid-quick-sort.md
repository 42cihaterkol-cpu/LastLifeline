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
- **Değişen / eklenen dosyalar:** `Assets/_Project/Scripts/Collections/HybridQuickSort.cs`, `Assets/_Project/Tests/EditMode/SortTests.cs`.
- **Alınan kararlar:**
  - `HybridQuickSort` (`Game.Collections`, saf C#): yerinde (`O(1)` heap / 0 GC), median-of-three pivot + Hoare iki yönlü bölümleme (sıralı, ters ve hepsi-eşit 10.000 elemanda dengeli `O(n log n)` bölünme).
  - Küçük alt dizilerde (`<= 16` eleman) doğrudan `InsertionSort.SortRange` çağrılır.
  - Her bölümlemede küçük parçaya özyineleme, büyük parçada `while` döngüsü (tail-call elimination) ile maksimum çağrı yığını `O(log n)` ile sınırlandı.
  - `SortTests.cs` içine boş/tek/kısmi sıralama, geçersiz argümanlar, 10.000 elemanlı (rastgele, sıralı, ters, hepsi eşit) ve 1024 elemanlı `Is.Not.AllocatingGCMemory()` testleri eklendi.
- **Bilinen sorunlar / Notlar:** Unity Editor projede açık olduğundan CLI Test Runner çalıştırılmadı; Unity EditMode Test Runner'da `SortTests` ve `BannedApiTests` yeşil onayı bekleniyor.
