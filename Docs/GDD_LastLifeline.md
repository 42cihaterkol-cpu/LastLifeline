# LAST LIFELINE — BIO-LOGISTICS: Oyun Tasarımı ve Teknik Mimari Dokümanı (GDD)

> *"Every module is a promise. Every shortcut is a gamble."*

**Motor & Teknoloji:** Unity 6 LTS, URP, Saf C# Veri Yapıları (`noEngineReferences: true`), PC Öncelikli + Steam Deck  
**Tür:** 3D İzometrik Uzay Lojistiği, Ticaret, Rota Planlama ve Hayatta Kalma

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
   - **Sefer sırasında rota menüsü kilitlidir (`IsDocked == false`)**; yalnızca **Tek Seçenekli Acil Durum Düğmesi** (en yakın güvenli istasyona görev ödülünü yakarak, itibar cezası ve yakıt maliyetiyle tek yönlü kaçış) aktiftir.
3. **Yolculuk (Sefer & Hayatta Kalma — Yatay Koridor):**
   - İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz, fren ve `ChronoDrive` (`SimulationTimeScale` üzerinden `%50` taktiksel yavaşlatma, ekstra yakıt ve soğuma süreli) ile ilerler; 360° serbest uçuş veya sağa-sola manevra yoktur.
   - Rölanti/bekleme sırasında da düşük oranda yakıt tüketimi ve yalnızca aktif yük taşıyan (`HasPayload == true`) `BioCargo` vagonlarında bozulma devam eder.
   - 500 kayıtlık (10 saniyelik) `Deque` yapısı **Kara Kutu / Telemetri Kayıtçısı** olarak fizik ve hasar durumunu kaydeder.
4. **Galaktik Pazar & Geliştirme (`IsDocked == true`):**
   - Koloni kriz etiketli (*"Salgın Uyarısı"*, *"İnşaat Seferberliği"* vb.) Galaktik Pazar tablosu, çok kriterli sıralama, `GreedyCargoLoader` otomatik yükleme ve `Taktiksel Diz` vagon optimizasyonu.

---

## 2. Kesinleşen 7 Vagon Tipi (`ModuleKind`)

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

- **Tehdit Tipleri (`ThreatKind`):** **Tekli Asteroidler** (`SingleAsteroid`), **Korsan Gemileri** (`Pirate`) ve özellikle Kestirme (`Shortcut`) hatlarında yoğunlaşan **Çok Dalgalı Asteroid Yağmurları** (`ShowerAsteroid` — `WaveTimer` + `WaveGap`). Tüm tehditler üst/alt kenarlardan uyarı işaretleriyle belirip sabit yan hatlardan saldırır (NavMesh/steering AI kapsam dışıdır; sabit boyutlu diziler + `ObjectPool`, 0 GC).
- **Asteroid Yağmuru Üçlü Taktiği:** (1) Durup yağmurun bitmesini bekleme (rölanti yakıt + `BioCargo` bozulması), (2) `Turret` + `Freight` tamponuyla savaşarak geçme veya (3) dalga aralarındaki boşluklardan gaz/frenle sıyrılma.
- **Taret Savunması:** Sınırlı `7m` yarıçapta en yakın tehdide otomatik kilitlenir; sol tıkla **Tıkla-Odaklan** seçilen hedef menzildeki taretlerde öncelik alır.
- **3 Aşamalı Vagon Hasarı (`ModuleHealthStage`):**
  - `%100–%31` **Aktif (`Active`)**
  - `<= %30` **Sarı Arıza (`Malfunctioning`):** `Turret` ateş etmez, `Thruster` itki vermez, `FuelCryo` soğutmaz/yakıt vermez; `BioCargo` ve `Passenger` vagonlarında ise yalnızca aktif yük/yolcu bulunanlarda (`HasPayload == true`) kritik geri sayım (ve bozulma) işler — boş taşınan yeni alınmış veya boşaltılmış vagonlarda sayaç çalışmaz.
  - `%0` **Patlama (`Destroyed`):** `DoublyLinkedList.Remove` ile silinir, arkasındaki sağlam vagonlar `SplitAfter` ile kopar; `FuelCryo` ise bitişik `Prev`/`Next` vagonlara alan hasarı uygular.
- **Ana Gövde Bölünmesi vs. Kopuk Parça Sadeleştirmesi:**
  - Ana bağlı gövdede iki tür `SplitAfter` tetiklenir: (a) vagonun ön/arka `%20` uç bağlantı bölgesine darbe (patlama olmadan) ve (b) orta vagonun `%0` patlaması. Sabit boyutlu kopuk/enkaz slot dizisiyle ana gövde art arda bölünebilir; oyuncu koridor ekseninde geri dönüp `Concat` ile kenetler (`MaxChainLength = 12` sınırı aşılmışsa enkaz `Concat` işlemi uyarı vererek engellenir).
  - **Kopuk Parça Sadeleştirmesi:** Kopan parçalar uzayda yan tehditlerden hasar alıp arızalanabilir veya `%0` canda yok olabilir ve belirli bir sürüklenme süresinden sonra kaybolur; **ancak kendi içinde tekrar `SplitAfter` yapmaz**.
