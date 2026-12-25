# LAST LIFELINE — BIO-LOGISTICS: Oyun Tasarımı ve Teknik Mimari Dokümanı (GDD)

> *"Every module is a promise. Every shortcut is a gamble."*

**Motor & Teknoloji:** Unity 6 (6000.6.10f1), URP, Input System, saf C# veri yapıları (`noEngineReferences: true`)
**Platform:** Önce PC, sonra Steam Deck (hedef)
**Tür:** 3D izometrik uzay lojistiği, ticaret, rota planlama ve hayatta kalma
**Görsel stil:** [VisualStyle_LastLifeline.md](VisualStyle_LastLifeline.md) (genel palet), [gorsel-stil.md](gorsel-stil.md) (istasyon ve menü örneği)

**Tema:** Ders dokümanı (Iron Caravan) demiryolu temalıdır. Last Lifeline aynı mekanikleri ve veri yapılarını uzayda kurar: lokomotif yerine kokpit, ray yerine uzay hattı, haydut yerine korsan. **Dersin hocası uzay temasını onayladı.**

Bu dokümandaki sayılar, karmaşıklıklar ve sınıf adları koddan alınmıştır. Kodda olmayan bir özellik burada yazmaz.

---

## 1. Temel Oyun Döngüsü

| Ders PDF'indeki faz | Last Lifeline karşılığı |
| :--- | :--- |
| Station | Kenetliyken (`IsDocked`) yolcu ve yük alma, vagon bakımı ve dizilimi |
| Journey | Rota seçimi, yatay koridorda sefer, tehditler, fırtına, telgraf |
| Market | Pazar panelinde yük alma ve sıralama; varışta otomatik teslimat |
| Upgrade | Vagon Bakım panelinde yeni vagon, yakıt, mermi ve onarım |

1. **İstasyon:** Oyun Alpha Dock'ta kenetli başlar. Alt ortadaki düğmeler **ROTA**, **PAZAR**, **VAGON ve GELİŞTİRME** ve **LİDERLİK TABLOSU** ekranlarını açar.
2. **Rota:** Oyuncu haritada istasyonları tıklar, güvenli veya kestirme rotayı seçer. Hareket öncesi mesafe, süre, yakıt ve yağmur riski gösterilir. Rota yalnızca istasyonda değişir.
3. **Sefer:** Tren yalnızca yatay eksende gaz ve fren yapar; dönüş veya serbest uçuş yoktur. Beklerken de az yakıt harcanır. Biyo yükün süresi sefer boyunca işler.
4. **Varış:** Tren hedefte kendiliğinden kenetlenir. Hedefi o istasyon olan yükler ödenir, diğerleri vagonda kalır.

**Tuşlar:** `A`/`D` fren ve gaz, `Shift` hızlan, `R` durunca tamir, `Z` (basılı tut) geri sar, sol tık hedefe odaklan, `T` istasyon, `M` harita, `ESC` geri veya duraklat. Haritada `Ctrl+Z` geri alır, `Ctrl+Y` yineler.

---

## 2. Kazanma ve Kaybetme

- **Kazanma (`VictoryRules`):** İki hedef birlikte dolmalıdır:
  1. 6 farklı istasyonun her birine en az bir ücretli teslimat,
  2. teslimatlardan toplam **5.000 kr** kazanç.
- Yolda veya yanlış istasyonda bırakılan yük hedefe sayılmaz. İlerleme istasyon ekranlarında `İstasyon 3/6 · 2100/5000 kr` biçiminde yazar.
- Hedef dolunca **HAT YENİDEN KURULDU** ekranı açılır. Oyuncu devam edebilir, liderlik tablosuna bakabilir veya yeniden başlayabilir.
- **Kaybetme:** Seferde yakıt biterse oyun durur ve **Acil Yakıt Tankeri** (`FuelRescue`, 500 kr) sorulur. Kabul edilirse tanker depoyu doldurur ve sefer sürer. Teklif reddedilirse oyun biter; kredisi yetmeyen oyuncu yalnızca reddedebilir. Oyunu bitiren tek durum budur.
- **Liderlik tablosu (`Leaderboard`):** Oyuncu, sabit tohumla üretilen 10.000 rakiple birlikte teslimat kazancına göre sıralanır.

