# LAST LIFELINE — Görsel Stil ve Varlık Üretim Rehberi

> *"Every module is a promise. Every shortcut is a gamble."*

Bu doküman; **Last Lifeline** için Unity 6 LTS (URP `17.6.0`) ve Blender 5.1 (`bpy` blockout + manuel vitrin parlatma) süreçlerinde bağlayıcı görsel stil, eksen/ölçek sözleşmesi, renk/malzeme paleti ve iş bölümü kurallarını tanımlar.

---

## 1. Sanat Yönü: Stilize NASA-Punk / Ağır Endüstriyel
- **Görsel Dil:** Temiz pahlı (chamfered/beveled) endüstriyel bloklar, mat kırık beyaz ana zırh panelleri, sıcak açık gri ikincil plakalar, koyu arduvaz-çelik alt şasi ve mekanik uç kenetlenme çeneleri. Gürültülü mikro greeble yerine uzaktan tek bakışta okunan güçlü silüetler hedeflenir.
- **Okunabilirlik Önceliği:** Kamera 45° izometrik açıdan baktığı için vagon türleri üstten/çaprazdan hem **silüet** hem **renk vurgusu** ile anında ayrışmalıdır. Koyu arduvaz-mavi uzay zemininden koparmak için tüm yüzeylerde yumuşak **kenar ışığı (rim light)** kullanılır.

### Kesin Renk Kuralı: Geniş Parlak Sarı Panel Yasağı
- **Parlak sarı / kehribar (`#F7C61A`) yalnızca `<= %30` "Sarı Arızalı" (`Malfunctioning`) durumuna ayrılmıştır** (yanıp sönen emisyonlu `Mat_State_Malfunctioning.mat`).
- Ana gövde, vagon veya istasyon panellerinde geniş parlak sarı/kehribar şerit kullanımı **YASAKTIR**. İstasyon ve kargo aksanları **muted endüstriyel turuncu (`#C96A2B`)**, **tıbbi/buz camgöbeği (`#24B8C9`)** veya **koyu arduvaz (`#2B323C`)** tonlarına çekilir.

---

## 2. Eksen ve Ölçek Sözleşmesi (Unity ↔ Blender 5.1)

| Kural | Değer | Gerekçe |
| :--- | :--- | :--- |
| **Dünya Koridor İlerleme Yönü** | `+X` (`corridorHeadingDegrees = 90°`) | Mekiğin yatay koridor ekseni. |
| **Prefab Lokal İleri Ekseni** | **`+Z`** (`Y = +90°` dönüşü uygulanır) | `ShipController`, `ModuleView` ve `Projectile_Base` (`LookRotation`) lokal `+Z` ileri varsayar. Blender export'unda burun Unity `+Z`'ye bakmalıdır. |
| **Vagon Aralığı (`spacing`)** | `2.5m` | Tüm `ModuleDefinition` varlıklarında sabit merkez-merkez mesafe. |
| **Vagon Boyu (`Z` Uzunluğu)** | **`1.8m – 2.1m`** | `2.5m` aralık içinde `0.4–0.7m` kuplaj çenesi payı bırakır; iç içe geçmeyi önler. |
| **Vagon Genişliği (`X`) / Yüksekliği (`Y`)** | `W: 1.0m – 1.3m`, `H: 0.8m – 1.2m` | İzometrik 45° kadrajda kalın ve okunabilir tren profili. |
| **Kök Pivot** | `(0, 0, 0)` (merkez hizalı) | `Module_Base` ve yeni prefab'larda kök ofseti sıfır tutulur. |

---

## 3. Kesinleşen 7 Vagon Silüeti ve 2 İstasyon Arketipi

### 7 Vagon Tipi (`ModuleKind`)
1. **`Hull` (Kokpit / Head):** Eğimli zırhlı lokomotif burnu, koyu camlı üst köprü, mat kırık beyaz ana gövde, yan manevra nozülleri (`L ≈ 2.1m`).
2. **`BioCargo` (Biyo-Kargo):** Kırık beyaz çerçeve içinde tıbbi/buz camgöbeği (`#24B8C9`) aydınlatmalı silindirik/kapsül biyo-tanklar.
3. **`Passenger` (Yolcu):** Uzun yan pencere şeridi boyunca yumuşak sıcak iç cam ışığı (`#F2C98A`, sarı arızayla karışmayan sıcak krem-kehribar cam) ve yuvarlatılmış üst kabin.
4. **`Freight` (Ağır Yük):** Koyu şasi üzerine oturan kilitli ağır sanayi konteynerleri, **muted endüstriyel turuncu (`#C96A2B`)** şeritler ve yedek parça sandıkları.
5. **`Turret` (Taret):** Alçak koyu arduvaz-çelik kaide, üstte yüksek kontrastlı döner çift namlu tareti ve muted turuncu hedefleme aksanı.
6. **`FuelCryo` (Yakıt / Kriyo):** Soğutma kanatçıklı yatay kriyo basınç tankları, buz camgöbeği boru hatları ve koyu çelik kelepçeler.
7. **`Thruster` (İtki / Motor):** Arkaya doğru açılan çift ağır itici çanı, çelik ısı kalkanı ve parlak buz-mavi egzoz çekirdeği (`#5CE1FF`).

