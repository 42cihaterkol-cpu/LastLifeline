# PROJE ANAYASASI: LAST LIFELINE — BIO-LOGISTICS (UNITY-101)

## 1. Proje Özeti ve Referans Dokümanlar
- **Oyun:** **Last Lifeline** (Biyo-Lojistik & Uzay İkmal Oyunu — Unity 6 LTS, URP, C#, PC öncelikli + Steam Deck; 3D İzometrik Uzay Lojistiği, Ticaret, Rota Planlama ve Hayatta Kalma).
- **Slogan:** *"Every module is a promise. Every shortcut is a gamble."*
- **Temel Felsefe:** Oyuncunun etkileşime girdiği her oyun mekaniği, arka planda sıfırdan yazılmış, Unity motorundan tamamen bağımsız (`noEngineReferences: true`) saf C# veri yapılarına dayanır.
- **Temel Oyun Döngüsü (Core Loop — 4 Faz):**
  1. **İstasyon (Kenetlenme, Bakım & Yükleme — `IsDocked`):** Kuyruktan kolonist/bilim insanı alımı, biyolojik kargo yükleme, yeni vagon (`BioCargo`, `Passenger`, `Freight`, `Turret`, `FuelCryo`, `Thruster`) satın alma, **Vagon Sat / Hurdaya Ayır (`Sell / Scrap`)** (`DoublyLinkedList.Remove` ile sağlam vagonu belirli yüzdeden satma veya enkazdan çıkan boş/bozuk vagonu düşük hurda bedeliyle çıkarma), krediyle sarı arızalı vagonları onarma (**"Tümünü Onar"**), `Freight` yedek parçalarını (`SpareParts`) doldurma, **"Kokpit Hariç Dizilimi Ters Çevir"** (`ReverseTailAfterHead` — `DoublyLinkedList.Reverse`) ve `Taktiksel Diz` ile dizilim optimizasyonu. İstasyonda `7m` taret menzil halkaları ve `FuelCryo–BioCargo` komşuluk bağları görsel olarak çizilir. Ana tren uzunluğu **`MaxChainLength = 12`** (Kokpit dahil) ile sınırlıdır; sınıra ulaşıldığında istasyonda vagon alımı ve uzayda enkaz `Concat` işlemi uyarı vererek engellenir. Rota düzenleme, ticaret ve vagon dizilimi **yalnızca güvenli istasyonlarda (`IsDocked`)** yapılabilir.
  2. **Navigasyon & Rota Planlama (`IsDocked`):** Yıldız haritasında (`RoutePlanner`) **BFS** (kaç atlama uzakta / ulaşılabilir istasyonlar) + **Dijkstra** ile güvenli (Mavi — En Güvenli) ve kestirme (Turuncu — En Kestirme) rotaların eşzamanlı önizlenmesi, Undo/Redo hamle geçmişi (`RouteEditHistory`) ve **Top-5 Heap** rota önerisi. Sefer sırasında rota menüsü kilitlidir; yalnızca **Tek Seçenekli Acil Durum Düğmesi** aktiftir.
  3. **Yolculuk (Sefer & Hayatta Kalma):** Telsiz sinyalleri (`RadioSignalFeed`), üst/alt kenarlardan sabit yan hatlarda gelen **Tekli Asteroidler**, **Korsan Gemileri** ve özellikle Kestirme (`Shortcut`) hatlarında yoğunlaşan **Çok Dalgalı Asteroid Yağmurları** (`WaveQueue`), darbede arka vagon kopması, `ChronoDrive` (basılı tutulduğunda `UnityEngine.Time.timeScale` yerine `Game.Simulation` içindeki `SimulationTimeScale = 0.5f` ile zamanı `%50` yavaşlatan, saniyede ekstra yakıt tüketen ve `Cooldown` süreli taktiksel sistem), **`BlackBoxRecorder`** (`500` kayıtlık `Deque`, `< 4 MB`, `PushBack` ile son 10 sn kaydı ve `TryPopBack` ile geriye doğru tekrar oynatma/analiz) ve kopan vagonlara yeniden kenetlenme (`MaxChainLength = 12` sınırıyla).
  4. **Galaktik Pazar, İtibar & İflas (`IsDocked`):** Koloni kriz etiketli (*"Salgın Uyarısı"*, *"İnşaat Seferberliği"* vb.) `MarketBoard` + `GreedyCargoLoader` ile ticaret, **Vagon Sat / Hurdaya Ayır** ve `Taktiksel Diz` (`TacticalOrderKey` + `SortInPlace`: `Kokpit -> Freight -> Turret -> BioCargo + Bitişik FuelCryo + Passenger -> Turret -> Freight`). Yüksek itibar VIP/yüksek ödemeli kontratları açar; düşük itibar yakıt ve yedek parça fiyatlarına zam uygular. Uzayda yakıt `0` olduğunda Game Over gerçekleşir (ekstra Acil Çekici Hizmeti ve enkaz telemetri ipucu UI'ları vakit kalırsa Sprint 6 sonrası ek hedef olarak bırakılır). Dikey dilim içeriği **8–12 istasyonluk 1 sektör**dür (`200` istasyon / `600` kenar `EditMode` benchmark testinde doğrulanır).
- **Kamera ve Yatay Koridor Hareket Kuralı:** İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz (hızlanma), fren (yavaşlama) ve `ChronoDrive` kullanarak ilerler; 360° serbest uçuş veya sağa-sola manevra **yoktur**. Bölme koptuğunda da aynı yatay koridor hattı üzerinde geri giderek `Concat` ile yeniden kenetlenir. Bekleme (rölanti) durumunda da düşük oranda yakıt tüketimi ve `BioCargo` bozulması devam eder.
- **Yandan Gelen Tehditler, Asteroid Yağmurları ve Taret Savunma Sistemi:**
  - **Tehdit Tipleri (`ThreatKind`):** **Tekli Asteroidler** (`SingleAsteroid`), **Korsan Gemileri** (`Pirate`) ve özellikle yüksek tehlikeli Kestirme (`Shortcut`) rotalarında yoğunlaşan **Karışık, Tek Yönlü Çok Dalgalı Asteroid Yağmurları** (`ShowerAsteroid`). Yağmurlar düzenli satırlar yerine olay başına tek bir yan yön (`+Z` veya `-Z`) seçilerek düzensiz küme (`Cluster`) halinde üretilir; merkez yoğunluklu `OffsetX` (iki rastgele örneğin ortalaması), `SpawnDelay`, `SpeedJitter` (`±%15–25`), dar `AngleJitter` (`±8–12°`) ve boyut/can çeşitliliği `Game.Simulation` içindeki deterministik `XorShift32` `struct` PRNG ile hesaplanır (0 GC). Tüm tehditler sabit yan hatlardan saldırır (karmaşık NavMesh/steering AI kapsam dışıdır; sabit boyutlu diziler + `ObjectPool` ile 0 GC).
  - **Sprint 6 Baskın & 4 Slotlu Ekran Dışı Gösterge Planı (Çekirdek Rubrik Yapıları Sonrası):** `BlackBoxRecorder`, `EventScheduler` ve `RoutePlanner` sonrası 2–3 gemilik sabit dizi baskın grupları (`Approaching`/`Engaging`/`Retreating`, 1B yatay takip + yan kulvar; duran trene yan hizadan ateş; `TrainSpeed > RaiderMaxSpeed` iken yakıt bedeliyle ~45–60 m `EscapeDistance` kaçışı; ağır/yavaş trende `7m` taret + Tıkla-Odaklan + `ChronoDrive`) ve `RadioSignalFeed` anons + 2–3 sn uyarı şeridi + sabit 4 slotlu (1 yağmur kümesi merkezi + en fazla 3 baskın gemisi) ekran kenarı yön/metre göstergesi (`Update` içinde string birleştirme yok; `TMP_Text.SetText` veya tam sayı metre değişiminde güncellenen `StringBuilder`/`char[]`) eklenir.
  - **Asteroid Yağmuru Üçlü Taktiği:** Dalgalar sabit zamanlayıcı (`WaveTimer`) ve geçiş boşluklarıyla (`WaveGap`) akar; oyuncu (1) durup yağmurun bitmesini bekleyebilir (rölanti yakıt + `BioCargo` bozulma maliyeti), (2) `Turret` + `Freight` tamponuyla savaşarak içinden geçebilir veya (3) dalga aralarındaki boşluklardan gaz/frenle sıyrılabilir.
  - **Darbe, 3 Aşamalı Hasar Döngüsü & Zincirleme Bölünme (`SplitAfter` / `Remove` / `Concat`):**
    - **3 Aşamalı Hasar:** `%100–%31` Aktif (`Active`), `<= %30` Sarı Arıza (`Malfunctioning` — `Turret` ateş etmez, `Thruster` itki vermez, `FuelCryo` soğutmaz/yakıt sağlamaz; `BioCargo` bozulma sayacı ve arızalı `BioCargo`/`Passenger` kritik geri sayımı yalnızca **`HasPayload == true`** olan vagonlarda işler, boş yeni alınmış veya boşaltılmış vagonlarda sayaç çalışmaz), `%0` Patlama (`Destroyed` — `DoublyLinkedList.Remove` ile silinir, arkasındaki sağlam vagonlar kopuk zincire ayrılır; `FuelCryo` patlarsa bitişik `Prev`/`Next` vagonlara alan hasarı uygular).
    - **İki Tür `SplitAfter` & Kopuk Parça Sadeleştirmesi:** Ana bağlı gövdede (a) vagonun ön/arka `%20` bağlantı bölgesine isabet (patlama olmadan `SplitAfter`), (b) orta vagonun `%0` patlaması görülür. Sabit boyutlu kopuk/enkaz zincir dizisiyle ana gövde art arda tekrar bölünebilir ve oyuncu geri dönüp `Concat` ile parçaları sırayla kenetler. Kopan parçalar ise uzayda hasar alıp arızalanabilir veya `%0` canda yok olabilir ve belirli bir sürüklenme süresinden sonra kaybolur, **ancak kendi içinde tekrar `SplitAfter` yapmaz**.
  - **Sabit Durarak Tamir (`StationarySpeedThreshold = 0.05f`):** Yalnızca mekik sabit dururken (`|Speed| <= 0.05f`) `Freight` vagonundan tamir yedek parçası (`SpareParts`) harcanarak sarı arızalı vagon onarılır (`R` tuşu). İstasyonda ise kredi karşılığı **"Tümünü Onar"** ve `SpareParts` dolumu yapılır.
  - **Üst HUD Parçalı Vagon Telemetri Çubuğu & Enkaz Avcılığı (`Salvage`):** Üst HUD'da sabit boyutlu yuvalarla Yeşil–Kırmızı can barı, Sarı + `[REPAIR]` arıza göstergesi ve Açık Gri + `[?]` kopuk/gizli enkaz telemetrisi (`Head → Tail` + önden arkaya kopuk sıra) yer alır. Tehlikeli/Kestirme rotalarda `HasDerelictSignal` ile beliren enkazlarda tam kör RNG yerine üzerine gelindiğinde tek kelimelik zayıf telemetri ipucu (`DerelictHintKind`: *"Soğutma Sızıntısı"*, *"Zayıf Yaşam Sinyali"*, *"Ağır Metal"*) gösterilir; `Concat` ile çekilip istasyona yanaşıldığında (`InspectDerelictsOnDock`) içeriği açığa çıkar.
  - **Sınırlı Yarıçaplı Taret Savunması:** Taret vagonları (`Turret`) yalnızca kendi konumları merkezli sınırlı bir yarıçap (~3–4 vagonluk alan) içindeki en yakın yan tehdide otomatik kilitlenir; uzun trenlerde taretlerin kapsamadığı **kör noktalar** oluşur. Oyuncu sol tıkla bir hedef seçtiğinde (**Tıkla-Odaklan**) o hedefi menzilinde gören taretler ona öncelik verir.
- **Kesinleşen 7 Vagon Tipi (`ModuleKind`):**
  1. **Kokpit (`Hull` / `Head`):** Komuta, temel itki ve `ChronoDrive`; yüksek zırhlı, asla kopmaz. Ayrı yükseltme ağacı yoktur; performans artışı `Thruster` vagonlarıyla sağlanır.
  2. **Biyo-Kargo Vagonu (`BioCargo`):** Organik dokular; yüksek ödül, kırılgan, yalnızca içinde aktif yük varken (`HasPayload == true`) Bozulma Sayacı (`Decay Timer`) ve kritik geri sayım işler.
  3. **Yolcu Vagonu (`Passenger`):** Kolonistler; sabit kredi/itibar, yalnızca içinde yolcu varken (`HasPayload == true`) hasarda kritik geri sayım/yolcu kaybı cezası oluşur, koparsa kurtarılmalıdır.
  4. **Yük Vagonu (`Freight`):** Sanayi tüpleri ve yedek parçalar; bozulma süresi yok, yüksek hacim, ancak ağırdır (hızlanma ve frenleme mesafesini artırır; yağmurlarda ön/arka tampon görevi görebilir).
  5. **Taret Vagonu (`Turret`):** Kendi konumu etrafındaki sınırlı yarıçaptaki (~3–4 vagonluk alan) yan tehditlere ateş eder; uzun trenlerde dizilim kör noktaları belirler.
  6. **Yakıt / Kriyo Vagonu (`FuelCryo`):** Ek yakıt kapasitesi sağlar ve `DoublyLinkedList` üzerindeki bitişik (`Prev` ve `Next`) `BioCargo` vagonlarının bozulma hızını **O(1)** kontrolle düşürür; vurulursa soğutma kaybı/patlama riski taşır.
  7. **İtki / Motor Vagonu (`Thruster`):** Kokpite ek itki gücü ve azami hız bonusu verir, karşılığında yakıt tüketim çarpanını artırır. `SplitAfter` ile koptuğunda hız/itki bonusu anında düşer, `Concat` ile geri kenetlendiğinde geri gelir.
- **Birincil Kaynaklar:** Proje kökündeki `Docs/` klasöründe bulunan dokümanlar bağlayıcı kurallardır. Yeni bir özelliğe başlamadan önce ilgili sprint ve veri yapısı kurallarını buradan doğrula:
  - `Docs/GDD_LastLifeline.md`
  - `Docs/VisualStyle_LastLifeline.md` (NASA-punk görsel palet, `+X` dünya / `+Z` lokal eksen, geniş sarı panel yasağı, paylaşımlı URP materyaller)
  - `Docs/Star Caravan — Oyun Tasarım ve Teknik Mimari Dokümanı (GDD).pdf`
  - `Docs/gd-week4-ProjectPresentation_88986e37dfca2db2400a63ed11a9212e.pdf`

## 2. Klasör Yapısı ve Katmanlı Mimari (`.asmdef` Sınırları)

```text
Assets/_Project/
├── Art/ & Audio/          # 3D modeller, materyaller, efektler, sesler
├── Data/                  # ScriptableObject varlıkları (ModuleDefinition, CargoDefinition, StationDefinition, WaveDefinition)
├── Prefabs/               # Ship_Hull, Module_Cargo, Module_Shield, Module_Turret
├── Scenes/                # Boot, SectorFlight (World / Station)
├── Scripts/
│   ├── Collections/       # [Game.Collections] Saf C# (noEngineReferences: true)
│   ├── Simulation/        # [Game.Simulation] Saf C# (noEngineReferences: true)
│   ├── Runtime/           # [Game.Runtime] MonoBehaviour köprüleri, Input, Kamera, Görselleştirme
│   └── Editor/            # Özel editör araçları
└── Tests/
    ├── EditMode/          # [Game.Tests.EditMode] Saf C# veri yapıları, sınır durumları ve BannedApiTests
    └── PlayMode/          # Sahne geçişleri, fizik senkronizasyonu ve Kara Kutu / ChronoDrive tutarlılığı
```

Bağımlılıklar yalnızca yukarıdan aşağıya tek yönlü akar:
- `Assets/_Project/Scripts/Collections` (`Game.Collections.asmdef`): **Saf C#** (`noEngineReferences: true`). Özel veri yapıları (`ArrayStack<T>`, `RingQueue<T>`, `DoublyLinkedList<T>`, `MinHeap<T, P>`, sıralama algoritmaları). Hiçbir katmana bağımlı olamaz.
- `Assets/_Project/Scripts/Simulation` (`Game.Simulation.asmdef`): **Saf C#** (`noEngineReferences: true`). Yalnızca `Game.Collections` referansı alabilir. Oyun kuralları (`ShipChain`, `DockQueue`, `RouteEditHistory`, `BlackBoxRecorder`, `ChronoDrive`, `MarketBoard`, `GreedyCargoLoader`, `EventScheduler`, `RoutePlanner`, `RadioSignalFeed`, `WaveQueue`).
- `Assets/_Project/Scripts/Runtime` (`Game.Runtime.asmdef`): Unity motoruna bağımlı katman (`Game.Collections` + `Game.Simulation` referanslı). Yalnızca girdi alma, görselleştirme, `MonoBehaviour` yaşam döngüsü ve `ScriptableObject` verilerini saf C# `struct` olarak `Simulation` katmanına aktarma işini yapar.
- `Assets/_Project/Scripts/Editor`: Özel Unity Editor araçları ve pencere uzantıları.
- `Assets/_Project/Tests/EditMode` (`Game.Tests.EditMode.asmdef`): Saf C# birim testleri ve `BannedApiTests`.
- `Assets/_Project/Tests/PlayMode`: Sahne geçişleri, fizik senkronizasyonu ve `BlackBoxRecorder` / `ChronoDrive` tutarlılık testleri.

## 3. Altı Temel Mühendislik Kuralı (İhlal Edilemez)
1. **Hazır Koleksiyon ve Sıralama Yasağı (`Game.Collections`, `Game.Simulation` ve `Game.Runtime`):** `System.Collections.Generic` içindeki `Stack`, `Queue`, `LinkedList`, `PriorityQueue` ile `List.Sort`, `Array.Sort`, `OrderBy` ve `System.Linq` kullanımı **KESİNLİKLE YASAKTIR** (`BannedApiTests` bunu `Game.Collections`, `Game.Simulation` ve `Game.Runtime` için otomatik denetler). Tüm yapılar ve sıralamalar sıfırdan yazılır; sıralama algoritması seçimi ve gerekçesi PR açıklamasında belirtilir.
2. **Saf C# Çekirdek:** `Game.Collections` ve `Game.Simulation` içine `using UnityEngine;` veya `using UnityEditor;` eklenemez (`noEngineReferences: true`); `using UnityEngine;` yalnızca `Game.Runtime` ve testlerde serbesttir. EditMode testleri saniyeler/milisaniyeler içinde çalışır.
3. **İnce MonoBehaviour Katmanı:** `Game.Runtime` bileşenleri yalnızca kullanıcı girdisi, görselleştirme ve Unity yaşam döngüsü köprüsüdür; oyun matematiği veya veri yapısı algoritması barındırmaz.
4. **Zero-GC Hedefi:** `Update` ve `FixedUpdate` döngülerinde bellek tahsisi (`new`), LINQ, boxing veya string birleştirme yapılmaz; `RingQueue` ve `MergeSort` yardımcı tamponları başlangıçta yeterli kapasiteyle önceden ayrılır (`Pre-allocated`), `Update` içinde `Grow()` asla çağrılmaz.
5. **Veri Odaklı Tasarım (`ScriptableObject`):** Statik tanımlar (`ModuleDefinition`, `CargoDefinition`, `StationDefinition`, `WaveDefinition`) `Assets/_Project/Data/` altında `public sealed class ... : ScriptableObject` (`[CreateAssetMenu]`, `[SerializeField, Min(...)] private` alanlar, salt-okunur property) olarak tutulur. **KRİTİK UYARI:** Play Mode'da bir `ScriptableObject` üzerine yazılan değerler kalıcı olur (persist); bu yüzden çalışma zamanı durumları **asla** `ScriptableObject` üzerinde tutulmaz, her zaman ayrı saf C# `struct` (örn. `ShipModuleState`) içinde saklanır.
6. **Testsiz Birleştirme Yok (Definition of Done):** Her veri yapısı ve simülasyon PR'ı şu dört şartla teslim edilir:
   - Sınır durumlarını (boş/dolu kapasite, wrap-around + grow sıra koruması, tek eleman, referans temizliği) kapsayan yeşil NUnit testleri.
   - `/// <summary>` içinde **Big-O** zaman ve alan karmaşıklığı notu.
   - Zero-GC doğrulaması.
   - **Unity Profiler** kaydı/görüntüsü.

## 4. Unity Temelleri, Yaşam Döngüsü ve Performans Kuralları

### Bileşen ve Prefab Tasarımı
- **Kalıtım yerine bileşim (Composition before inheritance):** Davranışları küçük, tek sorumluluklu bileşenlere böl; derin sınıf hiyerarşilerinden kaçın.
- **Prefab ve Prefab Variants:** `Module_Cargo`, `Module_Shield`, `Module_Turret` gibi türleri ortak taban prefab'dan (`Module_Base` / `Ship_Hull`) türet; sahnelerde manuel kopya bırakma.
- **`[SerializeField] private`:** Inspector'a açılacak alanları `public` yapmak yerine `[SerializeField] private` tanımla; kapsüllemeyi koru.
- **Referansları tek seferde önbellekle:** `GetComponent` çağrısını yalnızca `Awake` içinde yapıp alanda sakla; `Update` içinde asla `GetComponent` veya `Find` çağırma.

### Yaşam Döngüsü (Lifecycle) Sorumlulukları
- `Awake`: Kendi bileşen referanslarını (`GetComponent`) al ve önbellekle.
- `OnEnable`: Event aboneliklerini başlat (örn. telsiz/sinyal akışı).
- `Start`: Diğer nesnelere erişim.
- `FixedUpdate`: Fizik (sabit 50 Hz) ve `ChronoDrive` snapshot kaydı.
- `Update`: Girdi (input) ve oyun mantığı.
- `LateUpdate`: Kamera ve gövdeyi takip eden modül görselleri.
- `OnDisable`: Event aboneliklerini kapat (`OnEnable` / `OnDisable` her zaman eşli kullanılır).
- `OnDestroy`: Son temizlik.

### Performans Kuralları ("Her karede çalışan hiçbir şey bedava değildir")
| Kaçın (Yasak) | Tercih Et | Oyundaki Yeri |
| :--- | :--- | :--- |
| `Update` içinde `GetComponent`, `Find` | `Awake` içinde tek seferde al, alanda sakla | `ShipFollowView` |
| Her karede `new`, LINQ, string birleştirme | Önceden ayrılmış diziler, `struct`, `StringBuilder` | `ChronoDrive` |
| Sık `Instantiate` / `Destroy` döngüsü | `ArrayStack<T>` tabanlı `ObjectPool` | `ObjectPool` (mermi/asteroid) |
| `Physics.RaycastAll` | `Physics.RaycastNonAlloc` + önceden ayrılmış dizi | Taret / düşman nişan alma |
| `SendMessage`, string tabanlı event | C# `event` ve doğrudan referanslar | Telsiz / sinyal akışı |
| Tahmine dayalı optimizasyon | Önce **Unity Profiler** ile ölç, sonra değiştir | Her sprint sonunda zorunlu |

## 5. Veri Yapısı Sözleşmeleri, Sıralama Stratejisi ve Performans Hedefleri
- **`ArrayStack<T>` (`RouteEditHistory`, `UIScreenStack`, `ObjectPool`):** `Push`, `Pop`, `TryPop`, `Peek`, `Clear` (`Pop` ve `Clear` sırasında referans temizliği). Command deseninde (`INavigationCommand`: `Do`, `Undo`, `Redo`) yeni `Do` çağrısında `_redo.Clear()` uygulanır. **Hedef:** 200 adım geri alma, harita/rota durumunu başlangıç haline birebir döndürmelidir.
- **`RingQueue<T>` (4 Kullanım Yeri: `DockQueue`, `RadioSignalFeed`, `WaveQueue`, `RoutePlanner` BFS):** `_head`, `_tail`, `_count` indisli dairesel tampon; başlangıçta yeterli kapasiteyle önceden ayrılır (`Pre-allocated`) ve `Update` sırasında `Grow()` asla çağrılmaz (kütüphane düzeyinde `Grow()` wrap-around sırasını korur). **`Dequeue` sırasında `_buffer[_head] = default;` ile referans serbest bırakılır.** Bekleme süresi dolan yolcular iptal bayrağı alır ve `Dequeue` sırasında atlanır.
- **`DoublyLinkedList<T>` (`ShipChain`):** `Head`, `Tail`, `Count`; `AddLast`, `InsertAfter`, `Remove` O(1); `SplitAfter` (darbede bölme kopması), `Concat` (yeniden kenetlenme), `Reverse` (istasyonda `IsDocked == true` iken **"Kokpit Hariç Dizilimi Ters Çevir"** — `ReverseTailAfterHead`). Modül takibi `LateUpdate` içinde `Prev` bağlantısıyla yapılır.
- **`BlackBoxRecorder` (Sabit Kapasiteli `Deque`, PDF: `TimeCompass`):** `PushBack(in T item)` ile son 10 saniyeyi kaydeder (kapasite doluyken en eskiyi ezer), `TryPopBack(out T item)` ile geriye doğru tekrar oynatma ve analiz sağlar. **Hedef:** `500` kayıt (50 Hz × 10 sn), `struct` snapshot, **0 GC**, **< 4 MB** bellek.
- **`ChronoDrive` (`SimulationTimeScale = 0.5f`):** Oynanışta basılı tutulduğunda `UnityEngine.Time.timeScale` yerine `Game.Simulation` içindeki **`SimulationTimeScale`** çarpanıyla zamanı `%50` yavaşlatır, saniyede ekstra yakıt tüketir ve soğuma süresi (`Cooldown`) işler.
- **Sıralama Algoritmaları (`MarketBoard`, `GreedyCargoLoader`, `ShipChain` — 4 Sıralama + Taktiksel Diz):**
  - Envantere tek tek kargo ekleme → **Insertion Sort** (neredeyse sıralı veride O(n)).
  - Çoklu sütunlu koloni kriz etiketli (*"Salgın Uyarısı"*, *"İnşaat Seferberliği"* vb.) Galaktik Pazar tablosu → **Stable Merge Sort** (kararlı / stable; yardımcı tampon `Pre-allocated`, `Update` içinde tahsis yok).
  - 10.000+ satırlı liderlik/veri tablosu → **Hybrid Quick Sort** (in-place, ortalama O(n log n)).
  - Vagon dizilimi → **`Taktiksel Diz` (`TacticalOrderKey` + `DoublyLinkedList<T>.SortInPlace`):** `SortInPlace` (pointer tabanlı Linked List Merge Sort) çalıştırılmadan önce tek geçişte (O(n), 0 GC) ön/arka `Freight` tamponu, `Turret` aralığı ve `FuelCryo–BioCargo` bitişik eşleşmesine göre her vagona sabit bir **`TacticalOrderKey`** atanır; ardından `SortInPlace` düğümlerin `Prev`/`Next` işaretçilerini O(n log n) sürede kopyasız yeniden bağlar.
  - Maksimum tren uzunluğu → **`MaxChainLength = 12`** (Kokpit dahil; Zero-GC sabit boyutlu HUD ve çarpışma dizilerini korur, satın alma ve enkaz `Concat` işleminde aşılırsa uyarı verip engeller).
  - Auto-Load → **`GreedyCargoLoader`** (azalan değer/kütle oranıyla açgözlü yükleme).
  - En kârlı ilk 5 (Top-K) rota → **Heap tabanlı kısmi sıralama** (O(n log k)).
- **`MinHeap<TItem, TPriority>` (`EventScheduler`) & `RoutePlanner` (BFS + Dijkstra + Top-5 Heap):**
  - `Push`, `Pop`, `TryUpdatePriority` (decrease-key) — O(log n); zamanlanmış sektör olayları ve VIP kuyruk atlama mekaniğini yönetir.
  - **Eşit öncelik kuralı:** Öncelikler eşitse varış sırası (FIFO sıra numarası) ikincil anahtar olarak kullanılır.
  - **Rotalama (`RoutePlanner` — BFS + Dijkstra + Top-5):** `RingQueue` tabanlı **BFS** ulaşılabilir istasyonları ve atlama sayısını hesaplar; **Dijkstra** (`Mesafe × Tehlike Katsayısı`) haritada **Mavi (En Güvenli)** ve **Turuncu (En Kestirme)** rotaları aynı anda önizler. **Performans hedefi:** `200` istasyon / `600` hat `EditMode` benchmark testinde **< 1 ms** (oynanabilir dikey dilim içeriği **8–12 istasyonluk 1 sektör**dür).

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
| **Sprint 6** | Dikey Kesit & Final | `BlackBoxRecorder` (`Deque`), `ChronoDrive` (`SimulationTimeScale`), `MinHeap`, `RoutePlanner` (BFS + Dijkstra + Top-5) | `%50` zaman yavaşlatma (`SimulationTimeScale = 0.5f`), 10 sn `BlackBoxRecorder` analizi, VIP olayları, güneş patlamaları, Mavi/Turuncu rota önerisi ve 8–12 istasyonluk demo |

### Mevcut İlerleme (Checkpoint)
- **TAMAMLANDI (Bölüm 0):** Git + Git LFS kurulumu, `_Project` klasör iskeleti, 4 `.asmdef` dosyası (`Collections`, `Simulation`, `Runtime`, `Tests.EditMode`) ve `ArchitectureSanityTests` yeşil tik ile doğrulandı.
- **TAMAMLANDI (Sprint 1):** İskelet & Temel Uçuş (`BannedApiTests`, `ArrayStack<T>`, `RingQueue<T>`, `ShipFlightSimulation`, `ShipController`, `DefaultShipFlightConfig`, `Ship_Hull` prefab, `SectorFlight` sahnesi).
- **TAMAMLANDI (Sprint 2):** Modüler Gövde Zinciri (`DoublyLinkedList<T>` — O(1) `SplitAfter`, `Concat`, lazy `Count`, `Reverse`; `ShipChain`, `ShipModuleData`, `ShipChainTests` — 128/128 yeşil test; `ModuleDefinition`, `ModuleView`, `ShipChainController`, `Module_Base` ve `Cargo`/`Shield`/`Turret` Prefab Variant'ları, Play Mode `I`/`B`/`R` + yeniden kenetlenme ve Profiler doğrulandı).
- **TAMAMLANDI (Sprint 3):** İstasyon & Sinyal Akışı (`ObjectPool<T>` — `ArrayStack<T>` tabanlı; `DockQueue` — iptal bayraklı `RingQueue<T>` yolcu sırası; `RadioSignalChannel` — FIFO telsiz akışı ve C# `event`; `ObjectPoolTests` & `DockAndSignalTests` yeşil; `StationDockController`, `RadioSignalFeed`, `PooledEntity`, `SectorPoolManager`, `SectorWaveAndTurretTester`, `Projectile_Base` & `Asteroid_Base` prefab'ları, `SectorFlight` `SectorSystems` kurulumu, Play Mode `Space`/`G`/`T`/`P`/`E` ve Profiler 10.49 ms Zero-GC doğrulandı).
- **TAMAMLANDI (Sprint 4 + GDD & Rubric Hizalaması + Yağmur/Kamera Yaması):** Yıldız Haritası, Rota Editörü & Yatay Koridor Savunması (*Last Lifeline* 7 vagon tipi, `BioCargo` + `FuelCryo` O(1) soğutma, `Thruster`, `StarMap`, `RoutePlan` `IsDocked` kilidi & `EmergencyEscapeProtocol`, `RouteEditHistory` 200 adım Undo/Redo, `UIScreenStack`, `CorridorCombatSimulation` + `XorShift32` tek yönlü karışık Asteroid Yağmuru, asteroid–asteroid çarpışma/parçalanma, asimetrik ekran dışı doğuş & dinamik `+X` lead, `7m` sınırlı taret + Tıkla-Odaklan, 3 aşamalı hasar, ana gövde `SplitAfter` + kopuk parça alt-bölünmesiz sadeleştirme, `StationarySpeedThreshold = 0.05f` tamir, `Head → Tail` + önden arkaya telemetri çubuğu, `DerelictHintKind`, `CorridorCameraFollow` yatay kamera kilidi, PDF Rubric eşleme tablosu & `Docs/GDD_LastLifeline.md`, tüm EditMode testleri ve Play Mode/Profiler Zero-GC doğrulandı).
- **TAMAMLANDI (Görsel Temel — Adım 1 & 1b):** `Docs/VisualStyle_LastLifeline.md`, 11+2 paylaşımlı URP materyal paleti (`VisualPaletteConfig` + `VisualPalette.asset`), `LastLifelineLitRim.shader`, `LastLifelineBackdropUnlit.shader`, `ModuleView` paylaşımlı materyal köprüsü ve Zero-GC `CorridorBackdropController` (`SectorFlight` kurulumu; 175/175 EditMode testi yeşil, 0 hata/uyarı).
- **EKLENDİ (Blender 5.1 Blockout Araçları — `Tools/Blender/`):** `build_wagon_base_and_modules.py` (7 vagon), `build_stations_blockout.py` (`Station_BioHub` & `Station_DryDock`), `build_asteroids_and_raider.py` (6 asteroid varyantı + `Raider_Blockout`) ve `README.md` (Blender 5.1'de ilk çalıştırma testi ve manuel vitrin düzenlemesi bekliyor).
- **SIRADAKİ AŞAMA (Kullanıcı Onayıyla — Sprint 5):** Galaktik Pazar & Kargo (`Game.Collections` altında `Insertion`, `Pre-allocated Stable Merge`, `Hybrid Quick`, `DoublyLinkedList.SortInPlace`; istasyonda `7m` taret menzil halkaları & `FuelCryo–BioCargo` görsel bağları; **`Taktiksel Diz`** (`TacticalOrderKey` + `SortInPlace`), **"Kokpit Hariç Dizilimi Ters Çevir"** (`ReverseTailAfterHead`), istasyonda **Vagon Sat / Hurdaya Ayır (`Sell / Scrap`)**, **`HasPayload == true`**, **`MaxChainLength = 12`**, `MarketBoard`, basit `Reputation` çarpanı, yakıt `0` Game Over ve `GreedyCargoLoader` — ekstra Acil Çekici ve enkaz ipucu UI'ları vakit kalırsa Sprint 6 sonrasına bırakılır).

## 8. Çalışma ve İletişim Kuralları
- Küçük, doğrulanabilir adımlarla ilerle; her veri yapısından sonra Unity Test Runner'da yeşil tik onayı bekle.
- Kod üretirken mevcut mimari sınırları bozma ve her yeni sınıfın hangi katmana ait olduğunu açıkça belirt.
