# Last Lifeline — Görev Panosu

## Döngü
1. Sıradaki görevi seç (bağımlılıkları bitmiş olmalı).
2. **Gemini görevi:** Antigravity'de şunu yaz: `Tasks/<dosya>.md görevini uygula, bitince aynı dosyanın Rapor bölümünü doldur.`
3. **Claude görevi:** Claude'a görev numarasını söyle.
4. Unity Test Runner (EditMode) çalıştır. Kırmızı test varsa görev bitmemiştir.
5. Gemini'nin işini Claude'a incelet: `S5-xx incele` (rapor + diff yeter).
6. Onaylanınca commit at, tabloda durumu güncelle.

İki model aynı anda aynı dosyaya yazmaz.

## Sprint 5 (bitti; geçmiş kaydı)

Bu klasördeki görev dosyaları yazıldıkları günü anlatır. Kuralı sonradan değişenlerin başında "Bugün" notu vardır. Güncel durum: `Docs/GDD_LastLifeline.md`.

| # | Görev | Zorluk | Model | Bağımlılık | Durum |
|---|---|---|---|---|---|
| S5-00 | BannedApiTests'e Game.Runtime ekle | Düşük | Gemini | - | Tamam |
| S5-01 | HasPayload hatasını düzelt | Orta | Claude | - | Tamam |
| S5-02 | InsertionSort + StableMergeSort | Düşük | Gemini | - | Tamam |
| S5-03 | HybridQuickSort | Orta | Gemini | S5-02 | Tamam |
| S5-04 | DoublyLinkedList.SortInPlace | Yüksek | Claude | - | Tamam |
| S5-05 | MaxChainLength + Sell/Scrap | Orta | Claude | S5-01 | Tamam |
| S5-06 | Taktiksel Diz | Yüksek | Claude | S5-04 | Tamam |
| S5-07 | MarketBoard + GreedyCargoLoader | Orta | Gemini | S5-01, S5-02 | Tamam |
| S5-08 | Yakıt 0 Game Over (itibar da eklenmişti, sonradan etkisizleştirildi) | Orta | Gemini | S5-07 | Tamam |
| S5-09a | İstasyon ekonomisi (kredi, ikmal, onarım, alım) | Orta | Gemini | S5-05, S5-08 | Tamam |
| S5-09b | İstasyon arayüzü ve görsel bağlar | Orta | Gemini | S5-09a, S5-10 | Tamam |
| S5-10 | Shield kalıntıları + eksik veri/prefab | Düşük | Gemini | - | Tamam |
| S5-11 | İstasyona varış, sefere çıkış, istasyon görseli (`K` acil dönüş sonradan kaldırıldı) | Orta | Claude | S5-09b | Tamam |

## Her görev için ortak kabul şartları
- EditMode testlerinin tamamı yeşil.
- `/// <summary>` içinde Big-O notu, sıcak döngülerde 0 GC.
- Katman kuralları ve yasaklı API kuralları korunur.
- Yeni dosyaların `.meta` dosyaları Unity tarafından üretilip birlikte commit edilir.
