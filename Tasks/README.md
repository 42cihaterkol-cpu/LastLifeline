# Last Lifeline — Görev Panosu

## Döngü
1. Sıradaki görevi seç (bağımlılıkları bitmiş olmalı).
2. **Gemini görevi:** Antigravity'de şunu yaz: `Tasks/<dosya>.md görevini uygula, bitince aynı dosyanın Rapor bölümünü doldur.`
3. **Claude görevi:** Claude'a görev numarasını söyle.
4. Unity Test Runner (EditMode) çalıştır. Kırmızı test varsa görev bitmemiştir.
5. Gemini'nin işini Claude'a incelet: `S5-xx incele` (rapor + diff yeter).
6. Onaylanınca commit at, tabloda durumu güncelle.

İki model aynı anda aynı dosyaya yazmaz.

## Sprint 5 (dal: `feature/sprint-5-market-cargo`)

| # | Görev | Zorluk | Model | Bağımlılık | Durum |
|---|---|---|---|---|---|
| S5-00 | BannedApiTests'e Game.Runtime ekle | Düşük | Gemini | - | Tamam |
| S5-01 | HasPayload hatasını düzelt | Orta | Claude | - | Test bekliyor |
| S5-02 | InsertionSort + StableMergeSort | Düşük | Gemini | - | Bekliyor |
| S5-03 | HybridQuickSort | Orta | Gemini | S5-02 | Bekliyor |
| S5-04 | DoublyLinkedList.SortInPlace | Yüksek | Claude | - | Bekliyor |
| S5-05 | MaxChainLength + Sell/Scrap | Orta | Claude | S5-01 | Bekliyor |
| S5-06 | Taktiksel Diz | Yüksek | Claude | S5-04 | Bekliyor |
| S5-07 | MarketBoard + GreedyCargoLoader | Orta | Gemini | S5-01, S5-02 | Bekliyor |
| S5-08 | Reputation + yakıt 0 Game Over | Orta | Gemini | S5-07 | Bekliyor |
| S5-09 | İstasyon arayüzü ve görsel bağlar | Orta | Gemini | S5-05, S5-06, S5-07 | Bekliyor |
| S5-10 | Shield kalıntıları + eksik veri/prefab | Düşük | Gemini | - | Bekliyor |

## Her görev için ortak kabul şartları
- EditMode testlerinin tamamı yeşil.
- `/// <summary>` içinde Big-O notu, sıcak döngülerde 0 GC.
- Katman kuralları ve yasaklı API kuralları korunur.
- Yeni dosyaların `.meta` dosyaları Unity tarafından üretilip birlikte commit edilir.