---

## 3. İstasyon Ekranları

Pazar ve Vagon Bakım iki **ayrı paneldir**. Panelin yanındaki PAZAR, VAGON BAKIM ve ROTA düğmeleriyle aralarında geçilir.

### 3.1 Pazar paneli
- Her istasyonun kendi iş listesi vardır (`StationDefinition`). Her yükün bir hedef istasyonu bulunur; başka yerde bırakılan yük %40 öder.
- **Sütunlar:** Ad, Teslim ücreti, Hedef, Kütle, Oran (değer/kütle), Kriz, **Nadirlik**, Vagon. İlk yedi sütun başlığına tıklanınca tablo o sütuna göre sıralanır. PDF'in istediği fiyat, ağırlık ve nadirlik sıralaması böylece karşılanır.
- **Nadirlik (`CargoRarity`):** Yaygın, Az bulunur, Nadir; değeri her yükün `CargoDefinition` asset'inden gelir.
- **Kriz etiketleri:** Salgın, inşaat, yakıt kıtlığı ve tahliye (`ColonyCrisisTag`).
- **Otomatik Yükle:** Teklifleri değer/kütle oranına göre azalan sıralar ve uygun vagonlara yükler (`GreedyCargoLoader`).
- **Peron sırası:** Yolcu grupları sırayla biner, sabrı biten grup ayrılır. VIP yolcu sıranın önüne geçer.
- **Tamir kiti:** 150 kr, envanterde en fazla 5 adet.

### 3.2 Vagon Bakım paneli
- **Taktiksel Diz**, **Ters Çevir** ve vagonu ▲ / ▼ ile bir sıra taşıma.
- Yakıt (birimi 2 kr), taret mermisi (tanesi 1 kr) ve arızalı vagonların toplu onarımı (vagon başına 40 kr).
- 6 vagon tipini satın alma. Tren kokpit dahil en fazla **12** vagondur (`MaxChainLength`).
- Sağlam vagon taban değerinin %60'ına satılır, hurda %15 öder. Kokpit satılamaz.

### 3.3 Satış onayı
- **Boş vagon:** Aynı düğmeye 4 saniye içinde ikinci kez tıklanmalıdır.
- **Yüklü vagon:** Yükün adını yazan bir soru açılır: *"Bu vagonda … var. Satarsan yük de gider."* Düğmeler **YİNE DE SAT** (hurdada **YİNE DE AYIR**) ve **VAZGEÇ**'tir; `ESC` de vazgeçer.

---

## 4. Vagon Tipleri (`ModuleKind`)

| # | Vagon | Rolü |
| :--- | :--- | :--- |
| 1 | `Hull` (Kokpit) | Trenin başı, temel itki ve 100 birim yakıt. Kopmaz, patlamaz, satılmaz. |
| 2 | `BioCargo` | Biyo yük; yalnızca doluyken 90 saniyelik bozulma süresi işler. Bozulan yük %25 öder. |
| 3 | `Passenger` | Yolcu; doluyken arızalanırsa 18 saniyelik geri sayım başlar, süre biterse ödeme alınmaz. |
| 4 | `Freight` | Ağır yük; bozulmaz ama kütlesiyle hızlanmayı ve frenlemeyi yavaşlatır. |
| 5 | `Turret` | 7 m içindeki tehdide ateş eder; 60 mermi taşır. |
| 6 | `FuelCryo` | 150 birim ek yakıt; komşu biyo vagonun bozulmasını yavaşlatır. Patlarsa komşularına hasar verir. |
| 7 | `Thruster` | Ek itki ve azami hız; yakıt tüketimini artırır. |

Süre ve kapasite değerleri `Assets/_Project/Data/` altındaki asset'lerdedir.

---

## 5. Sefer: Tehditler, Hasar ve Olaylar

