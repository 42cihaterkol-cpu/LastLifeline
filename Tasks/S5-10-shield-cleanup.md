# S5-10: Eski Shield kalıntıları ve eksik varlıklar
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
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
