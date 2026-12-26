# LAST LIFELINE — Görsel Stil ve Varlık Üretim Rehberi

> *"Every module is a promise. Every shortcut is a gamble."*

Bu doküman; **Last Lifeline** için Unity 6 LTS (URP `17.6.0`) ve Blender 5.1 (`bpy` blockout + manuel vitrin parlatma) süreçlerinde bağlayıcı görsel stil, eksen/ölçek sözleşmesi, renk/malzeme paleti ve iş bölümü kurallarını tanımlar.

---

## 1. Sanat Yönü: Stilize NASA-Punk / Ağır Endüstriyel
- **Görsel Dil:** Temiz pahlı (chamfered/beveled) endüstriyel bloklar, mat kırık beyaz ana zırh panelleri, sıcak açık gri ikincil plakalar, koyu arduvaz-çelik alt şasi ve mekanik uç kenetlenme çeneleri. Gürültülü mikro greeble yerine uzaktan tek bakışta okunan güçlü silüetler hedeflenir.
- **Okunabilirlik Önceliği:** Kamera 45° izometrik açıdan baktığı için vagon türleri üstten/çaprazdan hem **silüet** hem **renk vurgusu** ile ayrışmalıdır. Trenin zeminden kopması için vagonlarda ve istasyonlarda arkadan gelen mavi **kenar ışığı** kullanılır (`LastLifelineStation.shader`).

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

## 3. Kesinleşen 7 Vagon Silüeti ve 6 İstasyon

### 7 Vagon Tipi (`ModuleKind`)
1. **`Hull` (Kokpit / Head):** Eğimli zırhlı lokomotif burnu, koyu camlı üst köprü, mat kırık beyaz ana gövde, yan manevra nozülleri (`L ≈ 2.1m`).
2. **`BioCargo` (Biyo-Kargo):** Kırık beyaz çerçeve içinde tıbbi/buz camgöbeği (`#24B8C9`) aydınlatmalı silindirik/kapsül biyo-tanklar.
3. **`Passenger` (Yolcu):** Uzun yan pencere şeridi boyunca **buz beyazı** ışık (`Wagon_Passenger_WarmWindow.mat`; adındaki "Warm" eskiden kalmadır, sarıyla karışmasın diye renk değişti) ve yuvarlatılmış üst kabin.
4. **`Freight` (Ağır Yük):** Koyu şasi üzerine oturan kilitli ağır sanayi konteynerleri, **muted endüstriyel turuncu (`#C96A2B`)** şeritler ve yedek parça sandıkları.
5. **`Turret` (Taret):** Alçak koyu arduvaz-çelik kaide, üstte yüksek kontrastlı döner çift namlu tareti ve muted turuncu hedefleme aksanı.
6. **`FuelCryo` (Yakıt / Kriyo):** Soğutma kanatçıklı yatay kriyo basınç tankları, buz camgöbeği boru hatları ve koyu çelik kelepçeler.
7. **`Thruster` (İtki / Motor):** Arkaya doğru açılan çift ağır itici çanı, çelik ısı kalkanı ve parlak buz-mavi egzoz çekirdeği (`#5CE1FF`).

### 6 İstasyon
Her istasyonun kendi modeli (`Resources/Stations`) ve kendi malzeme klasörü vardır; hangisinin hangi istasyona ait olduğu `StationBackdrop.cs` içindedir. Renk, ışık ve malzeme kuralları: [gorsel-stil.md](gorsel-stil.md).

---

## 4. Ortak Renk Paleti & SRP Batcher Uyumlu Materyal Seti

