# S5-09b: İstasyon arayüzü ve görsel bağlar
Model: Gemini

## Yapılacak (yalnızca Game.Runtime, oyun hesabı yok)
- İstasyonda: Taktiksel Diz, Ters Çevir, Sat/Hurda, Auto-Load, vagon alımı, yakıt ikmali, Tümünü Onar düğmeleri; pazar tablosu.
- Hesaplar S5-09a `StationServices` üzerinden yapılır. Önce S5-09a ve S5-10 bitmeli (vagon tanım varlıkları eksik).
- `7m` taret menzil halkaları ve FuelCryo–BioCargo bağ çizgileri (yalnızca `IsDocked`).
- `Update` içinde `new` ve string birleştirme yok.

Not: `ApplyTacticalOrder()` ve `ReverseModules()` istasyon şartını kendisi denetlemez; düğmeler yalnızca `IsDocked` iken çağırmalı.

## Dikkat (S5-09a incelemesi)
`StationServices.BuyModule` vagonu yalnızca simülasyona ekler. Görsel prefab ve yakıt kapasitesi eşitlemesi için `ShipChainController` `ModuleAttached` olayına bağlanmalı veya alım onun üzerinden yapılmalı.

## Kabul
- [ ] Play Mode'da elle deneme, Profiler kaydı

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
