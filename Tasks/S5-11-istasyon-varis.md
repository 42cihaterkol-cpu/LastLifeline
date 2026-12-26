# S5-11 — İstasyona varış ve acil dönüş

> **Bugün:** `K` acil dönüş ve `TryEmergencyReturn` kaldırıldı. Sefere planlı rotayla `D` / `W` tuşuyla çıkılır, "Sefere Çık" düğmesi yoktur. Tren geri giderek çıktığı istasyona dönebilir (`Voyage.TryReturn`). İstasyonların kendi modelleri vardır.

**Model:** Claude (uygulandı, tekrar yapma). **Bağımlılık:** S5-09b bitmiş ve onaylanmış olmalı (aynı dosyalar).

## Kullanıcı onayı (24.12.2026)
`K` = acil dönüş, kenetlenme varışta otomatik, ayrılış "Sefere Çık" düğmesiyle, `Backspace` kısayolu kaldırılır.
Bu onay yalnızca bu tuş değişikliği içindir; taret menzili `7m` kalır.

## Değişecek dosyalar
`StarMapAndHudController.cs`, `StationScreenController.cs` ("Sefere Çık" düğmesi), `SectorFlight.unity`, yeni istasyon prefab'ı.

## Hazır olan (Claude yazdı, değiştirme)
- `Game.Simulation/Voyage.cs`: `TryDepart()`, `Advance(mesafeFarkı)`, `TryEmergencyReturn(yakıt, bekleyenÖdül)`,
  `NearestStationNodeId`, `Remaining`, `DestinationNodeId`.
- `RoutePlan.ArriveAtNextStop()` (yalnızca `Voyage` kullanır).
- `VoyageTests.cs`.

## İş (yalnızca Game.Runtime)
1. `StarMapAndHudController` bir `Voyage` tutar. Oyun istasyonda (kenetli) başlar.
2. **Sefere çıkış:** kenetliyken "Sefere Çık" düğmesi (`TryDepart`). Rota boşsa uyarı: "Önce rota planla".
3. **İlerleme:** her karede gövdenin `CorridorDistance` farkını `voyage.Advance` içine ver. Ayrılışta referans
   değeri sıfırla. Oyun duraklatılmışken ilerleme olmaz.
4. **Varış:** `Advance` `true` dönerse gemi durur, "<istasyon adı> istasyonuna kenetlendin" yazar.
5. **`K` = Acil Durum:** yalnızca seferde çalışır, `TryEmergencyReturn` çağırır; dönen yakıt bedelini ve itibar
   cezasını uygular, gemiyi durdurur, hedef istasyonu ve cezaları ekranda gösterir. Kenetliyken `K` hiçbir şey yapmaz.
   Ekrandaki mevcut kaçış düğmesi de aynı yöntemi çağırır.
   `Backspace` kaçış kısayolu kaldırılır; HUD yardım satırı ve düğme metni `K`yi gösterir.
6. `ToggleDockedState` kaldırılır. Yeni tuş veya debug kısayolu ekleme.
7. HUD: seferde hedef istasyon, kalan mesafe ve "K: en yakın istasyon (<ad>)".
8. **İstasyon görseli:** kenetliyken sahnede basit bir istasyon prefab'ı (primitive'lerden) görünür, seferde gizlenir.

## Kurallar
- `.agent/rules/star-caravan.md` geçerli. Sıcak döngüde 0 GC (metinleri her karede yeniden üretme).
- İstasyon işlemleri yalnızca `IsDocked` iken (S5-09b kuralı).
- `Game.Simulation`, `Game.Collections` ve testlere dokunma. Commit atma, dosya silme.

## Kabul
- [ ] Rota planla → Sefere Çık → mesafe azalır → varışta otomatik kenetlenir, istasyon ekranı açılabilir.
- [ ] Yolun ilk yarısında `K` kalkış istasyonuna, ikinci yarısında hedefe kenetler.
- [ ] Seferde istasyon ekranı açılmaz; kenetliyken `K` etkisizdir.
- [ ] EditMode testleri yeşil.

## Rapor

Claude uyguladı. Ek: `ShipController.SetDocked`, `CorridorDefenseController.SetSafeZone`, `StationBackdrop.cs` (istasyon koddan üretilir, sahne değişmedi). "Sefere Çık" HUD düğmesidir. Unity derlemesi ve Play denemesi bekliyor.