- **Kaynak Varlıklar:** [VisualPalette.asset](file:///c:/Users/42cih/IronCaravan/Assets/_Project/Data/VisualPalette.asset) (`VisualPaletteConfig`), [LastLifelineLitRim.shader](file:///c:/Users/42cih/IronCaravan/Assets/_Project/Shaders/LastLifelineLitRim.shader) ve `Assets/_Project/Materials/` altındaki paylaşımlı materyaller.
- **Performans & Zero-GC Kuralı:** `Update`/`LateUpdate` içinde `new Material(...)` yasaktır; `ModuleView` yalnızca `Awake` içinde alt `Renderer[]` dizisini önbellekler ve durum geçişlerini (Aktif / Sarı Arızalı / Kopuk / Enkaz) önceden hazırlanmış paylaşımlı materyal referanslarıyla (SRP Batcher uyumlu, 0 GC) uygular.

Vagonlar bu tonların `Materials/Wagons/Wagon_*` sürümlerini kullanır (`LastLifelineStation.shader`). Aşağıdaki `Mat_*` malzemeleri ortak palettir ve değiştirilmez.

| Materyal | Kullanım | Temel Ton |
| :--- | :--- | :--- |
| `Mat_Hull_OffWhite.mat` | Ana gövde zırhı | `#E4E6E8` (mat kırık beyaz) |
| `Mat_Panel_WarmGrey.mat` | İkincil paneller & istasyon gövdesi | `#AEB2B6` (sıcak açık gri) |
| `Mat_Chassis_DarkSlate.mat` | Alt şasi & `%20` uç kenetlenme çeneleri | `#2B323C` (koyu arduvaz/çelik) |
| `Mat_BioCryo_Cyan.mat` | `BioCargo` & `FuelCryo` tank vurgusu | `#24B8C9` (tıbbi/buz camgöbeği) |
| `Mat_Freight_MutedOrange.mat` | `Freight` konteynerleri & istasyon şeridi | `#C96A2B` (muted endüstriyel turuncu) |
| `Mat_Passenger_WarmWindow.mat` | Eski sıcak pencere tonu; yolcu vagonu artık `Wagons/Wagon_Passenger_WarmWindow.mat` (buz beyazı) kullanır | `#F2C98A` |
| `Mat_Turret_DarkAccent.mat` | `Turret` gövde/namlu | `#353D48` (yüksek kontrast koyu çelik) |
| `Mat_Thruster_Exhaust.mat` | `Thruster` egzoz çekirdeği | `#5CE1FF` (parlak buz-mavi emisyon) |
| `Mat_State_Malfunctioning.mat` | **Yalnızca `<= %30` Sarı Arıza** | `#F7C61A` (yanıp sönen emisyon) |
| `Mat_State_Detached.mat` | Kopuk / sürüklenen vagon | `#C95632` (bakır-turuncu uyarı) |
| `Mat_State_Derelict.mat` | Gizli enkaz (`Salvage`) | `#7F8896` (soluk arduvaz-gri) |
| Paletteki arka plan renkleri | `spaceBackgroundColor` / `starMapBackgroundColor`; üstlerine bulutsu gelir (`gorsel-stil.md`) | `#0C1320` / `#0A101C` |

---

## 5. Mini harita ve hikâye pencereleri

**Mini harita (`MiniMapPanel`)**
- Yeri sol üst köşedir. Vagon çubuğu oraya kadar uzarsa çubuğun altına iner.
- Zemin koyu lacivert, çerçeve ve hatlar camgöbeğidir; zeminde küçük soluk yıldızlar vardır. **Sarı yoktur.**
- Güvenli hat düz, kestirme kesikli, seçili rota kalın ve parlaktır.
- İstasyon kare işaret ve kısa addır; gidilen istasyon daha büyük ve parlaktır. Kilitli istasyon soluk `?`'dir.
- Gemi, turkuaz çerçeveli beyaz baklava işaretidir.

| Öğe | Renk (R, G, B, saydamlık) |
| :--- | :--- |
| Zemin | 0.03, 0.05, 0.11, 0.94 |
| Güvenli hat | 0.25, 0.82, 0.88, 0.45 |
| Kestirme | 0.25, 0.82, 0.88, 0.28 |
| Seçili rota | 0.45, 0.95, 1.00, 1.00 |

Büyük rota haritasının renkleri ayrıdır: güvenli hat yeşil, kestirme kesikli kırmızı, fırtınalı hat turuncudur.

**Hikâye pencereleri (`IntroScreen`, `StoryNoteScreen`)**
- Duraklatma menüsüyle aynı pencereyi kullanır (`MenuWindow`): karartılmış arka plan, ortada lacivert panel, turkuaz başlık ve tek turkuaz düğme.
- Enkaz kaydında üstteki cümle soluk, kaydın kendisi kırık beyazdır.

---

## 6. Modeller nerede

- Vagon modelleri: `Assets/_Project/Models/Wagon_*.fbx`
- İstasyon, asteroit, korsan, kapalı enkaz ve rota haritası modelleri: `Assets/_Project/Resources/`
- Blender kaynakları ve üretim scriptleri: `Tools/Blender/`
- Vagon modellerini prefab'lara bağlayan editör aracı: `Assets/_Project/Editor/WagonModelSetup.cs`
