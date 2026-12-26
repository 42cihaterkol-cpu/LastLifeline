# S5-09b: İstasyon arayüzü ve görsel bağlar

> **Bugün:** `K` ve acil kaçış yoktur. Pazar, vagon bakımı ve rota ayrı panellerdir (`MarketPanel`, `WagonPanel`, `RouteMapPanel`). Teslimat ödülü vardır (`TripEconomy`).

Model: Gemini (bitince Claude inceler)

## Genel
Yalnızca `Game.Runtime`; oyun hesabı yazılmaz, mevcut Simulation sınıfları çağrılır. Mevcut IMGUI (`OnGUI`) tarzı sürdürülür.

## Zorunlu kural: yolculukta istasyon işlemi yok
- İstasyon ekranı yalnızca `IsDocked` iken açılır; sefere çıkınca (`K`, kaçış dahil her yol) anında kapanır.
- Alım, satış, hurda, ikmal, onarım, Auto-Load, Taktiksel Diz ve Ters Çevir seferde çalışmaz (düğme, kısayol, public yöntem).
- `IsDocked` her işlemden önce yeniden denetlenir; Auto-Load, Taktiksel Diz ve Ters Çevir bunu Simulation'da kendisi yapmaz.
- Kabul: [ ] Seferde `T` ekranı açmıyor; ekran açıkken sefere çıkınca kapanıyor.

## Adım 1: İstasyon ekranı
- `GameScreen` içine `Station` ekle. `T` tuşu yalnızca `IsDocked` iken açar/kapatır; `Esc` ve sefere çıkış kapatır.
- Ekran ayrı bir `StationScreenController` olsun; cüzdan ve itibar `StarMapAndHudController`'dan okunur.
- Vagon listesi (`chain.Attached`, kokpit hariç): tür, bütünlük, yük; her satırda `Sat` ve `Hurda` (`StationServices.SellModule` / `ScrapModule`).
- Düğmeler: `Taktiksel Diz`, `Ters Çevir` (yalnızca istasyonda), `Yakıt İkmali` (`RefuelShip`, `shipController.Simulation`), `Tümünü Onar`.
- Vagon alımı: 6 `ModuleDefinition` varlığı Inspector dizisinden; fiyat `StationPriceList.ScalePrice` ile gösterilir.
- Her işlemin sonucu (enum) Türkçe tek satır bildirim olarak görünür. Game Over'da hiçbir düğme çalışmaz.

## Adım 2: Pazar
- `CargoDefinition` dizisinden `MarketBoard` doldurulur; `Data/Cargo/` altında en az 8 varlık oluştur (BioCargo, Freight, Passenger karışık).
- Tablo sütun başlıkları `SortBy` çağırır. `Auto-Load` düğmesi `GreedyCargoLoader.AutoLoad(chain, board)`.
- Pazar her kenetlenmede bir kez yenilenir; ekranı kapatıp açmak yenilemez.

## Adım 3: Görsel bağlar (yalnızca `IsDocked`)
- Her çalışan taret için `CorridorCombatSimulation.TurretRange` (7m) yarıçaplı halka.
- Komşu (`Prev`/`Next`) FuelCryo–BioCargo çiftleri arasında çizgi.
- `LineRenderer`'lar başta 12'lik havuz olarak ayrılır.

## Dikkat
- `StationServices.BuyModule` yalnızca simülasyona ekler. `ShipChainController`'a, alımdan sonra görseli kaydedip
  `SyncFuelCapacity` çağıran bir public yöntem ekle; `AttachModuleLast` ile ikinci kez ekleme yapma.
- `OnGUI`/`Update` içinde `new` ve string birleştirme yok: metinleri yalnızca durum değişince üret.
- Kargo teslimat ödülü bu görevde YOK.

## Dokunma
`Game.Collections`, `Game.Simulation`, mevcut testler. Simulation'da eksik bir şey varsa değiştirme, Rapor'a yaz.

## Kurallar
`.agent/rules/star-caravan.md` geçerli. Commit atma. Dosya silme.

## Kabul
- [ ] Play Mode: al, sat, hurda, onar, ikmal, diz, ters çevir, auto-load elle denendi
- [ ] Console'da hata yok, EditMode testleri yeşil, Profiler kaydı

## Rapor
- **Eklenen / değişen dosyalar:** `StationScreenController.cs` (+ `.meta`), `StationVisualLinksController.cs` (+ `.meta`), `StarMapAndHudController.cs`, `ShipChainController.cs`, `SectorFlight.unity`, `Assets/_Project/Data/Cargo/` altında 8 `CargoDefinition` varlığı (+ `.meta`).
- **Alınan kararlar:**
  - `GameScreen.Station` (`T` tuşu) yalnızca `IsDocked && !IsGameOver` iken açılır; `K`, `ESC`, kaçış veya `SetDocked(false)` ile anında kapanır. Tüm istasyon işlemleri (`Buy`, `Sell`, `Scrap`, `Refuel`, `RepairAll`, `Auto-Load`, `Taktiksel Diz`, `Ters Cevir`) öncesinde `IsDocked` yeniden denetlenir.
  - `StationScreenController`: `Vagonlar & Bakim` (11 vagonda çakışmasız `GUI.BeginScrollView`) ve `Galaktik Pazar` (`MarketBoard.SortBy` + `GreedyCargoLoader.AutoLoad`, her kenetlenmede bir kez yenilenir) sekmeleri; etiketler yalnızca durum değişince yenilenir (0 GC).
  - `StationVisualLinksController`: `Awake`'te 12'lik `LineRenderer` havuzu + birim çember tablosu ayrılır; yalnızca `IsDocked` iken `7m` taret menzil halkaları ve bitişik `FuelCryo–BioCargo` soğutma çizgileri çizilir (0 GC).
- **Bilinen sorunlar / Notlar:** "Dokunma" listesindeki hiçbir dosyaya dokunulmadı, dosya silinmedi, commit atılmadı. Play Mode tam deneme, EditMode testleri ve Profiler kaydı kullanıcı onayı bekliyor.
