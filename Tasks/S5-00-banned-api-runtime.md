# S5-00: BannedApiTests Game.Runtime'ı da denetlesin
Model: Gemini

## Sorun
Kurallar yasaklı API denetiminin `Game.Runtime` için de çalıştığını söylüyor, ama
`Tests/EditMode/BannedApiTests.cs` içindeki `Assembly_DoesNotUseBannedApis` yalnızca
`Game.Collections` ve `Game.Simulation` için `TestCase` içeriyor.

## Yapılacak
`Game.Runtime` için denetim ekle. Runtime'da `UnityEngine` serbest olduğu için
UnityEngine yasağı bu assembly'ye uygulanmamalı; diğer yasaklar uygulanmalı.
Test assembly'si Runtime'a referans vermiyorsa gerekli asmdef referansını kontrol et.

## Kabul
- [ ] Üç assembly de denetleniyor, testler yeşil
- [ ] Runtime'da ihlal çıkarsa testi gevşetme, rapora yaz

## Rapor
- **Değişen dosyalar:** `Assets/_Project/Tests/EditMode/Game.Tests.EditMode.asmdef`, `Assets/_Project/Tests/EditMode/BannedApiTests.cs`.
- **Alınan kararlar:**
  - `Game.Tests.EditMode.asmdef` referanslarına `Game.Runtime` eklendi (dairesel bağımlılık yok).
  - `Assembly_DoesNotUseBannedApis` metodu `bool allowUnityEngine` parametresiyle güncellendi: `("Game.Collections", false)`, `("Game.Simulation", false)`, `("Game.Runtime", true)`.
  - `allowUnityEngine: true` iken yalnızca `UnityEngine` assembly/namespace denetimi atlanır; `System.Linq`, `UnityEditor`, hazır koleksiyonlar ve `List/Array/MemoryExtensions.Sort` yasakları `Game.Runtime` için tam uygulanır.
  - Öz-testlere `Scanner_AllowsUnityEngine_WhenPermitted` ve `Scanner_StillDetectsBannedApis_WhenUnityEnginePermitted` eklendi.
- **Durum / Bilinen sorunlar:** `Game.Runtime` kaynak taramasında 0 ihlal görüldü. Unity Editor projede açık olduğundan batchmode Test Runner başlatılamadı (`exit 1`); EditMode Test Runner onayı bekleniyor.