- **Tek asteroit:** Üst veya alt kenardan uyarıyla gelir.
- **Asteroit yağmuru:** Tek yönden, dalgalar hâlinde gelir. Güvenli hatta %20, kestirmede %70, fırtınalı hatta en az %90 olasılıkla çıkar. Taşların konumu, hızı, açısı ve boyutu `XorShift32` ile çeşitlenir.
- **Korsan baskını:** Güvenli hatta %10, kestirmede %40 olasılıkla, en fazla 2 gemi. Gemiler yaklaşır, trenin yanında uçup ateş eder ve çekilir (`Approach`, `Escort`, `Withdraw`). Ağır akıncı hızlanan trenin gerisinde kalır, hızlı avcı yetişir.
- **Güneş fırtınası:** Bir güvenli hatta uyarıyla başlar; o hatta asteroitler sıklaşır ve rota önerisi hattan kaçınır.
- **Taret:** Menzildeki en yakın tehdide kendiliğinden ateş eder; sol tıkla seçilen hedef önceliklidir.

**Hasar aşamaları (`ModuleHealthStage`):**
- Can %30'un üstünde: vagon çalışır.
- Can %30 ve altında: sarı arıza. Taret, itici ve kriyo durur; yüklü biyo 2 kat hızlı bozulur ve en geç 15 saniyede tamamen bozulur.
- Can %0: vagon patlar ve zincirden silinir, arkasındakiler kopar.

**Kopma ve kenetlenme:** Asteroit vagonun ön veya arka %20'lik ucuna çarparsa hasar vermeden bağlantıyı koparır. Oyuncu geri gelip kopan parçaya 3,5 m yaklaşınca parça trene yeniden bağlanır. Kopan parça hasar alabilir ama kendi içinde yeniden bölünmez.

**Tamir:** Tren dururken `R` en hasarlı vagonu 5 saniyede %100'e onarır ve 1 tamir kiti harcar. Tren hareket ederse tamir iptal olur, kit harcanmaz.

**Enkaz:** Güvenli hatta %20, kestirmede %60 olasılıkla yan şeritte kapalı bir vagon belirir. Üstünde yalnızca bir ipucu yazar: Soğutma Sızıntısı, Zayıf Yaşam Sinyali veya Ağır Metal. Oyuncu yanında durup 3 saniyede çeker; içerik istasyonda açılır.

**Zaman Pusulası:** `Z` basılı tutulunca son 10 saniye geri sarılır. Sefer başına bir kez, 300 kr. Konum, hız, yakıt, yol, vagonlar, hasar, yük süreleri, fırtına ve VIP saati birlikte geri döner; kopan veya patlayan vagon yerine gelir.

### 5.1 Sistem uyarıları (`SystemAlerts`)
Vagon çubuğunun altında yanıp sönen kırmızı şeritler. Aynı anda en acil 3 uyarı görünür; her uyarı başladığında ses bir kez çalar.

| Öncelik | Uyarı | Koşul |
| :--- | :--- | :--- |
| 1 | Vagon patladı | Patlamadan sonra 5 saniye |
| 2 | Vagon koptu | Kopan parça sahada durdukça |
| 3 | Yakıt kritik | Depo %25'in altında |
| 4 | Vagon canı düşük | Can %30 veya altında |
| 5 | Biyo süresi az | Bozulmaya 20 saniyeden az |
| 6 | Taret mermisi az | Mermi %20'nin altında |

Telgraf (`RadioSignalFeed`) bunlardan ayrıdır: korsan, fırtına, VIP, enkaz ve teslimat haberlerini sırayla gösterir.

### 5.2 Sesler (`AudioFeedback`)
- **Tek seferlik:** taret atışı, düşman atışı, darbe, vagon kopması, patlama, asteroit parçalanması, uyarı, sistem uyarısı, para, tamir bitti, kenetlenme, tıklama.
- **Döngü:** tren motoru, tamir, enkaz çekme, asteroit, düşman motoru, tanker motoru.
- Tren motorunun sesi hıza göre değişir. Döngüler duraklatmada susar; duraklatma menüsündeki **Ses: Açık / Kapalı** düğmesi tüm sesleri kapatır.
- 10 ses kaynağı baştan kurulur. Aynı ses üst üste binmesin diye her türün kısa bir bekleme süresi vardır.

