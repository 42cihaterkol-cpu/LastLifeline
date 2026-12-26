# Last Lifeline: Oyun ve Teknik Tasarım Dokümanı (GDD)

> *"Every module is a promise. Every shortcut is a gamble."*

- **Motor:** Unity 6 (6000.6.10f1), URP, yeni Input System
- **Tür:** 3D izometrik uzay lojistiği, ticaret ve hayatta kalma
- **Platform:** PC (Steam Deck hedefi henüz denenmedi)
- **Ders:** UNITY-101. Hocanın "Iron Caravan" sunumu demiryolunu anlatır; hoca uzay temasını onayladı. Lokomotif yerine kokpit, ray yerine uzay hattı, haydut yerine korsan var.

**Sayılar:** Fiyat, süre ve oranlar burada yazmaz; hangi asset'te durdukları Bölüm 5'tedir. Burada yalnız dersin istediği ölçüler (500 kayıt, 200 adım gibi) yazılır.

---

## 1. Oyun nasıl oynanır

Oyuncu bir uzay trenini yönetir. İstasyondan yük ve yolcu alır, rotasını seçer, yolda treni korur ve yükü hedefine götürür.

**Hikâye:** Büyük Güneş Patlaması hatları yakmış, istasyonlar susmuştur. Oyuncu, Turna gemisinin kaptanı Deniz Aral'dır; hatları yeniden bağlarken kaybolan kardeşi Ege'nin izini sürer. Giriş yazısı her yeni oyunda bir kez çıkar. Ege'nin beş kaydı bulunan enkazlardan gelir, zafer ekranı hikâyeyi bitirir. Bütün metinler `Data/Story.asset` içindedir.

1. **İstasyon:** Oyun Alpha Dock'ta başlar. Trende iki biyo vagon ve bir taret vardır; ilk biyo vagon Ceres'e gidecek yükle doludur.
   - **PAZAR:** Yük al, sütunlara göre sırala, Otomatik Yükle, tamir kiti al.
   - **VAGON ve GELİŞTİRME:** Vagon al, sat, hurdaya ayır, sırasını değiştir; yakıt, mermi ve onarım al.
   - **ROTA:** Harita. İstasyonları sırayla tıkla, Güvenli, Kestirme veya Önerilen Rota'yı seç.
2. **Sefer:** Tren yalnız ileri ve geri gider. Güvenli hat daha az, kestirme daha çok tehlikelidir.
   - Asteroitler ve asteroit yağmurları vagonlara hasar verir veya bağlantıyı koparır.
   - Korsanlar trenin yanında uçup ateş eder. Aynı vagona yeterince isabet gelirse o vagon ve arkasındakiler kopar. Kestirmede ve fırtınalı hatta bazen **TOPLU BASKIN** olur.
   - Kopan vagona geri gidince yeniden bağlanır. Yol kenarındaki enkaz, yanında durunca çekilir.
   - Güneş fırtınası bir güvenli hattı geçici olarak tehlikeli yapar.
   - Sol üstteki **mini harita** istasyonları, döşeli hatları, seçili rotayı ve geminin anlık yerini gösterir. Kilitli istasyon `?` olarak durur. Yalnız yolda görünür, tıklanmaz.
3. **Varış:** Tren kendiliğinden kenetlenir. Hedefi o istasyon olan yük ödenir. Geride kalan kopuk vagonlar silinir.
   - Trene bağlı enkazın içi burada açılır ve ondan çıkan **kayıt** ekranın ortasında okunur. Üstündeki cümle enkazın içeriğine göre değişir. Birden çok enkaz ulaşırsa kayıtlar art arda gelir; beşinciden sonra yenisi gelmez.
   - Tren geri dönerse çıktığı istasyona yeniden kenetlenir; rota ve pazar aynı kalır.
4. **Yeni hatlar:** Helios, Kepler ve Vega kilitli başlar. Haritadan **HAT AL** ile hattı alınır, tren ilk kez varınca istasyon açılır.

**Kazanma:** Dört görev bitince oyun kazanılır. Görevler seferde sağ altta görünür.
1. Kilitli istasyonları aç.
2. Her istasyona yük teslim et.
3. Teslimatlardan para kazan.
4. Enkaz bul ve istasyona ulaştır. Yalnız yolda bulunup trene bağlı gelen enkaz sayılır; oyuncunun kendi kopan vagonu ve geride kalan enkaz sayılmaz.

