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
- **`ChronoDrive` (Sabit Kapasiteli Deque):** `PushBack(in T)` (en eskiyi ezer), `TryPopBack(out T)`; **500 kayıt (50 Hz × 10 sn), `struct`, 0 GC, < 4 MB**.
- **Sıralama:** Tek tek ekleme → Insertion Sort; çoklu sütunlu pazar → Merge Sort (stable); 10.000+ satır → Hybrid Quick Sort; `ShipChain` Auto-Arrange → Linked List Merge Sort; Auto-Load → azalan sıralama + Greedy (değer/kütle); Top-5 rota → Heap kısmi sıralama O(n log k). Seçim gerekçesi PR'da açıklanır.
- **`MinHeap<TItem, TPriority>` & `RoutePlanner`:** `TryUpdatePriority` (decrease-key) O(log n); eşit öncelikte varış sırası (FIFO) ikincil anahtardır. Dijkstra (kenar maliyeti = `Mesafe × Tehlike Katsayısı`) 200 istasyon / 600 hat haritasında **< 1 ms** olmalıdır.

## 6. Test, Big-O, Git ve İş Akışı Kuralları
- **Testsiz Birleştirme Yok:** Her modül; sınır durumlarını (boş/dolu, wrap-around + grow, tek eleman, referans temizliği) kapsayan NUnit testleri, `/// <summary>` içinde **Big-O** zaman/alan notu, Zero-GC doğrulaması ve Unity Profiler kaydı ile teslim edilir.
- **Git:** `Force Text`, `Visible Meta Files`; prefab'larda çalış; `feature/<konu>` ve `fix/<konu>` dalları kullan; **`main` dalına doğrudan push yok**; **`.meta` dosyası asset'inden asla ayrılmaz**.
- **Kamera ve Yatay Koridor Hareket Kuralı:** İzometrik kamera açısında mekik sabit uzay koridorunda **yalnızca yatay eksende** gaz (hızlanma), fren (yavaşlama) ve `ChronoDrive` kullanarak ilerler; 360° serbest uçuş veya sağa-sola manevra yoktur.
- **Yandan Gelen Tehditler & Taret Savunma:** Asteroidler ve korsanlar ekranın üst/alt kenarlarından uyarı işaretleriyle belirip rotayı dik/çapraz kesen sabit yan hatlardan saldırır (karmaşık NavMesh/steering AI kapsam dışıdır). Yandan darbeler `DoublyLinkedList.SplitAfter` ile arka vagonları koparır; oyuncu geri dönüp `Concat` ile kenetlenir. Taretler en yakın yan tehdide otomatik kilitlenir; oyuncu sol tıkla hedef seçtiğinde (Tıkla-Odaklan) menzildeki taretler o hedefe öncelik verir.
- **Kesinleşen 6 Vagon Tipi (`ModuleKind`):** (1) `Hull` (Kokpit/Head, yüksek zırhlı, asla kopmaz), (2) `BioCargo` (organik doku, kırılgan, Bozulma Sayacı işler), (3) `Passenger` (kolonistler, hasarda yolcu kaybı cezası, koparsa kurtarılmalı), (4) `Freight` (bozulmasız ağır yük, hızlanma/fren mesafesini artırır), (5) `Turret` (yan tehditlere ateş eder, ortada önü/arkayı korur), (6) `FuelCryo` (ek yakıt + `DoublyLinkedList` `Prev`/`Next` komşu `BioCargo` bozulma hızını O(1) düşürür, vurulursa soğutma kaybı/patlama riski).
- **Aktif Checkpoint:** Bölüm 0, **Sprint 1**, **Sprint 2**, **Sprint 3** ve **Sprint 4** (Last Lifeline 6 vagon tipi + `BioCargo` bozulma / `FuelCryo` O(1) komşu soğutma, `StarMap`, `RoutePlan`, `INavigationCommand`, `RouteEditHistory` 200 adım Undo/Redo, `UIScreenStack<TScreen>`, yatay koridor uçuşu + kütle/yakıt, `CorridorCombatSimulation` yan saldırı & Tıkla-Odaklan taret, `CorridorDefenseController`, `StarMapAndHudController`, yeşil testler ve Profiler Zero-GC doğrulaması) tamamlandı. **Sıradaki adım (kullanıcı onayıyla):** Sprint 5 (Galaktik Pazar & Kargo — Insertion, Stable Merge, Hybrid Quick Sort, Linked List Merge Sort Auto-Arrange ve Greedy Auto-Load). Küçük adımlarla ilerle, her adımda Unity Test Runner onayı bekle ve yeni sınıfların katmanını açıkça belirt.
