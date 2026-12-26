# S5-10: Eski Shield kalıntıları ve eksik varlıklar

> **Bugün:** Bu görev bitti; kokpit dışındaki 6 vagonun prefab'ı ve veri dosyası vardır (kokpitinki `Ship_Hull.prefab` ve `DefaultShipFlightConfig.asset`); `Shield` yoktur.

Model: Gemini

## Durum
7 vagon tipinde kalkan yok, ama `Prefabs/Module_Shield.prefab` ve `Data/ShieldModuleDef.asset` duruyor.
Passenger, Freight, FuelCryo, Thruster için prefab/tanım dosyası görünmüyor.

## Yapılacak
- Önce Shield varlıklarının sahne/prefab referanslarını listele. Silmeden önce Cihat'a sor.
- Eksik vagon prefab variant'ları (`Module_Base` tabanlı) ve `ModuleDefinition` varlıkları.
- `StationDefinition` ve `WaveDefinition` ScriptableObject sınıfları.

## Kabul
- [ ] Unity Console'da eksik referans yok

## Rapor
- **Eklenen dosyalar:** `StationDefinition.cs`, `WaveDefinition.cs` (`Game.Runtime`); `Module_Passenger/Freight/FuelCryo/Thruster.prefab` (+ `.meta`, `Module_Base` variant); `Passenger/Freight/FuelCryo/ThrusterModuleDef.asset` (+ `.meta`).
- **Değişen dosya:** `Assets/_Project/Prefabs/Ship_Hull.prefab` (`insertableModule` referansı `ShieldModuleDef` yerine `FuelCryoModuleDef.asset`'e yönlendirildi).
- **Silinen dosyalar (onaylı):** `Module_Shield.prefab` (+ `.meta`) ve `ShieldModuleDef.asset` (+ `.meta`).
- **Alınan kararlar:** Prefab Variant'larda `Module_Base` tabanlı deterministik `PrefabInstance` ID'si korundu (`fileID: 7926985408254422544`) ve her yeni asset'e benzersiz `.meta` GUID'i verildi. Silme sonrası `Assets/_Project` taramasında 0 `Shield` / kırık GUID referansı kaldı.
- **Bilinen sorunlar / Notlar:** Commit atılmadı; Unity Editor'da yenileme (reimport) sonrası Console'da eksik referans olmadığı ve EditMode testlerinin yeşil olduğu doğrulanmalıdır.
