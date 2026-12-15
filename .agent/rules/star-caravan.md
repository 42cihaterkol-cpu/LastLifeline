---
trigger: always_on
description: Star Caravan: Bio-Logistics (UNITY-101) proje anayasası — mimari sınırlar, yasaklı API'ler, Unity yaşam döngüsü, Zero-GC performans, veri yapısı sözleşmeleri, test ve Git kuralları.
---

# Last Lifeline (Bio-Logistics) — Bağlayıcı Proje Kuralları

> *"Every module is a promise. Every shortcut is a gamble."*

Bu kural dosyası her sohbette otomatik aktiftir. Tam detaylar için kök dizindeki `GEMINI.md` ile `Docs/` klasöründeki GDD ve ders PDF'ine başvur.

## 1. Katmanlı Mimari ve `.asmdef` Sınırları
- Bağımlılıklar yalnızca yukarıdan aşağıya tek yönlü akar:
  - `Assets/_Project/Scripts/Collections` (`Game.Collections.asmdef`): **Saf C#** (`noEngineReferences: true`). Sıfırdan yazılmış veri yapıları ve sıralama algoritmaları. Hiçbir katmana bağımlı olamaz.
  - `Assets/_Project/Scripts/Simulation` (`Game.Simulation.asmdef`): **Saf C#** (`noEngineReferences: true`). Yalnızca `Game.Collections` referansı alabilir (`ShipChain`, `DockQueue`, `RouteEditHistory`, `ChronoDrive`, `MarketBoard`, `AutoLoader`, `EventScheduler`, `RoutePlanner`).
  - `Assets/_Project/Scripts/Runtime` (`Game.Runtime.asmdef`): İnce Unity köprüsü (`Game.Collections` + `Game.Simulation`). Oyun matematiği veya veri yapısı algoritması barındırmaz.
  - `Assets/_Project/Scripts/Editor`: Özel Unity Editor araçları.
  - `Assets/_Project/Tests/EditMode` (`Game.Tests.EditMode.asmdef`) & `Assets/_Project/Tests/PlayMode`: Birim testleri, `BannedApiTests` ve sahne/fizik/geri sarma testleri.

## 2. Yasaklı API'ler ve Saf C# Çekirdek
- `Game.Collections` ve `Game.Simulation` içinde `System.Collections.Generic` altındaki `Stack`, `Queue`, `LinkedList`, `PriorityQueue` ile `List.Sort`, `Array.Sort`, `OrderBy` ve `System.Linq` kullanımı **KESİNLİKLE YASAKTIR** (`BannedApiTests` ile denetlenir).
- `Collections` ve `Simulation` katmanlarına `using UnityEngine;` veya `using UnityEditor;` eklenemez.

## 3. Unity Bileşen, Prefab, Yaşam Döngüsü ve Veri Tasarımı
- **Kalıtım yerine bileşim:** Küçük, tek sorumluluklu bileşenler kullan.
- **Prefab & Variants:** `Module_Cargo`, `Module_Shield`, `Module_Turret` türlerini ortak taban prefab'dan türet; sahnelerde manuel kopya bırakma.
- **`[SerializeField] private`:** Inspector alanlarını `public` yapma; `GetComponent` çağrılarını yalnızca `Awake` içinde yapıp önbellekle.
- **Yaşam Döngüsü:** `Awake` (referans önbellekleme) → `OnEnable` (event abone) → `Start` (diğer nesnelere erişim) → `FixedUpdate` (50 Hz fizik ve `ChronoDrive` kaydı) → `Update` (girdi ve oyun mantığı) → `LateUpdate` (kamera ve modül takibi) → `OnDisable` (abonelik kapatma, `OnEnable` ile eşli) → `OnDestroy` (temizlik).
- **Veri Odaklı Tasarım:** Statik tanımlar `Assets/_Project/Data/` içinde `ScriptableObject` (`[CreateAssetMenu]`, `[SerializeField, Min(...)] private`, salt-okunur property) olarak tutulur. **Play Mode'da SO üzerine yazılan değerler kalıcı olur;** bu yüzden çalışma zamanı durumları asla SO üzerinde değil, ayrı saf C# `struct` içinde saklanır.

## 4. Zero-GC ve Performans Kuralları
- `Update` ve `FixedUpdate` içinde `new`, LINQ, boxing, string birleştirme, `GetComponent` veya `Find` **yasaktır** (önceden ayrılmış diziler, `struct`, `StringBuilder` kullan).
- Sık `Instantiate`/`Destroy` yerine `ArrayStack<T>` tabanlı `ObjectPool` kullan.
- `Physics.RaycastAll` yerine `Physics.RaycastNonAlloc` + önceden ayrılmış dizi kullan.
- `SendMessage` ve string tabanlı event yerine C# `event` ve doğrudan referans kullan.
- Tahmine dayalı optimizasyon yapma: her sprint sonunda **Unity Profiler** ile ölçüp doğrula.

