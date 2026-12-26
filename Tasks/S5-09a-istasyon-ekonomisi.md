# S5-09a: İstasyon ekonomisi

> **Bugün:** Fiyatlar kodda değil asset'lerdedir: vagon `*ModuleDef.asset`, yakıt ve onarım `Data/Stations`, başlangıç parası `GameRules.asset`. Aşağıdaki sayılar yalnız yedek değerdir. Onarım hasarlı kokpiti de kapsar.

Model: Gemini (bitince Claude inceler)

## Mevcut durum
- Kredi/cüzdan yok. `TrySellModule` / `TryScrapModule` kredi miktarını `out` ile döndürüyor, taban değeri çağıran veriyor.
- `ShipFlightSimulation.Refuel` hazır ama hiç çağrılmıyor; istasyonda yakıt ikmali yok.
- `ReputationModel.PriceMultiplier` hazır, kullanılmıyor.

## Yapılacak (Game.Simulation, saf C#)
- `CreditWallet`: tam sayı bakiye, negatife inmez; `TrySpend`, `Earn`. Başlangıç 1000.
- `StationPriceList`: `ModuleKind` başına taban değer (alış, satış ve hurda için tek kaynak):
  BioCargo 300, Passenger 250, Freight 200, Turret 350, FuelCryo 300, Thruster 400. Kokpit yok.
- `StationServices` (hepsi yalnızca `isDocked` iken; başarısızlıkta bakiye ve zincir DEĞİŞMEZ; sonuç enum ile döner):
  - Vagon alımı: `ceil(taban * PriceMultiplier)`. Tren doluysa (`HasRoomForModule`) para alınmaz.
  - Yakıt ikmali: birim başı 2 kredi * çarpan; para yetmezse yettiği kadar doldurur.
  - Tümünü Onar: sarı arızalı her bağlı vagon 40 kredi * çarpan; para yettiği kadar, baştan sona sırayla.
  - Sat / Hurda: mevcut `TrySellModule` / `TryScrapModule` çağrılır, dönen kredi cüzdana eklenir.
- Onarım için `ShipChain`'e yalnızca tek bir küçük yöntem eklenebilir; mevcut davranış değişmez.

## Yapılacak (Game.Runtime)
- Cüzdanı `StarMapAndHudController` tutsun, HUD'da "Kredi" görünsün. Düğme/ekran YOK (S5-09b).

## Kapsam dışı
`SpareParts` ikmali, kargo teslimat ödülü, arayüz.

## Dokunma
`Game.Collections`, `MarketBoard.cs`, `GreedyCargoLoader.cs`, `ReputationModel.cs`, `GameOverRules.cs`.

## Kurallar
`.agent/rules/star-caravan.md` geçerli: LINQ ve hazır koleksiyon yok, 0 GC, Türkçe `/// <summary>` + Big-O. Commit atma.

## Kabul
- [ ] Yeni `Tests/EditMode/StationEconomyTests.cs`: yetersiz bakiye, seferde red, dolu trende alım, kısmi ikmal,
      kısmi onarım, satışın cüzdana eklenmesi
- [ ] EditMode testlerinin tamamı yeşil

## Rapor
- **Eklenen / değişen dosyalar:** `Assets/_Project/Scripts/Simulation/CreditWallet.cs`, `Assets/_Project/Scripts/Simulation/StationPriceList.cs`, `Assets/_Project/Scripts/Simulation/StationServices.cs`, `Assets/_Project/Scripts/Simulation/ShipChain.cs` (yalnızca `RepairModuleFull`), `Assets/_Project/Scripts/Runtime/StarMapAndHudController.cs`, `Assets/_Project/Tests/EditMode/StationEconomyTests.cs`.
- **Alınan kararlar:**
  - `CreditWallet` (`Game.Simulation`, O(1), 0 GC): tam sayı bakiye (varsayılan 1000), `TrySpend`/`Earn`/`CanAfford`, asla negatife inmez.
  - `StationPriceList` (`Game.Simulation`, O(1), 0 GC): `BioCargo 300`, `Passenger 250`, `Freight 200`, `Turret 350`, `FuelCryo 300`, `Thruster 400`, `Hull` hariç; yakıt `2`/birim, onarım `40`/vagon, `ScalePrice` ile `ceil(taban * PriceMultiplier)`.
  - `StationServices` (`Game.Simulation`, 0 GC): tüm işlemler `isDocked` şartlı ve `StationServiceStatus` enum döndürür (`BuyModule`, `RefuelShip` kısmi destekli, `RepairAllMalfunctioning` baştan sona kısmi destekli, `SellModule`/`ScrapModule` mevcut `TrySellModule`/`TryScrapModule` üzerinden cüzdana ekler).
  - `StarMapAndHudController` (`Game.Runtime`): `CreditWallet` eklendi, üst HUD'da `"Kredi"` gösteriliyor (düğme/ekran yok).
- **Bilinen sorunlar / Notlar:** "Dokunma" listesindeki hiçbir dosyaya dokunulmadı, commit atılmadı. Unity EditMode Test Runner'da `StationEconomyTests` ve `BannedApiTests` yeşil onayı bekleniyor.
- **İnceleme düzeltmesi (Claude):** `float` çarpan hatası yüzünden 1 kredi fazla kesilmesi giderildi; test eklendi.
