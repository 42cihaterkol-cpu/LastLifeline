# S5-07: MarketBoard ve GreedyCargoLoader

> **Bugün:** Pazar tablosunda hedef istasyon ve nadirlik sütunları da vardır; istasyonun teklifleri `StationMarket` içinde kurulur.

Model: Gemini (bitince Claude inceler)

## Yapılacak (Game.Simulation)
- `MarketBoard`: kargo teklifleri (ad, değer, kütle, kriz etiketi); çoklu sütun sıralaması `StableMergeSort` ile,
  tampon önceden ayrılmış. Tekli ekleme `InsertionSort`.
- `GreedyCargoLoader`: azalan değer/kütle oranıyla, vagon kapasitesi ve tipine uyarak yükler (S5-01 API'si).
- `CargoDefinition` ScriptableObject (Runtime) → saf C# struct'a aktarım.

## Kabul
- [ ] Sıralama kararlılığı ve kapasite sınırı testleri, 0 GC

## Rapor
- **Eklenen dosyalar:** `Assets/_Project/Scripts/Simulation/MarketBoard.cs`, `Assets/_Project/Scripts/Simulation/GreedyCargoLoader.cs`, `Assets/_Project/Scripts/Runtime/CargoDefinition.cs`, `Assets/_Project/Tests/EditMode/MarketAndCargoTests.cs`. (`ShipChain.cs` değiştirilmedi.)
- **Alınan kararlar:**
  - `MarketBoard` (`Game.Simulation`): `CargoOffer` `readonly struct`, `ColonyCrisisTag`, `MarketSortColumn`; tek/çoklu sütun sıralaması önceden ayrılmış `_mergeBuffer` + `StableMergeSort` (`O(n log n)`, 0 GC, kararlı); tekli ekleme (`TryAddOffer`) aktif sıralama varsa `InsertionSort` (`O(n)`, 0 GC, kararlı).
  - `GreedyCargoLoader` (`Game.Simulation`): önceden ayrılmış `_workOffers`/`_mergeBuffer` ile tahta sırasını bozmadan azalan `Value / Mass` oranıyla sıralar; sağlam (`IsOperational && !IsUninspectedDerelict`), tipi eşleşen (`RequiredModuleKind`) ve kalan kapasitesi yeterli vagonlara doğrudan `ShipChain.LoadPayload` ile yükler (0 GC).
  - `CargoDefinition` (`Game.Runtime`, `ScriptableObject`): çalışma zamanı durumu tutmaz, `ToOffer(offerId)` ile saf C# `CargoOffer` struct'ı üretir.
  - `MarketAndCargoTests` (`Game.Tests.EditMode`): ardışık/çoklu sütun kararlılığı, tekli ekleme kararlılığı, kapasite/tip/arızalı vagon sınırları, `CargoDefinition.ToOffer` ve `Is.Not.AllocatingGCMemory()` testleri eklendi.
- **Bilinen sorunlar / Notlar:** Unity Editor projede açık olduğundan CLI Test Runner çalıştırılmadı; Unity EditMode Test Runner'da `MarketAndCargoTests` ve `BannedApiTests` yeşil onayı bekleniyor.
- **İnceleme düzeltmesi (Claude):** yüklenen teklif tahtadan çıkarılıyor (`TryRemoveOffer`); bozulmuş/kritik kayıplı vagonlar atlanıyor; iki test eklendi. Unity EditMode onayı bekliyor.