## 5. Veri Yapısı Sözleşmeleri ve Performans Hedefleri
- **`ArrayStack<T>`:** `Pop`/`Clear` sırasında referans temizliği; `RouteEditHistory` içinde 200 adım geri alma haritayı ilk durumuna birebir döndürmelidir (`Do` çağrısında `_redo.Clear()`).
- **`RingQueue<T>`:** Dairesel tampon + 2x `Grow()` (wrap-around sırasını koruyarak); `Dequeue` sırasında `_buffer[_head] = default;` ile referans temizliği; bekleme süresi dolan yolcular için iptal bayrağıyla atlama.
- **`DoublyLinkedList<T>` (`ShipChain`):** `AddLast`, `InsertAfter`, `Remove` O(1); `SplitAfter`, `Concat`, `Reverse`; `LateUpdate` modül takibi `Prev` üzerinden.
- **`ChronoDrive` (Sabit Kapasiteli Deque & Taktiksel Zaman Yavaşlatma):** `PushBack(in T)` (en eskiyi ezer), `TryPopBack(out T)`; **500 kayıt (50 Hz × 10 sn), `struct`, 0 GC, < 4 MB**. Taktiksel kullanımda basılı tutulduğunda zamanı `%50` yavaşlatır, saniyede ekstra yakıt tüketir ve ardından soğuma süresi (`Cooldown`) işler.
- **Sıralama (4 Algoritma + `Taktiksel Diz`):** `Game.Collections` altında tek tek ekleme → Insertion Sort; koloni kriz etiketli çoklu sütunlu pazar → Stable Merge Sort; 10.000+ satır → Hybrid Quick Sort; `DoublyLinkedList<T>.SortInPlace` (Linked List Merge Sort — UI'da tek **`Taktiksel Diz`** butonu: `Kokpit -> Freight -> Turret -> BioCargo + Bitişik FuelCryo + Passenger -> Turret -> Freight`); `GreedyCargoLoader` → azalan değer/kütle oranı; Top-5 rota → Heap kısmi sıralama O(n log k). Seçim gerekçesi PR'da açıklanır.
- **`MinHeap<TItem, TPriority>` & `RoutePlanner`:** `TryUpdatePriority` (decrease-key) O(log n); eşit öncelikte varış sırası (FIFO) ikincil anahtardır. Dijkstra (kenar maliyeti = `Mesafe × Tehlike Katsayısı`) haritada **Mavi (En Güvenli)** ve **Turuncu (En Kestirme)** rotaları aynı anda önizler (200 istasyon / 600 hat haritasında **< 1 ms**).

## 6. Test, Big-O, Git ve İş Akışı Kuralları
- **Testsiz Birleştirme Yok:** Her modül; sınır durumlarını (boş/dolu, wrap-around + grow, tek eleman, referans temizliği) kapsayan NUnit testleri, `/// <summary>` içinde **Big-O** zaman/alan notu, Zero-GC doğrulaması ve Unity Profiler kaydı ile teslim edilir.
- **Git:** `Force Text`, `Visible Meta Files`; prefab'larda çalış; `feature/<konu>` ve `fix/<konu>` dalları kullan; **`main` dalına doğrudan push yok**; **`.meta` dosyası asset'inden asla ayrılmaz**.
- **Kamera ve Yatay Koridor Hareket Kuralı:** İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz (hızlanma), fren (yavaşlama) ve `ChronoDrive` kullanarak ilerler; 360° serbest uçuş veya sağa-sola manevra yoktur. Rölanti/bekleme sırasında da düşük yakıt tüketimi ve `BioCargo` bozulması işler.
- **İstasyon Kilidi (`IsDocked`), Hizmetler, İtibar & İflas (Game Over):** Rota düzenleme, ticaret, krediyle **"Tümünü Onar"**, `Freight` `SpareParts` dolumu, yeni vagon satın alma ve vagon dizilimi (istasyonda `7m` taret menzil halkaları ve `FuelCryo–BioCargo` komşuluk bağları çizilir) yalnızca güvenli istasyonlarda (`IsDocked == true`) yapılabilir. Yüksek itibar VIP/yüksek ödemeli kontratları açar; düşük itibar yakıt ve yedek parça fiyatlarına zam uygular. Uzayda yakıt `0` olduğunda otomatik **Acil Çekici Hizmeti** (yüksek kredi cezası + aktif kargo iptali) çağrılır; kredi çekiciyi karşılamıyorsa veya tüm yük/yolcu vagonları yok olup kredi yeni vagon almaya yetmiyorsa **İflas (Game Over)** olur. Sefer sırasında rota menüsü kilitlidir; yalnızca **Tek Seçenekli Acil Durum Düğmesi** çalışır.
- **Yandan Gelen Tehditler, Asteroid Yağmurları & Taret Savunma:** Tehditler **Tekli Asteroidler** (`SingleAsteroid`), **Korsan Gemileri** (`Pirate`) ve özellikle Kestirme (`Shortcut`) rotalarında yoğunlaşan **Çok Dalgalı Asteroid Yağmurları** (`ShowerAsteroid` — sabit boyutlu diziler + `ObjectPool`, `WaveTimer`/`WaveGap`, bekleme vs. savaşma vs. sıyrılma üçlü taktiği) olarak üst/alt kenarlardan sabit yan hatlarda gelir (NavMesh/steering AI kapsam dışıdır). Taretler yalnızca kendi konumları merkezli sınırlı yarıçapı (`7m`, ~3–4 vagonluk alan) korur (uzun trenlerde kör noktalar oluşur); sol tıkla **Tıkla-Odaklan** hedefi menzildeki taretlerde öncelik alır.
- **3 Aşamalı Hasar, Bölünme Sadeleştirmesi, Sabit Tamir, Telemetri & Enkaz (`Salvage`):** Vagonlar `%100–%31` Aktif, `<= %30` Sarı Arıza (`Turret`/`Thruster`/`FuelCryo` durur; `BioCargo`/`Passenger` kritik geri sayıma girer), `%0` Patlama (`DoublyLinkedList.Remove` + arkadakiler kopar + `FuelCryo` `Prev`/`Next` alan hasarı) aşamalarından geçer. Ana gövdede ön/arka `%20` uç bağlantı darbesi veya `%0` patlama `SplitAfter` tetikler ve `Concat` ile kenetlenilir; **kopuk parçalar hasar alıp arızalanabilir veya `%0` canda yok olabilir ve sürüklenme süresi sonunda kaybolur, ancak kendi içinde tekrar `SplitAfter` yapmaz**. Sarı arızalı vagonlar seferde yalnızca dururken (`|Speed| <= 0.05`) `Freight` yedek parçasıyla onarılır; üst HUD parçalı vagon telemetri çubuğu (`Head → Tail` + önden arkaya kopuk sıra) gösterir. Tehlikeli rotalarda `HasDerelictSignal` enkazlarında üzerine gelindiğinde tek kelimelik zayıf telemetri ipucu (`DerelictHintKind`: *"Soğutma Sızıntısı"*, *"Zayıf Yaşam Sinyali"*, *"Ağır Metal"*) gösterilir; `Concat` ile çekilip istasyonda (`InspectDerelictsOnDock`) içeriği açığa çıkarılır.
- **Kesinleşen 7 Vagon Tipi (`ModuleKind`):** (1) `Hull` (Kokpit/Head, yüksek zırhlı, asla kopmaz, ayrı yükseltme ağacı yok), (2) `BioCargo` (Bozulma Sayacı işler), (3) `Passenger` (hasarda yolcu kaybı cezası), (4) `Freight` (bozulmasız ağır yük, hızlanma/fren mesafesini artırır), (5) `Turret` (sınırlı yarıçaplı yan savunma), (6) `FuelCryo` (ek yakıt + `Prev`/`Next` komşu `BioCargo` bozulmasını O(1) yavaşlatır), (7) `Thruster` (ek itki + azami hız bonusu, artan yakıt tüketimi; koparsa bonus düşer, kenetlenince geri gelir).
- **Aktif Checkpoint:** Bölüm 0, **Sprint 1**, **Sprint 2**, **Sprint 3** ve **Sprint 4 + GDD Kesinleştirme** (`Docs/GDD_LastLifeline.md`, 7 vagon tipi, `StarMap`, `RoutePlan` kilidi & `EmergencyEscapeProtocol`, `RouteEditHistory` 200 adım Undo/Redo, `UIScreenStack`, `CorridorCombatSimulation` Asteroid Yağmurları & `7m` taret + Tıkla-Odaklan, 3 aşamalı hasar, kopuk parçada alt-bölünme olmadan hasar/yok olma, `Speed == 0` tamir, `Head → Tail` + önden arkaya telemetri çubuğu `FillTelemetryOrder`, `DerelictHintKind` zayıf enkaz ipuçları, `CorridorDefenseController`, `StarMapAndHudController`, tüm EditMode testleri ve Play Mode/Profiler Zero-GC doğrulaması) tamamlandı. **Sıradaki adım (kullanıcı onayıyla):** Sprint 5 (`feature/sprint-5-market-cargo` — `Insertion`, `Stable Merge`, `Hybrid Quick`, `DoublyLinkedList.SortInPlace`, **`Taktiksel Diz`**, koloni kriz etiketli Galaktik Pazar, istasyon hizmetleri/itibar/iflas ve `GreedyCargoLoader`). Küçük adımlarla ilerle, her adımda Unity Test Runner onayı bekle ve yeni sınıfların katmanını açıkça belirt.
