# S5-09: İstasyon arayüzü ve görsel bağlar
Model: Gemini

## Yapılacak (yalnızca Game.Runtime, oyun hesabı yok)
- İstasyonda: Taktiksel Diz, Ters Çevir, Sat/Hurda, Auto-Load düğmeleri; pazar tablosu.
- `7m` taret menzil halkaları ve FuelCryo–BioCargo bağ çizgileri (yalnızca `IsDocked`).
- `Update` içinde `new` ve string birleştirme yok.

Not: `ApplyTacticalOrder()` ve `ReverseModules()` istasyon şartını kendisi denetlemez; düğmeler yalnızca `IsDocked` iken çağırmalı.

## Kabul
- [ ] Play Mode'da elle deneme, Profiler kaydı

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
