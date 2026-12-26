# PROJE ANAYASASI: LAST LIFELINE — BIO-LOGISTICS (UNITY-101)

## 1. Proje Özeti ve Referans Dokümanlar
- **Oyun:** **Last Lifeline** (Biyo-Lojistik & Uzay İkmal Oyunu — Unity 6 LTS, URP, C#, PC öncelikli + Steam Deck; 3D İzometrik Uzay Lojistiği, Ticaret, Rota Planlama ve Hayatta Kalma).
- **Slogan:** *"Every module is a promise. Every shortcut is a gamble."*
- **Temel Felsefe:** Oyuncunun etkileşime girdiği her oyun mekaniği, arka planda sıfırdan yazılmış, Unity motorundan tamamen bağımsız (`noEngineReferences: true`) saf C# veri yapılarına dayanır.
- **Temel Oyun Döngüsü (Core Loop — 4 Faz):**
  1. **İstasyon (`IsDocked`):** Peron sırasından yolcu, pazardan yük alınır. Vagon alınır, satılır veya hurdaya ayrılır (`Sell / Scrap`; yüklü vagonda onay sorulur). Krediyle yakıt, mermi, tamir kiti ve onarım alınır; onarım sarı arızalı vagonları ve her hasardaki kokpiti kapsar. **Ters Çevir** (`ReverseModules`), **Taktiksel Diz** ve ▲ / ▼ ile dizilim değişir. Taret menzil halkaları ve `FuelCryo–BioCargo` bağları çizilir. Tren kokpit dahil en fazla **12** vagondur (`MaxChainLength`). Bu işlemler ve rota düzenleme **yalnızca istasyonda** yapılır. Fiyat ve oranlar kodda değil `Assets/_Project/Data/` asset'lerindedir.
  2. **Rota (`IsDocked`):** Haritada istasyonlar sırayla tıklanır; **Güvenli** (yeşil), **Kestirme** (kesikli kırmızı) veya **Önerilen Rota** seçilir. Fırtınalı hat turuncudur. Durak sayısı **BFS**, öneri **Dijkstra** ve **Top-5 Heap** ile bulunur; Undo/Redo `RouteEditHistory`'dedir. Helios, Kepler ve Vega kilitli başlar: hattı alınır (`TrackNetwork`), istasyon ilk varışta açılır. Yoldayken sol üstte tıklanmayan bir **mini harita** görünür (`MiniMapPanel`, yerleri `MapProjection` hesaplar). Seferde rota kilitlidir ve acil dönüş düğmesi yoktur; tren geri giderek çıktığı istasyona dönebilir.
  3. **Yolculuk:** Telsiz (`RadioSignalFeed`), tek asteroitler, asteroit yağmurları (`WaveQueue`), korsan baskınları (`RaidQueue`), fırtına ve enkaz. Kopan vagona geri dönünce yeniden kenetlenilir; istasyona varınca geride kalan vagonlar silinir (`AbandonDetached`). **Zaman Pusulası:** `Z` basılı tutulunca son 10 saniye geri sarılır; sefer başına bir kez, ücretli. Kaydı `BlackBoxRecorder` tutar (`500` kayıtlık `Deque`, `< 4 MB`).
  4. **Pazar, kazanma ve kaybetme:** `MarketBoard` + `GreedyCargoLoader` ile ticaret. **Taktiksel Diz** vagonları taret korumasına göre dizer; sağlam taret yoksa sıra `Freight -> Turret -> Biyo/Kriyo -> Passenger -> Thruster` olur. İtibar etkisizdir (`ReputationModel` çarpanı hep `1`). Dört görev bitince oyun kazanılır (`VictoryRules`): kilitli istasyonları açmak, her istasyona teslimat, teslimat kazancı, istasyona enkaz ulaştırmak. Yakıt bitince tanker (`FuelRescue`), kokpitin canı bitince acil yardım gemisi (`HullRescue`) sorulur; reddedilirse Game Over olur. İçerik **6 istasyonluk 1 sektör**dür (`200` istasyon / `600` kenar testte doğrulanır).
- **Hikâye:** Giriş yazısı her yeni oyunda bir kez çıkar (`IntroScreen`), beş kayıt istasyonda sırayla okunur, zafer ekranında bir cümle vardır. Metinler yalnızca `Data/Story.asset` içindedir (`StoryDefinition`); koda hikâye metni yazma ve onaysız değiştirme.
- **Kamera ve Yatay Koridor Hareket Kuralı:** İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz (hızlanma) ve fren (yavaşlama) kullanarak ilerler; 360° serbest uçuş veya sağa-sola manevra **yoktur**. Bölme koptuğunda da aynı yatay koridor hattı üzerinde geri giderek `Concat` ile yeniden kenetlenir. Bekleme (rölanti) durumunda da düşük oranda yakıt tüketimi ve `BioCargo` bozulması devam eder.
- **Yandan Gelen Tehditler, Asteroid Yağmurları ve Taret Savunma Sistemi:**
  - **Tehdit Tipleri (`ThreatKind`):** Tek asteroit (`SingleAsteroid`), yağmur asteroiti (`ShowerAsteroid`) ve korsan (`Pirate`). Yağmur tek bir yandan (`+Z` veya `-Z`) dalgalar hâlinde gelir; konum, hız, açı ve boyut deterministik `XorShift32` ile çeşitlenir. Olasılık, hız ve hasar `AsteroidWaveDef.asset` ile `RaiderWaveDef.asset` içindedir. NavMesh/steering AI kapsam dışıdır.
  - **Korsan Baskını:** Gemiler sırayla çıkar (`RaidQueue`), aşamalar `Approach`/`Escort`/`Withdraw`. Aynı vagona yeterince isabet gelirse o vagon ve arkasındakiler kopar (`ShipChain.RaiderHits.cs`). Kestirmede veya fırtınalı hatta bazen daha kalabalık bir **TOPLU BASKIN** olur. Hızlanan trenin gerisinde kalan gemi çekilir. Ekran dışı yön/metre göstergesi yoktur.
  - **Asteroid Yağmuru Üçlü Taktiği:** Dalgalar sabit zamanlayıcı (`WaveTimer`) ve geçiş boşluklarıyla (`WaveGap`) akar; oyuncu (1) durup yağmurun bitmesini bekleyebilir (rölanti yakıt + `BioCargo` bozulma maliyeti), (2) `Turret` + `Freight` tamponuyla savaşarak içinden geçebilir veya (3) dalga aralarındaki boşluklardan gaz/frenle sıyrılabilir.
  - **Darbe, 3 Aşamalı Hasar Döngüsü & Zincirleme Bölünme (`SplitAfter` / `Remove` / `Concat`):**
    - **3 Aşamalı Hasar:** `%100–%31` Aktif (`Active`), `<= %30` Sarı Arıza (`Malfunctioning` — `Turret` ateş etmez, `Thruster` itki vermez, `FuelCryo` soğutmaz/yakıt sağlamaz; `BioCargo` bozulma sayacı ve arızalı `BioCargo`/`Passenger` kritik geri sayımı yalnızca **`HasPayload == true`** olan vagonlarda işler, boş yeni alınmış veya boşaltılmış vagonlarda sayaç çalışmaz), `%0` Patlama (`Destroyed` — `DoublyLinkedList.Remove` ile silinir, arkasındaki sağlam vagonlar kopuk zincire ayrılır; `FuelCryo` patlarsa bitişik `Prev`/`Next` vagonlara alan hasarı uygular).
    - **İki Tür `SplitAfter` & Kopuk Parça Sadeleştirmesi:** Ana bağlı gövdede (a) vagonun ön/arka `%20` bağlantı bölgesine isabet (patlama olmadan `SplitAfter`), (b) orta vagonun `%0` patlaması görülür. Sabit boyutlu kopuk/enkaz zincir dizisiyle ana gövde art arda tekrar bölünebilir ve oyuncu geri dönüp `Concat` ile parçaları sırayla kenetler. Kopan parçalar ise uzayda hasar alıp arızalanabilir veya `%0` canda yok olabilir ve istasyona varana kadar sahada kalır (süreyle kaybolmaz), **ancak kendi içinde tekrar `SplitAfter` yapmaz**.
  - **Sabit Durarak Tamir (`StationarySpeedThreshold = 0.05f`):** Tren dururken `R` en hasarlı vagonu tam onarır ve `1` tamir kiti harcar (süre `GameRules.asset`'te); tren hareket ederse iptal olur, kit harcanmaz. İstasyondaki ücretli onarım sarı arızalı vagonları ve hasarlı kokpiti kapsar.
  - **Vagon Çubuğu & Enkaz (`Salvage`):** Üstteki çubuk treni siluetlerle çizer: sağlam turkuaz, canı azalan turuncu, yalnız arızalı olan sarı. Enkaz hem güvenli hem kestirme hatta çıkabilir (`WreckSchedule`), kestirmede daha sıktır. Üstünde ipucu yazar (*"Soğutma Sızıntısı"*, *"Zayıf Yaşam Sinyali"*, *"Ağır Metal"*); yanında durunca çekilir, içi istasyonda açılır. Ulaşan her enkaz hikâyenin sıradaki kaydını getirir (`StoryLog`, `StoryNoteScreen`); kendi kopan vagonun ve ulaşmayan enkaz sayılmaz.
  - **Taret Savunması:** Taret yalnızca kendi menzilindeki en yakın tehdide ateş eder; menzil, hasar ve mermi `TurretModuleDef.asset`'tedir. Uzun trende **kör noktalar** oluşur. Sol tıkla seçilen hedef (**Tıkla-Odaklan**) önceliklidir.
- **Kesinleşen 7 Vagon Tipi (`ModuleKind`):**
  1. **Kokpit (`Hull` / `Head`):** Komuta ve temel itki; yüksek zırhlı, asla kopmaz. Ayrı yükseltme ağacı yoktur; performans artışı `Thruster` vagonlarıyla sağlanır.
  2. **Biyo-Kargo Vagonu (`BioCargo`):** Organik dokular; yüksek ödül, kırılgan, yalnızca içinde aktif yük varken (`HasPayload == true`) Bozulma Sayacı (`Decay Timer`) ve kritik geri sayım işler.
  3. **Yolcu Vagonu (`Passenger`):** Kolonistler; teslimatta kredi, yalnızca içinde yolcu varken (`HasPayload == true`) hasarda kritik geri sayım/yolcu kaybı cezası oluşur, koparsa kurtarılmalıdır.
  4. **Yük Vagonu (`Freight`):** Sanayi tüpleri ve ağır malzeme; bozulma süresi yok, yüksek hacim, ancak ağırdır (hızlanma ve frenleme mesafesini artırır; yağmurlarda ön/arka tampon görevi görebilir).
  5. **Taret Vagonu (`Turret`):** Kendi menzilindeki yan tehditlere sınırlı mermiyle ateş eder; uzun trenlerde dizilim kör noktaları belirler.
  6. **Yakıt / Kriyo Vagonu (`FuelCryo`):** Ek yakıt kapasitesi sağlar ve `DoublyLinkedList` üzerindeki bitişik (`Prev` ve `Next`) `BioCargo` vagonlarının bozulma hızını **O(1)** kontrolle düşürür; vurulursa soğutma kaybı/patlama riski taşır.
  7. **İtki / Motor Vagonu (`Thruster`):** Kokpite ek itki gücü ve azami hız bonusu verir, karşılığında yakıt tüketim çarpanını artırır. `SplitAfter` ile koptuğunda hız/itki bonusu anında düşer, `Concat` ile geri kenetlendiğinde geri gelir.
- **Birincil Kaynaklar:** Proje kökündeki `Docs/` klasöründe bulunan dokümanlar bağlayıcı kurallardır. Yeni bir özelliğe başlamadan önce ilgili sprint ve veri yapısı kurallarını buradan doğrula:
  - `Docs/GDD_LastLifeline.md`
  - `Docs/VisualStyle_LastLifeline.md` (NASA-punk görsel palet, `+X` dünya / `+Z` lokal eksen, geniş sarı panel yasağı, paylaşımlı URP materyaller)
  - `Docs/gd-week4-ProjectPresentation_88986e37dfca2db2400a63ed11a9212e.pdf`

## 2. Klasör Yapısı ve Katmanlı Mimari (`.asmdef` Sınırları)

```text
Assets/_Project/
├── Art/, Materials/, Models/, Shaders/   # Görsel varlıklar
├── Resources/             # Koddan yüklenen modeller ve sesler (Resources/Audio)
├── Data/                  # ScriptableObject varlıkları: GameRules, Economy, vagon, yük, istasyon, dalga, uçuş, palet, hikâye
├── Prefabs/               # Ship_Hull, Module_Base ve 6 vagon varyantı
├── Scenes/                # Boot, SectorFlight (dünya ve istasyon aynı sahnede)
├── Scripts/
│   ├── Collections/       # [Game.Collections] Saf C# (noEngineReferences: true)
│   ├── Simulation/        # [Game.Simulation] Saf C# (noEngineReferences: true)
│   └── Runtime/           # [Game.Runtime] MonoBehaviour köprüleri, Input, Kamera, Görselleştirme
├── Editor/                # Özel editör araçları
└── Tests/
    ├── EditMode/          # [Game.Tests.EditMode] Saf C# veri yapıları, sınır durumları ve BannedApiTests
    └── PlayMode/          # Sahne geçişleri, fizik senkronizasyonu, geri sarma tutarlılığı ve GC ölçümü
```

Bağımlılıklar yalnızca yukarıdan aşağıya tek yönlü akar:
- `Assets/_Project/Scripts/Collections` (`Game.Collections.asmdef`): **Saf C#** (`noEngineReferences: true`). Özel veri yapıları (`ArrayStack<T>`, `RingQueue<T>`, `DoublyLinkedList<T>`, `MinHeap<T, P>`, sıralama algoritmaları). Hiçbir katmana bağımlı olamaz.
- `Assets/_Project/Scripts/Simulation` (`Game.Simulation.asmdef`): **Saf C#** (`noEngineReferences: true`). Yalnızca `Game.Collections` referansı alabilir. Bütün oyun kuralları buradadır (örn. `ShipChain`, `CorridorCombatSimulation`, `DockQueue`, `RouteEditHistory`, `BlackBoxRecorder`, `MarketBoard`, `EventScheduler`, `RoutePlanner`, `TrackNetwork`, `VictoryRules`).
- `Assets/_Project/Scripts/Runtime` (`Game.Runtime.asmdef`): Unity motoruna bağımlı katman (`Game.Collections` + `Game.Simulation` referanslı). Yalnızca girdi alma, görselleştirme, `MonoBehaviour` yaşam döngüsü ve `ScriptableObject` verilerini saf C# `struct` olarak `Simulation` katmanına aktarma işini yapar.
- `Assets/_Project/Editor`: Özel Unity Editor araçları ve pencere uzantıları.
- `Assets/_Project/Tests/EditMode` (`Game.Tests.EditMode.asmdef`): Saf C# birim testleri ve `BannedApiTests`.
- `Assets/_Project/Tests/PlayMode`: Sahne geçişleri, fizik senkronizasyonu, geri sarma tutarlılığı ve GC ölçümü testleri.

## 3. Altı Temel Mühendislik Kuralı (İhlal Edilemez)
1. **Hazır Koleksiyon ve Sıralama Yasağı (`Game.Collections`, `Game.Simulation` ve `Game.Runtime`):** `System.Collections.Generic` içindeki `Stack`, `Queue`, `LinkedList`, `PriorityQueue` ile `List.Sort`, `Array.Sort`, `OrderBy` ve `System.Linq` kullanımı **KESİNLİKLE YASAKTIR** (`BannedApiTests` bunu `Game.Collections`, `Game.Simulation` ve `Game.Runtime` için otomatik denetler). Tüm yapılar ve sıralamalar sıfırdan yazılır; sıralama algoritması seçimi ve gerekçesi PR açıklamasında belirtilir.
2. **Saf C# Çekirdek:** `Game.Collections` ve `Game.Simulation` içine `using UnityEngine;` veya `using UnityEditor;` eklenemez (`noEngineReferences: true`); `using UnityEngine;` yalnızca `Game.Runtime` ve testlerde serbesttir. EditMode testleri saniyeler/milisaniyeler içinde çalışır.
3. **İnce MonoBehaviour Katmanı:** `Game.Runtime` bileşenleri yalnızca kullanıcı girdisi, görselleştirme ve Unity yaşam döngüsü köprüsüdür; oyun matematiği veya veri yapısı algoritması barındırmaz.
4. **Zero-GC Hedefi:** `Update` ve `FixedUpdate` döngülerinde bellek tahsisi (`new`), LINQ, boxing veya string birleştirme yapılmaz; `RingQueue` ve `MergeSort` yardımcı tamponları başlangıçta yeterli kapasiteyle önceden ayrılır (`Pre-allocated`), `Update` içinde `Grow()` asla çağrılmaz.
5. **Veri Odaklı Tasarım (`ScriptableObject`):** Statik tanımlar (`GameRulesDefinition`, `EconomyDefinition`, `ModuleDefinition`, `CargoDefinition`, `StationDefinition`, `WaveDefinition`, `RaiderWaveDefinition`, `ShipFlightConfig`, `VisualPaletteConfig`, `StoryDefinition`) `Assets/_Project/Data/` altındaki asset'lerde durur (`[SerializeField, Min(...)] private` alanlar, salt-okunur property). Yeni bir sayı koda değil asset'e yazılır. **KRİTİK UYARI:** Play Mode'da bir `ScriptableObject` üzerine yazılan değerler kalıcı olur; çalışma zamanı durumu her zaman ayrı saf C# `struct` veya sınıfta (örn. `ShipModuleState`) saklanır.
6. **Testsiz Birleştirme Yok (Definition of Done):** Her veri yapısı ve simülasyon PR'ı şu dört şartla teslim edilir:
   - Sınır durumlarını (boş/dolu kapasite, wrap-around + grow sıra koruması, tek eleman, referans temizliği) kapsayan yeşil NUnit testleri.
   - `/// <summary>` içinde **Big-O** zaman ve alan karmaşıklığı notu.
   - Zero-GC doğrulaması.
   - **Unity Profiler** kaydı/görüntüsü.

## 4. Unity Temelleri, Yaşam Döngüsü ve Performans Kuralları

### Bileşen ve Prefab Tasarımı
- **Kalıtım yerine bileşim (Composition before inheritance):** Davranışları küçük, tek sorumluluklu bileşenlere böl; derin sınıf hiyerarşilerinden kaçın.
- **Prefab ve Prefab Variants:** `Module_Cargo`, `Module_Passenger`, `Module_Freight`, `Module_Turret`, `Module_FuelCryo`, `Module_Thruster` türlerini ortak taban prefab'dan (`Module_Base`) türet; sahnelerde manuel kopya bırakma.
- **`[SerializeField] private`:** Inspector'a açılacak alanları `public` yapmak yerine `[SerializeField] private` tanımla; kapsüllemeyi koru.
- **Referansları tek seferde önbellekle:** `GetComponent` çağrısını yalnızca `Awake` içinde yapıp alanda sakla; `Update` içinde asla `GetComponent` veya `Find` çağırma.

### Yaşam Döngüsü (Lifecycle) Sorumlulukları
- `Awake`: Kendi bileşen referanslarını (`GetComponent`) al ve önbellekle.
- `OnEnable`: Event aboneliklerini başlat (örn. telsiz/sinyal akışı).
- `Start`: Diğer nesnelere erişim.
- `FixedUpdate`: Fizik (sabit 50 Hz) ve `BlackBoxRecorder` snapshot kaydı.
- `Update`: Girdi (input) ve oyun mantığı.
- `LateUpdate`: Kamera ve gövdeyi takip eden modül görselleri (`ShipChainController`).
- `OnDisable`: Event aboneliklerini kapat (`OnEnable` / `OnDisable` her zaman eşli kullanılır).
- `OnDestroy`: Son temizlik.

### Performans Kuralları ("Her karede çalışan hiçbir şey bedava değildir")
| Kaçın (Yasak) | Tercih Et | Oyundaki Yeri |
| :--- | :--- | :--- |
| `Update` içinde `GetComponent`, `Find` | `Awake` içinde tek seferde al, alanda sakla | `ShipChainController` |
| Her karede `new`, LINQ, string birleştirme | Önceden ayrılmış diziler, `struct`, `StringBuilder` | `BlackBoxRecorder` |
| Sık `Instantiate` / `Destroy` döngüsü | `ArrayStack<T>` tabanlı `ObjectPool` | `ObjectPool` (mermi/asteroid) |
| `Physics.RaycastAll` | `Physics.RaycastNonAlloc` + önceden ayrılmış dizi | Şu an fizik ışını yok; hedef `CorridorCombatSimulation`'da uzaklıkla bulunur |
| `SendMessage`, string tabanlı event | C# `event` ve doğrudan referanslar | Telsiz / sinyal akışı |
| Tahmine dayalı optimizasyon | Önce **Unity Profiler** ile ölç, sonra değiştir | Her sprint sonunda zorunlu |

## 5. Veri Yapısı Sözleşmeleri, Sıralama Stratejisi ve Performans Hedefleri
- **`ArrayStack<T>` (`RouteEditHistory`, `UIScreenStack`, `ObjectPool`):** `Push`, `Pop`, `TryPop`, `Peek`, `Clear` (`Pop` ve `Clear` sırasında referans temizliği). Command deseninde (`INavigationCommand`: `Do`, `Undo`, `Redo`) yeni `Do` çağrısında `_redo.Clear()` uygulanır. **Hedef:** 200 adım geri alma, harita/rota durumunu başlangıç haline birebir döndürmelidir.
- **`RingQueue<T>` (Kullanım Yerleri: `DockQueue`, `RadioSignalChannel`, `WaveQueue` ve `RaidQueue`, `RoutePlanner` BFS, `StoryLog`):** `_head`, `_tail`, `_count` indisli dairesel tampon; başlangıçta yeterli kapasiteyle önceden ayrılır (`Pre-allocated`) ve `Update` sırasında `Grow()` asla çağrılmaz (kütüphane düzeyinde `Grow()` wrap-around sırasını korur). **`Dequeue` sırasında `_buffer[_head] = default;` ile referans serbest bırakılır.** Bekleme süresi dolan yolcular iptal bayrağı alır ve `Dequeue` sırasında atlanır.
- **`DoublyLinkedList<T>` (`ShipChain`):** `Head`, `Tail`, `Count`; `AddLast`, `InsertAfter`, `Remove` O(1); `SplitAfter` (darbede bölme kopması), `Concat` (yeniden kenetlenme), `Reverse` (istasyonda `IsDocked == true` iken **"Kokpit Hariç Dizilimi Ters Çevir"** — `ReverseModules`). Modül takibi `LateUpdate` içinde `Prev` bağlantısıyla yapılır.
- **`BlackBoxRecorder` (Sabit Kapasiteli `Deque`, PDF: `TimeCompass`):** `PushBack(in T item)` ile son 10 saniyeyi kaydeder (kapasite doluyken en eskiyi ezer), `TryPopBack(out T item)` ile geriye doğru tekrar oynatma ve analiz sağlar. **Hedef:** `500` kayıt (50 Hz × 10 sn), `struct` snapshot, **0 GC**, **< 4 MB** bellek.
- **Zaman Pusulası (`TimeCompassController` + `BlackBoxRecorder`):** Seferde `Z` basılı tutulunca son 10 saniye geri sarılır; sefer başına bir kez, ücreti `Economy.asset`'te, hak istasyonda yenilenir. Konum, yakıt, yol, vagonlar, hasar ve olay saati birlikte döner. Zamanı yavaşlatan bir özellik yoktur.
- **Sıralama Algoritmaları (`MarketBoard`, `GreedyCargoLoader`, `ShipChain` — 4 Sıralama + Taktiksel Diz):**
  - Envantere tek tek kargo ekleme → **Insertion Sort** (neredeyse sıralı veride O(n)).
  - Çoklu sütunlu koloni kriz etiketli (*"Salgın Uyarısı"*, *"İnşaat Seferberliği"* vb.) Galaktik Pazar tablosu → **Stable Merge Sort** (kararlı / stable; yardımcı tampon `Pre-allocated`, `Update` içinde tahsis yok).
  - 10.000+ satırlı liderlik/veri tablosu → **Hybrid Quick Sort** (in-place, ortalama O(n log n)).
  - Vagon dizilimi → **`Taktiksel Diz` (`ShipChain.ApplyTacticalOrder`):** Önce `DoublyLinkedList<T>.SortInPlace` (kopyasız Linked List Merge Sort, O(n log n)) soğutma gruplarını kurar, sonra taretler en çok vagonu koruyacak yerlere konur. Taretler yetmezse teslim ücreti yüksek vagonlar önce korunur. Toplam O(C(n,t) · 2^(n−t) · n), n ≤ 11 vagon, t taret; 0 GC.
  - Maksimum tren uzunluğu → **`MaxChainLength = 12`** (Kokpit dahil; Zero-GC sabit boyutlu HUD ve çarpışma dizilerini korur, satın alma ve enkaz `Concat` işleminde aşılırsa uyarı verip engeller).
  - Auto-Load → **`GreedyCargoLoader`** (azalan değer/kütle oranıyla açgözlü yükleme).
  - En kârlı ilk 5 (Top-K) rota → **Heap tabanlı kısmi sıralama** (O(n log k)).
- **`MinHeap<TItem, TPriority>` (`EventScheduler`) & `RoutePlanner` (BFS + Dijkstra + Top-5 Heap):**
  - `Push`, `Pop`, `TryUpdatePriority` (decrease-key) — O(log n); zamanlanmış sektör olayları ve VIP kuyruk atlama mekaniğini yönetir.
  - **Eşit öncelik kuralı:** Öncelikler eşitse varış sırası (FIFO sıra numarası) ikincil anahtar olarak kullanılır.
  - **Rotalama (`RoutePlanner` — BFS + Dijkstra + Top-5):** `RingQueue` tabanlı **BFS** durak sayısını, **Dijkstra** (`Mesafe × Tehlike Katsayısı`) en hızlı yolu bulur ve fırtınalı hattan kaçınır. Güvenli rota düğmesi `SafePathFinder`'ı, kestirme düğmesi doğrudan kestirme hattını kullanır. **Performans hedefi:** `200` istasyon / `600` hat testinde **< 1 ms** (oyundaki harita 6 istasyondur).

## 6. Git ve Süreç Kuralları
- **Repo Ayarları:** Asset Serialization: `Force Text`; Version Control: `Visible Meta Files`; `.gitignore`: `Library`, `Temp`, `Obj`, `Logs`, `UserSettings`; Git LFS: `.fbx`, `.png`, `.psd`, `.wav`; Smart Merge: `UnityYAMLMerge`.
- **Çalışma Alışkanlıkları:**
  - Çakışmaları azaltmak için sahnelerde değil **prefab'larda** çalış.
  - Branch adlandırma: `feature/<konu>` (örn. `feature/ship-chain`), `fix/<konu>` (örn. `fix/queue-wrap`).
  - **`main` dalına doğrudan push yasaktır.**
  - **Bir `.meta` dosyası asla asset'inden ayrılmaz** (taşıma, yeniden adlandırma veya silme işlemlerinde birlikte işlenir).
  - Her PR: yeşil testler, Big-O notu, sıralama gerekçesi (varsa) ve Profiler kaydı içerir.

## 7. 6 Sprintlik Yol Haritası ve Mevcut İlerleme Durumu

| Sprint | Odak Konusu | İnşa Edilecek Veri Yapıları | Oynanabilir Çıktı (Deliverable) |
| :--- | :--- | :--- | :--- |
| **Sprint 1** | İskelet & Temel Uçuş | `ArrayStack<T>`, `RingQueue<T>` + Birim Testler | Uzay mekiğinin sektörde temel hareketi ve itici kontrolü |
| **Sprint 2** | Modüler Gövde Zinciri | `DoublyLinkedList<T>` (`SplitAfter`, `Concat`, `Reverse`) | Kargo/kalkan bölmelerini araya ekleme, darbede kopma ve kenetlenme |
| **Sprint 3** | İstasyon & Sinyal Akışı | `RingQueue<T>` (iptal bayraklı), Stack tabanlı `ObjectPool` | İstasyon kenetlenme sırası, yolcu alımı, telsiz akışı ve asteroid/mermi havuzu |
| **Sprint 4** | Yıldız Haritası & Rota Editörü | `INavigationCommand`, `RouteEditHistory`, `UIScreenStack` | Haritada durak seçimi, güvenli/kestirme hat değişimi (`Ctrl+Z`/`Ctrl+Y`) ve menüler |
| **Sprint 5** | Galaktik Pazar & Kargo | Insertion, Merge, Quick Sort & Linked List Merge Sort | Çoklu sütunlu pazar tablosu, biyolojik kargo ticareti, Auto-Load ve Auto-Arrange |
| **Sprint 6** | Dikey Kesit & Final | `BlackBoxRecorder` (`Deque`), `MinHeap`, `RoutePlanner` (BFS + Dijkstra + Top-5) | Zaman Pusulası (`Z` ile 10 sn geri sarma), VIP olayları, güneş patlamaları, rota önerisi ve 6 istasyonluk demo |

### Mevcut İlerleme (Checkpoint)
- **Kodda:** Altı sprintin veri yapıları ve oynanabilir çıktıları. Sonradan eklenenler: hat satın alma ve kilitli istasyonlar, dört görev, toplu baskın, acil yakıt tankeri, acil yardım gemisi, çıkış istasyonuna geri dönüş, hikâye ve enkaz kayıtları, mini harita.
- **Testler:** EditMode 1025, PlayMode 16. Yeni kural testsiz eklenmez.
- **Kaldırılanlar (geri getirme):** `K` acil dönüş, `Backspace` ve test tuşları, itibarın etkisi, ekran dışı ok göstergesi, `Shield` vagonu.
- **Açık kalanlar:** Güncel Profiler kaydı ve büyük kalan ekran sınıfları. Tam liste: `Docs/GDD_LastLifeline.md`, Bölüm 8.

## 8. Çalışma ve İletişim Kuralları
- Küçük, doğrulanabilir adımlarla ilerle; her veri yapısından sonra Unity Test Runner'da yeşil tik onayı bekle.
- Kod üretirken mevcut mimari sınırları bozma ve her yeni sınıfın hangi katmana ait olduğunu açıkça belirt.
