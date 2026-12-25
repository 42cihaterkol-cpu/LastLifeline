# Görsel Stil: Ceres Outpost örneği

Hedef: fotogerçekçi değil; stilize, derinlikli, koyu uzay. Diğer istasyonlar bu örneğe göre yapılır.
Genel palet ve ölçek kuralları için: `VisualStyle_LastLifeline.md`.

## Renk
| Yer | Renk (sRGB) | Not |
| :-- | :-- | :-- |
| Uzay zemini | `#171F33` | En koyu alan; bulutsu bunun üstüne eklenir |
| Bulutsu | mavi `#296B94`, mor `#663380` | Sönük kalır, trenle yarışmaz |
| Ana gövde | `#4F4F5C` | Soğuk koyu gri |
| Kapı ve kuleler | `#85706E` | Kahve-gri |
| Peron | `#9499A6` | Orta gri |
| Kubbe ve çanak | `#CCD1DB` | İstasyonun en açık yüzeyi |
| Ceres'in kimlik ışığı | kırmızı | Şerit, kapı lambası, işaret ışığı |
| Pencere | buz beyazı | Küçük ve seyrek; istasyonu büyük gösterir |

**Sarı yasak.** Sarı yalnızca arızalı vagonlarda kullanılır; yıldız, pencere ve lamba da sarı olamaz.

## Işık
- Sahnedeki tek ana ışık değişmedi. İstasyon bu ışığın %30'unu alır, böylece kendi lambaları öne çıkar.
- Arkadan gelen mavi ışık kenarları uzaydan ayırır.
- Kırmızı şeritler çevresindeki yüzeyi de boyar. Bu, shader içinde hesaplanır; ek ışık nesnesi yoktur.
- İstasyon gölge alır ve gölge düşürür. Alt kısımlar koyulaşır.

## Parlama (bloom)
- Eşik 1.25, şiddet 0.55, yayılma 0.65; kenar karartma (vignette) 0.28.
- Yalnızca ışık kaynakları parlar. Parlaması istenen malzemenin Emission değeri 2-4 arası olur; düz yüzeylerde Emission 0 kalır.
- Ayar yeri: `Assets/Settings/SampleSceneProfile.asset`. Bu profil tüm sefer sahnesini etkiler.

## Malzeme
- Doku yok. Panel çizgisi, aşınma ve pencere `LastLifeline/Station` shader'ında hesaplanır.
- Her istasyonun malzemeleri `Resources/Stations/<istasyon>`, vagonlarınki `Materials/Wagons` klasöründedir. `Materials/Mat_*` ortak malzemeleri değişmez.
- Rota haritası da aynı bulutsuyu ve parlamayı kullanır; istasyon simgeleri ortak malzemelerle kalır, yalnızca lambaları parlar.
- Metal farkı `Metal` ve `Smoothness` ile verilir: şasi 0.85, kule 0.75, gövde ve kubbe 0.6 civarı, boyalı yüzey 0.25, lamba 0. Paneller uzayı biraz farklı açıyla yansıtır.
- Panel çizgisi ince ve soluk olur; küçük parçalarda (namlu, şasi) kapalıdır (`Panel Size` = 0). Ceres kubbeleri ve radarında merkezden açılan dilimler kullanılır.
- `Model Scale`, kameradaki `Station Scale` ile aynı olmalı (2.5).

## Vagonlar
- Yolcu penceresi buz beyazı, motor ve sinyal ışıkları buz mavisi, biyo ve kriyo tankları camgöbeğidir.
- Arızalı vagon tamamen sarı yanıp söner (`Mat_State_Malfunctioning`); bu malzemeye dokunulmaz.
- Vagonlar istasyondan daha çok ana ışık alır (%42), böylece tren öne çıkar.

## Menü (duraklatma ekranı)
- Arka plan karartılır; panel koyu lacivert gövde, ince derz çizgileri ve buz beyazı pencere sırasından oluşur.
- Kenar ve ana düğme turkuazdır; diğer düğmeler arduvaz mavisidir. Kilitli düğme soluklaşır.
- Yazılar Türkçe ve sade olur; kod adı (sınıf, fonksiyon) ekranda görünmez.

## Derinlik sırası (arkadan öne)
Bulutsu ve küçük yıldızlar → kayan yıldızlar → Ceres gezegeni → kılavuz çizgileri → istasyon → tren.

## Performans
- Mesh ve malzeme yalnızca `Awake` içinde kurulur; kare başına bellek ayrılmaz.
- Kenar yumuşatma: PC kalite ayarında MSAA 4x.