- **Sabit Durarak Tamir (`|Speed| <= 0.05`):** Yalnızca mekik dururken `Freight` vagonundan `SpareParts` harcanarak sarı arızalı vagon onarılır (`R`).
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
  - Uzayda yakıt `0` olduğunda otomatik **Acil Çekici Hizmeti** devreye girer (yüksek kredi cezası + aktif kargo kontratlarının iptali).
  - Oyuncunun kredisi çekici masrafını karşılamıyorsa **VEYA** tüm yük/yolcu vagonları yok olup eldeki kredi yeni vagon satın almaya yetmiyorsa **İflas (Game Over)** gerçekleşir.

---

## 5. Sprint 5 & Sprint 6 Kesinleşen Teknik Kurallar

### Sprint 5: Galaktik Pazar, Kargo & Sıralama (`Game.Collections` & `Game.Simulation`)
- `Game.Collections` içinde sıfırdan 4 sıralama algoritması (0 hazır `Array.Sort`/`List.Sort`/LINQ):
  1. `InsertionSort` (envantere tek tek eklemede O(n) yakın-sıralı)
  2. `StableMergeSort` (çoklu sütunlu pazar tablosu, kararlı)
  3. `HybridQuickSort` (10.000+ satırlı tablolar, ortalama O(n log n))
  4. `DoublyLinkedList<T>.SortInPlace` (Linked List Merge Sort — düğüm yeniden bağlama, kopyasız)
- **Tek Tuş `Taktiksel Diz` (`TacticalOrderKey` + `SortInPlace`):** UI'da tek butonla çalıştırılır. `DoublyLinkedList<T>.SortInPlace` çağrılmadan önce vagonlar tek geçişte ($O(n)$, 0 GC) taranarak ön/arka `Freight` tamponu, `Turret` aralığı ve `FuelCryo–BioCargo` bitişik eşleşmesine göre dinamik bir **`TacticalOrderKey`** atanır; ardından `SortInPlace` düğümlerin `Prev`/`Next` işaretçilerini bu anahtar üzerinden $O(n \log n)$ sürede kopyasız yeniden bağlar (`Kokpit -> Freight -> Turret -> BioCargo + Bitişik FuelCryo + Passenger -> Turret -> Freight`).
- **İstasyonda Vagon Satma / Hurdaya Ayırma (`Sell / Scrap`):** İstasyonda (`IsDocked == true`) sağlam vagonlar değerinin belirli bir yüzdesine satılabilir; enkaz avcılığından (`Salvage`) çıkan boş veya bozuk içerikli vagonlar düşük bir hurda bedeliyle `DoublyLinkedList.Remove` kullanılarak zincirden çıkarılabilir.
- **Kapasite & İçerik Koruma Kuralları:** `MaxChainLength = 12` (Kokpit dahil; satın alma ve uzayda enkaz `Concat` sınırı) ve `HasPayload == true` (boş taşınan `BioCargo`/`Passenger` vagonlarında bozulma ve kritik geri sayım çalışmaz).
- **Koloni Kriz Etiketli Galaktik Pazar & `GreedyCargoLoader`:** *"Salgın Uyarısı"*, *"İnşaat Seferberliği"* gibi kriz çarpanlarına göre değer/kütle oranıyla azalan sıralama + açgözlü yükleme.

### Sprint 6: `ChronoDrive`, Kara Kutu `Deque`, `MinHeap` & `Dijkstra` Rotalama
- **`ChronoDrive` (`SimulationTimeScale`) ve Kara Kutu Telemetri `Deque` Ayrımı:**
  - `ChronoDrive` oynanışta yalnızca basılı tutulduğunda zamanı **`%50` yavaşlatan** (ekstra yakıt tüketimli ve soğuma süreli `Cooldown`) taktiksel bir sistem olarak çalışır; bu yavaşlatma `UnityEngine.Time.timeScale` yerine `Game.Simulation` içindeki **`SimulationTimeScale`** çarpanıyla uygulanır.
  - `500` kayıtlık (50 Hz × 10 sn, `< 4 MB`, 0 GC) sabit kapasiteli `Deque` veri yapısı ise zamanı geri sarmak yerine **Kara Kutu / Telemetri Kayıtçısı** olarak konumlandırılır (son 10 saniyenin fizik ve hasar durumunu kaydedip istasyonda veya çarpışma anında analiz/tekrar oynatma sunar).
- **`MinHeap<TItem, TPriority>` & `Dijkstra`:** FIFO eşit öncelik bağı + `TryUpdatePriority` (decrease-key O(log n)). Yıldız haritasında **Mavi (En Güvenli)** ve **Turuncu (En Kestirme)** rotaları aynı anda önizler (200 istasyon / 600 hat haritasında `< 1 ms`).

---

## 6. Katmanlı Mimari ve Mühendislik Kuralları

- `Game.Collections` (`noEngineReferences: true`) → hiç kimseye bağımlı değil.
- `Game.Simulation` (`noEngineReferences: true`) → yalnızca `Game.Collections`.
- `Game.Runtime` → ince `MonoBehaviour` köprüleri, `ScriptableObject` veri aktarımı, UI ve görselleştirme (`0 GC` sıcak döngüler).
- `Game.Tests.EditMode` & `PlayMode` → NUnit + `BannedApiTests` + `Is.Not.AllocatingGCMemory()` + Unity Profiler doğrulaması.
