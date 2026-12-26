# S5-08: İtibar çarpanı ve yakıt 0 Game Over

> **Bugün:** İtibar etkisizdir, çarpanlar hep `1`. Acil kaçış kaldırıldı. Yakıt bitince önce tanker (`FuelRescue`), kokpitin canı bitince yardım gemisi (`HullRescue`) sorulur; oyun reddedilince biter.

Model: Gemini (bitince Claude inceler)

## Mevcut durum
- İtibar `StarMapAndHudController` içinde `_reputation` (başlangıç 100); acil kaçış cezası orada düşülüyor.
- Yakıt `ShipFlightState.Fuel`; `IsOutOfFuel` hazır ama hiçbir yerde kullanılmıyor.

## Yapılacak (Game.Simulation, saf C#)
- `ReputationModel`: değer 0..100'e sınırlı; `ApplyPenalty`, `Add`.
  - `RewardMultiplier = 0.75 + 0.5 * (itibar / 100)` (0.75 .. 1.25)
  - `PriceMultiplier = 1.5 - 0.5 * (itibar / 100)` (1.5 .. 1.0; düşük itibar zam yapar)
- `GameOverRules.IsStranded(isDocked, fuel)`: yalnızca seferde (`!isDocked`) ve `fuel <= 0` iken `true`.

## Yapılacak (Game.Runtime, ince katman)
- `StarMapAndHudController` `ReputationModel` kullansın; HUD ödülü `ödül * RewardMultiplier` olarak göstersin.
- Game Over bir kez tetiklensin: uçuş girdisi dursun, ekranda "GAME OVER - Yakit tukendi" yazsın,
  `Enter` sahneyi yeniden yüklesin.
- Acil kaçışın yakıt bedeli depoyu sıfırlayıp gemiyi istasyona kenetlerse Game Over OLMAZ.

## Kapsam dışı
- Acil Çekici Hizmeti ve kredi/iflas sistemi YOK (GDD bölüm 4'te var, Sprint 6 sonrasına bırakıldı).
- İstasyon fiyatı henüz yok: `PriceMultiplier` yalnızca hazır dursun, S5-09 kullanacak.

## Dokunma
`ShipChain.cs`, `Game.Collections`, `MarketBoard.cs`, `GreedyCargoLoader.cs`.

## Kurallar
`.agent/rules/star-caravan.md` geçerli: LINQ ve hazır koleksiyon yok, `Update` içinde 0 GC, Türkçe `/// <summary>` + Big-O.
Commit atma.

## Kabul
- [ ] Yeni `Tests/EditMode/ReputationAndGameOverTests.cs`: çarpan uç değerleri (0, 100), sınırlama, Game Over dört durumu
      (istasyonda/seferde x yakıt var/yok)
- [ ] EditMode testlerinin tamamı yeşil

## Rapor
- **Eklenen / değişen dosyalar:** `Assets/_Project/Scripts/Simulation/ReputationModel.cs`, `Assets/_Project/Scripts/Simulation/GameOverRules.cs`, `Assets/_Project/Scripts/Runtime/ShipController.cs`, `Assets/_Project/Scripts/Runtime/StarMapAndHudController.cs`, `Assets/_Project/Tests/EditMode/ReputationAndGameOverTests.cs`.
- **Alınan kararlar:**
  - `ReputationModel` (`Game.Simulation`, saf C#, O(1), 0 GC): `[0, 100]` sınırlı; `ApplyPenalty`, `Add`, `RewardMultiplier` (`0.75..1.25`), `PriceMultiplier` (`1.5..1.0`), `CalculateReward`/`CalculatePrice`.
  - `GameOverRules.IsStranded(isDocked, fuel)` (`Game.Simulation`, O(1), 0 GC): yalnızca `!isDocked && fuel <= 0f` iken `true`; acil kaçış sonrası istasyona kenetli ve yakıt 0 iken Game Over tetiklenmez.
  - `ShipController.SetInputLocked(bool)` ile Game Over'da uçuş girdisi durdurulur; `StarMapAndHudController` ödülü `EffectivePendingReward` (`ödül * RewardMultiplier`) olarak gösterir, Game Over bir kez tetiklenir, `"GAME OVER - Yakit tukendi"` yazar ve `Enter` aktif sahneyi yeniden yükler.
  - `ReputationAndGameOverTests` (`Game.Tests.EditMode`): 0/50/100 uç değerler, clamp, negatif argüman exception, 4+ `IsStranded` durumu ve `Is.Not.AllocatingGCMemory()` testleri eklendi.
- **Bilinen sorunlar / Notlar:** "Dokunma" listesindeki hiçbir dosyaya dokunulmadı, commit atılmadı. Unity Editor açık olduğundan EditMode Test Runner yeşil onayı bekleniyor.
- **İnceleme düzeltmesi (Claude):** Game Over sonrası acil kaçış düğmesi gizlendi ve `ExecuteEmergencyEscape` engellendi.