**Kaybetme:** Oyun iki durumda biter:
- Yakıt biter ve oyuncu yakıt tankerini reddeder.
- Kokpitin canı biter ve oyuncu acil yardım gemisini reddeder.

Yardım ücretlidir; kredi yetmezse yalnız reddedilebilir.

### Vagonlar

| Vagon | Görevi |
| :--- | :--- |
| Kokpit (`Hull`) | Trenin başı. Kopmaz, satılmaz. |
| Biyo (`BioCargo`) | Değerli yük; doluyken zamanla bozulur. |
| Yolcu (`Passenger`) | Doluyken arızalanırsa geri sayım başlar. |
| Yük (`Freight`) | Bozulmaz ama ağırdır, treni yavaşlatır. |
| Taret (`Turret`) | Menzilindeki tehdide ateş eder; mermisi sınırlıdır. |
| Yakıt/Kriyo (`FuelCryo`) | Ek yakıt; bitişik biyo vagonun bozulmasını yavaşlatır. |
| İtici (`Thruster`) | Ek itki ve hız; daha çok yakıt harcar. |

Hasar üç aşamalıdır: çalışıyor, sarı arıza (vagon işini yapmaz), patlama. **Sarı renk yalnız arızalı vagonda kullanılır.**

---

## 2. Tuşlar

| Tuş | Ne yapar |
| :--- | :--- |
| `D` / `A` | Gaz / fren ve geri. `W`/`S` ve ok tuşları da çalışır. |
| `Shift` | Hızlan |
| `R` | Tren dururken en hasarlı vagonu tamir et (1 kit) |
| `Z` (basılı tut) | Seferde son 10 saniyeyi geri sar; sefer başına bir kez, ücretli |
| Sol tık | Seferde hedef seç; haritada istasyon seç |
| `T` / `M` | İstasyon ekranı / harita (yalnız istasyonda) |
| `D`, `W`, `→`, `↑` | İstasyonda: planlı rotayla sefere çık |
| `Ctrl+Z` / `Ctrl+Y` | İstasyonda: rota düzenlemesini geri al / yinele |
| `ESC` | Geri; açık ekran yoksa duraklat. Giriş yazısını ve enkaz kaydını da kapatır. |
| `Enter` | Oyun bitince yeniden başlat |

Liderlik tablosu duraklatma menüsünden, oyun sonu ve zafer ekranlarından açılır.

---

## 3. Mimari: üç katman

Bağımlılık yalnız aşağı doğrudur.

| Katman | Klasör | İçinde ne var |
| :--- | :--- | :--- |
| `Game.Runtime` | `Scripts/Runtime` | `MonoBehaviour`, girdi, ekranlar, ses, asset tanımları |
| `Game.Simulation` | `Scripts/Simulation` | Oyun kuralları, saf C# |
| `Game.Collections` | `Scripts/Collections` | Kendi yazdığımız veri yapıları ve sıralamalar, saf C# |

