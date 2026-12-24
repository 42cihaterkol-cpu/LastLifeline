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
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
