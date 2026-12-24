# S5-02: InsertionSort ve StableMergeSort
Model: Gemini

## Dosyalar (Game.Collections, saf C#)
- `Scripts/Collections/InsertionSort.cs`, `Scripts/Collections/StableMergeSort.cs`
- `Tests/EditMode/SortTests.cs`

## Sözleşme
- `Sort<T>(T[] items, int count, IComparer<T> comparer)`
- MergeSort yardımcı tamponu çağırandan alır: `Sort<T>(T[] items, T[] buffer, int count, IComparer<T> comparer)`; içeride tahsis yok.
- İkisi de kararlı (stable).

## Kabul
- [ ] Testler: boş, tek eleman, sıralı, ters, tekrarlı anahtarlarda kararlılık, count < dizi boyu
- [ ] `Is.Not.AllocatingGCMemory()` testi
- [ ] Geçersiz argümanlarda exception

## Rapor
- **Değişen / eklenen dosyalar:** `Assets/_Project/Scripts/Collections/InsertionSort.cs`, `Assets/_Project/Scripts/Collections/StableMergeSort.cs`, `Assets/_Project/Tests/EditMode/SortTests.cs`.
- **Alınan kararlar:**
  - `InsertionSort` (`Game.Collections`): yerinde, kararlı (`Compare > 0`), Big-O XML dokümantasyonlu; `HybridQuickSort` gibi sonraki kullanıcılar için ek `SortRange` metodu sağlandı.
  - `StableMergeSort` (`Game.Collections`): özyinelemesiz bottom-up iterative ping-pong birleştirme (`O(n log n)` zaman, `O(1)` yığın, harici `buffer` ile 0 GC, `Compare <= 0` ile kararlı; zaten sıralı alt dizilerde doğrudan `Array.Copy` hızlı yolu; `count > 1` iken `items == buffer` koruması).
  - `SortTests` (`Game.Tests.EditMode`): boş, `count == 0`, tek eleman, sıralı, ters, 2'nin kuvveti olmayan boyutlar dahil tekrarlı anahtarlarda kararlılık, `count < items.Length` kısmi sıralama, geçersiz argüman exception'ları ve `Is.Not.AllocatingGCMemory()` testleri eklendi.
- **Bilinen sorunlar / Notlar:** Unity Editor projede açık olduğundan CLI Test Runner çalıştırılmadı; Unity EditMode Test Runner'da `SortTests` ve `BannedApiTests` yeşil onayı bekleniyor. (Unity yeni `.cs` dosyaları için `.meta` dosyalarını otomatik oluşturacaktır.)
