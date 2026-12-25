# LAST LIFELINE — BIO-LOGISTICS: Oyun Tasarımı ve Teknik Mimari Dokümanı (GDD)

> *"Every module is a promise. Every shortcut is a gamble."*

**Motor & Teknoloji:** Unity 6 LTS, URP, Saf C# Veri Yapıları (`noEngineReferences: true`), PC Öncelikli + Steam Deck  
**Tür:** 3D İzometrik Uzay Lojistiği, Ticaret, Rota Planlama ve Hayatta Kalma  
**Görsel Stil Rehberi:** [VisualStyle_LastLifeline.md](file:///c:/Users/42cih/IronCaravan/Docs/VisualStyle_LastLifeline.md) (NASA-punk palet, `+X` dünya / `+Z` lokal eksen, geniş sarı panel yasağı, paylaşımlı URP materyaller)

---

## 1. Temel Oyun Döngüsü (4 Faz) ve İstasyon Kilidi (`IsDocked`)

1. **İstasyon (`IsDocked == true` — Kenetlenme, Bakım & Dizilim):**
   - Yolcu kuyruğundan kolonist/bilim insanı alımı, biyolojik kargo yükleme, yeni vagon (`BioCargo`, `Passenger`, `Freight`, `Turret`, `FuelCryo`, `Thruster`) satın alma, **Vagon Sat / Hurdaya Ayır (`Sell / Scrap`)** (`DoublyLinkedList.Remove` ile sağlam vagonu değerinin belirli bir yüzdesine satma veya enkazdan çıkan boş/bozuk vagonu düşük hurda bedeliyle çıkarma) ve vagon dizilimi.
   - **Maksimum Tren Uzunluğu (`MaxChainLength = 12`):** Zero-GC sabit boyutlu HUD telemetri ve çarpışma dizilerinin taşmasını önlemek için ana trene bağlanabilecek maksimum vagon sayısı Kokpit dahil **`12`** ile sabitlenir. Bu sınıra ulaşıldığında istasyonda yeni vagon satın alma ve uzayda enkaz kenetleme (`Concat`) uyarı vererek engellenir.
   - İstasyonda **kredi karşılığı sarı arızalı vagonları onarma ("Tümünü Onar")**, `Freight` vagonlarının tamir yedek parçalarını (`SpareParts`) doldurma ve yakıt ikmali yapılır.
   - İstasyonda dizilim sırasında **`7m` taret menzil halkaları** ve **`FuelCryo–BioCargo` komşuluk bağları** görsel olarak çizilir; oyuncu kör noktaları ve soğutma komşuluklarını anlık görür.
   - Bağlı çekilen gizli içerikli enkazların (`Salvage`) içeriği istasyona kenetlenildiğinde (`InspectDerelictsOnDock`) açığa çıkar.
2. **Navigasyon & Rota Planlama (`IsDocked == true`):**
   - Yıldız haritasında güvenli (uzun, düşük riskli) veya kestirme (kısa, yüksek tehlikeli) hat seçimi, Undo/Redo hamle geçmişi (`RouteEditHistory`) ve `Dijkstra` ile **Mavi (En Güvenli)** ve **Turuncu (En Kestirme)** rotaların aynı anda önizlenmesi.
   - **Sefer sırasında rota menüsü kilitlidir (`IsDocked == false`)**; tren varışa kadar rotasını değiştiremez. Yolda yakıt biterse **Acil Yakıt Tankeri** çağrılabilir (bkz. Bölüm 4).
3. **Yolculuk (Sefer & Hayatta Kalma — Yatay Koridor):**
   - İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz, fren ve `ChronoDrive` (`SimulationTimeScale = 0.5f` üzerinden `%50` taktiksel yavaşlatma, ekstra yakıt ve soğuma süreli) ile ilerler; 360° serbest uçuş veya sağa-sola manevra yoktur.
   - Rölanti/bekleme sırasında da düşük oranda yakıt tüketimi ve yalnızca aktif yük taşıyan (`HasPayload == true`) `BioCargo` vagonlarında bozulma devam eder.
   - `BlackBoxRecorder` (`500` kayıtlık sabit kapasiteli `Deque`, `< 4 MB`) son 10 saniyenin fizik ve hasar durumunu `PushBack` ile kaydeder, `TryPopBack` ile geriye doğru tekrar oynatma/analiz sunar.
4. **Galaktik Pazar & Geliştirme (`IsDocked == true`):**
   - Koloni kriz etiketli (*"Salgın Uyarısı"*, *"İnşaat Seferberliği"* vb.) `MarketBoard` tablosu, 4 sıralama algoritması, `GreedyCargoLoader` otomatik yükleme, `Taktiksel Diz` (`TacticalOrderKey` + `DoublyLinkedList.SortInPlace`) ve **"Kokpit Hariç Dizilimi Ters Çevir"** (`ReverseTailAfterHead` — `DoublyLinkedList.Reverse`).

---

## 2. PDF Rubric → Last Lifeline Sınıf Eşleme Tablosu

| Ders PDF / Rubric Kavramı | Last Lifeline Sınıfı / Yapısı | Veri Yapısı ve Rolü |
| :--- | :--- | :--- |
| `TrainChain` | `ShipChain` | `DoublyLinkedList<T>` (7 vagon tipi, `SplitAfter`, `Concat`, `Remove`, `ReverseTailAfterHead`, `SortInPlace`) |
| `PlatformQueue` | `DockQueue` | `RingQueue<T>` (istasyon rıhtım yolcu/kolonist sırası, iptal bayraklı atlama) |
| `TrackEditHistory` | `RouteEditHistory` | `ArrayStack<T>` (`INavigationCommand` Undo/Redo, 200 adım geri alma) |
| `TimeCompass` | `BlackBoxRecorder` | Sabit kapasiteli `Deque` (`500` kayıt, `< 4 MB`, `PushBack` kayıt / `TryPopBack` geriye doğru tekrar oynatma/analiz) |
| `TelegraphFeed` | `RadioSignalFeed` | `RingQueue<T>` + C# `event` (telsiz/telegraf ve tehdit sinyal akışı) |
| `EventScheduler` | `EventScheduler` | `MinHeap<TItem, TPriority>` (`TryUpdatePriority` decrease-key + FIFO eşit öncelik bağı; zamanlanmış sektör olayları ve VIP kuyruk atlama) |
| `RoutePlanner` | `RoutePlanner` | `RingQueue<T>` **BFS** (kaç atlama uzakta / ulaşılabilir istasyonlar) + **Dijkstra** (`< 1 ms`, 200 düğüm / 600 kenar benchmark) + **Top-5 Heap** |
| `MarketBoard` | `MarketBoard` | `InsertionSort`, `StableMergeSort`, `HybridQuickSort`, `DoublyLinkedList.SortInPlace` + `GreedyCargoLoader` |

### `RingQueue<T>` 4 Zorunlu Kullanım Yeri
1. `DockQueue` (istasyon rıhtım kuyruğu — iptal bayraklı).
2. `RadioSignalFeed` (telegraf/telsiz ve olay akışı).
3. `WaveQueue` (asteroid yağmuru dalga kuyruğu).
4. `RoutePlanner` içi **BFS** kuyruğu (ulaşılabilirlik ve atlama mesafesi).

### Veri Odaklı `ScriptableObject` Kartları (4 Tanım) ve Sahne Yapısı
- **4 `ScriptableObject` (`Assets/_Project/Data/`):** `ModuleDefinition`, `CargoDefinition`, `StationDefinition`, `WaveDefinition`. (Çalışma zamanı durumları Play Mode kalıcılığını önlemek için asla `ScriptableObject` üzerinde tutulmaz, saf C# `struct` içinde saklanır.)
- **Sahne Yapısı:** `Boot` ve `SectorFlight` (World / Station).

---

## 3. Kesinleşen 7 Vagon Tipi (`ModuleKind`)

| # | Vagon Tipi (`ModuleKind`) | Rol ve Özellikler |
| :--- | :--- | :--- |
| 1 | **`Hull` (Kokpit / Head)** | Komuta, temel itki ve `ChronoDrive`; yüksek zırhlı, asla kopmaz. Ayrı yükseltme ağacı yoktur; hız/itki artışı `Thruster` vagonlarıyla sağlanır. |
| 2 | **`BioCargo` (Biyo-Kargo)** | Organik dokular; yüksek ödül, kırılgan, yalnızca içinde aktif yük varken (`HasPayload == true`) Bozulma Sayacı (`Decay Timer`) işler. |
| 3 | **`Passenger` (Yolcu)** | Kolonistler; sabit kredi/itibar sağlar, hasarda yalnızca yolcu varken (`HasPayload == true`) kritik geri sayım / kayıp cezası doğar, koparsa kurtarılmalıdır. |
| 4 | **`Freight` (Yük & Yedek Parça)** | Sanayi tüpleri ve `SpareParts`; bozulma süresi yok, yüksek hacim, ancak ağırdır (hızlanma ve fren mesafesini artırır; yağmurlarda ön/arka tampon olabilir). |
| 5 | **`Turret` (Taret)** | Kendi konumu merkezli sınırlı yarıçap (`7m`, ~3–4 vagonluk alan) içindeki yan tehditlere ateş eder; uzun trenlerde kör noktalar oluşur. |
| 6 | **`FuelCryo` (Yakıt / Kriyo)** | Ek yakıt kapasitesi sağlar ve `DoublyLinkedList` üzerindeki bitişik (`Prev` / `Next`) `BioCargo` vagonlarının bozulma hızını **O(1)** düşürür; patlarsa `Prev`/`Next` alan hasarı verir. |
| 7 | **`Thruster` (İtki / Motor)** | Kokpite ek itki ve azami hız bonusu verir, yakıt tüketim çarpanını artırır. Koptuğunda bonus düşer, `Concat` ile geri kenetlenince geri gelir. |

---

## 3. Yan Tehditler, 3 Aşamalı Hasar, Bölünme ve Enkaz (`Salvage`)

- **Tehdit Tipleri (`ThreatKind`):** **Tekli Asteroidler** (`SingleAsteroid`), **Korsan Gemileri** (`Pirate`) ve özellikle Kestirme (`Shortcut`) hatlarında yoğunlaşan **Karışık, Tek Yönlü Asteroid Yağmurları** (`ShowerAsteroid` — `WaveTimer` + `WaveGap`). Tüm tehditler üst/alt kenarlardan uyarı işaretleriyle belirip sabit yan hatlardan saldırır (NavMesh/steering AI kapsam dışıdır; sabit boyutlu diziler + `ObjectPool`, 0 GC).
- **Karışık, Tek Yönlü Asteroid Yağmuru (Aktif):** Yağmurlar düzenli satırlar halinde değil, olay başına tek bir yan yön (`+Z` veya `-Z`) seçilerek düzensiz bir küme (`Cluster`) olarak üretilir. Her taşın merkez yoğunluklu `OffsetX` (iki rastgele örneğin ortalaması), düzensiz kısa `SpawnDelay`, `SpeedJitter` (yaklaşık `±%15–25`), dar `AngleJitter` (yaklaşık `±8–12°`) ve boyut/can (`SizeScale`/`HP`) çeşitliliği `Game.Simulation` içindeki deterministik `XorShift32` `struct` PRNG ile hesaplanır (0 GC).
- **Asteroid Yağmuru Üçlü Taktiği:** (1) Durup yağmurun bitmesini bekleme (rölanti yakıt + `BioCargo` bozulması), (2) `Turret` + `Freight` tamponuyla savaşarak geçme veya (3) dalga aralarındaki boşluklardan gaz/frenle sıyrılma.
- **Taret Savunması:** Sınırlı `7m` yarıçapta en yakın tehdide otomatik kilitlenir; sol tıkla **Tıkla-Odaklan** seçilen hedef menzildeki taretlerde öncelik alır.
- **3 Aşamalı Vagon Hasarı (`ModuleHealthStage`):**
  - `%100–%31` **Aktif (`Active`)**
  - `<= %30` **Sarı Arıza (`Malfunctioning`):** `Turret` ateş etmez, `Thruster` itki vermez, `FuelCryo` soğutmaz/yakıt vermez; `BioCargo` ve `Passenger` vagonlarında ise yalnızca aktif yük/yolcu bulunanlarda (`HasPayload == true`) kritik geri sayım (ve bozulma) işler — boş taşınan yeni alınmış veya boşaltılmış vagonlarda sayaç çalışmaz.
  - `%0` **Patlama (`Destroyed`):** `DoublyLinkedList.Remove` ile silinir, arkasındaki sağlam vagonlar `SplitAfter` ile kopar; `FuelCryo` ise bitişik `Prev`/`Next` vagonlara alan hasarı uygular.
- **Ana Gövde Bölünmesi vs. Kopuk Parça Sadeleştirmesi:**
  - Ana bağlı gövdede iki tür `SplitAfter` tetiklenir: (a) vagonun ön/arka `%20` uç bağlantı bölgesine darbe (patlama olmadan) ve (b) orta vagonun `%0` patlaması. Sabit boyutlu kopuk/enkaz slot dizisiyle ana gövde art arda bölünebilir; oyuncu koridor ekseninde geri dönüp `Concat` ile kenetler (`MaxChainLength = 12` sınırı aşılmışsa enkaz `Concat` işlemi uyarı vererek engellenir).
  - **Kopuk Parça Sadeleştirmesi:** Kopan parçalar uzayda yan tehditlerden hasar alıp arızalanabilir veya `%0` canda yok olabilir ve belirli bir sürüklenme süresinden sonra kaybolur; **ancak kendi içinde tekrar `SplitAfter` yapmaz**.
- **Sabit Durarak Tamir (`StationarySpeedThreshold = 0.05f`, `|Speed| <= 0.05f`):** Yalnızca mekik sabit dururken `Freight` vagonundan `SpareParts` harcanarak sarı arızalı vagon onarılır (`R`).
- **Kokpit Hariç Dizilimi Ters Çevir (`ReverseTailAfterHead` — `DoublyLinkedList.Reverse`):** İstasyonda (`IsDocked == true`) tek komutla kokpit arkasındaki tüm vagonların sırasını O(n), 0 GC sürede tersine çevirir.
- **Üst HUD Parçalı Vagon Telemetri Çubuğu (`FillTelemetryOrder`):** Sabit boyutlu yuvalarda Yeşil–Kırmızı can, Sarı + `[REPAIR]` ve Açık Gri + `[?]` gösterilir; her kare önce `Head → Tail` bağlı vagonları, ardından koridor ekseninde önden arkaya fiziksel sırayla kopuk/sürüklenen parçaları listeler (0 GC).
- **Enkaz Avcılığı & Zayıf Telemetri İpucu (`DerelictHintKind`):** Kestirme/tehlikeli rotalarda `HasDerelictSignal` ile beliren enkazlarda tam kör RNG yerine üzerine gelindiğinde tek kelimelik zayıf telemetri ipucu gösterilir:
  - `CoolingLeak` — *"Soğutma Sızıntısı"* (`BioCargo` sinyali)
  - `FaintLifeSign` — *"Zayıf Yaşam Sinyali"* (`Passenger` sinyali)
  - `HeavyMetal` — *"Ağır Metal"* (`Freight` sinyali)

---

## 4. Ekonomi, İtibar (`Reputation`) ve Game Over / İflas Kuralları

- **İtibar (`Reputation`) Etkisi:**
  - Yüksek itibar VIP ve yüksek ödemeli kontratların kilidini açar.
  - Düşük itibar istasyonlardaki yakıt, onarım ve yedek parça (`SpareParts`) fiyatlarına zam uygular.
- **Başarısızlık (Game Over / İflas) Koşulları:**
  - Uzayda yakıt `0` olduğunda oyun durur ve oyuncuya **Acil Yakıt Tankeri** sorulur (varsayılan `500 kr`; ücret ve dolum oranı Inspector'dan ayarlanır). Kabul edilirse tek yakıt vagonlu bir tren yan şeritten gelir, depoyu doldurur ve sefer kaldığı yerden sürer; tanker yanımızdayken tehdit gelmez, yük ve kontratlar korunur.
  - Oyuncu tankeri reddederse ya da kredisi ücrete yetmediği için seferi bitirirse **VEYA** tüm yük/yolcu vagonları yok olup eldeki kredi yeni vagon satın almaya yetmiyorsa **İflas (Game Over)** gerçekleşir.

---

## 5. Dikey Dilim Kapsamı, Sprint 5 & Sprint 6 Kesinleşen Teknik Kurallar

- **Dikey Dilim İçerik Kapsamı:** Oynanabilir içerik **8–12 istasyonluk 1 sektör** olarak sabitlenir; performans hedefi (`< 1 ms`) ayrıca `200` istasyon / `600` kenar `EditMode` benchmark testinde doğrulanır.

### Sprint 5: Galaktik Pazar, Kargo & Sıralama (`Game.Collections` & `Game.Simulation`)
- `Game.Collections` içinde sıfırdan 4 sıralama algoritması (0 hazır `Array.Sort`/`List.Sort`/LINQ):
  1. `InsertionSort` (envantere tek tek eklemede O(n) yakın-sıralı)
  2. `StableMergeSort` (çoklu sütunlu pazar tablosu, kararlı; yardımcı tamponlar `Pre-allocated`, `Update` içinde bellek tahsisi/büyüme yok)
  3. `HybridQuickSort` (10.000+ satırlı tablolar, ortalama O(n log n))
  4. `DoublyLinkedList<T>.SortInPlace` (Linked List Merge Sort — düğüm yeniden bağlama, kopyasız)
- **Tek Tuş `Taktiksel Diz` (`TacticalOrderKey` + `SortInPlace`):** UI'da tek butonla çalıştırılır. `DoublyLinkedList<T>.SortInPlace` çağrılmadan önce vagonlar tek geçişte ($O(n)$, 0 GC) taranarak ön/arka `Freight` tamponu, `Turret` aralığı ve `FuelCryo–BioCargo` bitişik eşleşmesine göre sabit bir **`TacticalOrderKey`** atanır; ardından `SortInPlace` düğümlerin `Prev`/`Next` işaretçilerini bu anahtar üzerinden $O(n \log n)$ sürede kopyasız yeniden bağlar (`Kokpit -> Freight -> Turret -> BioCargo + Bitişik FuelCryo + Passenger -> Turret -> Freight`).
- **İstasyonda Vagon Satma / Hurdaya Ayırma (`Sell / Scrap`) & Ters Çevir:** İstasyonda (`IsDocked == true`) sağlam vagonlar değerinin belirli bir yüzdesine satılabilir; enkaz avcılığından (`Salvage`) çıkan boş veya bozuk içerikli vagonlar düşük bir hurda bedeliyle `DoublyLinkedList.Remove` kullanılarak zincirden çıkarılabilir; `ReverseTailAfterHead` ile kokpit hariç dizilim ters çevrilebilir.
- **Sprint 5 Çekirdek Kapsamı vs. Ek Hedefler (Stretch Goals):** Sprint 5 çekirdeğinde sabit `TacticalOrderKey` + `DoublyLinkedList.SortInPlace`, `GreedyCargoLoader`, `MarketBoard`, `Sell / Scrap`, `MaxChainLength = 12`, `HasPayload == true`, basit `Reputation` çarpanı ve yakıt `0` Game Over yer alır. **Acil Yakıt Tankeri** (`FuelRescue`) sonradan eklendi. Ekstra **enkaz telemetri ipucu UI'ları** vakit kalırsa Sprint 6 sonrasına bırakılır.

### Sprint 6: `BlackBoxRecorder`, `ChronoDrive`, `MinHeap` & `RoutePlanner`
- **`BlackBoxRecorder` (500 Kayıtlık Sabit Kapasiteli `Deque`):** `PushBack` ile son 10 saniyenin (50 Hz × 10 sn, `< 4 MB`, 0 GC) fizik ve hasar durumunu kaydeder; `TryPopBack` ile istasyonda veya çarpışma anında geriye doğru tekrar oynatma ve telemetri analizi sunar.
- **`ChronoDrive` (`SimulationTimeScale = 0.5f`):** Oynanışta basılı tutulduğunda zamanı `%50` yavaşlatan, saniyede ekstra yakıt tüketen ve soğuma süreli (`Cooldown`) taktiksel sistemdir; `UnityEngine.Time.timeScale` yerine `Game.Simulation` içindeki **`SimulationTimeScale`** çarpanıyla uygulanır.
- **`EventScheduler` (`MinHeap<TItem, TPriority>`):** `TryUpdatePriority` (decrease-key O(log n)) + eşit öncelikte FIFO sıra numarası bağıyla zamanlanmış sektör olaylarını ve VIP kuyruk atlama mekaniğini yönetir.
- **`RoutePlanner` (`BFS` + `Dijkstra` + `Top-5 Heap`):** `RingQueue` tabanlı **BFS** ile istasyonların kaç atlama uzakta olduğu/ulaşılabilirliği hesaplanır; **Dijkstra** haritada **Mavi (En Güvenli)** ve **Turuncu (En Kestirme)** rotaları aynı anda önizler (`200` düğüm / `600` kenar `EditMode` benchmark testinde `< 1 ms`); en kârlı ilk 5 rota **Top-5 Heap** ile kısmi sıralanır.
- **2–3 Gemilik Yabancı Uzay Aracı Baskını & Kaçış Mekaniği (Sprint 6 — Çekirdek Rubrik Yapıları Sonrası):** `BlackBoxRecorder`, `EventScheduler` ve `RoutePlanner` tamamlandıktan sonra eklenir. Baskınlar 2–3 gemilik sabit dizi grubu halinde gelir; NavMesh/steering olmadan yalnızca 1B yatay eksende takip + sabit yan kulvar konumlandırmasıyla (`Approaching`, `Engaging`, `Retreating`) çalışır. Tren duruyorsa (`Speed ≈ 0`) gemiler yan hizada kalıp ateş açar. `TrainSpeed > RaiderMaxSpeed` ise oyuncu yüksek yakıt bedeliyle `EscapeDistance` (~45–60 m) açıp kaçabilir; ağır/yavaş trenlerde veya `Shortcut` ön pusularında `7m` taret + Tıkla-Odaklan + `ChronoDrive` gerekir.
- **Telsiz Anonsu, Büyük Uyarı ve 4 Slotlu Ekran Dışı Gösterge (Sprint 6):** Tehdit uyarıları mevcut `RadioSignalFeed` (`RingQueue`) üzerinden telsiz anonsu ve üst telemetri barı altında 2–3 saniyelik uyarı şeridi olarak gösterilir. Kamera dışındaki aktif yağmur kümesi merkezi (`1` slot — `HasActiveShowerCluster` / `ActiveShowerClusterCenter`) ve baskın gemileri (en fazla `3` slot) için sabit `4` UI slotlu ekran kenarı yön + metre göstergesi kullanılır. `Update` içinde string birleştirme yasaktır; mevcut UI metin bileşenine göre `TMP_Text.SetText` veya yalnızca tam sayı metre değiştiğinde güncellenen önceden ayrılmış `StringBuilder`/`char[]` tamponu kullanılır.

---

## 6. Katmanlı Mimari ve Mühendislik Kuralları

- `Game.Collections` (`noEngineReferences: true`) → hiç kimseye bağımlı değil.
- `Game.Simulation` (`noEngineReferences: true`) → yalnızca `Game.Collections`.
- `Game.Runtime` → ince `MonoBehaviour` köprüleri, `ScriptableObject` veri aktarımı, UI ve görselleştirme (`0 GC` sıcak döngüler).
- **`BannedApiTests` Kapsamı:** Yasaklı API (`System.Linq`, `Array.Sort`, `List.Sort`, `OrderBy`, hazır `Stack`/`Queue`/`LinkedList`/`PriorityQueue`) denetimi `Game.Collections` ve `Game.Simulation` yanında **`Game.Runtime`** katmanında da geçerlidir (`using UnityEngine;` yalnızca `Game.Runtime` ve testlerde serbesttir).
- **Zero-GC Kapasite Kuralı:** `RingQueue` ve `MergeSort` yardımcı tamponları başlangıçta yeterli kapasiteyle önceden ayrılır (`Pre-allocated`); `Update`/`FixedUpdate` döngüsünde `Grow()` asla çağrılmaz.
- `Game.Tests.EditMode` & `PlayMode` → NUnit + `BannedApiTests` + `Is.Not.AllocatingGCMemory()` + `200/600` rota benchmark'ı + Unity Profiler doğrulaması.
