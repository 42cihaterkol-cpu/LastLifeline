# Last Lifeline: dikey kesit (Sprint 1-6) ve son eklemeler

## Oyunun özeti

Last Lifeline, Unity 6 ile yapılmış 3D izometrik bir uzay lojistiği ve hayatta kalma oyunudur. Dersteki "Iron Caravan" mekaniklerini uzaya taşır: lokomotif yerine kokpit, ray yerine uzay hattı, haydut yerine korsan var. Uzay temasını hoca onayladı.

Oyuncu istasyondan yük ve yolcu alır, rotasını seçer, yolda treni asteroit ve korsanlardan korur, yükü hedefine götürür. Yeni hatlar satın alarak kilitli istasyonları açar. Yolda bulduğu enkazlardan kaybolan kardeşi Ege'nin kayıtları çıkar.

Dört görev bitince oyun kazanılır:
1. Kilitli istasyonları aç.
2. Her istasyona yük teslim et.
3. Teslimatlardan para kazan.
4. Enkaz bul ve istasyona ulaştır.

**Mimari:** `Game.Collections` ← `Game.Simulation` ← `Game.Runtime`. İlk ikisi saf C#'tır (`noEngineReferences: true`). Fiyat, süre ve metinler `ScriptableObject` asset'lerindedir.

## Son eklenenler

### Gezen güneş fırtınası
- Fırtına sabit bir hat değil, rota haritasında yavaşça gezen kızıl bir alandır. Bir süre sonra kaybolur, başka yerde yeniden belirir.
- Tren alanın içindeyken fırtına başlar: büyük uyarı, hafif titreme, cızırtı ve arkada kızıl dalgalar. Asteroitler sıklaşır. Alan çekilince biter.
- Önerilen Rota fırtınalı hattı çok pahalı sayar. Alan, açık istasyonlar arasındaki bütün temiz yolları kapatacak bir yere giremez.
- Geri sarma (`Z`) fırtınanın yerini ve hedefini de geri alır.
- Kod: `StormField`, `StormShow`, `EventScheduler.cs` (`WorldEvents`), `StormView`, `StormMapView`

### Tek parça uzay gemisi ve yeni gemiler
- Bütün modüller aynı gövde kesitini paylaşır. Aralarını kenetlenme bağlantısı kapatır; kopan yerde bağlantı görünmez.
- Yakıt gemisinin ve tamir gemisinin kendi modelleri var (`Rescue_Tanker`, `Rescue_Repair`).
- Korsanlarda iki gemi tipi var: ağır akıncı ve hızlı avcı (`LL_Enemy_Raider`, `LL_Enemy_Hunter`).
- Yardım gemileri gelirken istasyonun içinden geçmeyen yanı seçer (`SideLane`).

### Tamir ve yakıt
- **Robot kollu tamir:** Yolda `R` ile vagon tamirinde gemi gelir, iki kolu vagonu tutar, kaynak yapar, bitince turkuaz halka çıkar. İstasyonda yalnız halka çıkar. Süre ve kit harcaması değişmedi. Kod: `RepairVisit`, `TwoBoneArm`, `RepairArm`
- **Yakıt borusu:** Tankerin borusu kokpite uzanır; depo yalnız boru bağlıyken dolar. Kod: `FuelHoseCurve`, `FuelHose`
- **Tek vagon onarımı:** Vagon Bakım ekranında her arızalı vagonun kendi ONAR düğmesi var. Onarılan satır kısa süre turkuaz yanıp söner. Kod: `StationServices.RepairModule`, `RepairFlash`

### Başlangıç ve kademeli gelir
- Oyun üç parçayla başlar: kokpit, taret ve Ceres'e yüklü bir yük vagonu.
- Teslim ücreti %60'tan başlar, tren büyüdükçe ve görevler ilerledikçe %100'e çıkar. Ücret hiç düşmez.
- Yolun tehlikesi de aynı kademeyle artar, ama trenin o anki boyuna bakar: tren küçülürse kolaylaşır.
- Yük taşıyacak vagonu ve parası kalmayan oyuncuya istasyon bedava onarım ya da yük vagonu verir.
- Kod: `JourneyGrowth`, `GrowthTuning`, `StationAid`