---

## 6. PDF → Last Lifeline Veri Yapısı Eşlemesi

| PDF'de oyuncunun gördüğü | PDF sınıfı | Bizdeki sınıf | Veri yapısı |
| :--- | :--- | :--- | :--- |
| Kopan, araya giren, dönen vagonlar | `TrainChain` | `ShipChain` | `DoublyLinkedList<T>` |
| Peron sırası | `PlatformQueue` | `DockQueue` | `RingQueue<T>`; VIP için `MinHeap` |
| Telgraf mesajları | `TelegraphFeed` | `RadioSignalFeed`, `RadioSignalChannel` | `RingQueue<T>` + C# `event` |
| Haydut dalgaları | `PlatformQueue` | `RaidQueue` (korsan), `WaveQueue` (asteroit) | `RingQueue<T>` |
| Ray döşerken geri al / yinele | `TrackEditHistory` | `RouteEditHistory` | İki `ArrayStack<T>` + Command |
| Menüde Geri düğmesi | `UIScreenStack` | `UIScreenStack` | `ArrayStack<T>` |
| Nesne havuzu | `ObjectPool` | `ObjectPool` | `ArrayStack<T>` |
| Son 10 saniyeyi geri sarma | `TimeCompass` | `TimeCompassController`, `BlackBoxRecorder` | Sabit kapasiteli `Deque<T>` |
| Pazar tablosu | `MarketBoard` | `MarketBoard` | Insertion Sort + Merge Sort |
| Auto-Arrange | `MarketBoard` | `ShipChain.ApplyTacticalOrder` | Bağlı liste üzerinde Merge Sort |
| Auto-Load | — | `GreedyCargoLoader` | Azalan sıralama + greedy |
| 10.000+ satırlı liderlik tablosu | `MarketBoard` | `Leaderboard` | Hybrid Quick Sort |
| VIP yolcu, zamanlı olaylar | `EventScheduler` | `EventScheduler`, `WorldEvents` | `MinHeap<TItem, TPriority>` |
| Rota önerisi | `RoutePlanner` | `RoutePlanner` | BFS + Dijkstra + en iyi 5 için heap |

**`RingQueue<T>` kullanım yerleri:** PDF dört yer ister: peron (`DockQueue`), telgraf (`RadioSignalChannel`), dalgalar (`WaveQueue`, `RaidQueue`) ve rota BFS'i (`RoutePlanner.ComputeHops`).

**Rota hesapları oyunda nerede çalışır:**
- **Önerilen Rota:** `RoutePlanner` Dijkstra ile fırtınalı hattı pahalı sayar, adayları kâra göre karşılaştırır ve en iyi 5'i saklar.
- **Haritadaki durak sayıları:** `RoutePlanner.ComputeHops` (BFS).
- **Güvenli rota düğmesi:** `SafePathFinder`; yalnızca güvenli hatlarda, dizi tabanlı Dijkstra.
- **Kestirme düğmesi:** İki istasyon arasındaki doğrudan hattı seçer; arama yapmaz.

---

## 7. Big-O ve Bellek Notları

n = eleman, V = istasyon, E = hat, k = saklanan sonuç, S = kopuk parça yuvası (8).

### 7.1 Koleksiyonlar (`Game.Collections`)