### 2 İstasyon Arketipi
1. **Yan İskeleli Uzun Gövde + Üç Kollu Merkez (Ana Sektör İstasyonu):** Uzun prizmatik kırık beyaz/sıcak gri gövde, bir uçta 3 kollu radyal enerji/iletişim göbeği; referanstaki sarı şeritler yerine **muted turuncu / tıbbi camgöbeği / koyu arduvaz** kimlik şeritleri.
2. **Arkası Açık U-Kanal Kuru Rıhtım (Bakım / İleri Karakol İstasyonu):** Trenin yatay `+X` koridorundan doğrudan içine yanaşabildiği, iki paralel ağır koyu arduvaz-çelik iskele kolundan oluşan açık uçlu U-kanal kuru rıhtım.

---

## 4. Ortak Renk Paleti & SRP Batcher Uyumlu Materyal Seti

- **Kaynak Varlıklar:** [VisualPalette.asset](file:///c:/Users/42cih/IronCaravan/Assets/_Project/Data/VisualPalette.asset) (`VisualPaletteConfig`), [LastLifelineLitRim.shader](file:///c:/Users/42cih/IronCaravan/Assets/_Project/Shaders/LastLifelineLitRim.shader) ve `Assets/_Project/Materials/` altındaki paylaşımlı materyaller.
- **Performans & Zero-GC Kuralı:** `Update`/`LateUpdate` içinde `new Material(...)` yasaktır; `ModuleView` yalnızca `Awake` içinde alt `Renderer[]` dizisini önbellekler ve durum geçişlerini (Aktif / Sarı Arızalı / Kopuk / Enkaz) önceden hazırlanmış paylaşımlı materyal referanslarıyla (SRP Batcher uyumlu, 0 GC) uygular.

| Materyal | Kullanım | Temel Ton |
| :--- | :--- | :--- |
| `Mat_Hull_OffWhite.mat` | Ana gövde zırhı | `#E4E6E8` (mat kırık beyaz) |
| `Mat_Panel_WarmGrey.mat` | İkincil paneller & istasyon gövdesi | `#AEB2B6` (sıcak açık gri) |
| `Mat_Chassis_DarkSlate.mat` | Alt şasi & `%20` uç kenetlenme çeneleri | `#2B323C` (koyu arduvaz/çelik) |
| `Mat_BioCryo_Cyan.mat` | `BioCargo` & `FuelCryo` tank vurgusu | `#24B8C9` (tıbbi/buz camgöbeği) |
| `Mat_Freight_MutedOrange.mat` | `Freight` konteynerleri & istasyon şeridi | `#C96A2B` (muted endüstriyel turuncu) |
| `Mat_Passenger_WarmWindow.mat` | `Passenger` kabin cam ışığı | `#F2C98A` (sıcak iç cam ışığı) |
| `Mat_Turret_DarkAccent.mat` | `Turret` gövde/namlu | `#353D48` (yüksek kontrast koyu çelik) |
| `Mat_Thruster_Exhaust.mat` | `Thruster` egzoz çekirdeği | `#5CE1FF` (parlak buz-mavi emisyon) |
| `Mat_State_Malfunctioning.mat` | **Yalnızca `<= %30` Sarı Arıza** | `#F7C61A` (yanıp sönen emisyon) |
| `Mat_State_Detached.mat` | Kopuk / sürüklenen vagon | `#C95632` (bakır-turuncu uyarı) |
| `Mat_State_Derelict.mat` | Gizli enkaz (`Salvage`) | `#7F8896` (soluk arduvaz-gri) |
| Uzay / Harita Arka Planı | `Main Camera` Solid Color & StarMap | `#0C1320` / `#0A101C` (koyu arduvaz-mavi) |

---

## 5. Hibrit İş Bölümü ve Sprint 5–6 Takvim Eşleşmesi

- **Antigravity:** Renk/materyal paleti, URP `LastLifelineLitRim` shader, `Tools/Blender/*.py` parametrik blockout scriptleri, Unity prefab/sahne entegrasyonu, `ModuleView` ve HUD/UI bağlantıları.
- **Kullanıcı (Blender 5.1):** Vitrin (hero) silüet parlatma, manuel bevel/pah, detay ekleme ve UV düzenleme.
- **Takvim Eşleşmesi:**
  - **Sprint 5 Öncesi (Adım 1 — Aktif):** Görsel stil dokümanı, `VisualPalette.asset`, paylaşımlı URP materyaller + rim shader, çok-renderer `ModuleView`, `SectorFlight` koyu uzay arka plan & ışık dengesi.
  - **Sprint 5:** Galaktik Pazar, 4 sıralama, `Taktiksel Diz`, `Sell / Scrap`, `HasPayload`, `MaxChainLength = 12`, istasyon `7m` taret halkaları & `FuelCryo–BioCargo` bağları + Blender vagon blockout entegrasyonu.
  - **Sprint 6:** `BlackBoxRecorder` + Zaman Pusulası (`Z` ile geri sarma), `EventScheduler`, `RoutePlanner` (BFS + Dijkstra + Top-5) + **Adım 2 `StarMap` UI**, **en fazla 2 gemilik baskın** (ekran dışı gösterge yok) ve **`Salvage` enkaz görsel/UI cilası**.