### Rota ekranı
- Solda Kestirme Rota, Güvenli Rota, Geri Al ve Son İstasyonu Değiştir düğmeleri; altta rota bilgisi ve renk açıklaması var.
- Rota seçilince ekranda kısa süre "ROTA SEÇİLDİ" ve seçilen rotanın türü yazar.

### Efekt ve ses
- Patlama halkası, saçılan parçalar ve hıza göre uzayan itici alevi. Patlamalar ve parçalar havuzdan gelir.
- Uzaktaki olaylar daha kısık duyulur.
- ESC menüsünde ses %10'luk adımlarla ayarlanır ya da kapatılır; ayar oyun kapanınca da saklanır.

## Sprintler

### Sprint 1: İskelet ve temel uçuş
- `ArrayStack<T>`, `RingQueue<T>`
- Yatay koridor uçuşu (`ShipFlightSimulation`), yasaklı API denetimi (`BannedApiTests`)

### Sprint 2: Vagon zinciri
- `DoublyLinkedList<T>`: `SplitAfter`, `Concat`, `Reverse`
- Araya vagon ekleme, kopma ve yeniden kenetlenme (`ShipChain`)

### Sprint 3: İstasyon ve sinyal akışı
- `ObjectPool<T>`, iptal bayraklı peron sırası (`DockQueue`)
- Sırayla gelen telgraf mesajları (`RadioSignalChannel`)

### Sprint 4: Rota editörü ve ekranlar
- Command deseniyle geri al / yinele (`RouteEditHistory`), ekran yığını (`UIScreenStack`)
- Yıldız haritası, asteroit yağmuru, taret savunması, üç aşamalı hasar

### Sprint 5: Pazar ve kargo
- `InsertionSort`, `StableMergeSort`, `HybridQuickSort`, bağlı listede `SortInPlace`
- Pazar tablosu, Otomatik Yükle, Taktiksel Diz, vagon alma ve satma

### Sprint 6: Dikey kesit
- `Deque<T>`, `MinHeap<TItem, TPriority>`, `RoutePlanner` (BFS + Dijkstra + en iyi 5)
- Zaman Pusulası (`Z`), VIP yolcu, güneş fırtınası, korsan baskını, liderlik tablosu

### Sprintlerden sonra
- Kuralların `MonoBehaviour`'dan saf C#'a, sayıların asset'lere taşınması
- Hat satın alma ve kilitli istasyonlar, toplu baskın
- Acil yakıt tankeri, acil yardım gemisi, çıkış istasyonuna geri dönüş
- Hikâye girişi, enkaz kayıtları, dördüncü görev, mini harita
- Yukarıdaki "Son eklenenler"

## Test sonuçları

Unity Test Runner'da çalıştırıldı:

| Test | Sayı | Sonuç |
| :--- | :--- | :--- |
| EditMode | 1278 | Hepsi geçti |
| PlayMode | 50 | Hepsi geçti |

Sunumdaki hedeflerin testleri:

| Hedef | Test |
| :--- | :--- |
| Sarma ve büyüme sırayı korur | `RingQueueTests.Enqueue_AfterWrap_GrowKeepsOrder` |
| 200 adım geri alma haritayı ilk hâline döndürür | `RouteEditHistoryTests` |
| 500 kayıt, 4 MB altı | `BlackBoxRecorderTests` |
| 200 istasyon / 600 hatta arama 1 ms altı (fırtınasız) | `RoutePlannerTests` |
| 10.000 satır sıralama | `SortTests`, `LeaderboardTests` |
| Yasaklı koleksiyon ve sıralama çağrısı yok | `BannedApiTests` |
| Ölçülen uçuşlarda scriptlerin `Update`, `FixedUpdate`, `LateUpdate` çağrıları bellek ayırmaz | `FlightGcAllocTests`, `StormPlayTests` (PlayMode) |

Son eklenenlerin başlıca testleri:

| Konu | Test |
| :--- | :--- |
| Fırtına alanı, temiz yol, geri sarma | `StormFieldTests`, `StormPlayTests` |
| Robot kol, tamir gemisi, kenetlenme bağlantısı | `TwoBoneArmTests`, `RepairVisitTests`, `WagonGapTests`, `RepairAndBellowsPlayTests` |
| Yakıt borusu ve rota seçimi | `FuelHoseCurveTests`, `RouteNoticeTests`, `RouteAndTankerPlayTests` |
| Gemilerin ve enkazların istasyona girmemesi | `SideLaneTests`, `SideLanePlayTests` |
| Başlangıç, kademe, istasyon yardımı, ses ayarı | `StartEconomyTests`, `JourneyGrowthTests`, `StationAidTests`, `SoundSettingsTests`, `StartTrainPlayTests` |

## Big-O notları

n = eleman, V = istasyon, E = hat, k = saklanan sonuç, t = taret.

**Kendi veri yapılarımız**

| Yapı | Zaman | Ek alan |
| :--- | :--- | :--- |
| `ArrayStack` | `Push` amortize O(1), `Pop` ve `Peek` O(1) | O(n) |
| `RingQueue` | `Enqueue`, `Dequeue` amortize O(1) | O(n) |
| `Deque` | Ekleme ve çıkarma O(1) | O(kapasite), büyümez |
| `DoublyLinkedList` | Ekleme, çıkarma, `SplitAfter`, `Concat` O(1); `Reverse` O(n) | O(n) |
| `MinHeap` | `Push`, `Pop`, `TryUpdatePriority` O(log n); `Peek` O(1) | O(n) |
| `ObjectPool` | `Rent` O(1) (hazır nesne varsa), `Return` amortize O(1) | O(n) |

`SplitAfter` sonrasındaki ilk `Count` okuması O(n), sonrakiler O(1)'dir. `Push` ve `Enqueue` yalnız dizi büyürken O(n) sürer. `MinHeap.Push` da büyürken O(n)'dir.

**Sıralamalar**

| Algoritma | Zaman | Ek alan |
| :--- | :--- | :--- |
| `InsertionSort` | En iyi O(n), en kötü O(n²) | O(1) |
| `StableMergeSort` | O(n log n) | O(n), tampon baştan ayrılır |
| `HybridQuickSort` | Ortalama O(n log n), en kötü O(n²) | O(log n) yığın |
| `SortInPlace` (bağlı liste) | O(n log n) | O(1) |

**Rota ve oyun sistemleri**

| Sistem | Zaman |
| :--- | :--- |
| BFS (`ComputeHops`) | O(V + E) |
| Dijkstra (`FindFastestPath`), kendi `MinHeap`'imizle | O((V + E) log V) |
| Dijkstra, haritada fırtına varken | Her hatta ayrıca O(V) alan denetimi: O((V + E) log V + V · E) |
| En kârlı 5 rota (`FindTopRoutes`) | Seçim O(n log k); n = denenen aday rota |
| Güvenli rota düğmesi (`SafePathFinder`) | O(V² + V · E), dizi tabanlı Dijkstra |
| Fırtına alanını taşıma ve temiz yol denetimi (`StormField`) | O(V²) |
| Zamanlı olay ekleme, erteleme, silme (`EventScheduler`) | O(log n) |
| Kara kutuya bir kayıt | O(vagon + kopuk parça) |
| Taktiksel Diz | O(C(n,t) · 2^(n−t) · n), n ≤ 11 |
| Mini harita çizimi | O(V² + rota uzunluğu), V = 6 |

## Sıralama tercihleri ve gerekçesi

- **Pazara tek teklif ekleme: Insertion Sort.** Tablo zaten sıralıdır, tek yeni eleman için O(n) yeter.
- **Pazar sütunları: Merge Sort.** Kararlıdır; oyuncu ikinci sütuna basınca önceki sıra bozulmaz.
- **Liderlik tablosu: Hybrid Quick Sort.** 10.001 satırı yerinde sıralar, ek dizi istemez. Ortanca-üçlü pivot kullanır, 16 ve daha az elemanlı parçaları Insertion Sort ile bitirir.
- **Taktiksel Diz: bağlı listede Merge Sort.** Vagonlar kopyalanmaz, yalnız bağları değişir. Ardından taretlerin yeri aranır; bu adım üsteldir ama vagon sınırı (kokpit dahil 12) küçük tutar.
- **Otomatik Yükle: azalan sıralama + greedy.** Değer/kütle oranı hızlı ve yeterince iyi sonuç verir; en iyi sonucu garanti etmez.
- **En iyi 5 rota: heap.** Bütün adayları sıralamak gerekmez.

