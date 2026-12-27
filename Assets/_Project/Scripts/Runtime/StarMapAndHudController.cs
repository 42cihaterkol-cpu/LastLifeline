using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Game.Collections;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="UIScreenStack{TScreen}"/> için ekran kimlikleri. Katman: <c>Game.Runtime</c>.
    /// </summary>
    public enum GameScreen
    {
        FlightHud = 0,
        StarMapEditor = 1,
        PauseMenu = 2,
        Station = 3,
        Leaderboard = 4,
        Victory = 5,
        FuelRescue = 6,

        /// <summary>Yeni oyunun giriş yazısı.</summary>
        Intro = 7,

        /// <summary>İstasyona ulaşan enkazdan çıkan kayıt.</summary>
        StoryNote = 8,
    }

    /// <summary>
    /// Yıldız Haritası'ndaki tıklamaları (çizimi <see cref="RouteMapPanel"/> yapar), istasyon kenetlenme kilidini (<c>IsDocked</c>), seferde yakıt
    /// bitince çağrılan yakıt tankerini, önceden ayrılmış sabit boyutlu <b>Parçalı Vagon Telemetri
    /// Çubuğunu</b> ve enkaz açığa çıkarma (<c>InspectDerelictsOnDock</c>) bildirimlerini yöneten ince HUD/UI köprüsü.
    /// Katman: <c>Game.Runtime</c>.
    /// </summary>
    public sealed class StarMapAndHudController : MonoBehaviour
    {
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private CorridorDefenseController defenseController;
        [Tooltip("Boşsa sahnede bulunur.")]
        [SerializeField] private RadioSignalFeed radioFeed;
        [Tooltip("Hedef, tanker, enkaz, fırtına ve VIP ayarları (Data/GameRules).")]
        [SerializeField] private GameRulesDefinition rules;
        [Tooltip("Tamir kiti, geri sarma, satış ve ödeme oranları (Data/Economy).")]
        [SerializeField] private EconomyDefinition economy;
        [SerializeField] private bool showOverlay = true;

        private EconomyRules _economy;
        private StarMap _starMap;
        private TrackNetwork _tracks;
        private TrackMapPanel _trackPanel;
        private RoutePlan _routePlan;
        private RouteEditHistory _history;
        private UIScreenStack<GameScreen> _screenStack;

        private ReputationModel _reputationModel;
        private CreditWallet _wallet;
        private bool _isGameOver;
        private GameOverCause _gameOverCause;
        private bool _isPaused;
        private string _statusNotice = string.Empty;
        // Varış yazıları baştan kurulur: [istasyon, açılan enkaz sayısı]
        private readonly string[,] _arrivalTexts = new string[RouteMapView.StationCount + 1, ShipChain.MaxChainLength + 1];
        // İlk varışta açılan istasyonun yazısı; dizinler aynı
        private readonly string[,] _openedTexts = new string[RouteMapView.StationCount + 1, ShipChain.MaxChainLength + 1];
        private readonly string[] _lostTexts = new string[ShipChain.MaxChainLength + 1];
        // Teslimat tutarı yazıya ancak çizilirken eklenir (Update içinde yazı birleştirilmez)
        private string _deliveryNotice;
        private int _deliveryNoticePay;
        private string _topWarningMessage = string.Empty;
        private float _topWarningTimer;
        private bool _wasDocked;
        private Voyage _voyage;
        private StationBackdrop _station;
        private TimeCompassController _timeCompass;
        private WreckSchedule _wrecks;
        private StormShow _stormShow;
        private StormView _stormView;
        private CorridorCameraFollow _cameraFollow;
        private StationScreenController _stationScreen;
        private Camera _camera;
        private RescueShips _rescues;
        private readonly MenuWindow _menuWindow = new MenuWindow();
        private PauseScreen _pauseScreen;
        private GameOverScreen _gameOverScreen;
        private VictoryScreen _victoryScreen;
        private LeaderboardScreen _leaderboardScreen;
        private IntroScreen _introScreen;
        private StoryNoteScreen _noteScreen;
        private StoryLog _storyLog;
        private VictoryRules _victory;
        private MissionPanel _missions;
        private float _lastCorridorDistance;
        private string _voyageText = string.Empty;
        // [hedef istasyon][kalan metre]; Awake içinde haritadaki en uzun hatta göre kurulur
        private string[][] _voyageTexts;

        private RouteMapView _mapView;
        private RouteMapTexts _mapTexts;
        private RouteMapPanel _mapPanel;
        private readonly RouteConfirm _routeConfirm = new RouteConfirm();
        private RouteNotice _routeNotice;
        private RouteDraft _draft;
        private bool _mapDirty = true;
        private RoutePlanner _planner;
        private RouteAdvisor _advisor;
        private WorldEvents _worldEvents;
        private readonly TelegraphDisplay _telegraphDisplay = new TelegraphDisplay();
        private TelegraphTexts _telegraphTexts;
        private TelegraphBanner _telegraphBanner;
        private HudTexts _hudTexts;
        private FlightHudScreen _flightHud;
        private SystemAlerts _systemAlerts;
        private const int StartStation = StationContracts.AlphaDock;
        private const string ExpeditionHint = "Rota keşfedilmemiş istasyonda bitiyor; önce oraya var, sonra devam et.";
        private const string DepartHint = "D / W ile yola çık.";
        private JourneyGrowth _growth;

        // Bu varışta artan ücret; durum yazısına bir kez eklenir
        private int _raisedPay;
        private AudioFeedback _audio;

        /// <summary>Oyunun asset'teki genel kuralları. O(1).</summary>
        public GameRulesDefinition Rules => rules;

        /// <summary>Asset'teki fiyat ve oranlar; ilk erişimde bir kez okunur, bileşenlerin uyanma sırası önemli değildir. O(1).</summary>
        public EconomyRules Economy => _economy ??= economy != null
            ? economy.ToRules()
            : throw new System.InvalidOperationException("Ekonomi asset'i bağlı değil (Data/Economy).");

        /// <summary>İstasyon asset'lerinden kurulan harita; ilk erişimde bir kez kurulur. O(1).</summary>
        public StarMap Map => _starMap ??= StarMap.CreateRing(
            GetComponent<StationScreenController>().BuildMapNodes(), rules.UnitsPerMapUnit, rules.ShortcutHazard);

        /// <summary>Kilitli istasyonlar ve satın alınan hatlar; ilk erişimde bir kez kurulur. O(1).</summary>
        public TrackNetwork Tracks => _tracks ??= new TrackNetwork(
            Map, GetComponent<StationScreenController>().BuildLocks(), StartStation, Economy);

        public RoutePlan Plan => _routePlan;
        public RouteEditHistory History => _history;
        public WorldEvents WorldEvents => _worldEvents;

        /// <summary>Enkaz kayıtlarının sırası. O(1).</summary>
        public StoryLog StoryLog => _storyLog;
        public UIScreenStack<GameScreen> ScreenStack => _screenStack;
        public ReputationModel ReputationModel => _reputationModel;
        public CreditWallet Wallet => _wallet;
        public int Credits => _wallet != null ? _wallet.Balance : 0;
        public float Reputation => _reputationModel != null ? _reputationModel.Value : 0f;
        public float PendingReward => EstimateIncome(out _);
        public float EffectivePendingReward => _reputationModel != null ? _reputationModel.CalculateReward(PendingReward) : PendingReward;

        /// <summary>Bağlı yüklerin şu anki teslimat değeri; <paramref name="full"/> hasarsız değerdir. O(n), 0 GC.</summary>
        private float EstimateIncome(out float full)
        {
            float current = 0f;
            full = 0f;
            if (chainController != null && chainController.Chain != null)
            {
                TripEconomy.Estimate(chainController.Chain, out current, out full, Economy);
            }

            return current;
        }
        public bool IsGameOver => _isGameOver;

        /// <summary>Mekik iki istasyon arasındaysa <c>true</c>. O(1).</summary>
        public bool IsVoyageActive => _voyage.IsActive;

        /// <summary>Etapta alınan yol. O(1).</summary>
        public float VoyageProgress => _voyage.Progress;

        /// <summary>Seferde, oyun sürerken ve üstte başka ekran yokken <c>true</c>. O(1), 0 GC.</summary>
        public bool CanUseTimeCompass => !_isGameOver && _voyage.IsActive && !_rescues.IsActive
            && _screenStack.TryPeek(out GameScreen top) && top == GameScreen.FlightHud;

        /// <summary>Yardım gemisi (yakıt veya kokpit) sorulurken, yaklaşırken veya çalışırken <c>true</c>; o sürede geri sarma kaydı tutulmaz. O(1).</summary>
        public bool IsWaitingForTanker => _rescues.HoldsShip;

        /// <summary>Tankerin borusu kokpite bağlı mı; depo yalnızca o zaman dolar. O(1).</summary>
        public bool IsFuelHoseConnected => _rescues.IsHoseConnected;

        /// <summary>Yardım gemisi tamir edilen kokpitin veya vagonun yanında mı. O(1).</summary>
        public bool IsRepairShipHere => _rescues.IsRepairShipHere;

        /// <summary>Tamir kolları vagonu tutuyor mu. O(1).</summary>
        public bool AreRepairArmsGripping => _rescues.AreArmsGripping;

        /// <summary>Üst HUD'da 3 saniyelik uyarı gösterir. O(1), 0 GC.</summary>
        public void ShowWarning(string message) => Warn(message);

        /// <summary>Geri sarılan etap yolunu, koridor mesafesini ve hattaki fırtınayı birlikte uygular. O(1), 0 GC.</summary>
        public void RestoreVoyage(float progress, float corridorDistance)
        {
            _voyage.RestoreProgress(progress);
            _lastCorridorDistance = corridorDistance;
            if (defenseController != null)
            {
                defenseController.RestoreLegStorm(IsLegStormActive());
            }

            _wrecks.Rewind(progress, chainController != null && chainController.Chain.ContainsModule(_wrecks.ModuleId));
        }

        private void Awake()
        {
            if (rules == null)
            {
                throw new System.InvalidOperationException("Oyun kuralları asset'i bağlı değil (Data/GameRules).");
            }

            StoryDefinition story = rules.Story != null
                ? rules.Story
                : throw new System.InvalidOperationException("Hikâye asset'i bağlı değil (Data/Story, GameRules içinden).");
            _storyLog = new StoryLog(story.WreckLogCount);
            _hudTexts = new HudTexts(rules.Wagons.MaxRepairKits);

            // Aynı nesnedeki bileşen: istasyon ve fiyat asset'leri oradadır
            _stationScreen = GetComponent<StationScreenController>();
            _starMap = Map;
            _tracks = Tracks;
            if (chainController != null)
            {
                chainController.StartingCargoValuePerUnit = Economy.FallbackValuePerUnit;
                chainController.StartingCargoUnits = rules.Growth.StartCargoUnits;
            }

            _trackPanel = new TrackMapPanel(Economy);
            BuildVoyageTexts();
            _planner = new RoutePlanner(_starMap, Economy, _tracks);
            CreateWorldEvents();
            AlertTuning alerts = rules.Alerts;
            _systemAlerts = new SystemAlerts(in alerts);
            _routePlan = new RoutePlan(_starMap, startNodeId: StartStation, initialCapacity: 32, isDocked: true);
            _voyage = new Voyage(_routePlan);
            _history = new RouteEditHistory(initialCapacity: 64);
            _routeNotice = new RouteNotice(rules.RouteNoticeSeconds);
            _draft = new RouteDraft(_routePlan, _history, _tracks);
            _advisor = new RouteAdvisor(_routePlan, _draft, _history, _planner, rules.StormRouteCostFactor);
            _screenStack = new UIScreenStack<GameScreen>(8);
            _screenStack.Push(GameScreen.FlightHud);
            // Sahne her yeni oyunda bir kez kurulur; giriş yazısı da yalnızca burada açılır
            _screenStack.Push(GameScreen.Intro);

            _reputationModel = new ReputationModel(rules.StartingReputation);
            _wallet = new CreditWallet(rules.StartingCredits);
            _growth = new JourneyGrowth(rules.Growth, Economy);
            _victory = new VictoryRules(rules.GoalStations, rules.GoalEarnings, rules.GoalOpenedStations, rules.GoalWrecks);
            _missions = new MissionPanel(_victory);
            _flightHud = new FlightHudScreen(_hudTexts, new WagonBar(_hudTexts, LoadSilhouettes(), Turret.Ammo),
                new AlertBanners(WagonTexts.BuildKindLabels(), in alerts), _telegraphBanner, _missions,
                new MiniMapPanel(_starMap, _routePlan, _tracks, _voyage), Economy.RewindPrice, rules.Wagons.MaxWagons);
            _wrecks = new WreckSchedule((uint)System.Environment.TickCount * 0x85EBCA6Bu, rules.Wreck);
            _camera = Camera.main;
            _cameraFollow = _camera != null ? _camera.GetComponent<CorridorCameraFollow>() : null;
            _stormShow = new StormShow(rules.StormShow);
            _stormView = new StormView(_camera);
            _rescues = new RescueShips(rules, _menuWindow, _wallet, shipController, chainController, defenseController);
            _pauseScreen = new PauseScreen(_menuWindow, rules.Sound.StepPercent);
            _gameOverScreen = new GameOverScreen(_menuWindow);
            _victoryScreen = new VictoryScreen(_menuWindow, story.VictoryText);
            _introScreen = new IntroScreen(_menuWindow, story.IntroText);
            _noteScreen = new StoryNoteScreen(_menuWindow, story, _storyLog);
            _leaderboardScreen = new LeaderboardScreen(_menuWindow);
            _isGameOver = false;
            _wasDocked = true;
            _station = new GameObject("StationBackdrop").AddComponent<StationBackdrop>();
            _station.Configure(rules.StationViewMargin);
            if (defenseController != null)
            {
                defenseController.SetStations(_station.Obstacles);
            }

            _mapView = new GameObject("RouteMapView").AddComponent<RouteMapView>();
            _mapView.Initialize(_starMap);
            _mapView.ShowStorm(_worldEvents);
            _mapTexts = new RouteMapTexts(
                _starMap, _routePlan, _draft, _tracks, _planner, _advisor, _worldEvents, _reputationModel, Economy, EstimateFuel, ShowerPercent);
            _mapPanel = new RouteMapPanel(
                _mapView, _mapTexts, _trackPanel, _telegraphBanner, _starMap, _routePlan, _draft, _tracks, _worldEvents);
            _history.HistoryChanged += MarkMapDirty;
            if (radioFeed == null)
            {
                radioFeed = FindAnyObjectByType<RadioSignalFeed>();
            }

            _timeCompass = new GameObject("TimeCompass").AddComponent<TimeCompassController>();
            _timeCompass.Initialize(this, shipController, chainController, defenseController, Economy.RewindPrice,
                rules.RewindHoldSeconds, rules.RewindSpeed);
            _audio = new GameObject("AudioFeedback").AddComponent<AudioFeedback>();
            _audio.Configure(rules.Sound, chainController);
        }

        private void OnEnable()
        {
            if (_worldEvents == null)
            {
                return;
            }

            _worldEvents.StormChanged += HandleStormChanged;
            _worldEvents.StormLinesChanged += HandleStormLinesChanged;
            _worldEvents.VipArrived += HandleVipArrived;
            _worldEvents.VipLeft += HandleVipLeft;
            if (radioFeed != null)
            {
                radioFeed.OnSignalReceived += HandleTelegraph;
            }

            if (chainController != null)
            {
                chainController.WagonDestroyed += HandleWagonDestroyed;
                chainController.SalvageEnded += HandleSalvageEnded;
            }

            if (defenseController != null)
            {
                defenseController.MassRaidStarted += HandleMassRaidStarted;
            }
        }

        /// <summary>Taretin satılan vagon asset'indeki değerleri. O(vagon türü), 0 GC.</summary>
        private TurretSpec Turret
        {
            get
            {
                ModuleDefinition definition = _stationScreen.FindPurchasable(ModuleKind.Turret);
                return definition != null ? definition.Turret : TurretSpec.Default;
            }
        }

        private void Start()
        {
            // Zincir ve savaş kendi Awake'lerinde kurulur; asset değerleri ilk adımdan önce burada verilir
            if (chainController != null)
            {
                chainController.Configure(rules);
            }

            if (defenseController != null)
            {
                defenseController.ConfigureTurrets(Turret);
            }

            RefreshDanger();
            ArriveAtStation();
            _rescues.Build(_stationScreen, _station.Obstacles);
        }

        private void OnDisable()
        {
            if (_worldEvents == null)
            {
                return;
            }

            _worldEvents.StormChanged -= HandleStormChanged;
            _worldEvents.StormLinesChanged -= HandleStormLinesChanged;
            _worldEvents.VipArrived -= HandleVipArrived;
            _worldEvents.VipLeft -= HandleVipLeft;
            if (radioFeed != null)
            {
                radioFeed.OnSignalReceived -= HandleTelegraph;
            }

            if (chainController != null)
            {
                chainController.WagonDestroyed -= HandleWagonDestroyed;
                chainController.SalvageEnded -= HandleSalvageEnded;
            }

            if (defenseController != null)
            {
                defenseController.MassRaidStarted -= HandleMassRaidStarted;
            }
        }

        /// <summary>"Hedef | Kalan" yazılarını her istasyon için, oraya giden en uzun hattın her metresine bir kez kurar.</summary>
        private void BuildVoyageTexts()
        {
            var longest = new int[RouteMapView.StationCount + 1];
            for (int i = 0; i < _starMap.EdgeCount; i++)
            {
                RouteEdge edge = _starMap.GetEdgeAt(i);
                longest[edge.ToNodeId] = Mathf.Max(longest[edge.ToNodeId], Mathf.CeilToInt(edge.Distance));
            }

            for (int station = 1; station < longest.Length; station++)
            {
                string arrived = GetStationName(station) + " istasyonuna kenetlendin";
                _arrivalTexts[station, 0] = arrived + ". T: istasyon ekranı, M: harita.";
                for (int wrecks = 1; wrecks <= ShipChain.MaxChainLength; wrecks++)
                {
                    _arrivalTexts[station, wrecks] = arrived + ": " + wrecks + " enkaz vagonunun içeriği açığa çıktı.";
                }

                for (int wrecks = 0; wrecks <= ShipChain.MaxChainLength; wrecks++)
                {
                    _openedTexts[station, wrecks] = "Yeni istasyon açıldı! " + _arrivalTexts[station, wrecks];
                }
            }

            for (int lost = 0; lost < _lostTexts.Length; lost++)
            {
                _lostTexts[lost] = WagonMessages.Lost(lost);
            }

            _voyageTexts = new string[longest.Length][];
            for (int station = 1; station < longest.Length; station++)
            {
                string prefix = "Hedef: " + GetStationName(station) + " | Kalan: ";
                var texts = new string[longest[station] + 1];
                for (int remaining = 0; remaining < texts.Length; remaining++)
                {
                    texts[remaining] = prefix + remaining;
                }

                _voyageTexts[station] = texts;
            }
        }

        private void CreateWorldEvents()
        {
            WorldEventSettings settings = rules.ToWorldEvents();
            _worldEvents = new WorldEvents(_starMap, in settings, (uint)System.Environment.TickCount, _tracks);
            _telegraphTexts = new TelegraphTexts(_starMap);
            _telegraphBanner = new TelegraphBanner(_telegraphTexts, _telegraphDisplay);
        }

        /// <summary>Mesajı telgraf kuyruğuna ekler. O(1), 0 GC.</summary>
        private void Telegraph(SignalPriority priority, TelegraphKind kind, int argument = 0, int stationId = 0)
        {
            if (radioFeed != null)
            {
                radioFeed.PublishSignal(priority, stationId, TelegraphCode.Encode(kind, argument));
            }
        }

        private void HandleVipArrived()
            => Telegraph(SignalPriority.Trade, TelegraphKind.VipArrived, _worldEvents.VipStationId);

        private void HandleVipLeft()
            => Telegraph(SignalPriority.Trade, TelegraphKind.VipLeft, _worldEvents.VipStationId);

        private void HandleWagonDestroyed(int moduleId, ModuleKind kind)
            => _systemAlerts.NotifyWagonDestroyed(moduleId, kind);

        private void HandleMassRaidStarted() => _systemAlerts.NotifyMassRaid();

        private void TickSystemAlerts()
        {
            if (_isGameOver || _isPaused)
            {
                return;
            }

            ShipChain chain = chainController != null ? chainController.Chain : null;
            float fuel = shipController != null ? shipController.CurrentState.Fuel : 0f;
            float maxFuel = shipController != null ? shipController.CurrentState.MaxFuel : 0f;
            if (_systemAlerts.Evaluate(chain, fuel, maxFuel, Time.deltaTime))
            {
                _audio?.Play(SfxKind.Alert);
            }
        }

        private void HandleTelegraph(RadioSignal signal) => _telegraphBanner.Receive(in signal);

        /// <summary>Geri sarma başlarken ekrandaki mesajı kaldırır ve akışı bekletir. O(1), 0 GC.</summary>
        public void BeginTelegraphRewind()
        {
            _telegraphDisplay.BeginRewind(Time.time);
            if (radioFeed != null)
            {
                radioFeed.SetPaused(true);
            }
        }

        /// <summary>Geri sarılan sürede gelen mesajları kuyruktan siler; olaylar yeniden yaşanınca yeniden gelirler. O(n), 0 GC.</summary>
        public void EndTelegraphRewind(float rewoundSeconds)
        {
            if (radioFeed != null)
            {
                radioFeed.DropNewerThan(_telegraphDisplay.RewoundTo(rewoundSeconds));
            }
        }

        /// <summary>Mesaj yalnızca göründüğü ekranda akar ve süresi dolunca kalkar. O(1), 0 GC.</summary>
        private void TickTelegraph()
        {
            bool visible = _screenStack.TryPeek(out GameScreen top) && TelegraphBanner.IsShownOn(top);
            if (radioFeed != null)
            {
                radioFeed.SetPaused(!visible);
            }

            _telegraphDisplay.Tick(visible, Time.deltaTime);
        }

        /// <summary>Olay saatini ilerletir ve trenin fırtınada olup olmadığını savunmaya bildirir. O(V²), 0 GC.</summary>
        private void TickWorldEvents()
        {
            bool flying = _voyage.IsActive;
            _worldEvents.Tick(Time.deltaTime, flying ? _voyage.DestinationNodeId : _routePlan.StartNodeId);

            if (defenseController != null)
            {
                defenseController.SetLegStorm(IsLegStormActive());
            }
        }

        /// <summary>Seferdeki tren fırtına alanının içindeyse <c>true</c>. O(V), 0 GC.</summary>
        private bool IsLegStormActive() => _worldEvents.IsTrainInStorm(_voyage);

        /// <summary>Tren fırtınanın içinde mi; ekran, ses ve titreşim buna uyar. O(1).</summary>
        public bool IsInStorm => _stormShow.IsInside;

        /// <summary>Kızıllığın gücü (0..1). O(1).</summary>
        public float StormStrength => _stormShow.Strength;

        /// <summary>
        /// Fırtınanın görüntüsünü, titreşimini ve giriş uyarısını yürütür. Geri sararken de çalışır: kayıttaki yere dönen tren
        /// alandan çıkınca kızıllık söner; o sırada uyarı çıkmaz. O(V), 0 GC.
        /// </summary>
        private void TickStormShow()
        {
            if (_stormShow.Tick(Time.deltaTime, !_isGameOver && IsLegStormActive(), announce: !_timeCompass.IsRewinding))
            {
                _audio?.Play(SfxKind.Warning);
            }

            _stormView.Show(_stormShow.Strength);
            if (_cameraFollow != null)
            {
                _stormShow.Shake(out float right, out float up);
                _cameraFollow.SetShake(right, up);
            }
        }

        /// <summary>Alan yeni bir hatta değdi veya çekildi: öneriler o anki yerinden kaçınır, rota yazıları yenilenir. O(1), 0 GC.</summary>
        private void HandleStormLinesChanged()
        {
            if (_worldEvents.Storm == StormPhase.None)
            {
                _advisor.ClearStorm();
            }
            else
            {
                _advisor.SetStorm(_worldEvents.Field);
            }

            _mapDirty = true;
        }

        /// <summary>Fırtına belirince, başlayınca ve bitince telgrafla duyurur. O(V), 0 GC.</summary>
        private void HandleStormChanged()
        {
            _mapDirty = true;

            // Geri sarılan fırtına duyurulmaz; yeniden yaşanınca duyurulur
            if (!_timeCompass.IsRewinding)
            {
                if (_worldEvents.Storm == StormPhase.Warning)
                {
                    _audio?.Play(SfxKind.Warning);
                }

                Telegraph(
                    SignalPriority.Hazard,
                    _worldEvents.Storm == StormPhase.Warning ? TelegraphKind.StormWarning
                        : _worldEvents.Storm == StormPhase.Active ? TelegraphKind.StormStarted
                        : TelegraphKind.StormEnded,
                    _worldEvents.Field.NearestStation());
            }
        }

        /// <summary>Fırtına uyarısı veya durumu; fırtına yoksa <c>null</c>. O(1), 0 GC.</summary>
        public string StormText
            => _telegraphTexts.Storm(_worldEvents.Storm, _worldEvents.Field.NearestStation());

        /// <summary>Kalan süreyi hazır yazılardan verir (yukarı yuvarlar). O(1), 0 GC.</summary>
        public string SecondsText(float seconds) => _hudTexts.Seconds(seconds);

        private void LateUpdate()
        {
            ApplyPause(IsStoryOpen() || IsPauseMenuOpen() || IsRescueOfferOpen() || (IsLeaderboardOpen() && !_isGameOver));
            UpdateRouteMap();
        }

        private void OnDestroy()
        {
            _rescues?.Dispose();
            _stormView?.Dispose();

            // timeScale sahne değişse de kalır; yeni sahne donuk başlamasın
            if (_isPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private bool IsPauseMenuOpen()
        {
            return !_isGameOver && _screenStack != null
                && _screenStack.TryPeek(out GameScreen top) && top == GameScreen.PauseMenu;
        }

        /// <summary>Zamanı durdurur veya sürdürür; duraklatmada hedef seçme tıklaması da kapanır. O(1), 0 GC.</summary>
        private void ApplyPause(bool paused)
        {
            if (paused == _isPaused)
            {
                return;
            }

            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (defenseController != null)
            {
                defenseController.enabled = !paused;
            }

            _audio?.SetPaused(paused);
        }

        private void UpdateEngineAudio()
        {
            if (_audio == null)
            {
                return;
            }

            bool inFlight = !_isGameOver && !_routePlan.IsDocked && !_timeCompass.IsRewinding && !IsRescueOfferOpen();
            float speed = shipController != null ? shipController.CurrentState.Speed : 0f;
            float maxSpeed = shipController != null && shipController.Simulation != null
                ? Mathf.Max(1f, shipController.EstimateCruiseSpeed() * 1.25f)
                : 12f;
            _audio.UpdateEngine(inFlight, speed, maxSpeed, _isPaused);

            ShipChain chain = chainController != null ? chainController.Chain : null;
            bool repairing = !_isGameOver && !_timeCompass.IsRewinding && chain != null
                && (chain.IsRepairing || _rescues.IsRepairing);
            _audio.UpdateRepairLoop(repairing, _isPaused);

            bool towing = inFlight && chain != null
                && chain.FreeWreck != null && chain.FreeWreck.Value.SalvageRemaining > 0f;
            _audio.UpdateTowLoop(towing, _isPaused);

            float asteroidVolume = inFlight && defenseController != null
                ? defenseController.CalculateAsteroidAudioVolume()
                : 0f;
            _audio.UpdateAsteroidLoop(inFlight, asteroidVolume, _isPaused);

            float raiderVolume = inFlight && defenseController != null
                ? defenseController.CalculateRaiderAudioVolume()
                : 0f;
            _audio.UpdateRaiderEngineLoop(inFlight, raiderVolume, _isPaused);

            float rescueVolume = !_isGameOver && !_routePlan.IsDocked && !_timeCompass.IsRewinding ? _rescues.EngineVolume : 0f;
            _audio.UpdateStormLoop(_stormShow.Volume, _isPaused);
            _audio.UpdateTankerEngineLoop(rescueVolume > 0f, rescueVolume, _isPaused);
        }

        private void Update()
        {
            TickStormShow();
            UpdateEngineAudio();

            // Geri sararken yol, yakıt, olay saati ve tuşlar beklemede; durumu kayıt belirler
            if (_timeCompass.IsRewinding)
            {
                _systemAlerts.Clear();
                return;
            }

            AdvanceVoyage();
            TickRescues();
            TickSystemAlerts();

            if (_isGameOver)
            {
                Keyboard gameOverKb = Keyboard.current;
                if (gameOverKb != null && (gameOverKb.enterKey.wasPressedThisFrame || gameOverKb.numpadEnterKey.wasPressedThisFrame))
                {
                    RestartScene();
                }
                else if (gameOverKb != null && gameOverKb.escapeKey.wasPressedThisFrame && IsLeaderboardOpen())
                {
                    _screenStack.TryPop(out _);
                }

                return;
            }

            TickWorldEvents();
            TickTelegraph();

            if (_topWarningTimer > 0f)
            {
                _topWarningTimer = Mathf.Max(0f, _topWarningTimer - Time.deltaTime);
            }

            if (!_routePlan.IsDocked && _screenStack.TryPeek(out GameScreen activeScreen)
                && (activeScreen == GameScreen.StarMapEditor || activeScreen == GameScreen.Station))
            {
                CloseStarMapIfOpen();
            }

            if (_wasDocked && !_routePlan.IsDocked)
            {
                CloseStarMapIfOpen();
            }

            _wasDocked = _routePlan.IsDocked;

            TickRouteConfirm();

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            // Yardım sorusuna yalnızca düğmelerle cevap verilir
            if (IsRescueOfferOpen())
            {
                return;
            }

            // Hikâye, duraklatma, liderlik ve zafer ekranında yalnızca ESC çalışır
            if (IsStoryOpen() || IsPauseMenuOpen() || IsLeaderboardOpen() || IsVictoryOpen())
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    HandleBackOrPause();
                }

                return;
            }

            if (kb.mKey.wasPressedThisFrame)
            {
                ToggleStarMapScreen();
            }

            if (kb.tKey.wasPressedThisFrame)
            {
                ToggleStationScreen();
            }

            // Yüklü vagonun satış sorusu açıksa ESC yalnızca onu kapatır
            if (kb.escapeKey.wasPressedThisFrame && (_stationScreen == null || !_stationScreen.TryCancelSellAsk()))
            {
                HandleBackOrPause();
            }

            if (_routePlan.IsDocked && (kb.dKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame
                || kb.rightArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                && _screenStack.TryPeek(out GameScreen drivingScreen) && drivingScreen == GameScreen.FlightHud)
            {
                DepartStation();
            }

            if (_routePlan.IsDocked)
            {
                bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                if (ctrlHeld && kb.zKey.wasPressedThisFrame)
                {
                    UndoRouteEdit();
                }
                else if (ctrlHeld && kb.yKey.wasPressedThisFrame)
                {
                    _history.Redo();
                }
            }
        }

        private void OnGUI()
        {
            if (!showOverlay || _screenStack == null)
            {
                return;
            }

            _mapPanel.EnsureStyles();
            _flightHud.EnsureStyles(_mapPanel.TextStyle, _mapPanel.ButtonStyle);
            _menuWindow.EnsureStyles(_mapPanel.TitleStyle, _mapPanel.TextStyle, _mapPanel.ButtonStyle);
            GameScreen current = _screenStack.TryPeek(out GameScreen top) ? top : GameScreen.FlightHud;

            DrawFlightHud(current);

            if (current == GameScreen.Leaderboard)
            {
                HandleMenuAction(_leaderboardScreen.Draw());
                return;
            }

            if (_isGameOver)
            {
                HandleMenuAction(_gameOverScreen.Draw(_gameOverCause));
                return;
            }

            if (current == GameScreen.StarMapEditor && _routePlan.IsDocked)
            {
                DrawRouteMap();
            }
            else if (current == GameScreen.PauseMenu)
            {
                HandleMenuAction(_pauseScreen.Draw(_routePlan.IsDocked, _audio.Volume));
            }
            else if (current == GameScreen.Victory)
            {
                HandleMenuAction(_victoryScreen.Draw());
            }
            else if (current == GameScreen.Intro)
            {
                HandleMenuAction(_introScreen.Draw());
            }
            else if (current == GameScreen.StoryNote)
            {
                HandleMenuAction(_noteScreen.Draw());
            }
            else if (current == GameScreen.FuelRescue)
            {
                HandleMenuAction(_rescues.Draw());
            }
        }

        /// <summary>Planlanan rotanın ilk etabına ayrılır; rota boşsa oyuncuyu uyarır.</summary>
        public void DepartStation()
        {
            if (_isGameOver || !_routePlan.IsDocked)
            {
                return;
            }

            if (_routePlan.EdgeCount == 0 || !_starMap.TryGetEdge(_routePlan.GetEdgeIdAt(0), out RouteEdge firstLeg))
            {
                Warn("Önce rota planla (M tuşu).");
                return;
            }

            float tank = shipController != null ? shipController.CurrentState.Fuel : 0f;
            float needed = EstimateFuel(firstLeg.Distance, out _);
            if (_advisor.ShouldWarnFuel(needed, tank, Time.unscaledTime))
            {
                Warn($"Yakıt yetmez (~{needed:F0}/{tank:F0})! T: yakıt al. Yine de çıkmak için tekrar gaz ver.");
                return;
            }

            if (!_voyage.TryDepart())
            {
                return;
            }

            _advisor.ResetFuelWarning();
            _routeConfirm.Cancel();
            _draft.ForgetChoice();
            _rescues.BeginLeg(StationServices.RepairPrice(_reputationModel, _stationScreen != null ? _stationScreen.Prices : null));

            _history.Clear();
            CloseStarMapIfOpen();
            _lastCorridorDistance = shipController != null ? shipController.CurrentState.CorridorDistance : 0f;
            _station.Depart(_voyage.DestinationNodeId, firstLeg.Distance);
            SetUndocked();
            if (defenseController != null)
            {
                RefreshDanger();
                defenseController.BeginLeg(firstLeg.Kind == RouteEdgeKind.Shortcut);
            }

            _wrecks.BeginLeg(rules.WreckChance(firstLeg.Kind == RouteEdgeKind.Shortcut), firstLeg.Distance);
            _wasDocked = false;
            _statusNotice = "Sefer başladı. Vazgeçersen A ile istasyona geri dön.";
        }

        private void AdvanceVoyage()
        {
            if (_isGameOver || !_voyage.IsActive || shipController == null)
            {
                return;
            }

            float distance = shipController.CurrentState.CorridorDistance;
            float delta = distance - _lastCorridorDistance;
            _lastCorridorDistance = distance;

            if (_voyage.TryReturn(delta))
            {
                DockAt(_voyage.OriginNodeId, opened: false);
                return;
            }

            if (_voyage.Advance(delta))
            {
                // İstasyon, yük teslim edilmeden önce açılır
                DockAt(_voyage.DestinationNodeId, _tracks.Arrive(_voyage.DestinationNodeId));
                return;
            }

            if (defenseController != null)
            {
                defenseController.SetStationApproach(_voyage.Remaining <= defenseController.StationClearDistance);
                defenseController.SetDockDistance(_voyage.Remaining, _voyage.Progress);
            }

            UpdateLegThreats();
            SpawnWreckIfDue();

            _voyageText = HudTexts.Pick(_voyageTexts[_voyage.DestinationNodeId], Mathf.CeilToInt(_voyage.Remaining));
        }

        /// <summary>İstasyona yanaşır: geride kalan vagonları siler, enkazları açar, buraya gelen yükü teslim eder, görevleri işler; hepsi bittiyse zafer ekranını bir kez açar. Enkaz kaydı en üstte açılır, zafer onun altından gelir. Varışta ve geri dönüşte aynıdır. O(n).</summary>
        /// <param name="station">Yanaşılan istasyon.</param>
        /// <param name="opened">İstasyon bu varışla ilk kez mi açıldı.</param>
        private void DockAt(int station, bool opened)
        {
            _history.Clear();
            _draft.ForgetChoice();
            ArriveAtStation(); // geri sarma kayıtları burada silinir
            LeaveLostWagons();
            int inspected = RevealWrecks();
            _statusNotice = (opened ? _openedTexts : _arrivalTexts)[station, Mathf.Clamp(inspected, 0, ShipChain.MaxChainLength)];
            bool won = opened && _victory.RecordOpening();
            for (int i = 0; i < inspected; i++)
            {
                won |= _victory.RecordWreck();
            }

            if (chainController != null && chainController.Chain != null)
            {
                int pay = TripEconomy.Deliver(
                    chainController.Chain, _wallet, _reputationModel, station, Economy);
                if (pay > 0)
                {
                    _audio?.Play(SfxKind.Money);
                    _deliveryNotice = _statusNotice;
                    _deliveryNoticePay = pay;
                    Telegraph(SignalPriority.Trade, TelegraphKind.Delivery, pay, station);
                    won |= _victory.RecordDelivery(station, pay);
                }
            }

            _missions.Refresh(_victory);
            _raisedPay = _growth.RecordArrival(WagonCount, _victory.AverageProgress) ? _growth.PayPercent : 0;
            GiveStationAid();
            if (won)
            {
                _victoryScreen.SetEarnings(_victory.Earnings);
                _screenStack.Push(GameScreen.Victory);
            }

            if (_storyLog.HasNote)
            {
                _screenStack.Push(GameScreen.StoryNote);
            }
        }

        /// <summary>Kokpit hariç bağlı vagon sayısı. O(1).</summary>
        private int WagonCount => chainController != null && chainController.Chain != null ? chainController.Chain.AttachedCount - 1 : 0;

        /// <summary>Pazardaki yeni yüklerin ücreti (değerin yüzdesi); oyun büyüdükçe artar. O(1).</summary>
        public int PayPercent => _growth.PayPercent;

        /// <summary>Yolun tehlikesini trenin boyuna ve görevlere göre ayarlar. O(1), 0 GC.</summary>
        private void RefreshDanger()
        {
            if (defenseController != null)
            {
                defenseController.SetGrowth(rules.Growth, _growth.DangerLevel(WagonCount));
            }
        }

        /// <summary>Yük taşıyamaz hâle gelmiş ve parası yetmeyen oyuncuya bedava onarım veya yük vagonu verir. Varışta bir kez çağrılır. O(n).</summary>
        private void GiveStationAid()
        {
            ModuleDefinition freight = _stationScreen.FindPurchasable(ModuleKind.Freight);
            if (freight == null || chainController == null || chainController.Chain == null)
            {
                return;
            }

            StationPrices prices = _stationScreen.Prices;
            StationServices.CheckBuyModule(
                chainController.Chain, _wallet.Balance, _reputationModel, ModuleKind.Freight, out int freightPrice, prices);
            switch (StationAid.Check(
                chainController.Chain, _wallet.Balance, freightPrice, StationServices.RepairPrice(_reputationModel, prices),
                out DLNode<ShipModuleState> broken))
            {
                case AidKind.RepairWagon:
                    chainController.Chain.RepairModuleFull(broken);
                    _statusNotice = "İstasyon arızalı yük vagonunu bedava onardı. T: pazardan yük al.";
                    break;
                case AidKind.FreightWagon:
                    chainController.AttachModuleLast(freight);
                    _statusNotice = "Yük vagonun kalmadı: istasyon bedava bir yük vagonu verdi. T: pazardan yük al.";
                    break;
            }
        }

        /// <summary>Kopup geride kalan vagonları siler ve oyuncuya kaç vagon kaybettiğini söyler. O(n), 0 GC.</summary>
        private void LeaveLostWagons()
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            int lost = chain != null ? chain.AbandonDetached() : 0;
            if (lost > 0)
            {
                Warn(HudTexts.Pick(_lostTexts, lost));
            }
        }

        /// <summary>Etabın enkazını, yaklaşınca yan şeride bırakır ve telgrafla haber verir. Bırakma anı dışında O(1), 0 GC.</summary>
        private void SpawnWreckIfDue()
        {
            if (!_wrecks.TrySpawn(_voyage.Progress, out float ahead) || chainController == null || _stationScreen == null)
            {
                return;
            }

            ModuleDefinition definition = _stationScreen.FindPurchasable(WreckSchedule.KindOf(_wrecks.Outcome));
            DLNode<ShipModuleState> node = chainController.SpawnWreck(
                definition, ahead, _wrecks.Outcome, _wrecks.IsTopLane, _station.Obstacles);
            if (node != null)
            {
                _wrecks.ModuleId = node.Value.ModuleId;
                Telegraph(SignalPriority.Trade, TelegraphKind.WreckSighted, node.Value.IsInTopLane ? 1 : 0);
            }
        }

        /// <summary>Varışta bağlı enkazların içeriğini açar, duyurur ve kayıtlarını sıraya koyar; geride kalan enkazı kaldırır. O(n).</summary>
        private int RevealWrecks()
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            if (chain == null)
            {
                return 0;
            }

            chain.RemoveFreeWreck();
            for (DLNode<ShipModuleState> n = chain.Hull.Next; n != null; n = n.Next)
            {
                if (n.Value.IsUninspectedDerelict)
                {
                    Telegraph(SignalPriority.Trade, TelegraphKind.WreckRevealed, (int)n.Value.HiddenDerelictOutcome);
                    _storyLog.Deliver(n.Value.HiddenDerelictOutcome);
                }
            }

            return chain.InspectDerelictsOnDock();
        }

        private void HandleSalvageEnded(SalvageStep result)
        {
            _statusNotice = result == SalvageStep.Attached
                ? "Enkaz bağlandı. İçeriği istasyonda açılacak."
                : "Tren hareket etti: enkaz çekme iptal.";
        }

        private void SetUndocked()
        {
            if (shipController != null)
            {
                shipController.SetDocked(false);
            }

            if (defenseController != null)
            {
                defenseController.SetSafeZone(false);
            }
        }

        /// <summary>Etapta bekleyen yağmuru ve baskını zamanı gelince başlatır.</summary>
        private void UpdateLegThreats()
        {
            if (defenseController != null)
            {
                defenseController.TryStartLegShower(_voyage.Progress / _voyage.LegLength, _voyage.LegLength);
                defenseController.UpdateLegRaid(_voyage.Progress, _voyage.LegLength);
            }
        }

        /// <summary>Treni durdurur, tehditleri gönderir, Zaman Pusulası'nı yeniler ve istasyonu trenin yanına getirir.</summary>
        private void ArriveAtStation()
        {
            if (shipController != null)
            {
                shipController.SetDocked(true);
            }

            if (defenseController != null)
            {
                defenseController.SetSafeZone(true);
            }

            _timeCompass.RenewAtStation();
            _station.Dock(shipController != null ? shipController.transform.position : Vector3.zero, _routePlan.StartNodeId);
        }

        /// <summary>İstasyonun adı; bilinmiyorsa boş. O(1).</summary>
        public string GetStationName(int nodeId)
        {
            return _starMap.TryGetNode(nodeId, out StarNode node) ? node.Name : string.Empty;
        }

        /// <summary>Yıldız Haritası ekranını yalnızca istasyondayken (<c>IsDocked</c>) açar veya kapatır.</summary>
        public void ToggleStarMapScreen()
        {
            if (!_routePlan.IsDocked)
            {
                _topWarningMessage = "Rota menüsü yalnızca güvenli istasyonlarda açılabilir!";
                _topWarningTimer = 3.0f;
                return;
            }

            if (_screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.StarMapEditor);
            }
        }

        /// <summary>İstasyon ekranını yalnızca istasyondayken (<c>IsDocked</c>) açar veya kapatır.</summary>
        public void ToggleStationScreen()
        {
            if (_isGameOver)
            {
                return;
            }

            if (!_routePlan.IsDocked)
            {
                _topWarningMessage = "İstasyon ekranı yalnızca güvenli istasyonlarda açılabilir!";
                _topWarningTimer = 3.0f;
                return;
            }

            if (_screenStack.TryPeek(out GameScreen top) && top == GameScreen.Station)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.Station);
            }
        }

        /// <summary>
        /// Panel yanındaki düğmeler için: açık istasyon ekranının veya haritanın yerine istenen ekranı koyar; ekranlar üst
        /// üste birikmediği için <c>ESC</c> tek basışta geri döner. Zaten açıksa etkisizdir. O(k), 0 GC.
        /// </summary>
        public void ShowDockScreen(GameScreen screen)
        {
            if (_isGameOver || !_routePlan.IsDocked)
            {
                return;
            }

            while (_screenStack.TryPeek(out GameScreen top) && (top == GameScreen.Station || top == GameScreen.StarMapEditor))
            {
                if (top == screen)
                {
                    return;
                }

                _screenStack.TryPop(out _);
            }

            _screenStack.Push(screen);
        }

        private void CloseStarMapIfOpen()
        {
            if (_screenStack == null)
            {
                return;
            }

            while (_screenStack.TryPeek(out GameScreen top) && top != GameScreen.FlightHud)
            {
                _screenStack.TryPop(out _);
            }
        }

        /// <summary>Geri (<c>ESC</c>) tuşu: üst ekran varsa kapatıp öncekine döner; ana HUD'daysa duraklatma menüsünü açar.</summary>
        public void HandleBackOrPause()
        {
            if (_screenStack.TryPeek(out GameScreen top) && top == GameScreen.StoryNote)
            {
                CloseNote();
            }
            else if (_screenStack.CanGoBack)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.PauseMenu);
            }
        }

        /// <summary>Uçuş ekranını o anki durumla çizer; oyuncu enkazı isterse çekmeyi başlatır. O(n), yazılar değişmedikçe 0 GC.</summary>
        private void DrawFlightHud(GameScreen current)
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            ShipFlightState ship = shipController != null ? shipController.CurrentState : default;
            EstimateIncome(out float fullIncome);
            var state = new FlightHudState
            {
                Screen = current,
                IsGameOver = _isGameOver,
                IsDocked = _routePlan.IsDocked,
                IsRewinding = _timeCompass.IsRewinding,
                IsRewindReady = _timeCompass.IsReady,
                Chain = chain,
                Speed = ship.Speed,
                Fuel = ship.Fuel,
                Credits = Credits,
                Income = EffectivePendingReward,
                FullIncome = _reputationModel != null ? _reputationModel.CalculateReward(fullIncome) : fullIncome,
                Events = _worldEvents,
                Alerts = _systemAlerts,
                StormAlpha = _stormShow.NoticeAlpha,
                Warning = _topWarningTimer > 0f ? _topWarningMessage : null,
                Voyage = _voyageText,
                Tanker = _rescues.PhaseText,
                Footer = _hudTexts.Footer(StatusNotice(), chainController != null ? chainController.LastRepairMessage : null),
                Camera = shipController != null ? _camera : null,
                FlightPlaneY = shipController != null ? shipController.FlightPlaneY : 0f,
            };

            if (defenseController != null && defenseController.Combat != null && defenseController.Combat.IsAsteroidShowerActive)
            {
                state.IsRaining = true;
                state.IsRainOnShortcut = defenseController.Combat.CurrentShower.IsShortcutRoute;
            }

            if (_routePlan.IsDocked)
            {
                state.NextStop = NextStopText();
            }

            if (_flightHud.Draw(in state) && chain != null)
            {
                chain.TryStartSalvage(state.Speed);
            }

            if (defenseController != null)
            {
                defenseController.LabelFreeArea = _flightHud.MiniMapPixels;
            }
        }

        private string NextStopText()
        {
            if (_routePlan.EdgeCount == 0)
            {
                return "M: rota planla";
            }

            int stop = _routePlan.GetStopAt(1);
            return _hudTexts.NextStop(stop, GetStationName(stop), _routePlan.EdgeCount);
        }

        private static Texture2D[] LoadSilhouettes()
        {
            var silhouettes = new Texture2D[StationPrices.KindCount];
            for (int i = 0; i < silhouettes.Length; i++)
            {
                silhouettes[i] = Resources.Load<Texture2D>("Hud/Silhouette_" + ((ModuleKind)i).ToString());
            }

            return silhouettes;
        }

        /// <summary>Durum yazısı; varışta kazanılan tutarı ve artan ücreti ilk çizimde bir kez ekler. O(1).</summary>
        private string StatusNotice()
        {
            if (_deliveryNotice != null)
            {
                if (ReferenceEquals(_statusNotice, _deliveryNotice))
                {
                    _statusNotice = _deliveryNotice + " Teslimat: +" + _deliveryNoticePay + " kr.";
                }

                _deliveryNotice = null;
            }

            if (_raisedPay > 0)
            {
                _statusNotice += " Yüklerin ücreti arttı: %" + _raisedPay + ".";
                _raisedPay = 0;
            }

            return _statusNotice;
        }

        private void UpdateRouteMap()
        {
            bool open = !_isGameOver && _routePlan.IsDocked
                && _screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor;
            _mapView.SetVisible(open);

            if (!open)
            {
                _draft.Reset();
                _trackPanel.Reset();
                _routeNotice.Hide();
                _mapDirty = true;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 point = mouse.position.ReadValue();
                int stationIndex = _mapView.HitStation(point);
                if (stationIndex >= 0)
                {
                    _audio?.Play(SfxKind.Click);
                    ToggleWaypoint(stationIndex + 1);
                }
            }

            if (_mapDirty)
            {
                RefreshDanger(); // haritadaki yağmur yüzdesi trenin şimdiki boyuna göredir
                RefreshRouteMap();
            }
        }

        /// <summary>Tıklanan istasyonu uğranacaklar sırasına ekler; sıradaki son istasyona tekrar tıklamak çıkarır.</summary>
        private void ToggleWaypoint(int nodeId)
        {
            switch (_draft.Toggle(nodeId))
            {
                case RouteDraftResult.AlreadyThere:
                    Warn("Rota zaten burada bitiyor; önce başka bir istasyon seç.");
                    break;
                case RouteDraftResult.StationLocked:
                    Warn(TrackMapPanel.HintOf(_tracks.Check(nodeId, _routePlan.IsDocked, Credits)));
                    break;
                case RouteDraftResult.ExpeditionEndsHere:
                    Warn(ExpeditionHint);
                    break;
            }

            _mapDirty = true;
        }

        /// <summary>Seçilen istasyonları tıklama sırasıyla gezen rotayı tek Undo adımında ekler.</summary>
        private void PlanWaypoints(RouteEdgeKind kind)
        {
            switch (_draft.Plan(kind))
            {
                case RouteDraftResult.NothingSelected:
                    Warn("Önce haritadan istasyonları sırayla seç.");
                    break;
                case RouteDraftResult.ExpeditionEndsHere:
                    Warn(ExpeditionHint);
                    break;
                case RouteDraftResult.Done:
                    _topWarningTimer = 0f;
                    _routeNotice.Show(kind == RouteEdgeKind.Shortcut ? RouteChoice.Shortcut : RouteChoice.Safe, Time.unscaledTime);
                    break;
            }
        }

        /// <summary>
        /// İstasyondayken seçili ve kilitli rotayı tek hamlede temizler; Geri Al ile geri getirilebilir. O(L).
        /// </summary>
        private void ClearRoute()
        {
            if (!_draft.CanClear)
            {
                return;
            }

            CancelRouteConfirm();
            _advisor.Forget();
            _mapTexts.ForgetSuggestion();
            _routeNotice.Hide();
            _topWarningTimer = 0f;

            _draft.Clear();
            _mapDirty = true;
        }

        /// <summary>Harita yazılarını ve hatlarını yalnızca bir şey değiştiğinde yeniler; rota varsa ve depoya sığıyorsa onu kilitler.</summary>
        private void RefreshRouteMap()
        {
            _mapDirty = false;
            _mapPanel.RefreshModel();
            _mapTexts.Refresh(
                shipController != null ? shipController.CurrentState.Fuel : 0f,
                shipController != null ? shipController.CurrentState.MaxFuel : 0f);
            if (_routePlan.EdgeCount == 0 || _mapTexts.IsRouteTooLong)
            {
                CancelRouteConfirm();
                return;
            }

            _mapTexts.ShowConfirmation();
            _routeConfirm.Confirm(_routePlan);
        }

        /// <summary>Haritayı çizer ve basılan düğmenin işini yapar. Yazılar değişmedikçe 0 GC.</summary>
        private void DrawRouteMap()
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            _mapTexts.RefreshCargo(chain);
            bool isWarning = _topWarningTimer > 0f;
            var state = new RouteMapState
            {
                Credits = Credits,
                IsConfirmed = _routeConfirm.IsConfirmed && _draft.Count == 0,
                IsWarning = isWarning,
                Notice = isWarning ? _topWarningMessage : StatusNotice(),
                RepairMessage = chainController != null ? chainController.LastRepairMessage : null,
                StormText = StormText,
                StormSeconds = SecondsText(_worldEvents.StormSecondsLeft),
                Choice = _routeNotice.Choice,
                ChoiceAlpha = _routeNotice.AlphaAt(Time.unscaledTime),
            };

            switch (_mapPanel.Draw(in state, out int stationToBuy))
            {
                case RouteMapAction.BuyTrack:
                    BuyTrack(stationToBuy);
                    break;
                case RouteMapAction.PlanShortcut:
                    PlanWaypoints(RouteEdgeKind.Shortcut);
                    break;
                case RouteMapAction.PlanSafe:
                    PlanWaypoints(RouteEdgeKind.Safe);
                    break;
                case RouteMapAction.Undo:
                    UndoRouteEdit();
                    break;
                case RouteMapAction.ChangeLast:
                    ChangeLastStation();
                    break;
                case RouteMapAction.Clear:
                    ClearRoute();
                    break;
                case RouteMapAction.Suggest:
                    SuggestRoute();
                    break;
            }
        }

        private void CancelRouteConfirm()
        {
            _routeConfirm.Cancel();
            ClearDepartHint();
        }

        private void ClearDepartHint()
        {
            if (ReferenceEquals(_statusNotice, DepartHint))
            {
                _statusNotice = string.Empty;
            }
        }

        /// <summary>Kilitli güzergâhla harita kapanınca kalkış ipucunu gösterir. O(n), 0 GC.</summary>
        private void TickRouteConfirm()
        {
            bool mapOnTop = _screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor;
            switch (_routeConfirm.Tick(_routePlan, mapOnTop))
            {
                case RouteConfirmStep.Cancelled:
                    ClearDepartHint();
                    break;
                case RouteConfirmStep.Finished:
                    _statusNotice = DepartHint;
                    break;
            }
        }

        private void UndoRouteEdit()
        {
            if (_draft.Undo())
            {
                _mapDirty = true;
            }
        }

        /// <summary>
        /// Trendeki yüklere göre en kârlı rotayı, vagonlar boşsa yakıta sığan en ucuz ulaşılabilir rotayı planlar;
        /// yeniden basınca sıradaki öneriye geçer. Mevcut plan tek Undo adımıyla geri gelir.
        /// </summary>
        private void SuggestRoute()
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            if (chain == null || shipController == null)
            {
                return;
            }

            RouteCostModel costs = BuildCostModel();
            switch (_advisor.Suggest(chain, _reputationModel, in costs))
            {
                case RouteAdviceResult.NoProfitableRoute:
                    Warn("Bu yüklerle kârlı rota yok; yakıt vagonu eklemeyi dene.");
                    return;
                case RouteAdviceResult.TankTooSmall:
                    Warn("Depo kapasitesi hiçbir etaba yetmiyor; yakıt vagonu eklemeyi dene.");
                    return;
                case RouteAdviceResult.OnlyLockedCargo:
                    Warn("Bütün yükler kilitli istasyonlara gidiyor. Hattı aldıysan istasyonu haritadan kendin seç.");
                    return;
                case RouteAdviceResult.NotApplied:
                    return;
            }

            _mapTexts.ShowSuggestion();
            _routeNotice.Show(RouteChoice.Suggested, Time.unscaledTime);
            _topWarningTimer = 0f;
            _mapDirty = true;
        }

        /// <summary>Trenin şu anki dizilimiyle iki örnek mesafeden süre ve yakıt değerlerini kurar. O(W).</summary>
        private RouteCostModel BuildCostModel()
        {
            float fuel = EstimateFuel(RouteAdvisor.SampleDistance, out float seconds);
            EstimateFuel(RouteAdvisor.SampleDistance * 2f, out float doubleSeconds);
            return RouteAdvisor.BuildCosts(
                fuel, seconds, doubleSeconds, shipController.CurrentState.MaxFuel, _stationScreen.Prices.FuelPricePerUnit);
        }

        private void ChangeLastStation()
        {
            switch (_draft.ChangeLastStop())
            {
                case RouteDraftResult.NoStopToChange:
                    Warn("Değiştirilecek durak yok.");
                    break;
                case RouteDraftResult.NothingSelected:
                    Warn("Önce yeni hedef istasyonu seç.");
                    break;
            }
        }

        private void Warn(string message)
        {
            _topWarningMessage = message;
            _topWarningTimer = 3.0f;
        }

        private void MarkMapDirty()
        {
            _mapDirty = true;
        }

        private int ShowerPercent(bool shortcut, bool storm = false)
        {
            if (defenseController == null)
            {
                return 0;
            }

            if (storm)
            {
                return defenseController.GetStormShowerPercent(shortcut);
            }

            return shortcut ? defenseController.ShortcutShowerPercent : defenseController.SafeShowerPercent;
        }

        private float EstimateFuel(float distance, out float seconds)
        {
            seconds = 0f;
            return shipController != null ? shipController.EstimateFuel(distance, out seconds) : 0f;
        }

        /// <summary>
        /// İstasyonun hattını satın alır. Alınınca adı ve hattı haritada görünür; istasyon ilk varışta açılır. O(E).
        /// </summary>
        public TrackPurchaseResult BuyTrack(int nodeId)
        {
            int price = _tracks.NextPrice;
            TrackPurchaseResult result = _tracks.TryBuy(nodeId, _routePlan.IsDocked, _wallet);
            if (result != TrackPurchaseResult.Success)
            {
                Warn(TrackMapPanel.HintOf(result));
                return result;
            }

            _audio?.Play(SfxKind.Money);
            _topWarningTimer = 0f;
            _statusNotice = "Hat alındı (-" + price + " kr): " + GetStationName(nodeId)
                + ". Rotanın sonuna ekleyip yola çık; varınca istasyon açılır.";
            _mapDirty = true;
            return result;
        }

        private bool IsRescueOfferOpen() => !_isGameOver && _rescues.IsOfferOpen;

        /// <summary>Yakıt veya kokpit canı bitince soruyu açar; çağrılan gemi işini bitirince haber verir. O(1), 0 GC.</summary>
        private void TickRescues()
        {
            if (_isGameOver)
            {
                return;
            }

            switch (_rescues.Tick(Time.deltaTime, _routePlan.IsDocked))
            {
                case RescueEvent.Offered:
                    CloseStarMapIfOpen();
                    _screenStack.Push(GameScreen.FuelRescue);
                    break;
                case RescueEvent.FuelDone:
                    _statusNotice = _rescues.FuelDoneText;
                    break;
                case RescueEvent.HullDone:
                    _statusNotice = "Kokpit onarıldı, sefer devam ediyor.";
                    break;
            }
        }

        /// <summary>Yardım gemisini çağırır; geri sarma, parası ödenmiş yardımın öncesine dönemez. O(n), 0 GC.</summary>
        public void AcceptRescue(TankerOption option)
        {
            if (_rescues.TryAccept(option, out string notice))
            {
                _screenStack.TryPop(out _);
                _timeCompass.ForgetRecords();
                _statusNotice = notice;
            }
        }

        /// <summary>Okunan kaydı kapatır; bekleyen kayıt varsa pencere onunla açık kalır. O(1), 0 GC.</summary>
        private void CloseNote()
        {
            if (!_storyLog.Close())
            {
                _screenStack.TryPop(out _);
            }
        }

        /// <summary>Giriş yazısı veya enkaz kaydı açıksa <c>true</c>; okunurken zaman durur.</summary>
        private bool IsStoryOpen()
            => _screenStack.TryPeek(out GameScreen top) && (top == GameScreen.Intro || top == GameScreen.StoryNote);

        private bool IsVictoryOpen() => _screenStack.TryPeek(out GameScreen top) && top == GameScreen.Victory;

        private bool IsLeaderboardOpen() => _screenStack.TryPeek(out GameScreen top) && top == GameScreen.Leaderboard;

        /// <summary>
        /// Liderlik tablosunu oyuncunun şu anki kazancıyla açık menünün üstüne açar; kapanınca o menüye dönülür. Ortalama O(n log n); çizim 0 GC.
        /// </summary>
        public void OpenLeaderboard()
        {
            if (IsLeaderboardOpen())
            {
                return;
            }

            _leaderboardScreen.Refresh(_wallet.CargoEarnings);
            _screenStack.Push(GameScreen.Leaderboard);
        }

        /// <summary>Menü pencerelerindeki düğmelerin işini yapar. O(1).</summary>
        private void HandleMenuAction(MenuAction action)
        {
            switch (action)
            {
                case MenuAction.Close:
                    _screenStack.TryPop(out _);
                    break;
                case MenuAction.CloseNote:
                    CloseNote();
                    break;
                case MenuAction.OpenLeaderboard:
                    OpenLeaderboard();
                    break;
                case MenuAction.ToggleAudio:
                    _audio.Volume.ToggleMuted();
                    ApplyVolume();
                    break;
                case MenuAction.LowerVolume:
                    _audio.Volume.Lower();
                    ApplyVolume();
                    break;
                case MenuAction.RaiseVolume:
                    _audio.Volume.Raise();
                    ApplyVolume();
                    break;
                case MenuAction.Restart:
                    RestartScene();
                    break;
                case MenuAction.Quit:
                    QuitGame();
                    break;
                case MenuAction.AcceptRescue:
                    AcceptRescue(TankerOption.FullTank);
                    break;
                case MenuAction.AcceptFuelPack:
                    AcceptRescue(TankerOption.EmergencyPack);
                    break;
                case MenuAction.DeclineRescue:
                    TriggerGameOver(_rescues.Decline());
                    break;
            }
        }

        /// <summary>Yeni ses düzeyini uygular, kaydeder ve duyulsun diye bir tık sesi çalar. O(P).</summary>
        private void ApplyVolume()
        {
            _audio.ApplyVolume();
            _audio.SaveVolume();
            _audio.Play(SfxKind.Click);
        }

        private void TriggerGameOver(GameOverCause cause)
        {
            _isGameOver = true;
            _gameOverCause = cause;
            CloseStarMapIfOpen();
            if (shipController != null)
            {
                shipController.SetInputLocked(true);
            }
        }

        private static void QuitGame()
        {
            if (Application.isEditor)
            {
                Debug.Log("[StarMapAndHudController] Çıkış yalnızca build alınmış oyunda pencereyi kapatır.");
                return;
            }

            Application.Quit();
        }

        private static void RestartScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
