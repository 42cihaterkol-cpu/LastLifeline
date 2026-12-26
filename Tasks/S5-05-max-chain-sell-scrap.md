# S5-05: MaxChainLength = 12 ve Sell / Scrap

> **Bugün:** Satış ve hurda oranı `Economy.asset`'te, vagon sınırı `GameRules.asset`'tedir. Yüklü vagon (yolcu dahil) onay sorusundan sonra satılabilir. Kredi `CreditWallet`'tadır; Ters Çevir istasyon ekranındadır.

Model: Claude

## Yapılacak
- `MaxChainLength = 12` (kokpit dahil): ekleme, araya ekleme ve yeniden kenetlenme (`Concat`) engellenir, uyarı verilir.
  Engellenen parça kopuk kalır, veri kaybolmaz.
- İstasyonda (`IsDocked`) vagon satma (değerin yüzdesi) ve hurdaya ayırma (düşük bedel). Kokpit satılamaz.
- `ReverseModules()` zaten var; yalnızca istasyon dışında çağrılamadığı kontrol edilecek.

## Kabul
- [ ] Sınır testleri: 12. vagon olur, 13. olmaz; kenetlenme sınırı; seferde satış reddi

## Rapor
- `MaxChainLength = 12`: `AddModuleLast`/`InsertModuleAfter` doluyken `null` döner + `AttachBlocked`; sığmayan parça kenetlenmez, kopuk kalır.
- `TrySellModule` (%60, yalnızca sağlam) / `TryScrapModule` (%15). Yolcu dolu vagon satılamaz/hurdaya ayrılamaz. Oranlar ve yolcu kuralı varsayım.
- Krediyi tutan cüzdan yok; taban fiyatı çağıran verir (S5-08/S5-09). Ekran uyarısı yok, yalnızca Console.
- `ReverseModules` Runtime'da hiç çağrılmıyor; `IsDocked` şartı S5-09 düğmesinde.
- Unity EditMode testi bekleniyor.