- Alttaki iki katmanda `noEngineReferences: true` açıktır; Unity'yi hiç görmezler.
- `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `List.Sort`, `Array.Sort` ve LINQ üç katmanda da yasaktır. `BannedApiTests` denetler.
- Değişen oyun durumu asset'e yazılmaz, saf C# tarafında tutulur.
- `Update`, `FixedUpdate` ve `LateUpdate` içinde bellek ayrılmaması hedeftir; diziler ve yazılar baştan hazırlanır.

**Sahneler:** `Boot` açılır ve `SectorFlight`'ı yükler. Sunumdaki `World` ve `Station` bizde tek sahnededir, çünkü istasyon ekranları aynı trenin, cüzdanın ve pazarın üstünde açılır.

---

## 4. Hocanın sunumundaki maddeler hangi dosyada

Yollar `Assets/_Project/` içindedir. `C/` = `Scripts/Collections`, `S/` = `Scripts/Simulation`, `R/` = `Scripts/Runtime`.

### Dünya, hikâye ve oyun döngüsü (slayt 3-4)

| Sunum | Dosya |
| :--- | :--- |
| World, story: kaybolan kardeşin izi | `Data/Story.asset`, `S/StoryLog.cs`, `R/IntroScreen.cs`, `R/StoryNoteScreen.cs` |
| Station: yolcular sırayla biner, yük alınır, vagon eklenir | `S/DockQueue.cs`, `S/StationMarket.cs`, `S/StationServices.cs`, `R/StationScreenController.cs` |
| Journey: rota, haydut, fırtına, telgraf | `S/Voyage.cs`, `S/RaidSchedule.cs`, `S/EventScheduler.cs`, `R/RadioSignalFeed.cs`, `R/MiniMapPanel.cs` |
| Market: satış; fiyat, ağırlık ve nadirliğe göre sıralama | `S/TripEconomy.cs`, `S/MarketBoard.cs`, `R/MarketPanel.cs` |
| Upgrade: yeni vagon, yeni hat, yeni şehir | `R/WagonPanel.cs`, `S/TrackNetwork.cs`, `R/TrackMapPanel.cs` |

### Veri yapıları (slayt 6 ve 13-18)

| Sunumdaki sınıf | Bizdeki sınıf ve dosya | Veri yapısı |
| :--- | :--- | :--- |
| `TrainChain`: kopma, araya girme, dönme | `ShipChain`, `S/ShipChain.cs` | `C/DoublyLinkedList.cs` |
| `PlatformQueue`: peron | `DockQueue`, `S/DockQueue.cs` | `C/RingQueue.cs`; VIP için `C/MinHeap.cs` |
| `PlatformQueue`: telgraf | `RadioSignalChannel`, `S/RadioSignalChannel.cs` | `C/RingQueue.cs` |
| `PlatformQueue`: dalgalar | `S/RaidQueue.cs` (korsan), `S/WaveQueue.cs` (asteroit) | `C/RingQueue.cs` |
| `TrackEditHistory`: geri al / yinele | `RouteEditHistory`, `S/RouteEditHistory.cs` | İki `C/ArrayStack.cs` + Command |
| `UIScreenStack`: Geri düğmesi | `S/UIScreenStack.cs` | `C/ArrayStack.cs` |
| `ObjectPool` | `C/ObjectPool.cs`; kullanan `R/SectorPoolManager.cs`, `R/StationDockController.cs` | `C/ArrayStack.cs` |
| `TimeCompass`: son 10 saniye | `S/BlackBoxRecorder.cs`, `R/TimeCompassController.cs` | `C/Deque.cs` |
| `EventScheduler`: VIP ve zamanlı olaylar | `S/EventScheduler.cs` | `C/MinHeap.cs` |
| `RoutePlanner`: BFS + Dijkstra | `S/RoutePlanning.cs` | `C/RingQueue.cs` (BFS), `C/MinHeap.cs` (Dijkstra) |

`RingQueue`, sunumun istediği dört yerden başka enkaz kayıtlarının sırasında da kullanılır (`S/StoryLog.cs`).

### Sıralamalar (slayt 17)

| Sunum | Dosya | Neden bu algoritma |
| :--- | :--- | :--- |
| Tek tek yük ekleme: Insertion Sort | `C/InsertionSort.cs`, kullanan `S/MarketBoard.cs` | Tablo zaten neredeyse sıralıdır |
| Pazar tablosu: Merge Sort | `C/StableMergeSort.cs`, kullanan `S/MarketBoard.cs` | Kararlıdır; önceki sıra korunur |
| 10.000+ satırlı liderlik: Hybrid Quick Sort | `C/HybridQuickSort.cs`, kullanan `S/Leaderboard.cs` | Yerinde çalışır, ortalamada hızlıdır |
| Auto-Arrange: bağlı listede Merge Sort | `SortInPlace` (`C/DoublyLinkedList.cs`), kullanan `S/ShipChain.cs` | Düğümler kopyalanmaz, yeniden bağlanır |
| Auto-Load: azalan sıralama + greedy | `S/GreedyCargoLoader.cs` | Değer/kütle oranı yeterince iyidir |
| En kârlı 5 rota: heap | `FindTopRoutes` (`S/RoutePlanning.cs`) | Hepsini sıralamak gerekmez |

### Kurallar, Unity temelleri ve süreç (slayt 7-12, 19-20)

| Sunum | Nerede |
| :--- | :--- |
| Kendi koleksiyonların, saf C# çekirdek | `Scripts/Collections`, `Scripts/Simulation`; denetleyen `Tests/EditMode/BannedApiTests.cs` |
| İnce MonoBehaviour | `Scripts/Runtime`; büyük kalan sınıflar için Bölüm 8 |
| Sayılar asset'te | `Data/`; tanım sınıfları `R/*Definition.cs`, `R/ShipFlightConfig.cs`, `R/VisualPaletteConfig.cs` |
| Prefab Variant | `Prefabs/Module_Base.prefab` ve ondan türeyen 6 `Module_*` prefab'ı |
| Kayıt `FixedUpdate`'te | `R/TimeCompassController.cs` |
| Vagon takibi `LateUpdate`'te | `R/ShipChainController.cs` |
| Abonelik `OnEnable` / `OnDisable` çiftinde | `R/RadioSignalFeed.cs`, `R/ShipChainController.cs`, `R/CorridorDefenseController.cs` |
| `RaycastNonAlloc` (nişan alma) | Kullanılmıyor: hedef, fizik ışını olmadan uzaklıkla bulunur (`S/CorridorCombatSimulation.cs`) |
| Boot, World, Station sahneleri | `Scenes/Boot.unity`, `Scenes/SectorFlight.unity` (World ve Station birlikte) |
| EditMode ve PlayMode testleri | `Tests/EditMode`, `Tests/PlayMode` |
| Git ayarları | `.gitattributes` (LFS, UnityYAMLMerge), `.gitignore`, `ProjectSettings/EditorSettings.asset` (Force Text) |

---

## 5. Sayılar hangi asset'te

Hepsi `Assets/_Project/Data/` altındadır.

| Asset | İçindeki sayılar |
| :--- | :--- |
| `GameRules.asset` | Başlangıç parası, görev hedefleri, tanker ve yardım gemisi, vagon sınırı, arıza eşiği, tamir süresi, enkaz, fırtına, VIP, yolcu sabrı, uyarı eşikleri |
| `Economy.asset` | Tamir kiti ve geri sarma ücreti, satış ve hurda oranı, teslim oranları, hat fiyatları |
| `*ModuleDef.asset` | Vagon fiyatı, can, kütle, kapasite; tarette menzil, hasar ve mermi |
| `Stations/*.asset` | Harita konumu, yakıt ve onarım fiyatı, kilit, satılan işler |
| `Cargo/*.asset` | Yükün değeri, kütlesi, krizi ve nadirliği |
| `AsteroidWaveDef.asset` | Asteroit ve yağmur sıklığı, hızı, hasarı |
| `RaiderWaveDef.asset` | Baskın olasılığı, gemi sayısı, kaç isabette kopma |
| `DefaultShipFlightConfig.asset` | Hız, itki, yakıt tüketimi, kütlenin etkisi |
| `Story.asset` | Sayı değil metin: giriş, beş kayıt, enkaz türüne göre cümleler, zafer cümlesi |

Kodda bazı varsayılan sayılar da durur. Bunlar asset verilmeyen yerlerde (çoğunlukla testlerde) kullanılır; oyun asset'i okur.

---

## 6. Veri yapıları ve Big-O

n = eleman, V = istasyon, E = hat, k = saklanan sonuç.

| Yapı | Zaman | Alan |
| :--- | :--- | :--- |
| `ArrayStack<T>` | `Push` amortize O(1); `Pop`, `Peek` O(1); `Clear` O(n) | O(n) |
| `RingQueue<T>` | `Enqueue`, `Dequeue` amortize O(1); iptal edilen eleman atlanır | O(n) |
| `Deque<T>` | Ekleme ve çıkarma O(1); dolunca en eskiyi ezer | O(kapasite), büyümez |
| `DoublyLinkedList<T>` | `AddLast`, `InsertAfter`, `Remove`, `SplitAfter`, `Concat` O(1); `Reverse` O(n) | O(n) |
| `MinHeap<TItem, TPriority>` | `Push`, `Pop`, `TryUpdatePriority` O(log n); eşitlikte ilk gelen önce | O(n) |
| `ObjectPool<T>` | `Rent` O(1), `Return` amortize O(1) | O(n) |
| `InsertionSort` | En iyi O(n), en kötü O(n²) | O(1) |
| `StableMergeSort` | O(n log n) | O(n), tampon baştan ayrılır |
| `HybridQuickSort` | Ortalama O(n log n), en kötü O(n²) | O(log n) çağrı yığını |
| `SortInPlace` (bağlı liste) | O(n log n) | O(1) |

`SplitAfter` sonrasındaki ilk `Count` okuması O(n), sonrakiler O(1)'dir.

| Sistem | Zaman |
| :--- | :--- |
| Durak sayısı (BFS), `ComputeHops` | O(V + E) |
| En hızlı yol (Dijkstra), `FindFastestPath` | O((V + E) log V) |
| En kârlı 5 rota, `FindTopRoutes` | Seçim O(n log k) |
| Güvenli rota düğmesi, `SafePathFinder` | O(V² + V·E), dizi tabanlı Dijkstra |
| Kara kutu kaydı | O(vagon sayısı); 500 kayıt, 4 MB altı |
| Vagon takibi | O(n) |
| Enkaz kaydı ekleme ve kapatma, `StoryLog` | O(1) |
| Mini haritada istasyon ve gemi yeri, `MapProjection` | Kurulum ve sorgu O(V) |
| Mini harita çizimi, `MiniMapPanel` | O(V² + rota uzunluğu); V = 6 |
| Taktiksel Diz | O(C(n,t) · 2^(n−t) · n); t = taret. Üstel ama vagon sayısı en fazla 11 |

Taktiksel Diz önce `SortInPlace` ile soğutma gruplarını kurar, sonra taretleri en çok vagonu koruyacak yerlere koyar.

---

## 7. Testler

Unity'de: **Window > General > Test Runner**. EditMode saf kuralları, PlayMode açık sahneyi dener. Bugün **EditMode'da 1025, PlayMode'da 16 test** vardır.

| Sunumdaki hedef | Test |
| :--- | :--- |
| Sarma ve büyüme sırayı korur | `RingQueueTests.Enqueue_AfterWrap_GrowKeepsOrder` |
| 200 adım geri alma haritayı ilk hâline döndürür | `RouteEditHistoryTests.TwoHundredSteps_…` |
| 500 kayıt, 4 MB altı | `BlackBoxRecorderTests.Recorder_Holds500Records_Under4Megabytes` |
| 200 istasyon / 600 hatta 1 ms altı | `RoutePlannerTests.FastestPath_On200Stations600Lines_…` |
| Eşit öncelikte varış sırası | `MinHeapTests.EqualPriority_FirstInFirstOut_EvenAfterGrow` |
| 10.000+ satır | `SortTests.HybridQuickSort_TenThousand_…`, `LeaderboardTests` |
| Yasaklı API | `BannedApiTests` |

Son eklenenlerin EditMode testleri: `MissionTests` (dört görev), `StoryLogTests` ve `StoryAssetTests` (kayıt sırası, metinlerin birebirliği), `MiniMapTests` (istasyon ve gemi yeri, `?` kuralı, panellerin üst üste binmemesi).

**PlayMode (16 test):**

| Dosya | Ne dener |
| :--- | :--- |
| `SceneFlowTests` | `Boot`, `SectorFlight`'ı açar |
| `WagonChainPlayTests` | Vagon eklenir; kopan vagon geri gelince bağlanır |
| `RewindPlayTests` | `Z` geçmişi aynen geri getirir |
| `FlightGcAllocTests` | Sakin, asteroitli ve telgraflı seferde kare döngüleri bellek ayırmaz |
| `ExpeditionPlayTests` | Hattı alınan istasyon ilk varışta açılır |
| `ReturnAndRescuePlayTests` | Geri dönüş, geride kalan vagonların silinmesi, kokpit yardımı |
| `PauseLeaderboardPlayTests` | Liderlik tablosu duraklatma menüsünden açılır |
| `StoryPlayTests` | Giriş bir kez çıkar; iki enkazın kaydı istasyonda art arda gelir; geri sarılan enkaz kayıt vermez |

---

## 8. Bilinen eksikler

- **Profiler kaydı eski:** Elimizdeki kayıtlar 15 Aralık'tan; bugünkü oyunu göstermez. `ProfilerCaptures/` Git'e de girmez, PR'a görüntü ayrıca eklenmelidir.
- **Büyük sınıflar:** `StarMapAndHudController` (yaklaşık 1700 satır), `StationScreenController` ve `CorridorDefenseController` (yaklaşık 1000'er satır) "ince MonoBehaviour" kuralına göre hâlâ büyüktür.
- **Ekran çizimi ölçülmüyor:** GC testleri `OnGUI`'yi saymaz.
- **Sahne farkı:** `World` ve `Station` ayrı sahne değildir (Bölüm 3).
- **İtibar etkisizdir:** `ReputationModel` durur ama fiyatı ve ödülü değiştirmez.
- **Hat almanın geri alması yoktur:** `Ctrl+Z` yalnız rota düzenlemesini geri alır.
- **Kalıntı bileşen:** `SectorWaveAndTurretTester` sahnede durur; tuşu yoktur, otomatik üretimi kapalıdır.
- **Kayıt yoktur:** Oyun kapanınca ilerleme saklanmaz.
- **Kullanılmayan cümle:** `Story.asset` içindeki yük enkazı cümlesi (`freightNote`) ekrana gelmez, çünkü oyunda içi yük dolu enkaz çıkmaz.
