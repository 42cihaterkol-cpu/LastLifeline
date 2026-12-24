# S5-05: MaxChainLength = 12 ve Sell / Scrap
Model: Claude

## Yapılacak
- `MaxChainLength = 12` (kokpit dahil): ekleme, araya ekleme ve yeniden kenetlenme (`Concat`) engellenir, uyarı verilir.
  Engellenen parça kopuk kalır, veri kaybolmaz.
- İstasyonda (`IsDocked`) vagon satma (değerin yüzdesi) ve hurdaya ayırma (düşük bedel). Kokpit satılamaz.
- `ReverseModules()` zaten var; yalnızca istasyon dışında çağrılamadığı kontrol edilecek.

## Kabul
- [ ] Sınır testleri: 12. vagon olur, 13. olmaz; kenetlenme sınırı; seferde satış reddi

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