## Veri yapısı tercihleri ve gerekçesi

- **Tren: çift yönlü bağlı liste.** Ortadan kopma ve kenetlenme O(1)'dir; dizide elemanları kaydırmak gerekirdi. Vagon takibi `Prev` bağını kullanır.
- **Peron, telgraf, dalgalar, BFS ve enkaz kayıtları: dairesel kuyruk.** Hepsinde ilk gelen ilk çıkar.
- **Zaman Pusulası: sabit kapasiteli deque.** Kayıt en eskiyi ezer, geri sarma en yeniyi alır. 500 kayıt baştan ayrılır.
- **Geri al / yinele, ekranlar ve nesne havuzu: yığın.** Son giren ilk çıkar.
- **VIP, zamanlı olaylar ve Dijkstra: min-heap.** Öncelik sonradan değişebilir; eşitlikte ilk gelen önce çıkar.

## Profiler

![Uçuş sırasında Profiler görüntüsü](Profiler_ucus.png)

Unity Editor'de, Play Mode'da uçuş sırasında alındı. Seçili tek kare (10309) için:

| Satır | GC Alloc | Süre |
| :--- | :--- | :--- |
| `UpdateScene` | 0 B | 0,86 ms |
| `RenderPlayModeViewCameras` | 8,2 KB | 2,35 ms |
| `PlayerLoop` toplamı | 8,2 KB | 3,22 ms |

- 8,2 KB'ın tamamı URP'nin kamera çizimi altında görünüyor (`Inl_RenderCameraStack`). Bu satırın altı açılmadı; en alttaki kaynağı incelenmedi.
- Görüntü tek bir kareyi gösterir; bütün oyun için bellek ayırma sonucu çıkarılamaz.
- Aynı kayıtta kareler çoğunlukla 16 ms'nin altında, ama aralıklı olarak 33 ms'yi aşan, bazıları 66 ms'ye varan sıçramalar var. Nedenleri incelenmedi.
- Ölçüm Editor'dedir; derlenmiş oyunda (build) ölçüm yapılmadı.

## Bilinen eksikler

- **Büyük sınıflar:** `StarMapAndHudController` (1747 satır), `CorridorDefenseController` (1102), `StationScreenController` (1017) ve `ShipChainController` (803) "ince MonoBehaviour" kuralına göre hâlâ büyük.
- **Performans:** Profiler'daki 8,2 KB'ın kaynağı ve kare sıçramalarının nedeni bilinmiyor. GC testleri `OnGUI` çizimini saymıyor.
- **Fırtına sınırı:** Fırtına alanı en çok 64 istasyon çiftini destekler, yani 11 istasyona kadar çalışır. Oyunda 6 istasyon var. 200 istasyonluk hız testi fırtınasızdır.
- **Mini harita:** Yoldayken açık olan mini haritada fırtına alanı görünmüyor; yalnız büyük rota haritasında var.
- **Sahneler:** `World` ve `Station` ayrı sahne değil; ikisi de `SectorFlight` içinde. İstasyon ekranları aynı trenin, cüzdanın ve pazarın üstünde açılıyor.
- **İtibar:** Model duruyor ama fiyatı ve ödülü etkilemiyor.
- **Geri alma:** Hat satın almanın geri alması yok.
- **Kayıt:** Oyun kapanınca ilerleme saklanmıyor; yalnız ses ayarı saklanıyor.
- **Kalıntı bileşen:** Eski deneme bileşeni `SectorWaveAndTurretTester` hâlâ sahnede.
- **Belgeler:** `GDD_LastLifeline.md` ve `GEMINI.md` son eklenenleri anlatmıyor (eski fırtına ve eski test sayıları yazıyor). `VisualStyle_LastLifeline.md` fırtınayı hâlâ turuncu hat olarak anlatıyor.
- **Platform:** Steam Deck'te denenmedi.