| Yapı | Zaman | Alan ve bellek |
| :--- | :--- | :--- |
| `ArrayStack<T>` | `Push` amortize O(1), `Pop`/`Peek` O(1), `Clear` O(n) | O(n); dolunca 2 kat büyür. Çıkan yuva temizlenir. |
| `RingQueue<T>` | `Enqueue` ve `Dequeue` amortize O(1); iptal edilenler atlanır | O(n); dolunca 2 kat büyür, sıra korunur. Çıkan yuva temizlenir. |
| `Deque<T>` | Ekleme ve çıkarma O(1) | O(kapasite); büyümez, dolunca en eskiyi ezer. |
| `DoublyLinkedList<T>` | `AddLast`, `InsertAfter`, `Remove`, `SplitAfter`, `Concat` O(1); `Reverse` O(n) | O(n). `SplitAfter` sonrasında ilk `Count` okuması O(n), sonra O(1). |
| `MinHeap<TItem, TPriority>` | `Push`, `Pop` O(log n); `TryUpdatePriority` elemanı ortalama O(1) bulur, toplam O(log n) | O(n); eşit öncelikte ilk gelen önce çıkar. |
| `ObjectPool<T>` | `Rent` O(1), `Return` amortize O(1) | O(n); havuz doluyken `Rent` bellek ayırmaz. |

### 7.2 Sıralamalar

| Algoritma | Kullanıldığı yer | Neden | Zaman | Ek alan |
| :--- | :--- | :--- | :--- | :--- |
| `InsertionSort` | Pazara tek teklif ekleme | Neredeyse sıralı veri | En iyi O(n), en kötü O(n²) | O(1) |
| `StableMergeSort` | Pazar sütunları, Otomatik Yükle | Kararlı: önceki sıra korunur | O(n log n) | O(n), baştan ayrılan tampon |
| `HybridQuickSort` | 10.001 satırlı liderlik tablosu | Yerinde ve hızlı | Ortalama O(n log n), en kötü O(n²) | O(log n) çağrı yığını |
| `DoublyLinkedList.SortInPlace` | Taktiksel Diz | Düğümler yeniden bağlanır, kopyalanmaz | O(n log n) | O(1) |

`HybridQuickSort` ortanca-üçlü pivot kullanır ve 16 elemandan kısa parçaları `InsertionSort` ile bitirir.

### 7.3 Oyun sistemleri

| Sistem | Zaman | Bellek |
| :--- | :--- | :--- |
| Vagon takibi (`UpdateFollow`) | O(n) | 0 GC |
| Kopma ve kenetlenme (`TryBreakAfter`, `TryRecouple`) | O(S); liste işlemi O(1) | 0 GC |
| Taktiksel Diz | O(C(n,t) · 2^(n−t) · n), n ≤ 11 vagon, t taret | Yaklaşık 48 KB çalışma tablosu, bir kez ayrılır |
| `BlackBoxRecorder` kaydı | O(n + S) | 500 kayıt × 5.336 bayt ≈ 2,5 MB; PDF sınırı 4 MB |
| `ComputeHops` (BFS) | O(V + E) | O(V) |
| `RoutePlanner` Dijkstra | O((V + E) log V) | O(V + E) |
| En iyi 5 rota seçimi | O(n log k), k = 5, n = aday rota | O(k) rota |
| `SafePathFinder` | O(V² + V·E); haritada V = 6 | O(V) |
| `EventScheduler` | Ekleme, erteleme, iptal O(log n) | O(n) |
| Savaş adımı (`CorridorCombatSimulation.Step`) | O(C × M + C²), C = tehdit yuvası, M = vagon; C² asteroitlerin birbirine çarpması | Sabit diziler |
| `SystemAlerts.Evaluate` | O(n + a²), a ≤ 48 aktif uyarı | Sabit diziler |

Taktiksel Diz önce `SortInPlace` ile soğutma gruplarını kurar, sonra taretlerin yerini alt küme taramasıyla seçer. Üstel kısım vagon sınırı (12) sayesinde küçük kalır.

**Bellek kuralı:** `Update`, `FixedUpdate` ve `LateUpdate` içinde bellek ayrılmaz. Tamponlar baştan ayrılır, sefer yazıları sahne açılırken hazırlanır. Kopma, varış ve enkaz çıkması gibi tek seferlik olaylar yeni yazı veya nesne oluşturabilir.

---

## 8. Mimari

- `Game.Collections` (`noEngineReferences: true`) → hiçbir katmana bağlı değil.
- `Game.Simulation` (`noEngineReferences: true`) → yalnızca `Game.Collections`.
- `Game.Runtime` → `MonoBehaviour` bileşenleri: girdi, görsel, ses, arayüz. İki ekran sınıfı (`StarMapAndHudController`, `StationScreenController`) büyüktür; yağmur ve baskın zamanlaması da bu katmandadır.
- **Yasaklı API'ler:** `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `List.Sort`, `Array.Sort` ve LINQ üç katmanda da yasaktır.

**Veri asset'leri (`ScriptableObject`):** Vagon (`ModuleDefinition`), yük (`CargoDefinition`), istasyon (`StationDefinition`), asteroit dalgası (`WaveDefinition`) ve korsan baskını (`RaiderWaveDefinition`); ayrıca uçuş (`ShipFlightConfig`) ve renk (`VisualPaletteConfig`) ayarları. Oyun sırasında değişen durum asset'e yazılmaz, saf C# tarafında tutulur.

**Sahneler:**
- `Boot` derleme listesinde ilk sahnedir; yalnızca `SectorFlight`'ı yükler.
- `SectorFlight` hem dünyayı hem istasyonu içerir.
- **PDF'den fark:** PDF `Boot`, `World` ve `Station` sahnelerini gösterir. Bizde World ve Station aynı sahnededir, çünkü istasyon ekranları aynı trenin, cüzdanın, pazarın ve rotanın üstüne açılan panellerdir. Ayrı sahne bu durumun taşınmasını gerektirirdi; teslime yakın hata riskine karşı tek sahne korundu.

**İstasyon ve fiyat verisi:** İstasyonun adı, harita konumu, yakıt ve onarım fiyatı `StationDefinition`'dan; vagon fiyatı `ModuleDefinition`'dan okunur. Hat mesafeleri konumlardan hesaplanır (`StarMap.CreateRing`).

**Harita:** 6 istasyon: Alpha Dock, Ceres Outpost, Helios BioLab, Kepler Refinery, Vega Colony, Titan Relay. Komşu istasyonlar güvenli hatla, diğerleri kestirmeyle bağlıdır.

---

## 9. Testler

### 9.1 EditMode (`Game.Tests.EditMode`, 36 test dosyası)
Saf C# kuralları ve veri yapılarını denetler. PDF hedeflerinin testleri:

| PDF hedefi | Test |
| :--- | :--- |
| Sarma ve büyüme sırayı korur | `RingQueueTests.Enqueue_AfterWrap_GrowKeepsOrder` |
| 200 adım geri alma haritayı ilk hâline döndürür | `RouteEditHistoryTests.TwoHundredSteps_…` |
| 500 kayıt, 4 MB altı | `BlackBoxRecorderTests.Recorder_Holds500Records_Under4Megabytes` |
| 200 istasyon / 600 hatta arama 1 ms altı | `RoutePlannerTests.FastestPath_On200Stations600Lines_…` |
| 10.000+ satır sıralama | `SortTests.HybridQuickSort_TenThousand_…`, `LeaderboardTests` |
| Hazır koleksiyon ve sıralama yasağı | `BannedApiTests` |
| Sıfır bellek ayırma | Koleksiyon ve sıralama testlerinde `Is.Not.AllocatingGCMemory()` |

### 9.2 PlayMode (`Game.Tests.PlayMode`, 7 test)
PDF'in PlayMode tanımı: "Scenes, physics and rewind consistency".

| Konu | Ne denetleniyor |
| :--- | :--- |
| Sahne | `Boot`, `SectorFlight`'ı açar; tren istasyonda hazırdır |
| Vagon ekleme | Yeni vagon sona bağlanır ve seferde treni izler |
| Kopma ve kenetlenme | Kopan vagonlar geride kalır, geri gelince aynı sırayla bağlanır |
| Geri sarma | Geri sarılan her adım, seferde yaşanmış durumla birebir aynıdır |
| GC Alloc (3 test) | Ölçer doğru sayar; sakin ve asteroitli seferde `Update`, `FixedUpdate`, `LateUpdate` bellek ayırmaz |

GC testleri `OnGUI`'yi denetlemez.
