using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Game.Collections;
using Game.Simulation;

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
    }

    /// <summary>
    /// Yıldız Haritası rota planlayıcısını, istasyon kenetlenme kilidini (<c>IsDocked</c>), seferde yakıt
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
        [SerializeField] private float startingReputation = 100f;
        [SerializeField, Min(0)] private int startingCredits = CreditWallet.DefaultStartingCredits;
        [SerializeField] private bool showOverlay = true;

        [Header("Kazanma Hedefi")]
        [Tooltip("En az bir teslimat yapılması gereken farklı istasyon sayısı.")]
        [SerializeField, Range(1, StationContracts.StationCount)] private int goalStations = StationContracts.StationCount;
        [Tooltip("Teslimatlardan kazanılması gereken toplam kredi.")]
        [SerializeField, Min(1)] private int goalEarnings = 5000;

        [Header("Harita")]
        [Tooltip("Haritadaki 1 birimin sefer mesafesi. İstasyon konumları Data/Stations asset'lerindedir.")]
        [SerializeField, Min(1f)] private float unitsPerMapUnit = 22f;
        [Tooltip("Rota önerisi kestirme hattı bu kadar kat uzun sayar.")]
        [SerializeField, Min(1f)] private float shortcutHazard = 2.3f;

        [Header("Acil Yakıt Tankeri")]
        [Tooltip("Seferde yakıt bitince çağrılan tankerin ücreti (kr).")]
        [SerializeField, Min(0)] private int tankerPrice = 500;
        [Tooltip("Tankerin doldurduğu depo oranı; 1 = tam depo.")]
        [SerializeField, Range(0.05f, 1f)] private float tankerFillRatio = 1f;

        [Header("Enkaz Avcılığı")]
        [Tooltip("Güvenli etapta yan şeritte enkaz çıkma olasılığı; 0 = hiç, 1 = her etap.")]
        [SerializeField, Range(0f, 1f)] private float safeWreckChance = 0.2f;
        [Tooltip("Kestirme etapta yan şeritte enkaz çıkma olasılığı; 0 = hiç, 1 = her etap.")]
        [SerializeField, Range(0f, 1f)] private float shortcutWreckChance = 0.6f;

        [Header("Güneş Fırtınası (sn)")]
        [Tooltip("Oyun başından ilk fırtına uyarısına kadar.")]
        [SerializeField, Min(0f)] private float firstStormDelay = 60f;
        [Tooltip("Uyarı, fırtınadan bu kadar önce çıkar.")]
        [SerializeField, Min(0f)] private float stormWarningSeconds = 20f;
        [SerializeField, Min(1f)] private float stormDurationSeconds = 75f;
        [SerializeField, Min(1f)] private float stormGapMin = 60f;
        [SerializeField, Min(1f)] private float stormGapMax = 120f;
        [Tooltip("Önerilen rota fırtınalı hattı bu kadar kat uzun sayar.")]
        [SerializeField, Min(1f)] private float stormRouteCostFactor = 8f;

        [Header("VIP Yolcu (sn)")]
        [SerializeField, Min(0f)] private float firstVipDelay = 30f;
        [Tooltip("VIP pazarda bu kadar bekler.")]
        [SerializeField, Min(1f)] private float vipStaySeconds = 90f;
        [SerializeField, Min(1f)] private float vipGapMin = 60f;
        [SerializeField, Min(1f)] private float vipGapMax = 120f;

        private StarMap _starMap;
        private RoutePlan _routePlan;
        private RouteEditHistory _history;
        private UIScreenStack<GameScreen> _screenStack;

        private ReputationModel _reputationModel;
        private CreditWallet _wallet;
        private GUIStyle _creditTitleStyle;
        private GUIStyle _creditValueStyle;
        private GUIStyle _incomeStyle;
        private GUIStyle _keyStyle;
        private GUIStyle _hudTitleStyle;
        private GUIStyle _hudSmallStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _bannerNumberStyle;
        private bool _isGameOver;
        private bool _isPaused;
        private string _statusNotice = string.Empty;
        // Varış yazıları baştan kurulur: [istasyon, açılan enkaz sayısı]
        private readonly string[,] _arrivalTexts = new string[RouteMapView.StationCount + 1, ShipChain.MaxChainLength + 1];
        // Teslimat tutarı yazıya ancak çizilirken eklenir (Update içinde yazı birleştirilmez)
        private string _deliveryNotice;
        private int _deliveryNoticePay;
        private int _telegraphDeliveryPay;
        private int _telegraphDeliveryStation;
        private string _topWarningMessage = string.Empty;
        private float _topWarningTimer;
        private readonly GUIContent _showerContent = new GUIContent();
        private int _showerTextKey = -1;
        private bool _wasDocked;
        private Voyage _voyage;
        private StationBackdrop _station;
        private TimeCompassController _timeCompass;
        private WreckSchedule _wrecks;
        private StationScreenController _stationScreen;
        private Camera _camera;
        private FuelRescue _rescue;
        private FuelTankerView _tanker;
        private string _tankerPriceText = string.Empty;
        private string _tankerAcceptText = string.Empty;
        private const float FuelOfferHeight = 374f;
        private const int LeaderboardTopRows = 10;
        private const float LeaderboardHeight = 636f;
        private Leaderboard _leaderboard;
        private VictoryRules _victory;
        private string _goalText = string.Empty;
        private string _victoryEarningsText = string.Empty;
        private const float VictoryHeight = 414f;
        private readonly string[] _rankTexts = new string[LeaderboardTopRows + 1];
        private readonly string[] _captainTexts = new string[LeaderboardTopRows + 1];
        private readonly string[] _earningTexts = new string[LeaderboardTopRows + 1];
        private int _leaderboardRows;
        private string _leaderboardStatus = string.Empty;
        private GUIStyle _scoreStyle;
        private GUIStyle _scoreRightStyle;
        private float _lastCorridorDistance;
        private string _voyageText = string.Empty;
        // [hedef istasyon][kalan metre]; Awake içinde haritadaki en uzun hatta göre kurulur
        private string[][] _voyageTexts;

        private RouteMapView _mapView;
        private readonly int[] _waypoints = new int[12];
        private readonly int[] _clearedWaypoints = new int[12];
        private readonly int[] _tourBuffer = new int[64];
        private readonly string[] _mapOrder = { "", "", "", "", "", "" };
        private int _waypointCount;
        private int _clearedWaypointCount;
        private bool _mapDirty = true;
        private string _mapRouteText = string.Empty;
        private string _mapFuelText = string.Empty;
        private string _mapPreviewText = string.Empty;
        private SafePathFinder _pathFinder;
        private readonly int[] _pathBuffer = new int[RouteMapView.StationCount];
        private RoutePlanner _planner;
        private WorldEvents _worldEvents;
        // Yazılar Awake içinde bir kez kurulur; olay çıkınca bellek ayrılmaz
        private string[,] _stormWarningTexts;
        private string[,] _stormActiveTexts;
        private string[] _vipTexts;
        private string[] _vipLeftTexts;
        private string _telegraphText = string.Empty;
        private Color _telegraphColor;
        private float _telegraphTimer;
        private float _rewindStartedAt;
        private const float TelegraphSeconds = 4f;
        private const float TelegraphWidth = 540f;
        private const float EventBannerWidth = 470f;
        private const float EventBannerHeight = 28f;
        private const float AlertBannerWidth = 440f;
        private const float AlertBannerHeight = 26f;
        private const float AlertBannerGap = 3f;
        private const string AlertFuelLowText = "YAKIT KRİTİK: %25 altı!";
        private static readonly Color StormOrange = new Color(1f, 0.48f, 0.12f, 1f);
        // Kırmızı sistem uyarısı paleti (sarı yok)
        private static readonly Color AlertBgDim = new Color(0.28f, 0.04f, 0.06f, 0.90f);
        private static readonly Color AlertBgBright = new Color(0.55f, 0.08f, 0.11f, 0.96f);
        private static readonly Color AlertRedDim = new Color(0.82f, 0.14f, 0.18f, 1f);
        private static readonly Color AlertRedBright = new Color(1.00f, 0.24f, 0.26f, 1f);
        private readonly SystemAlerts _systemAlerts = new SystemAlerts();
        private readonly string[] _alertDetachedTexts = new string[7];
        private readonly string[] _alertDestroyedTexts = new string[7];
        private readonly string[,] _alertHealthTexts = new string[ShipChain.MaxChainLength, 7];
        private readonly string[,] _alertBioTexts = new string[ShipChain.MaxChainLength, 7];
        private readonly string[,] _alertAmmoTexts = new string[ShipChain.MaxChainLength, 7];
        private readonly int[] _hopCounts = new int[RouteMapView.StationCount];
        private int _suggestionRank;
        private int _suggestionHash;
        private string _suggestionText = string.Empty;
        private string _suggestionButtonText = SuggestLabel;
        private const string SuggestLabel = "Önerilen Rota";
        private float _fuelWarnUntil;
        private bool _destinationShown;
        private readonly string[] _mapInfo = { "", "", "", "" };
        private GUIStyle _mapLabelStyle;
        private GUIStyle _mapTitleStyle;
        private GUIStyle _mapTextStyle;
        private GUIStyle _mapButtonStyle;
        private GUIStyle _pauseTitleStyle;
        private GUIStyle _pauseHintStyle;
        private GUIStyle _pauseStatusStyle;
        private readonly GUIContent _mapContent = new GUIContent();
        private readonly string[] _mapStationLabels = new string[RouteMapView.StationCount];
        private readonly string[] _mapCargoLabels = new string[RouteMapView.StationCount];
        private readonly float[] _mapCargoValues = new float[RouteMapView.StationCount];
        private readonly int[] _mapCargoWagons = new int[RouteMapView.StationCount];
        private int _mapCargoHash;
        private int _confirmedRouteHash;
        private bool _routeTooLong;
        private float _confirmCloseAt;
        private string _confirmText = string.Empty;
        private const float ConfirmCloseDelay = 1.5f;
        private const string DepartHint = "D / W ile yola çık.";
        private static readonly string[] InfoTitles = { "İstasyon", "Mesafe", "Risk", "Süre" };
        private static readonly Color MapNavy = new Color(0.05f, 0.08f, 0.16f, 1f);
        private static readonly Color MapSlate = new Color(0.17f, 0.23f, 0.36f, 1f);
        private static readonly Color MapTurquoise = new Color(0.25f, 0.82f, 0.88f, 1f);
        private static readonly Color MapOffWhite = new Color(0.92f, 0.94f, 0.97f, 1f);
        private static readonly Color MapMuted = new Color(0.62f, 0.68f, 0.78f, 1f);
        private static readonly Color MapWarning = new Color(0.95f, 0.5f, 0.32f, 1f);
        private static readonly Color MapPlate = new Color(0.12f, 0.365f, 0.45f, 1f);
        private static readonly Color MapPlateEdge = new Color(0.47f, 0.67f, 0.71f, 1f);
        // T menüsündeki satır zemini
        private static readonly Color MapRow = new Color(0.09f, 0.13f, 0.23f, 1f);
        // Yalnızca arızalı vagon
        private static readonly Color WagonFaulty = new Color(1f, 0.85f, 0.15f, 1f);
        // Duraklatma ve oyun sonu (Docs/gorsel-stil.md): lacivert gövde, derz ve buz beyazı pencere
        private static readonly Color PauseDim = new Color(0.02f, 0.03f, 0.06f, 0.62f);
        private static readonly Color PauseSeam = new Color(0.045f, 0.055f, 0.09f, 1f);
        private static readonly Color PauseWindow = new Color(0.80f, 0.93f, 1f, 1f);
        private const float MenuWidth = 480f;
        private const float MenuHeight = 290f;
        private const float PauseMenuHeight = 418f;
        private const float GameOverMenuHeight = 354f;
        private const string LabelAudioOn = "Ses: Açık";
        private const string LabelAudioOff = "Ses: Kapalı";
        // Bit 1 olan pencere yanar
        private const int PauseWindowPattern = 0x1B66D;
        private const int PauseWindowCount = 20;
        private readonly WagonTelemetryEntry[] _telemetrySlots = new WagonTelemetryEntry[16];
        private readonly int[] _wagonLoadKeys = new int[16];
        private readonly string[] _wagonLoadTexts = new string[16];
        private int _telemetryCount;
        private const float PanelWidth = 240f;
        private const float CreditPanelBottom = 112f;
        private const float KeyPanelWidth = 330f;
        private const float KeyPanelHeight = 190f;
        private static readonly string[] KeyNames = { "A / D", "Shift", "R", "Sol Tık", "T", "M", "ESC" };
        private static readonly string[] KeyActions =
        {
            "Fren / Gaz", "Hızlan", "Durunca tamir", "Odaklan",
            "İstasyon", "Harita", "Geri / Duraklat"
        };
        // Sayılar Awake içinde bir kez yazıya çevrilir; çizimde bellek ayrılmaz.
        private readonly string[] _wholeTexts = new string[600];
        private readonly string[] _tenthTexts = new string[600];
        private readonly string[] _kitTexts = new string[ShipChain.MaxRepairKits + 1];
        private readonly string[] _fuelTexts = new string[600];
        private readonly string[] _secondTexts = new string[600];
        private readonly string[] _ammoTexts = new string[ShipModuleState.TurretAmmoCapacity + 1];
        private readonly string[,] _wagonNameTexts = new string[7, 101]; // [tür, can yüzdesi]
        private readonly string[] _unknownWagonTexts = new string[7];
        private int _shownDetached = -1;
        private string _detachedText = string.Empty;
        private const float WagonBarMaxHeightRatio = 0.08f;
        private const float SilhouetteBottom = 0.047f;
        private static readonly float[] SilhouetteTops = { 0.953f, 0.922f, 0.938f, 1f, 1f, 0.844f, 0.891f };
        private readonly Texture2D[] _wagonSilhouettes = new Texture2D[7];
        private GUIStyle _wagonLabelStyle;
        private GUIStyle _repairCountdownStyle;
        private GUIStyle _wreckStyle;
        private AudioFeedback _audio;
        private readonly StringBuilder _hudBuilder = new StringBuilder(320);

        public StarMap Map => _starMap;
        public RoutePlan Plan => _routePlan;
        public RouteEditHistory History => _history;
        public WorldEvents WorldEvents => _worldEvents;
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
                TripEconomy.Estimate(chainController.Chain, out current, out full);
            }

            return current;
        }
        public bool IsGameOver => _isGameOver;

        /// <summary>Kazanma hedefinin ilerlemesi; yalnızca teslimatta yenilenen hazır yazı. O(1), 0 GC.</summary>
        public string GoalText => _goalText;

        /// <summary>Mekik iki istasyon arasındaysa <c>true</c>. O(1).</summary>
        public bool IsVoyageActive => _voyage.IsActive;

        /// <summary>Etapta alınan yol. O(1).</summary>
        public float VoyageProgress => _voyage.Progress;

        /// <summary>Seferde, oyun sürerken ve üstte başka ekran yokken <c>true</c>. O(1), 0 GC.</summary>
        public bool CanUseTimeCompass => !_isGameOver && _voyage.IsActive && !_rescue.IsActive
            && _screenStack.TryPeek(out GameScreen top) && top == GameScreen.FlightHud;

        /// <summary>Tanker sorulurken, yaklaşırken veya doldururken <c>true</c>; o sürede geri sarma kaydı tutulmaz. O(1).</summary>
        public bool IsWaitingForTanker => _rescue.HoldsShip;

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
            for (int i = 0; i < _wagonSilhouettes.Length; i++)
            {
                _wagonSilhouettes[i] = Resources.Load<Texture2D>("Hud/Silhouette_" + ((ModuleKind)i).ToString());
            }

            for (int i = 0; i < _wholeTexts.Length; i++)
            {
                _wholeTexts[i] = i.ToString();
                _tenthTexts[i] = (i * 0.1f).ToString("F1");
            }

            for (int i = 0; i < _kitTexts.Length; i++)
            {
                _kitTexts[i] = i + "/" + ShipChain.MaxRepairKits;
            }

            BuildSystemAlertTexts();
            BuildWagonTexts();

            // Aynı nesnedeki bileşen: istasyon ve fiyat asset'leri oradadır
            _stationScreen = GetComponent<StationScreenController>();
            _starMap = StarMap.CreateRing(_stationScreen.BuildMapNodes(), unitsPerMapUnit, shortcutHazard);
            BuildVoyageTexts();
            _pathFinder = new SafePathFinder(_starMap);
            _planner = new RoutePlanner(_starMap);
            CreateWorldEvents();
            _routePlan = new RoutePlan(_starMap, startNodeId: 1, initialCapacity: 32, isDocked: true);
            _voyage = new Voyage(_routePlan);
            _history = new RouteEditHistory(initialCapacity: 64);
            _screenStack = new UIScreenStack<GameScreen>(8);
            _screenStack.Push(GameScreen.FlightHud);

            _reputationModel = new ReputationModel(startingReputation);
            _wallet = new CreditWallet(startingCredits);
            _victory = new VictoryRules(goalStations, goalEarnings);
            RefreshGoalText();
            _wrecks = new WreckSchedule((uint)System.Environment.TickCount * 0x85EBCA6Bu);
            _camera = Camera.main;
            _rescue = new FuelRescue(tankerPrice, tankerFillRatio);
            _tankerPriceText = tankerPrice + " kr";
            _tankerAcceptText = "Evet, çağır (" + tankerPrice + " kr)";
            _tanker = new GameObject("FuelTanker").AddComponent<FuelTankerView>();
            _isGameOver = false;
            _wasDocked = true;
            _station = new GameObject("StationBackdrop").AddComponent<StationBackdrop>();
            _mapView = new GameObject("RouteMapView").AddComponent<RouteMapView>();
            _mapView.Initialize(_starMap);
            _history.HistoryChanged += MarkMapDirty;
            if (radioFeed == null)
            {
                radioFeed = FindAnyObjectByType<RadioSignalFeed>();
            }

            _timeCompass = new GameObject("TimeCompass").AddComponent<TimeCompassController>();
            _timeCompass.Initialize(this, shipController, chainController, defenseController);
            _audio = new GameObject("AudioFeedback").AddComponent<AudioFeedback>();
        }

        private void OnEnable()
        {
            if (_worldEvents == null)
            {
                return;
            }

            _worldEvents.StormChanged += HandleStormChanged;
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
        }

        private void Start()
        {
            SetStationPresence(true);
            BuildTanker();
        }

        private void OnDisable()
        {
            if (_worldEvents == null)
            {
                return;
            }

            _worldEvents.StormChanged -= HandleStormChanged;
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
        }

        /// <summary>Vagon çubuğunda seferde değişen yazıları bir kez kurar.</summary>
        private void BuildWagonTexts()
        {
            for (int i = 0; i < _fuelTexts.Length; i++)
            {
                _fuelTexts[i] = "Yakıt " + i;
                _secondTexts[i] = i + " sn";
            }

            for (int i = 0; i < _ammoTexts.Length; i++)
            {
                _ammoTexts[i] = "Mermi " + i;
            }

            for (int k = 0; k < _unknownWagonTexts.Length; k++)
            {
                string label = GetShortKindLabel((ModuleKind)k);
                _unknownWagonTexts[k] = label + " ?";
                for (int percent = 0; percent <= 100; percent++)
                {
                    _wagonNameTexts[k, percent] = label + " %" + percent;
                }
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
            var settings = new WorldEventSettings
            {
                FirstStormDelay = firstStormDelay,
                StormWarning = stormWarningSeconds,
                StormDuration = stormDurationSeconds,
                StormGapMin = stormGapMin,
                StormGapMax = stormGapMax,
                FirstVipDelay = firstVipDelay,
                VipStay = vipStaySeconds,
                VipGapMin = vipGapMin,
                VipGapMax = vipGapMax,
            };
            _worldEvents = new WorldEvents(_starMap, in settings, (uint)System.Environment.TickCount);
            const int count = RouteMapView.StationCount + 1;
            _stormWarningTexts = new string[count, count];
            _stormActiveTexts = new string[count, count];
            _vipTexts = new string[count];
            _vipLeftTexts = new string[count];
            for (int a = 1; a < count; a++)
            {
                _vipTexts[a] = "VIP yolcu: " + GetStationName(a) + " pazarında";
                _vipLeftTexts[a] = "VIP yolcu ayrıldı: " + GetStationName(a);
                for (int b = 1; b < count; b++)
                {
                    string line = GetStationName(a) + " - " + GetStationName(b);
                    _stormWarningTexts[a, b] = "Fırtına geliyor: " + line;
                    _stormActiveTexts[a, b] = "GÜNEŞ FIRTINASI: " + line;
                }
            }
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

        private void BuildSystemAlertTexts()
        {
            for (int k = 0; k < 7; k++)
            {
                string label = GetShortKindLabel((ModuleKind)k);
                _alertDetachedTexts[k] = "VAGON KOPTU: " + label + " — Geri dönüp kenetle";
                _alertDestroyedTexts[k] = "VAGON PATLADI: " + label;

                for (int w = 0; w < ShipChain.MaxChainLength; w++)
                {
                    string prefix = w == 0 ? label : "#" + w + " " + label;
                    _alertHealthTexts[w, k] = prefix + ": Can %30 altı!";
                    _alertBioTexts[w, k] = prefix + ": Süre 20 sn altı!";
                    _alertAmmoTexts[w, k] = prefix + ": Mermi %20 altı!";
                }
            }
        }

        private string GetSystemAlertText(in SystemAlertEntry alert)
        {
            int kind = Mathf.Clamp((int)alert.ModuleKind, 0, 6);
            int wagon = Mathf.Clamp(alert.WagonIndex, 0, ShipChain.MaxChainLength - 1);
            return alert.Kind switch
            {
                SystemAlertKind.FuelLow => AlertFuelLowText,
                SystemAlertKind.WagonDetached => _alertDetachedTexts[kind],
                SystemAlertKind.WagonDestroyed => _alertDestroyedTexts[kind],
                SystemAlertKind.WagonHealthCritical => _alertHealthTexts[wagon, kind],
                SystemAlertKind.BioCargoExpiring => _alertBioTexts[wagon, kind],
                SystemAlertKind.TurretAmmoLow => _alertAmmoTexts[wagon, kind],
                _ => string.Empty,
            };
        }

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

        /// <summary>Üst vagon can barının hemen altında yanıp sönen kırmızı sistem uyarılarını çizer (en fazla 3 satır). O(1), 0 GC.</summary>
        private float DrawSystemAlerts(float screenWidth, float topY)
        {
            int count = _systemAlerts.VisibleCount;
            if (count == 0)
            {
                return topY;
            }

            float pulse = 0.5f + (0.5f * Mathf.Sin(Time.unscaledTime * 7.5f));
            Color bg = Color.Lerp(AlertBgDim, AlertBgBright, pulse);
            Color edge = Color.Lerp(AlertRedDim, AlertRedBright, pulse);
            float x = (screenWidth - AlertBannerWidth) * 0.5f;
            float y = topY + 6f;

            for (int i = 0; i < count; i++)
            {
                SystemAlertEntry entry = _systemAlerts.GetVisible(i);
                var rect = new Rect(x, y, AlertBannerWidth, AlertBannerHeight);
                MapFill(rect, bg);
                MapFill(new Rect(rect.x, rect.y, 5f, rect.height), edge);
                MapFill(new Rect(rect.x, rect.y, rect.width, 1.5f), edge);
                MapFill(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f), edge);
                MapText(new Rect(rect.x + 12f, rect.y, 62f, rect.height), "UYARI", _hudSmallStyle, AlertRedBright);
                MapText(new Rect(rect.x + 76f, rect.y, rect.width - 84f, rect.height),
                    GetSystemAlertText(in entry), _bannerStyle, MapOffWhite);
                y += AlertBannerHeight + AlertBannerGap;
            }

            return y - AlertBannerGap;
        }

        /// <summary>Kuyruktan sırası gelen mesajı ekrana alır; teslimat tutarı yazıya çizilirken eklenir. O(1), 0 GC.</summary>
        private void HandleTelegraph(RadioSignal signal)
        {
            string text = GetTelegraphText(in signal);
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            bool delivery = TelegraphCode.Decode(signal.MessageCode, out int amount) == TelegraphKind.Delivery;
            _telegraphDeliveryPay = delivery ? amount : 0;
            _telegraphDeliveryStation = signal.SenderSectorId;
            _telegraphText = text;
            _telegraphTimer = TelegraphSeconds;
            _telegraphColor = signal.Priority switch
            {
                SignalPriority.Distress => MapWarning,
                SignalPriority.Hazard => StormOrange,
                _ => MapTurquoise,
            };
        }

        private string GetTelegraphText(in RadioSignal signal)
        {
            TelegraphKind kind = TelegraphCode.Decode(signal.MessageCode, out int argument);
            switch (kind)
            {
                case TelegraphKind.Asteroid:
                case TelegraphKind.AsteroidShower:
                    return null;
                case TelegraphKind.Raider:
                    return argument == (int)ThreatSide.Top ? "Korsan gemisi yaklaşıyor: üst taraf" : "Korsan gemisi yaklaşıyor: alt taraf";
                case TelegraphKind.StormWarning:
                    TelegraphCode.SplitLine(argument, out int warnFrom, out int warnTo);
                    return _stormWarningTexts[warnFrom, warnTo];
                case TelegraphKind.StormStarted:
                    TelegraphCode.SplitLine(argument, out int stormFrom, out int stormTo);
                    return _stormActiveTexts[stormFrom, stormTo];
                case TelegraphKind.StormEnded:
                    return "Güneş fırtınası sona erdi.";
                case TelegraphKind.VipArrived:
                    return _vipTexts[argument];
                case TelegraphKind.VipLeft:
                    return _vipLeftTexts[argument];
                case TelegraphKind.WagonDetached:
                    return null;
                case TelegraphKind.Delivery:
                    return "Teslimat";
                case TelegraphKind.WreckSighted:
                    return "Enkaz sinyali: ileride, alt şeritte.";
                case TelegraphKind.WreckRevealed:
                    return WreckContentText((DerelictRevealOutcome)argument);
                default:
                    return null;
            }
        }

        /// <summary>Geri sarma başlarken ekrandaki mesajı kaldırır ve akışı bekletir. O(1), 0 GC.</summary>
        public void BeginTelegraphRewind()
        {
            _telegraphTimer = 0f;
            _rewindStartedAt = Time.time;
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
                radioFeed.DropNewerThan(_rewindStartedAt - rewoundSeconds);
            }
        }

        /// <summary>Mesaj yalnızca göründüğü ekranda akar ve süresi dolunca kalkar. O(1), 0 GC.</summary>
        private void TickTelegraph()
        {
            bool visible = _screenStack.TryPeek(out GameScreen top) && top != GameScreen.StarMapEditor
                && top != GameScreen.Station && top != GameScreen.Leaderboard && top != GameScreen.Victory;
            if (radioFeed != null)
            {
                radioFeed.SetPaused(!visible);
            }

            if (visible && _telegraphTimer > 0f)
            {
                _telegraphTimer -= Time.deltaTime;
            }
        }

        private void DrawTelegraph(Rect rect)
        {
            if (_telegraphDeliveryPay > 0)
            {
                _telegraphText = "Teslimat: " + GetStationName(_telegraphDeliveryStation) + ", +" + _telegraphDeliveryPay + " kr";
                _telegraphDeliveryPay = 0;
            }

            MapFill(rect, MapNavy);
            MapFill(new Rect(rect.x, rect.y, 5f, rect.height), _telegraphColor);
            MapText(new Rect(rect.x + 14f, rect.y, 70f, rect.height), "TELGRAF", _hudSmallStyle, MapMuted);
            MapText(new Rect(rect.x + 84f, rect.y, rect.width - 92f, rect.height), _telegraphText, _bannerStyle, _telegraphColor);
        }

        /// <summary>Olay saatini ilerletir ve gidilen hattaki fırtınayı savunmaya bildirir. O(1), 0 GC.</summary>
        private void TickWorldEvents()
        {
            bool flying = _voyage.IsActive;
            int from = flying ? _voyage.OriginNodeId : 0;
            int to = flying ? _voyage.DestinationNodeId : 0;
            _worldEvents.Tick(Time.deltaTime, flying ? to : _routePlan.StartNodeId, from, to);

            if (defenseController != null)
            {
                defenseController.SetLegStorm(IsLegStormActive());
            }
        }

        /// <summary>Gidilen hatta fırtına sürüyorsa <c>true</c>. O(1), 0 GC.</summary>
        private bool IsLegStormActive()
        {
            return _voyage.IsActive && _worldEvents.Storm == StormPhase.Active
                && _worldEvents.IsStormLine(_voyage.OriginNodeId, _voyage.DestinationNodeId);
        }

        /// <summary>Uyarıdan itibaren öneriler hattan kaçınır; eski öneri geçersiz sayılır. O(1), 0 GC.</summary>
        private void HandleStormChanged()
        {
            ApplyStormToPlanner();
            _suggestionHash = 0;
            _mapDirty = true;

            // Geri sarılan fırtına duyurulmaz; yeniden yaşanınca duyurulur
            if (!_timeCompass.IsRewinding)
            {
                if (_worldEvents.Storm == StormPhase.Warning || _worldEvents.Storm == StormPhase.Active)
                {
                    _audio?.Play(SfxKind.Warning);
                }

                Telegraph(
                    SignalPriority.Hazard,
                    _worldEvents.Storm == StormPhase.Warning ? TelegraphKind.StormWarning
                        : _worldEvents.Storm == StormPhase.Active ? TelegraphKind.StormStarted
                        : TelegraphKind.StormEnded,
                    TelegraphCode.Line(_worldEvents.StormFromNodeId, _worldEvents.StormToNodeId));
            }
        }

        private void ApplyStormToPlanner()
        {
            if (_worldEvents.Storm == StormPhase.None)
            {
                _planner.ClearStorm();
            }
            else
            {
                _planner.SetStorm(_worldEvents.StormFromNodeId, _worldEvents.StormToNodeId, stormRouteCostFactor);
            }
        }

        /// <summary>Fırtına uyarısı veya durumu; fırtına yoksa <c>null</c>. O(1), 0 GC.</summary>
        public string StormText => _worldEvents.Storm switch
        {
            StormPhase.Warning => _stormWarningTexts[_worldEvents.StormFromNodeId, _worldEvents.StormToNodeId],
            StormPhase.Active => _stormActiveTexts[_worldEvents.StormFromNodeId, _worldEvents.StormToNodeId],
            _ => null,
        };

        /// <summary>Kalan süreyi hazır yazılardan verir (yukarı yuvarlar). O(1), 0 GC.</summary>
        public string SecondsText(float seconds) => CachedNumber(_wholeTexts, Mathf.CeilToInt(seconds));

        /// <summary>Ölçeklenmiş IMGUI alanında yazı ve sağda geri sayım olan şerit çizer. O(1), 0 GC.</summary>
        private void DrawEventBanner(Rect rect, string text, float seconds, Color color)
        {
            MapFill(rect, MapNavy);
            MapFill(new Rect(rect.x, rect.y, 5f, rect.height), color);
            MapText(new Rect(rect.x + 14f, rect.y, rect.width - 80f, rect.height), text, _bannerStyle, color);
            MapText(new Rect(rect.xMax - 62f, rect.y, 30f, rect.height), SecondsText(seconds), _bannerNumberStyle, MapOffWhite);
            MapText(new Rect(rect.xMax - 28f, rect.y, 26f, rect.height), "sn", _bannerStyle, MapOffWhite);
        }

        private void LateUpdate()
        {
            ApplyPause(IsPauseMenuOpen() || IsFuelOfferOpen());
            UpdateRouteMap();
        }

        private void OnDestroy()
        {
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

            bool inFlight = !_isGameOver && !_routePlan.IsDocked && !_timeCompass.IsRewinding && !IsFuelOfferOpen();
            float speed = shipController != null ? shipController.CurrentState.Speed : 0f;
            float maxSpeed = shipController != null && shipController.Simulation != null
                ? Mathf.Max(1f, shipController.EstimateCruiseSpeed() * 1.25f)
                : 12f;
            _audio.UpdateEngine(inFlight, speed, maxSpeed, _isPaused);

            ShipChain chain = chainController != null ? chainController.Chain : null;
            bool repairing = !_isGameOver && !_timeCompass.IsRewinding && chain != null && chain.IsRepairing;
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

            bool tankerMoving = !_isGameOver && !_routePlan.IsDocked && !_timeCompass.IsRewinding
                && (_rescue.Phase == FuelRescuePhase.Approaching || _rescue.Phase == FuelRescuePhase.Leaving);
            float tankerProximity = tankerMoving
                ? 1f - Mathf.Clamp01(Mathf.Abs(_rescue.TankerOffset) / FuelRescue.ExitDistance)
                : 0f;
            _audio.UpdateTankerEngineLoop(tankerMoving, tankerProximity, _isPaused);
        }

        private void Update()
        {
            UpdateEngineAudio();

            // Geri sararken yol, yakıt, olay saati ve tuşlar beklemede; durumu kayıt belirler
            if (_timeCompass.IsRewinding)
            {
                _systemAlerts.Clear();
                return;
            }

            AdvanceVoyage();
            TickFuelRescue();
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

            // Yakıt sorusuna yalnızca düğmelerle cevap verilir
            if (IsFuelOfferOpen())
            {
                return;
            }

            // Duraklatma, liderlik ve zafer ekranında yalnızca ESC çalışır
            if (IsPauseMenuOpen() || IsLeaderboardOpen() || IsVictoryOpen())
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

            EnsureMapStyles();
            EnsureHudStyles();
            GameScreen current = _screenStack.TryPeek(out GameScreen top) ? top : GameScreen.FlightHud;

            DrawTopFlightHud(current);

            if (current == GameScreen.Leaderboard)
            {
                DrawLeaderboardWindow();
                return;
            }

            if (_isGameOver)
            {
                DrawGameOverOverlay();
                return;
            }

            if (current == GameScreen.StarMapEditor && _routePlan.IsDocked)
            {
                DrawRouteMapOverlay();
            }
            else if (current == GameScreen.PauseMenu)
            {
                DrawPauseMenuWindow();
            }
            else if (current == GameScreen.Victory)
            {
                DrawVictoryWindow();
            }
            else if (current == GameScreen.FuelRescue)
            {
                DrawFuelOfferWindow();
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
            if (needed > tank && Time.unscaledTime > _fuelWarnUntil)
            {
                _fuelWarnUntil = Time.unscaledTime + 4f;
                Warn($"Yakıt yetmez (~{needed:F0}/{tank:F0})! T: yakıt al. Yine de çıkmak için tekrar gaz ver.");
                return;
            }

            if (!_voyage.TryDepart())
            {
                return;
            }

            _fuelWarnUntil = 0f;
            _destinationShown = false;

            _history.Clear();
            CloseStarMapIfOpen();
            _lastCorridorDistance = shipController != null ? shipController.CurrentState.CorridorDistance : 0f;
            SetUndocked();
            if (defenseController != null)
            {
                defenseController.BeginLeg(firstLeg.Kind == RouteEdgeKind.Shortcut);
            }

            _wrecks.BeginLeg(firstLeg.Kind == RouteEdgeKind.Shortcut ? shortcutWreckChance : safeWreckChance, firstLeg.Distance);
            _wasDocked = false;
            _statusNotice = "Sefer başladı.";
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

            if (_voyage.Advance(delta))
            {
                _history.Clear();
                SetStationPresence(true);
                int inspected = RevealWrecks();
                _statusNotice = _arrivalTexts[_voyage.DestinationNodeId, Mathf.Clamp(inspected, 0, ShipChain.MaxChainLength)];
                if (chainController != null && chainController.Chain != null)
                {
                    int pay = TripEconomy.Deliver(chainController.Chain, _wallet, _reputationModel, _voyage.DestinationNodeId);
                    if (pay > 0)
                    {
                        _audio?.Play(SfxKind.Money);
                        _deliveryNotice = _statusNotice;
                        _deliveryNoticePay = pay;
                        Telegraph(SignalPriority.Trade, TelegraphKind.Delivery, pay, _voyage.DestinationNodeId);
                        RecordDelivery(_voyage.DestinationNodeId, pay);
                    }
                }

                return;
            }

            if (defenseController != null)
            {
                defenseController.SetStationApproach(_voyage.Remaining <= defenseController.StationShatterDistance);
            }

            UpdateLegScenery();
            SpawnWreckIfDue();

            _voyageText = CachedNumber(_voyageTexts[_voyage.DestinationNodeId], Mathf.CeilToInt(_voyage.Remaining));
        }

        /// <summary>Etabın enkazını, yaklaşınca yan şeride bırakır ve telgrafla haber verir. Bırakma anı dışında O(1), 0 GC.</summary>
        private void SpawnWreckIfDue()
        {
            if (!_wrecks.TrySpawn(_voyage.Progress, out float ahead) || chainController == null || _stationScreen == null)
            {
                return;
            }

            ModuleDefinition definition = _stationScreen.FindPurchasable(WreckSchedule.KindOf(_wrecks.Outcome));
            DLNode<ShipModuleState> node = chainController.SpawnWreck(definition, ahead, _wrecks.Outcome);
            if (node != null)
            {
                _wrecks.ModuleId = node.Value.ModuleId;
                Telegraph(SignalPriority.Trade, TelegraphKind.WreckSighted);
            }
        }

        /// <summary>Varışta bağlı enkazların içeriğini açar ve duyurur, geride kalan enkazı kaldırır. O(n).</summary>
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

        private static string WreckContentText(DerelictRevealOutcome outcome) => outcome switch
        {
            DerelictRevealOutcome.IntactBioCargo => "Enkazdan çıkan: sağlam biyo kargo.",
            DerelictRevealOutcome.SpoiledBioCargo => "Enkazdan çıkan: bozulmuş biyo kargo.",
            DerelictRevealOutcome.SurvivingPassengers => "Enkazdan çıkan: hayatta kalan yolcular.",
            DerelictRevealOutcome.SparePartsFreight => "Enkazdan çıkan: tamir kitleri.",
            _ => "Enkazdan çıkan: boş vagon.",
        };

        private static string WreckHintText(DerelictHintKind hint) => hint switch
        {
            DerelictHintKind.CoolingLeak => "Soğutma Sızıntısı",
            DerelictHintKind.FaintLifeSign => "Zayıf Yaşam Sinyali",
            _ => "Ağır Metal",
        };

        /// <summary>Enkazın üstünde ipucunu, hizasında durunca çekme düğmesini veya engelin nedenini çizer. O(S), 0 GC.</summary>
        private void DrawWreck(float screenWidth, float screenHeight)
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            DLNode<ShipModuleState> wreck = chain != null ? chain.FreeWreck : null;
            if (wreck == null || _camera == null || shipController == null)
            {
                return;
            }

            FlightVector2 position = wreck.Value.Position;
            Vector3 screen = _camera.WorldToScreenPoint(new Vector3(position.X, shipController.FlightPlaneY, position.Z));
            float x = screen.x * screenWidth / Screen.width;
            float y = screenHeight - (screen.y * screenHeight / Screen.height);
            if (screen.z <= 0f || x < 0f || x > screenWidth || y < 0f || y > screenHeight)
            {
                return;
            }

            const float Width = 210f;
            x = Mathf.Clamp(x - (Width * 0.5f), 8f, screenWidth - Width - 8f);
            var hint = new Rect(x, y - 74f, Width, 26f);
            MapFill(hint, MapNavy);
            MapText(hint, WreckHintText(wreck.Value.DerelictHint), _wreckStyle, MapOffWhite);

            float speed = shipController.CurrentState.Speed;
            var action = new Rect(x, hint.y - 40f, Width, 36f);
            switch (chain.CheckSalvage(speed))
            {
                case SalvageBlock.InProgress:
                    float done = 1f - (wreck.Value.SalvageRemaining / ShipChain.SalvageSeconds);
                    MapFill(action, MapNavy);
                    MapFill(new Rect(action.x, action.yMax - 6f, action.width * Mathf.Clamp01(done), 6f), MapTurquoise);
                    MapText(action, "Enkaz çekiliyor", _wreckStyle, MapTurquoise);
                    break;
                case SalvageBlock.ShipMoving:
                    MapFill(action, MapNavy);
                    MapText(action, "Çekmek için dur", _wreckStyle, MapMuted);
                    break;
                case SalvageBlock.TrainFull:
                    MapButton(action, "Enkazı Çek", false, MapTurquoise);
                    var reason = new Rect(x, action.y - 30f, Width, 26f);
                    MapFill(reason, MapNavy);
                    MapText(reason, "Tren dolu: en fazla 12 vagon", _wreckStyle, MapWarning);
                    break;
                case SalvageBlock.None:
                    if (MapButton(action, "Enkazı Çek", true, MapTurquoise))
                    {
                        chain.TryStartSalvage(speed);
                    }

                    break;
            }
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

        /// <summary>Kalkış istasyonunu geride bırakır, varışı uzaktan gösterir, bekleyen yağmuru başlatır.</summary>
        private void UpdateLegScenery()
        {
            const float ViewRange = 60f;

            if (!_destinationShown)
            {
                if (_voyage.Remaining <= ViewRange && shipController != null)
                {
                    Vector3 ahead = shipController.transform.position + (Vector3.right * _voyage.Remaining);
                    _station.Show(ahead, _voyage.DestinationNodeId);
                    _destinationShown = true;
                }
                else if (_voyage.Progress > ViewRange)
                {
                    _station.Hide();
                }
            }

            if (defenseController != null)
            {
                defenseController.TryStartLegShower(_voyage.Progress / _voyage.LegLength);
                defenseController.UpdateLegRaid(_voyage.Progress, _voyage.LegLength);
            }
        }

        private void SetStationPresence(bool docked)
        {
            if (shipController != null)
            {
                shipController.SetDocked(docked);
            }

            if (defenseController != null)
            {
                defenseController.SetSafeZone(docked);
            }

            if (docked)
            {
                _timeCompass.RenewAtStation();
                Vector3 shipPosition = shipController != null ? shipController.transform.position : Vector3.zero;
                _station.Show(shipPosition, _routePlan.StartNodeId);
            }
            else
            {
                _station.Hide();
            }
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
            if (_screenStack.CanGoBack)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.PauseMenu);
            }
        }

        /// <summary>Üst HUD'u yüksek çözünürlükte büyüyen ölçekle çizer ve IMGUI ayarlarını geri yükler. O(n).</summary>
        private void DrawTopFlightHud(GameScreen current)
        {
            float uiScale = Mathf.Max(1f, Screen.height / 900f);
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldBox = GUI.skin.box.fontSize;
            int oldLabel = GUI.skin.label.fontSize;
            int oldButton = GUI.skin.button.fontSize;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            GUI.skin.box.fontSize = 17;
            GUI.skin.label.fontSize = 15;
            GUI.skin.button.fontSize = 17;

            DrawTopFlightHudContent(current, Screen.width / uiScale, Screen.height / uiScale);

            GUI.matrix = oldMatrix;
            GUI.skin.box.fontSize = oldBox;
            GUI.skin.label.fontSize = oldLabel;
            GUI.skin.button.fontSize = oldButton;
        }

        private void DrawTopFlightHudContent(GameScreen current, float screenWidth, float screenHeight)
        {
            DrawCreditPanel(screenWidth);

            float trainBottom = 0f;
            float alertBottom = 0f;
            // İstasyon menüsü açıkken vagon çubuğu ve tuş kutusu gizlenir.
            if (current != GameScreen.StarMapEditor && current != GameScreen.Station)
            {
                trainBottom = DrawTelemetryBar(screenWidth, screenHeight);
                if (!_isGameOver)
                {
                    alertBottom = DrawSystemAlerts(screenWidth, trainBottom);
                }

                DrawKeyPanel(screenHeight);
            }

            float bannerY = Mathf.Max(trainBottom, CreditPanelBottom) + 8f;
            float centerBannerY = Mathf.Max(bannerY, alertBottom + 6f);

            // Seferde M tuşuyla harita açma girişimi için üst HUD uyarı kutusu
            if (current != GameScreen.StarMapEditor && current != GameScreen.Station && _topWarningTimer > 0f && !string.IsNullOrEmpty(_topWarningMessage))
            {
                GUI.color = MapWarning;
                GUI.Box(new Rect(10f, bannerY, 410f, 28f), _topWarningMessage);
                GUI.color = Color.white;
            }

            if (current != GameScreen.StarMapEditor && current != GameScreen.Station && !_isGameOver)
            {
                float eventY = bannerY + 34f;
                if (_worldEvents.Storm != StormPhase.None)
                {
                    DrawEventBanner(new Rect(10f, eventY, EventBannerWidth, EventBannerHeight),
                        StormText, _worldEvents.StormSecondsLeft, StormOrange);
                    eventY += EventBannerHeight + 6f;
                }

                if (_worldEvents.IsVipWaiting)
                {
                    DrawEventBanner(new Rect(10f, eventY, EventBannerWidth, EventBannerHeight),
                        _vipTexts[_worldEvents.VipStationId], _worldEvents.VipSecondsLeft, MapTurquoise);
                }

                if (_telegraphTimer > 0f)
                {
                    // Olay şeritlerinin altında sabit yer: şerit gelip gidince mesaj kaymaz
                    DrawTelegraph(new Rect(10f, bannerY + 34f + (2f * (EventBannerHeight + 6f)), TelegraphWidth, EventBannerHeight));
                }
            }

            // Çok dalgalı Asteroid Yağmuru uyarısı
            if (defenseController != null && defenseController.Combat != null && defenseController.Combat.IsAsteroidShowerActive)
            {
                AsteroidShowerState shower = defenseController.Combat.CurrentShower;
                int showerKey = shower.IsShortcutRoute ? 2 : 1;
                if (showerKey != _showerTextKey)
                {
                    _showerTextKey = showerKey;
                    _showerContent.text = shower.IsShortcutRoute
                        ? "! ASTEROİT YAĞMURU (KESTİRME) !"
                        : "! ASTEROİT YAĞMURU (GÜVENLİ) !";
                }

                Vector2 showerSize = GUI.skin.box.CalcSize(_showerContent);
                float showerWidth = showerSize.x + 28f;
                GUI.color = new Color(1f, 0.55f, 0.1f, 1f);
                GUI.Box(new Rect((screenWidth - showerWidth) * 0.5f, centerBannerY, showerWidth, Mathf.Max(30f, showerSize.y + 4f)),
                    _showerContent);
                GUI.color = Color.white;
            }

            if (!_routePlan.IsDocked && !_isGameOver)
            {
                if (current == GameScreen.FlightHud && !_timeCompass.IsRewinding)
                {
                    DrawWreck(screenWidth, screenHeight);
                }

                GUI.Box(new Rect(screenWidth - 460f, bannerY, 450f, 26f), _voyageText);
                if (_rescue.IsActive && _rescue.Phase != FuelRescuePhase.Offer)
                {
                    var tankerRect = new Rect((screenWidth - 300f) * 0.5f, centerBannerY, 300f, 30f);
                    MapFill(tankerRect, MapNavy);
                    MapFill(new Rect(tankerRect.x, tankerRect.y, 5f, tankerRect.height), MapTurquoise);
                    MapText(tankerRect, TankerPhaseText(_rescue.Phase), _repairCountdownStyle, MapTurquoise);
                }
            }
            else if (!_isGameOver && current == GameScreen.FlightHud)
            {
                GUI.Box(new Rect(screenWidth - 330f, bannerY, 320f, 30f),
                    _routePlan.EdgeCount == 0
                        ? "M: rota planla"
                        : NextStopText());
            }

            string footer = FooterText();
            if (current != GameScreen.StarMapEditor && !string.IsNullOrEmpty(footer))
            {
                GUI.Label(new Rect(356f, screenHeight - 30f, screenWidth - 366f, 24f), footer);
            }
        }

        // Sık çizilen HUD yazıları; yalnızca gösterdikleri değer değişince yeniden kurulur
        private int _shownCredits = int.MinValue;
        private string _creditPanelText;
        private int _shownIncome = int.MinValue;
        private int _shownLoss = int.MinValue;
        private string _incomeText;
        private int _shownNextStop = int.MinValue;
        private int _shownEdgeCount = int.MinValue;
        private string _nextStopText;
        private string _footerNotice;
        private string _footerRepair;
        private string _footerText;

        private string CreditPanelText()
        {
            int credits = Credits;
            if (credits != _shownCredits)
            {
                _shownCredits = credits;
                _creditPanelText = credits + " kr";
            }

            return _creditPanelText;
        }

        private string IncomeText(int income, int loss)
        {
            if (income != _shownIncome || loss != _shownLoss)
            {
                _shownIncome = income;
                _shownLoss = loss;
                _incomeText = loss > 0 ? "+" + income + " kr  (-" + loss + ")" : "+" + income + " kr";
            }

            return _incomeText;
        }

        private string NextStopText()
        {
            int stop = _routePlan.GetStopAt(1);
            int edges = _routePlan.EdgeCount;
            if (stop != _shownNextStop || edges != _shownEdgeCount)
            {
                _shownNextStop = stop;
                _shownEdgeCount = edges;
                _nextStopText = $"D / W: {GetStationName(stop)} (kalan {edges} etap)";
            }

            return _nextStopText;
        }

        /// <summary>Durum yazısı; varışta kazanılan tutarı ilk çizimde bir kez ekler. O(1).</summary>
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

            return _statusNotice;
        }

        private string FooterText()
        {
            string notice = StatusNotice();
            string repair = chainController != null ? chainController.LastRepairMessage : null;
            if (string.IsNullOrEmpty(repair))
            {
                return notice;
            }

            if (!ReferenceEquals(notice, _footerNotice) || !ReferenceEquals(repair, _footerRepair))
            {
                _footerNotice = notice;
                _footerRepair = repair;
                _footerText = $"{notice}  |  {repair}";
            }

            return _footerText;
        }

        /// <summary>Sağ üstteki sabit kredi ve sefer sonu tahmini gelir paneli. O(n).</summary>
        private void DrawCreditPanel(float screenWidth)
        {
            if (_creditTitleStyle == null)
            {
                _creditTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
                _creditValueStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
                _incomeStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            }

            var panel = new Rect(screenWidth - PanelWidth - 10f, 8f, PanelWidth, CreditPanelBottom - 8f);
            DrawPanel(panel);

            Color offWhite = new Color(0.9f, 0.92f, 0.95f, 1f);
            Color cyan = new Color(0.35f, 0.85f, 0.95f, 1f);
            Color orange = new Color(0.95f, 0.55f, 0.3f, 1f);
            float x = panel.x + 14f;
            float w = panel.width - 20f;

            float income = EffectivePendingReward;
            EstimateIncome(out float full);
            if (_reputationModel != null)
            {
                full = _reputationModel.CalculateReward(full);
            }

            int loss = Mathf.RoundToInt(full) - Mathf.RoundToInt(income);

            GUI.color = cyan;
            GUI.Label(new Rect(x, panel.y + 4f, w, 18f), "KREDİ", _creditTitleStyle);
            GUI.color = offWhite;
            GUI.Label(new Rect(x, panel.y + 18f, w, 36f), CreditPanelText(), _creditValueStyle);
            GUI.color = cyan;
            GUI.Label(new Rect(x, panel.y + 56f, w, 18f), "HEDEFLERDE TESLİM GELİRİ", _creditTitleStyle);
            GUI.color = loss > 0 ? orange : offWhite;
            GUI.Label(
                new Rect(x, panel.y + 72f, w, 28f),
                IncomeText(Mathf.RoundToInt(income), loss),
                _incomeStyle);
            GUI.color = Color.white;
        }

        private void EnsureHudStyles()
        {
            if (_keyStyle != null)
            {
                return;
            }

            _keyStyle = new GUIStyle(_mapTextStyle) { fontSize = 13, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _hudTitleStyle = new GUIStyle(_keyStyle) { fontSize = 17, fontStyle = FontStyle.Bold };
            _hudSmallStyle = new GUIStyle(_keyStyle) { fontSize = 11, fontStyle = FontStyle.Bold };
            _bannerStyle = new GUIStyle(_keyStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            _bannerNumberStyle = new GUIStyle(_bannerStyle) { alignment = TextAnchor.MiddleRight };
            _wagonLabelStyle = new GUIStyle(_hudTitleStyle) { alignment = TextAnchor.MiddleCenter };
            _repairCountdownStyle = new GUIStyle(_hudTitleStyle) { alignment = TextAnchor.MiddleCenter };
            _wreckStyle = new GUIStyle(_hudTitleStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
        }

        private static string CachedNumber(string[] texts, int value)
        {
            return texts[Mathf.Clamp(value, 0, texts.Length - 1)];
        }

        /// <summary>Sol alttaki durum ve tuş paneli; T menüsündeki kart ve satır görünümü. O(n), 0 GC.</summary>
        private void DrawKeyPanel(float screenHeight)
        {
            var panel = new Rect(10f, screenHeight - KeyPanelHeight - 8f, KeyPanelWidth, KeyPanelHeight);
            DrawPanel(panel);
            float x = panel.x + 18f;
            float w = panel.width - 28f;

            ShipChain chain = chainController != null ? chainController.Chain : null;
            MapText(new Rect(x, panel.y + 7f, 140f, 22f), _routePlan.IsDocked ? "İSTASYONDA" : "SEFERDE", _hudTitleStyle, MapTurquoise);
            // Yan şeritteki enkaz bizden kopan bir vagon değildir
            int detached = chain != null ? chain.TotalDetachedModuleCount - (chain.FreeWreck != null ? 1 : 0) : 0;
            if (detached > 0)
            {
                if (detached != _shownDetached)
                {
                    _shownDetached = detached;
                    _detachedText = "Kopuk vagon: " + detached;
                }

                MapText(new Rect(x + w - 110f, panel.y + 7f, 110f, 22f), _detachedText, _keyStyle, MapWarning);
            }

            float speed = shipController != null ? Mathf.Abs(shipController.CurrentState.Speed) : 0f;
            float cardW = (w - 6f) * 0.5f;
            float cardY = panel.y + 33f;
            DrawStatCard(new Rect(x, cardY, cardW, 42f), "HIZ", CachedNumber(_tenthTexts, Mathf.RoundToInt(speed * 10f)), MapOffWhite);
            int kits = chain != null ? chain.RepairKits : 0;
            DrawStatCard(new Rect(x + cardW + 6f, cardY, cardW, 42f), "KİT",
                CachedNumber(_kitTexts, kits), kits > 0 ? MapOffWhite : MapMuted);

            for (int i = 0; i < KeyNames.Length; i++)
            {
                float keyX = x + ((i % 2) * 150f);
                float keyY = panel.y + 84f + ((i / 2) * 20f);
                MapText(new Rect(keyX, keyY, 48f, 20f), KeyNames[i], _keyStyle, MapTurquoise);
                MapText(new Rect(keyX + 49f, keyY, 103f, 20f), KeyActions[i], _keyStyle, MapOffWhite);
            }

            bool rewindReady = _timeCompass.IsReady;
            float rewindY = panel.y + 164f;
            MapText(new Rect(x, rewindY, 48f, 20f), "Z", _keyStyle, rewindReady ? MapTurquoise : MapMuted);
            MapText(new Rect(x + 49f, rewindY, w - 49f, 20f),
                rewindReady ? "Basılı tut: 10 sn geri sar (300 kr)" : "Geri sarma kullanıldı", _keyStyle,
                rewindReady ? MapOffWhite : MapMuted);
        }

        private void DrawStatCard(Rect rect, string title, string value, Color valueColor)
        {
            MapFill(rect, MapRow);
            MapText(new Rect(rect.x + 7f, rect.y + 3f, rect.width - 8f, 15f), title, _hudSmallStyle, MapMuted);
            MapText(new Rect(rect.x + 7f, rect.y + 18f, rect.width - 8f, 21f), value, _hudTitleStyle, valueColor);
        }

        private static void DrawPanel(Rect panel)
        {
            MapFill(panel, MapNavy);
            MapFill(new Rect(panel.x, panel.y, 6f, panel.height), MapTurquoise);
        }

        /// <summary>
        /// Treni yandan siluet olarak çizer (kokpit en sağda). Ekran yüksekliğinin en fazla %8'ini kaplar,
        /// çözünürlüğe göre ölçeklenir ve 12+ vagonda da ekran sınırlarından taşmaz. O(n), 0 GC.
        /// </summary>
        /// <returns>Çizilen tren panelinin alt kenarı.</returns>
        private float DrawTelemetryBar(float screenWidth, float screenHeight)
        {
            if (chainController == null || chainController.Chain == null)
            {
                return 0f;
            }

            ShipChain chain = chainController.Chain;
            PopulateTelemetrySlots(chain);
            if (_telemetryCount == 0)
            {
                return 0f;
            }

            int detached = 0;
            for (int i = 0; i < _telemetryCount; i++)
            {
                if (_telemetrySlots[i].IsDetached)
                {
                    detached++;
                }
            }

            // Toplam panel yüksekliği daima ekran yüksekliğinin <= %8'i ile sınırlıdır.
            float panelHeight = Mathf.Max(36f, Mathf.Floor(screenHeight * WagonBarMaxHeightRatio));
            float outerPadY = Mathf.Max(2f, Mathf.Floor(panelHeight * 0.045f));
            float cardHeight = panelHeight - (outerPadY * 2f);
            float silHeight = Mathf.Max(12f, Mathf.Floor(cardHeight * 0.44f));
            float trackHeight = Mathf.Max(2f, Mathf.Floor(cardHeight * 0.065f));
            float lineHeight = Mathf.Max(9f, (cardHeight - silHeight - trackHeight - 4f) * 0.5f);

            float padLeft = Mathf.Max(10f, Mathf.Floor(panelHeight * 0.16f));
            float padRight = Mathf.Max(6f, Mathf.Floor(panelHeight * 0.10f));
            float basePitch = panelHeight * 1.12f;
            float baseDetachedGap = detached > 0 ? Mathf.Max(6f, basePitch * 0.16f) : 0f;

            // Sağ üstteki kredi paneline çarpmadan ve sol kenardan taşmadan 12+ vagona sığdır.
            float maxRight = screenWidth - PanelWidth - 18f;
            float maxPanelWidth = Mathf.Max(180f, maxRight - 10f);
            float maxContentWidth = Mathf.Max(120f, maxPanelWidth - padLeft - padRight);
            float naturalContentWidth = (_telemetryCount * basePitch) + baseDetachedGap;
            float fitScale = naturalContentWidth > maxContentWidth ? (maxContentWidth / naturalContentWidth) : 1f;

            float pitch = basePitch * fitScale;
            float detachedGap = baseDetachedGap * fitScale;
            float contentWidth = naturalContentWidth * fitScale;
            float panelWidth = contentWidth + padLeft + padRight;

            float panelX = (screenWidth - panelWidth) * 0.5f;
            if (panelX + panelWidth > maxRight)
            {
                panelX = maxRight - panelWidth;
            }

            if (panelX < 10f)
            {
                panelX = 10f;
            }

            float panelY = 8f;
            float cardY = panelY + outerPadY;
            float right = panelX + padLeft + contentWidth;

            float silWidth = Mathf.Min(silHeight * 2f, Mathf.Max(16f, pitch - 4f));
            float drawSilHeight = silWidth * 0.5f;
            float silTopOffset = (silHeight - drawSilHeight) * 0.5f;

            _wagonLabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(lineHeight * 0.78f, pitch * 0.165f)), 8, 12);

            DrawPanel(new Rect(panelX, panelY, panelWidth, panelHeight));

            // Satır zeminleri önce çizilir; her kart panel içinde hizalı kalır.
            float cardInsetX = pitch > 28f ? 1.5f : 0.5f;
            for (int i = 0; i < _telemetryCount; i++)
            {
                float cardX = right - ((i + 1) * pitch) - (_telemetrySlots[i].IsDetached ? detachedGap : 0f);
                MapFill(new Rect(cardX + cardInsetX, cardY, pitch - (cardInsetX * 2f), cardHeight), MapRow);
            }

            // Yakıt tek depodur: gösterimde önce kokpit dolu sayılır, sonra öndeki tanklar; arkadaki tank önce boşalır.
            float fuelLeft = shipController != null ? shipController.CurrentState.Fuel : 0f;
            DLNode<ShipModuleState> node = chain.Hull;

            float trackY = cardY + 2f + silHeight + 1f;
            float nameY = trackY + trackHeight + 1f;
            float infoY = nameY + lineHeight;

            for (int i = 0; i < _telemetryCount; i++)
            {
                ref readonly WagonTelemetryEntry slot = ref _telemetrySlots[i];
                DLNode<ShipModuleState> wagon = slot.IsDetached ? null : node;
                node = node != null ? node.Next : null;

                float x = right - ((i + 1) * pitch) - (slot.IsDetached ? detachedGap : 0f);
                bool unknown = slot.IsDetached;
                bool repairing = !unknown && chain.IsRepairing && slot.ModuleId == chain.RepairingModuleId;
                float health = unknown ? 1f : Mathf.Clamp01(slot.IntegrityRatio);
                Color color = unknown || repairing
                    ? MapMuted
                    : slot.HealthStage == ModuleHealthStage.Malfunctioning
                        ? WagonFaulty
                        : health > 0.6f ? MapTurquoise : MapWarning;

                var rect = new Rect(x + ((pitch - silWidth) * 0.5f), cardY + 2f + silTopOffset, silWidth, drawSilHeight);
                DrawWagonFill(rect, (int)slot.Kind, repairing ? 1f : health, color);
                if (repairing)
                {
                    int countdown = Mathf.Clamp(
                        Mathf.CeilToInt(chain.RepairRemainingSeconds),
                        1,
                        (int)ShipChain.RepairDurationSeconds);
                    string countdownText = CachedNumber(_wholeTexts, countdown);
                    _repairCountdownStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(drawSilHeight * 0.85f), 11, 20);
                    MapText(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), countdownText, _repairCountdownStyle, MapNavy);
                    MapText(rect, countdownText, _repairCountdownStyle, MapOffWhite);
                }

                MapText(new Rect(x, nameY, pitch, lineHeight), WagonNameText(slot.Kind, unknown, Mathf.RoundToInt(health * 100f)),
                    _wagonLabelStyle, color);

                if (unknown || wagon == null)
                {
                    continue;
                }

                ref readonly ShipModuleState state = ref wagon.Value;
                float ratio = -1f;
                WagonInfo info = WagonInfo.None;
                int amount = 0;

                if (state.Kind == ModuleKind.Hull || (state.Kind == ModuleKind.FuelCryo && state.IsOperational))
                {
                    float capacity = state.FuelCapacity;
                    float share = Mathf.Min(fuelLeft, capacity);
                    fuelLeft -= share;
                    ratio = capacity > 0f ? share / capacity : 0f;
                    info = WagonInfo.Fuel;
                    amount = Mathf.RoundToInt(share);
                }
                else if (state.Kind == ModuleKind.Turret && state.IsOperational)
                {
                    ratio = state.AmmoLeft / (float)ShipModuleState.TurretAmmoCapacity;
                    info = WagonInfo.Ammo;
                    amount = state.AmmoLeft;
                }
                else if (state.HasDecayTimer && state.HasPayload)
                {
                    ratio = state.BaseDecaySeconds > 0f ? Mathf.Clamp01(state.RemainingDecaySeconds / state.BaseDecaySeconds) : 0f;
                    info = state.IsSpoiled ? WagonInfo.Spoiled : WagonInfo.Seconds;
                    amount = state.IsSpoiled ? 0 : Mathf.CeilToInt(state.RemainingDecaySeconds);
                }
                else if (state.Kind == ModuleKind.Passenger && state.HasPayload && state.HealthStage == ModuleHealthStage.Malfunctioning)
                {
                    info = state.IsCriticalLost ? WagonInfo.Lost : WagonInfo.Seconds;
                    amount = state.IsCriticalLost ? 0 : Mathf.CeilToInt(state.RemainingCriticalSeconds);
                }
                else if (state.HealthStage == ModuleHealthStage.Malfunctioning)
                {
                    info = WagonInfo.Repair;
                }
                else if (state.IsUninspectedDerelict)
                {
                    info = WagonInfo.Sealed;
                }
                else if (state.CargoCapacity > 0 && state.Kind != ModuleKind.Turret)
                {
                    info = WagonInfo.Load;
                    amount = state.CurrentLoad;
                }

                if (repairing)
                {
                    info = WagonInfo.Repair;
                }

                if (ratio >= 0f)
                {
                    float trackPad = Mathf.Min(4f, pitch * 0.08f);
                    var track = new Rect(x + trackPad, trackY, Mathf.Max(4f, pitch - (trackPad * 2f)), trackHeight);
                    MapFill(track, MapSlate);
                    MapFill(new Rect(track.x, track.y, track.width * ratio, track.height), PauseWindow);
                }

                MapText(new Rect(x, infoY, pitch, lineHeight), WagonInfoText(i, info, amount, state.CargoCapacity),
                    _wagonLabelStyle, MapOffWhite);
            }

            return panelY + panelHeight;
        }

        private enum WagonInfo
        {
            None = 0,
            Fuel = 1,
            Ammo = 2,
            Seconds = 3,
            Load = 4,
            Spoiled = 5,
            Lost = 6,
            Repair = 7,

            /// <summary>Enkazdan geldi; içeriği istasyonda açılacak.</summary>
            Sealed = 8,
        }

        /// <summary>Vagon adı ve canı; hazır yazılardan gelir. O(1), 0 GC.</summary>
        private string WagonNameText(ModuleKind kind, bool unknown, int percent)
            => unknown ? _unknownWagonTexts[(int)kind] : _wagonNameTexts[(int)kind, percent];

        /// <summary>Vagonun kaynak yazısı; hazır yazılardan gelir. O(1), 0 GC.</summary>
        private string WagonInfoText(int index, WagonInfo info, int amount, int capacity) => info switch
        {
            WagonInfo.None => string.Empty,
            WagonInfo.Fuel => CachedNumber(_fuelTexts, amount),
            WagonInfo.Ammo => CachedNumber(_ammoTexts, amount),
            WagonInfo.Seconds => CachedNumber(_secondTexts, amount),
            WagonInfo.Load => WagonLoadText(index, amount, capacity),
            WagonInfo.Spoiled => "BOZUK",
            WagonInfo.Lost => "KAYIP",
            WagonInfo.Sealed => "Yük ?",
            _ => "TAMİR",
        };

        /// <summary>Yük seferde değişmez; yazı yalnızca yük veya vagon sırası değişince yenilenir. O(1).</summary>
        private string WagonLoadText(int index, int amount, int capacity)
        {
            int key = 1 + (amount * 1000) + capacity;
            if (_wagonLoadKeys[index] != key)
            {
                _wagonLoadKeys[index] = key;
                _wagonLoadTexts[index] = "Yük " + amount + "/" + capacity;
            }

            return _wagonLoadTexts[index];
        }

        /// <summary>Silueti soluk zemin olarak, can oranı kadarını alttan dolu renkte çizer. O(1), 0 GC.</summary>
        private void DrawWagonFill(Rect rect, int kind, float ratio, Color color)
        {
            Texture2D silhouette = kind >= 0 && kind < _wagonSilhouettes.Length ? _wagonSilhouettes[kind] : null;
            if (silhouette == null)
            {
                MapFill(rect, MapSlate);
                return;
            }

            GUI.color = new Color(0.45f, 0.48f, 0.58f, 0.4f);
            GUI.DrawTexture(rect, silhouette, ScaleMode.StretchToFill, true);

            // Doluluk, dokudaki boş kenarlara göre değil siluetin kendi yüksekliğine göre hesaplanır.
            float bottom = SilhouetteBottom;
            float top = bottom + ((SilhouetteTops[kind] - bottom) * ratio);
            GUI.color = color;
            GUI.DrawTextureWithTexCoords(
                new Rect(rect.x, rect.y + (rect.height * (1f - top)), rect.width, rect.height * (top - bottom)),
                silhouette,
                new Rect(0f, bottom, 1f, top - bottom),
                true);
            GUI.color = Color.white;
        }

        private void PopulateTelemetrySlots(ShipChain chain)
        {
            _telemetryCount = chain.FillTelemetryOrder(_telemetrySlots);
        }

        private static string GetShortKindLabel(ModuleKind kind) => kind switch
        {
            ModuleKind.Hull => "Kokpit",
            ModuleKind.BioCargo => "Biyo",
            ModuleKind.Passenger => "Yolcu",
            ModuleKind.Freight => "Yük",
            ModuleKind.Turret => "Taret",
            ModuleKind.FuelCryo => "Kriyo",
            ModuleKind.Thruster => "İtici",
            _ => "Vagon",
        };

        private void UpdateRouteMap()
        {
            bool open = !_isGameOver && _routePlan.IsDocked
                && _screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor;
            _mapView.SetVisible(open);

            if (!open)
            {
                _waypointCount = 0;
                _clearedWaypointCount = 0;
                _mapDirty = true;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 point = mouse.position.ReadValue();
                HandleRouteMapClick(_mapView.HitTest(point, out int stationIndex), stationIndex);
            }

            if (_mapDirty)
            {
                RefreshRouteMap();
            }
        }

        private void HandleRouteMapClick(RouteMapHit hit, int stationIndex)
        {
            if (hit != RouteMapHit.None)
            {
                _audio?.Play(SfxKind.Click);
            }

            switch (hit)
            {
                case RouteMapHit.Station:
                    ToggleWaypoint(stationIndex + 1);
                    break;
                case RouteMapHit.ShortRoute:
                    PlanWaypoints(RouteEdgeKind.Shortcut);
                    break;
                case RouteMapHit.SafeRoute:
                    PlanWaypoints(RouteEdgeKind.Safe);
                    break;
                case RouteMapHit.Undo:
                    UndoRouteEdit();
                    break;
                case RouteMapHit.ChangeLast:
                    ChangeLastStation();
                    break;
            }
        }

        /// <summary>Tıklanan istasyonu uğranacaklar sırasına ekler; sıradaki son istasyona tekrar tıklamak çıkarır.</summary>
        private void ToggleWaypoint(int nodeId)
        {
            _clearedWaypointCount = 0;
            if (_waypointCount > 0 && _waypoints[_waypointCount - 1] == nodeId)
            {
                _waypointCount--;
            }
            else if (_waypointCount == 0 && nodeId == _routePlan.CurrentEndNodeId)
            {
                Warn("Rota zaten burada bitiyor; önce başka bir istasyon seç.");
            }
            else if (_waypointCount < _waypoints.Length)
            {
                _waypoints[_waypointCount++] = nodeId;
            }

            _mapDirty = true;
        }

        /// <summary>Seçilen istasyonları tıklama sırasıyla gezen rotayı tek Undo adımında ekler.</summary>
        private void PlanWaypoints(RouteEdgeKind kind)
        {
            if (_waypointCount == 0)
            {
                Warn("Önce haritadan istasyonları sırayla seç.");
                return;
            }

            int count = BuildTour(_routePlan.CurrentEndNodeId, kind);
            if (count > 0)
            {
                _waypointCount = 0;
                _clearedWaypointCount = 0;
                _history.Do(new AddPathCommand(_routePlan, _tourBuffer, count));
                _mapDirty = true;
            }
        }

        /// <summary>
        /// İstasyondayken seçili ve onaylanmış rotayı tek hamlede temizler; Geri Al ile geri getirilebilir. O(L).
        /// </summary>
        private void ClearRoute()
        {
            if (!_routePlan.IsDocked || (_routePlan.EdgeCount == 0 && _waypointCount == 0))
            {
                return;
            }

            _confirmedRouteHash = 0;
            _confirmCloseAt = 0f;
            if (ReferenceEquals(_statusNotice, DepartHint))
            {
                _statusNotice = string.Empty;
            }

            _suggestionHash = 0;
            _suggestionButtonText = SuggestLabel;
            _topWarningTimer = 0f;

            if (_routePlan.EdgeCount > 0)
            {
                _clearedWaypointCount = 0;
                _waypointCount = 0;
                _history.Do(new ClearRouteCommand(_routePlan));
            }
            else
            {
                System.Array.Copy(_waypoints, _clearedWaypoints, _waypointCount);
                _clearedWaypointCount = _waypointCount;
                _waypointCount = 0;
            }

            _mapDirty = true;
        }

        private void UndoRouteEdit()
        {
            if (_waypointCount > 0)
            {
                _waypointCount--;
                _clearedWaypointCount = 0;
                _mapDirty = true;
            }
            else if (_clearedWaypointCount > 0)
            {
                System.Array.Copy(_clearedWaypoints, _waypoints, _clearedWaypointCount);
                _waypointCount = _clearedWaypointCount;
                _clearedWaypointCount = 0;
                _mapDirty = true;
            }
            else
            {
                _history.Undo();
            }
        }

        /// <summary><see cref="_tourBuffer"/> içine seçili istasyonları gezen hatları yazar. O(W·(V² + V·E)).</summary>
        private int BuildTour(int from, RouteEdgeKind kind)
        {
            int total = 0;
            for (int i = 0; i < _waypointCount; i++)
            {
                int length = BuildSegment(from, _waypoints[i], kind);
                if (length == 0 || total + length > _tourBuffer.Length)
                {
                    return 0;
                }

                for (int j = 0; j < length; j++)
                {
                    _tourBuffer[total++] = _pathBuffer[j];
                }

                from = _waypoints[i];
            }

            return total;
        }

        /// <summary>Kestirmede doğrudan hat; komşularda (ve güvenli rotada) güvenli yol.</summary>
        private int BuildSegment(int from, int to, RouteEdgeKind kind)
        {
            if (kind == RouteEdgeKind.Shortcut
                && _starMap.TryFindEdge(from, to, RouteEdgeKind.Shortcut, out RouteEdge direct))
            {
                _pathBuffer[0] = direct.EdgeId;
                return 1;
            }

            return _pathFinder.Find(from, to, _pathBuffer);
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

            bool hasCargo = HasTargetedCargo(chain);
            RouteCostModel costs = BuildCostModel();
            int count = hasCargo
                ? _planner.FindTopRoutes(_routePlan.StartNodeId, chain, _reputationModel, in costs)
                : _planner.FindEmptyTrainRoutes(_routePlan.StartNodeId, _reputationModel, in costs);
            if (count == 0 && _worldEvents.Storm != StormPhase.None)
            {
                // Dolaşmak zarar ettiriyorsa veya ulaşımı kesiyorsa fırtınadan geçen rota, uyarısıyla birlikte önerilir
                _planner.ClearStorm();
                count = hasCargo
                    ? _planner.FindTopRoutes(_routePlan.StartNodeId, chain, _reputationModel, in costs)
                    : _planner.FindEmptyTrainRoutes(_routePlan.StartNodeId, _reputationModel, in costs);
                ApplyStormToPlanner();
            }

            if (count == 0)
            {
                Warn(hasCargo
                    ? "Bu yüklerle kârlı rota yok; yakıt vagonu eklemeyi dene."
                    : "Depo kapasitesi hiçbir etaba yetmiyor; yakıt vagonu eklemeyi dene.");
                return;
            }

            bool showingSuggestion = _waypointCount == 0 && _suggestionHash != 0 && RouteHash() == _suggestionHash;
            _suggestionRank = showingSuggestion ? (_suggestionRank + 1) % count : 0;
            int edges = _planner.CopySuggestionEdges(_suggestionRank, _tourBuffer);
            if (edges == 0)
            {
                return;
            }

            _waypointCount = 0;
            _clearedWaypointCount = 0;
            if (!showingSuggestion || count > 1)
            {
                _history.Do(new ReplaceRouteCommand(_routePlan, _tourBuffer, edges));
            }

            RouteSuggestion suggestion = _planner.GetSuggestion(_suggestionRank);
            _suggestionHash = RouteHash();
            _suggestionText = hasCargo
                ? $"Öneri {_suggestionRank + 1}/{count}: net +{suggestion.NetProfit:F0} kr "
                    + $"(teslimat {suggestion.Income:F0}, yakıt -{suggestion.FuelCost:F0}), yaklaşık {suggestion.Seconds:F0} sn. "
                    + "Hasar hesaba katılmaz."
                : $"Boş sefer önerisi {_suggestionRank + 1}/{count}: yakıt ~{suggestion.FuelCost:F0} kr, "
                    + $"yaklaşık {suggestion.Seconds:F0} sn.";
            _suggestionButtonText = count > 1 ? "Sonraki Öneri" : SuggestLabel;
            _topWarningTimer = 0f;
            _mapDirty = true;
        }

        private static bool HasTargetedCargo(ShipChain chain)
        {
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.HasPayload && n.Value.CargoDestinationId != 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Süre tahmini mesafeyle doğrusaldır; iki örnekten birim ve kalkış payı çıkar. O(W).</summary>
        private RouteCostModel BuildCostModel()
        {
            const float Sample = 100f;
            float fuel = EstimateFuel(Sample, out float seconds);
            EstimateFuel(Sample * 2f, out float doubleSeconds);
            float perUnit = (doubleSeconds - seconds) / Sample;
            return new RouteCostModel(
                perUnit, seconds - (perUnit * Sample), fuel / seconds, shipController.CurrentState.MaxFuel,
                _stationScreen.Prices.FuelPricePerUnit);
        }

        private void ChangeLastStation()
        {
            if (_routePlan.EdgeCount == 0)
            {
                Warn("Değiştirilecek durak yok.");
                return;
            }

            int leg = _routePlan.EdgeCount - 1;
            int from = _routePlan.GetStopAt(leg);
            int target = _waypointCount > 0 ? _waypoints[_waypointCount - 1] : 0;
            if (target == 0 || target == from || target == _routePlan.CurrentEndNodeId)
            {
                Warn("Önce yeni hedef istasyonu seç.");
                return;
            }

            _starMap.TryGetEdge(_routePlan.GetEdgeIdAt(leg), out RouteEdge current);
            int count = BuildSegment(from, target, current.Kind);
            if (count > 0)
            {
                _waypointCount = 0;
                _history.Do(new AddPathCommand(_routePlan, _pathBuffer, count, replaceLast: true));
                _mapDirty = true;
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

        /// <summary>Halkaları, hatları ve harita metinlerini yalnızca bir şey değiştiğinde yeniler.</summary>
        private void RefreshRouteMap()
        {
            _mapDirty = false;

            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                _mapOrder[i] = string.Empty;
                _mapView.SetStationRing(i, false);
                for (int j = i + 1; j < RouteMapView.StationCount; j++)
                {
                    _mapView.SetLane(i, j, false);
                }
            }

            _mapView.SetCurrentStation(_routePlan.StartNodeId - 1);

            _hudBuilder.Clear();
            _hudBuilder.Append("Rota: ");
            float longestLeg = 0f;
            float totalFuel = 0f;
            float firstFuel = 0f;
            float totalSeconds = 0f;
            int plannedShowers = 0;
            bool plannedStorm = false;
            for (int i = 0; i < _routePlan.StopCount; i++)
            {
                int stop = _routePlan.GetStopAt(i);
                _hudBuilder.Append(GetStationName(stop));
                if (i > 0 && _waypointCount == 0)
                {
                    AddOrderNumber(stop, i);
                }

                if (i < _routePlan.EdgeCount && _starMap.TryGetEdge(_routePlan.GetEdgeIdAt(i), out RouteEdge leg))
                {
                    _hudBuilder.Append(leg.Kind == RouteEdgeKind.Shortcut ? " =[KESTİRME]=> " : " -> ");
                    _mapView.SetLane(leg.FromNodeId - 1, leg.ToNodeId - 1, true);
                    float fuel = EstimateFuel(leg.Distance, out float legSeconds);
                    totalFuel += fuel;
                    totalSeconds += legSeconds;
                    plannedShowers += leg.Kind == RouteEdgeKind.Shortcut ? 1 : 0;
                    plannedStorm |= _worldEvents.IsStormLine(leg.FromNodeId, leg.ToNodeId);
                    longestLeg = Mathf.Max(longestLeg, fuel);
                    if (i == 0)
                    {
                        firstFuel = fuel;
                    }
                }
            }

            _hudBuilder.Append("   (").Append(_routePlan.CalculateTotalDistance().ToString("F0")).Append(" birim)");
            _mapRouteText = _hudBuilder.ToString();

            float tank = shipController != null ? shipController.CurrentState.Fuel : 0f;
            float capacity = shipController != null ? shipController.CurrentState.MaxFuel : 0f;
            _routeTooLong = _routePlan.EdgeCount > 0 && longestLeg > capacity;
            if (_routeTooLong && _confirmedRouteHash != 0)
            {
                _confirmedRouteHash = 0;
                _confirmCloseAt = 0f;
                if (ReferenceEquals(_statusNotice, DepartHint))
                {
                    _statusNotice = string.Empty;
                }
            }

            if (_routePlan.EdgeCount == 0)
            {
                _mapFuelText = $"Depo: {tank:F0}/{capacity:F0} yakıt. İstasyonları sırayla tıkla, sonra Güvenli veya Kestirme.";
            }
            else
            {
                string verdict = longestLeg > capacity
                    ? "<color=#FF6060>Bir etap depoya sığmıyor: yakıt vagonu ekle veya rotayı değiştir.</color>"
                    : firstFuel > tank
                        ? "<color=#FF6060>YETMEZ: T ile yakıt al.</color>"
                        : totalFuel > tank
                            ? "<color=#FFA050>İlk etap yeter; yolda ikmal gerekecek.</color>"
                            : "<color=#40F0C0>Yakıt tüm rotaya yeter.</color>";
                _mapFuelText = $"Depo: {tank:F0}/{capacity:F0} | İlk etap: ~{firstFuel:F0} | Tüm rota: ~{totalFuel:F0} | {verdict}";
            }

            _mapInfo[0] = "Seç...";
            _mapInfo[1] = _mapInfo[2] = _mapInfo[3] = "-";
            _mapPreviewText = string.Empty;

            if (_waypointCount == 0)
            {
                if (_routePlan.EdgeCount > 0)
                {
                    _mapInfo[0] = $"{_routePlan.EdgeCount} durak";
                    _mapInfo[1] = $"{_routePlan.CalculateTotalDistance():F0}";
                    _mapInfo[2] = plannedStorm
                        ? $"<color=#FF7A1F>Fırtına: yağmur riski %{ShowerPercent(plannedShowers > 0, true)}</color>"
                        : plannedShowers > 0
                            ? $"<color=#FF6060>Yağmur riski %{ShowerPercent(true)}</color>"
                            : $"<color=#40F0C0>Yağmur riski %{ShowerPercent(false)}</color>";
                    _mapInfo[3] = $"{totalSeconds:F0}s";
                }

                bool suggested = _suggestionHash != 0 && RouteHash() == _suggestionHash;
                string stormNote = plannedStorm ? "<color=#FF7A1F>Rota fırtınalı hattan geçiyor.</color>" : string.Empty;
                _mapPreviewText = !suggested ? stormNote : plannedStorm ? _suggestionText + " " + stormNote : _suggestionText;
                if (!suggested)
                {
                    _suggestionButtonText = SuggestLabel;
                }

                RefreshStationLabels();
                return;
            }

            _suggestionButtonText = SuggestLabel;
            for (int i = 0; i < _waypointCount; i++)
            {
                AddOrderNumber(_waypoints[i], i + 1);
                _mapView.SetStationRing(_waypoints[i] - 1, true);
            }

            int end = _routePlan.CurrentEndNodeId;
            PreviewTour(end, RouteEdgeKind.Safe, out float safeDistance, out float safeFuel, out float safeSeconds, out _, out bool safeStorm);
            PreviewTour(end, RouteEdgeKind.Shortcut, out float quickDistance, out float quickFuel, out float quickSeconds, out int showers, out bool quickStorm);

            _mapInfo[0] = _waypointCount == 1
                ? GetStationName(_waypoints[0])
                : $"{_waypointCount} durak";
            _mapInfo[1] = $"<color=#40F0C0>{safeDistance:F0}</color> / <color=#FF6060>{quickDistance:F0}</color>";
            _mapInfo[2] = $"<color=#40F0C0>Risk %{ShowerPercent(false, safeStorm)}</color> / <color=#FF6060>%{ShowerPercent(showers > 0, quickStorm)}</color>";
            _mapInfo[3] = $"<color=#40F0C0>{safeSeconds:F0}s</color> / <color=#FF6060>{quickSeconds:F0}s</color>";

            _hudBuilder.Clear();
            _hudBuilder.Append("Seçim: ");
            for (int i = 0; i < _waypointCount; i++)
            {
                _hudBuilder.Append(i + 1).Append(". ").Append(GetStationName(_waypoints[i])).Append("  ");
            }

            _hudBuilder.Append("| Yakıt: Güvenli ~").Append(safeFuel.ToString("F0"))
                .Append(" / Kestirme: ~").Append(quickFuel.ToString("F0"));
            _mapPreviewText = _hudBuilder.ToString();
            RefreshStationLabels();
        }

        /// <summary>İstasyon adını, ziyaret sırasını ve güvenli hatlarla kaç durak uzakta olduğunu yazar. O(V + E).</summary>
        private void RefreshStationLabels()
        {
            _planner.ComputeHops(_routePlan.StartNodeId, _hopCounts);
            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                string label = _mapOrder[i].Length == 0 ? GetStationName(i + 1) : $"[{_mapOrder[i]}] {GetStationName(i + 1)}";
                _mapStationLabels[i] = _hopCounts[i] > 0 ? $"{label} ({_hopCounts[i]} durak)" : label;
            }
        }

        private int RouteHash()
        {
            int hash = (17 * 31) + _routePlan.StartNodeId;
            hash = (hash * 31) + _routePlan.EdgeCount;
            for (int i = 0; i < _routePlan.EdgeCount; i++)
            {
                hash = (hash * 31) + _routePlan.GetEdgeIdAt(i);
            }

            return hash;
        }

        /// <summary>Planlı rotayı onaylar; yalnızca bilgilendirir, kalkış kurallarını etkilemez. O(n).</summary>
        private void ConfirmRoute()
        {
            _hudBuilder.Clear();
            _hudBuilder.Append("Güzergâh onaylandı: ");
            for (int i = 0; i < _routePlan.StopCount; i++)
            {
                if (i > 0)
                {
                    _hudBuilder.Append("  ->  ").Append(i).Append(". ");
                }

                _hudBuilder.Append(GetStationName(_routePlan.GetStopAt(i)));
            }

            _confirmText = _hudBuilder.ToString();
            _confirmedRouteHash = RouteHash();
            _confirmCloseAt = Time.unscaledTime + ConfirmCloseDelay;
            _topWarningTimer = 0f;
        }

        /// <summary>Rota değişince onayı sıfırlar; süre dolunca haritayı kapatır. O(n), 0 GC.</summary>
        private void TickRouteConfirm()
        {
            if (_confirmedRouteHash == 0)
            {
                return;
            }

            if (RouteHash() != _confirmedRouteHash)
            {
                _confirmedRouteHash = 0;
                _confirmCloseAt = 0f;
                if (ReferenceEquals(_statusNotice, DepartHint))
                {
                    _statusNotice = string.Empty;
                }

                return;
            }

            if (_confirmCloseAt <= 0f)
            {
                return;
            }

            bool mapOnTop = _screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor;
            if (mapOnTop && Time.unscaledTime < _confirmCloseAt)
            {
                return;
            }

            if (mapOnTop)
            {
                _screenStack.TryPop(out _);
            }

            _confirmCloseAt = 0f;
            _statusNotice = DepartHint;
        }

        private void PreviewTour(int from, RouteEdgeKind kind, out float distance, out float fuel, out float seconds, out int showers, out bool storm)
        {
            distance = 0f;
            fuel = 0f;
            seconds = 0f;
            showers = 0;
            storm = false;

            int count = BuildTour(from, kind);
            for (int i = 0; i < count; i++)
            {
                if (_starMap.TryGetEdge(_tourBuffer[i], out RouteEdge step))
                {
                    distance += step.Distance;
                    fuel += EstimateFuel(step.Distance, out float stepSeconds);
                    seconds += stepSeconds;
                    showers += step.Kind == RouteEdgeKind.Shortcut ? 1 : 0;
                    storm |= _worldEvents.IsStormLine(step.FromNodeId, step.ToNodeId);
                    _mapView.SetLane(step.FromNodeId - 1, step.ToNodeId - 1, true);
                }
            }
        }

        private void AddOrderNumber(int nodeId, int number)
        {
            int index = nodeId - 1;
            _mapOrder[index] = _mapOrder[index].Length == 0 ? number.ToString() : _mapOrder[index] + ", " + number;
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

        private void DrawRouteMapOverlay()
        {
            EnsureMapStyles();
            DrawStormLine();
            DrawStationLabels();

            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1280f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (_worldEvents.Storm != StormPhase.None)
            {
                DrawEventBanner(new Rect(((Screen.width / scale) - EventBannerWidth) * 0.5f, 14f, EventBannerWidth, 32f),
                    StormText, _worldEvents.StormSecondsLeft, StormOrange);
            }

            DrawRouteInfoPanel(scale);
            DrawConfirmButton(scale);
            DrawRouteBottomPanel(Screen.width / scale, Screen.height / scale);

            GUI.matrix = oldMatrix;
        }

        private void EnsureMapStyles()
        {
            if (_mapLabelStyle == null)
            {
                _mapLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true, wordWrap = false, alignment = TextAnchor.MiddleCenter
                };
                _mapTextStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true, wordWrap = true, fontSize = 20, alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                _mapTextStyle.normal.textColor = Color.white;
                _mapTextStyle.hover.textColor = Color.white;
                _mapTitleStyle = new GUIStyle(_mapTextStyle) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
                _mapButtonStyle = new GUIStyle(_mapTextStyle)
                {
                    fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
                };
            }

            _mapLabelStyle.fontSize = Mathf.Max(11, Screen.height / 52);
        }

        /// <summary>İstasyonlara giden yükün özetini yalnızca yük değişince yeniler. O(n); değişiklik yoksa 0 GC.</summary>
        private void RefreshCargoLabels()
        {
            ShipChain chain = chainController != null ? chainController.Chain : null;
            int hash = 17;
            if (chain != null)
            {
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
                {
                    TripEconomy.EstimateWagon(in n.Value, out float current, out _);
                    hash = unchecked((((hash * 31) + n.Value.CargoDestinationId) * 31) + Mathf.RoundToInt(current) + (n.Value.HasPayload ? 1 : 0));
                }
            }

            if (hash == _mapCargoHash)
            {
                return;
            }

            _mapCargoHash = hash;
            System.Array.Clear(_mapCargoValues, 0, _mapCargoValues.Length);
            System.Array.Clear(_mapCargoWagons, 0, _mapCargoWagons.Length);
            if (chain != null)
            {
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
                {
                    int index = n.Value.CargoDestinationId - 1;
                    if (n.Value.HasPayload && index >= 0 && index < RouteMapView.StationCount)
                    {
                        TripEconomy.EstimateWagon(in n.Value, out float current, out _);
                        _mapCargoValues[index] += current;
                        _mapCargoWagons[index]++;
                    }
                }
            }

            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                _mapCargoLabels[i] = _mapCargoWagons[i] == 0
                    ? null
                    : $"Teslim: {_mapCargoWagons[i]} vagon, {Mathf.RoundToInt(_reputationModel.CalculateReward(_mapCargoValues[i]))} kr";
            }
        }

        /// <summary>
        /// Fırtınalı hattı haritada turuncu çizer: uyarıda kesikli, fırtına sürerken düz. Hat 3B modele dokunmadan
        /// ekranda çizilir. O(1), 0 GC.
        /// </summary>
        private void DrawStormLine()
        {
            const float Margin = 1.2f;
            const float LaneHeight = 0.55f;
            const int Dashes = 9;

            if (_worldEvents.Storm == StormPhase.None || !_mapView.IsReady)
            {
                return;
            }

            Vector2 from = _mapView.StationPosition(_worldEvents.StormFromNodeId - 1);
            Vector2 to = _mapView.StationPosition(_worldEvents.StormToNodeId - 1);
            Vector2 inset = (to - from).normalized * Margin;
            var worldStart = new Vector3(from.x + inset.x, LaneHeight, from.y + inset.y);
            var worldEnd = new Vector3(to.x - inset.x, LaneHeight, to.y - inset.y);
            Vector2 start = _mapView.ScreenRect(worldStart, worldStart).position;
            Vector2 end = _mapView.ScreenRect(worldEnd, worldEnd).position;

            float length = Vector2.Distance(start, end);
            float thickness = Mathf.Max(5f, Screen.height / 130f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg, start);
            if (_worldEvents.Storm == StormPhase.Active)
            {
                MapFill(new Rect(start.x, start.y - (thickness * 0.5f), length, thickness), StormOrange);
            }
            else
            {
                float step = length / Dashes;
                for (int i = 0; i < Dashes; i++)
                {
                    MapFill(new Rect(start.x + (i * step), start.y - (thickness * 0.5f), step * 0.6f, thickness), StormOrange);
                }
            }

            GUI.matrix = oldMatrix;
        }

        private void DrawStationLabels()
        {
            RefreshCargoLabels();
            float lineHeight = _mapLabelStyle.fontSize + 8f;
            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                Vector2 point = _mapView.StationLabelPoint(i);
                _mapContent.text = _mapStationLabels[i];
                float labelWidth = _mapLabelStyle.CalcSize(_mapContent).x + 12f;
                GUI.Label(new Rect(point.x - (labelWidth * 0.5f), point.y - (lineHeight * 0.5f), labelWidth, lineHeight), _mapContent, _mapLabelStyle);
                if (i + 1 == _routePlan.StartNodeId)
                {
                    GUI.Label(new Rect(point.x - 110f, point.y + (lineHeight * 0.4f), 220f, lineHeight), "(BURADASIN)", _mapLabelStyle);
                }
                else if (_mapCargoLabels[i] != null)
                {
                    MapText(new Rect(point.x - 160f, point.y + (lineHeight * 0.4f), 320f, lineHeight), _mapCargoLabels[i], _mapLabelStyle, MapTurquoise);
                }
            }
        }

        private static void MapFill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void MapText(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = old;
        }

        private float MapTextHeight(string text, float width)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            _mapContent.text = text;
            return _mapTextStyle.CalcHeight(_mapContent, width);
        }

        private bool MapButton(Rect rect, string label, bool enabled, Color background)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            MapFill(rect, enabled
                ? (hover ? Color.Lerp(background, Color.white, 0.18f) : background)
                : Color.Lerp(background, MapNavy, 0.65f));
            MapText(rect, label, _mapButtonStyle, !enabled
                ? Color.Lerp(MapMuted, MapNavy, 0.35f)
                : background == MapTurquoise ? MapNavy : MapOffWhite);
            if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                _audio?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>Haritadaki Rota Bilgisi levhasının üstünü kaplayan okunaklı panel ve çizgi açıklaması. O(1).</summary>
        private void DrawRouteInfoPanel(float scale)
        {
            Rect model = _mapView.ScreenRect(new Vector3(-15.85f, -0.25f, -0.8f), new Vector3(-10.55f, 4.3f, 2.4f));
            var panel = new Rect(
                Mathf.Max(12f, (model.x / scale) - 24f),
                (model.y / scale) - 16f,
                Mathf.Max((model.width / scale) + 40f, 472f),
                Mathf.Max((model.height / scale) + 32f, 444f));
            MapFill(panel, MapNavy);
            MapFill(new Rect(panel.x, panel.y, 6f, panel.height), MapTurquoise);

            float x = panel.x + 34f;
            float w = panel.width - 62f;
            float y = panel.y + 24f;
            MapText(new Rect(x, y, w, 34f), "ROTA BİLGİSİ", _mapTitleStyle, MapTurquoise);
            y += 40f;
            MapText(new Rect(x, y, w, 56f), _waypointCount > 0
                ? "Yeşil değer: güvenli rota. Kırmızı değer: kestirme rota."
                : _routePlan.EdgeCount > 0
                    ? "Planlı rotanın toplamı."
                    : "İstasyonlara sırayla tıkla, sonra Güvenli ya da Kestirme Rota'ya bas.", _mapTextStyle, MapMuted);
            y += 60f;
            for (int row = 0; row < _mapInfo.Length; row++)
            {
                MapText(new Rect(x, y, 110f, 28f), InfoTitles[row], _mapTextStyle, MapMuted);
                MapText(new Rect(x + 110f, y, w - 110f, 28f), _mapInfo[row], _mapTextStyle, MapOffWhite);
                y += 32f;
            }

            y += 10f;
            MapFill(new Rect(x, y, w, 2f), MapSlate);
            y += 12f;
            MapFill(new Rect(x, y + 10f, 46f, 6f), _mapView.SafeLaneColor);
            MapText(new Rect(x + 60f, y, w - 60f, 28f), "Açık yeşil: seçili / planlı rota", _mapTextStyle, MapOffWhite);
            y += 30f;
            MapFill(new Rect(x, y + 10f, 46f, 6f), _mapView.DimLaneColor);
            MapText(new Rect(x + 60f, y, w - 60f, 28f), "Koyu yeşil: kullanılmayan güvenli hat", _mapTextStyle, MapOffWhite);
            y += 30f;
            Color shortColor = _mapView.ShortLaneColor;
            for (int dash = 0; dash < 3; dash++)
            {
                MapFill(new Rect(x + (dash * 17f), y + 10f, 12f, 6f), shortColor);
            }

            MapText(new Rect(x + 60f, y, w - 60f, 28f), "Kesikli kırmızı: kestirme", _mapTextStyle, MapOffWhite);
            y += 30f;
            MapFill(new Rect(x, y + 10f, 46f, 6f), StormOrange);
            MapText(new Rect(x + 60f, y, w - 60f, 28f), "Turuncu: güneş fırtınası", _mapTextStyle, MapOffWhite);
        }

        /// <summary>Büyük harita düğmelerinin altına, aynı görünümde onay düğmesi çizer. O(1).</summary>
        private void DrawConfirmButton(float scale)
        {
            Rect model = _mapView.ScreenRect(new Vector3(10.6f, -3.3f, -0.15f), new Vector3(15.8f, -2.2f, 0.75f));
            var rect = new Rect(model.x / scale, model.y / scale, model.width / scale, Mathf.Max(model.height / scale, 58f));
            bool confirmed = _confirmedRouteHash != 0;
            bool enabled = !confirmed && !_routeTooLong && _routePlan.EdgeCount > 0;
            bool hover = enabled && rect.Contains(Event.current.mousePosition);

            Color plate = hover ? Color.Lerp(MapPlate, Color.white, 0.18f) : MapPlate;
            Color edge = MapPlateEdge;
            if (!enabled && !confirmed)
            {
                plate = Color.Lerp(plate, MapNavy, 0.65f);
                edge = Color.Lerp(edge, MapNavy, 0.65f);
            }

            MapFill(rect, edge);
            MapFill(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), plate);
            MapFill(new Rect(rect.x, rect.y, 8f, rect.height), edge);
            MapText(rect, confirmed ? "ONAYLANDI" : "GÜZERGÂHI ONAYLA", _mapButtonStyle,
                enabled || confirmed ? MapOffWhite : Color.Lerp(MapMuted, MapNavy, 0.35f));
            if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                _audio?.Play(SfxKind.Click);
                ConfirmRoute();
            }

            if (_routeTooLong)
            {
                var reason = new Rect(rect.x, rect.yMax + 4f, rect.width, 30f);
                MapFill(reason, MapNavy);
                MapText(reason, "Bir etap depoya sığmıyor", _mapButtonStyle, MapWarning);
            }
        }

        /// <summary>Rota, depo, seçim ve istasyon mesajını alt alta, satır kaydırarak gösteren alt panel. O(1).</summary>
        private void DrawRouteBottomPanel(float width, float height)
        {
            string selection = _confirmedRouteHash != 0 ? _confirmText : _mapPreviewText;
            string notice = _topWarningTimer > 0f ? _topWarningMessage : StatusNotice();
            string repair = chainController != null ? chainController.LastRepairMessage : null;

            float panelWidth = width - 32f;
            float textWidth = panelWidth - 44f;
            float routeHeight = MapTextHeight(_mapRouteText, textWidth);
            float fuelHeight = MapTextHeight(_mapFuelText, textWidth);
            float selectionHeight = MapTextHeight(selection, textWidth);
            float noticeHeight = MapTextHeight(notice, textWidth);
            float repairHeight = MapTextHeight(repair, textWidth);
            float panelHeight = 56f + routeHeight + fuelHeight + selectionHeight + noticeHeight + repairHeight + 28f;

            var panel = new Rect(16f, height - panelHeight - 12f, panelWidth, panelHeight);
            MapFill(panel, MapNavy);
            MapFill(new Rect(panel.x, panel.y, 6f, panel.height), MapTurquoise);

            float x = panel.x + 24f;
            MapText(new Rect(x, panel.y + 10f, 300f, 34f), "GÜZERGÂH", _mapTitleStyle, MapTurquoise);

            float right = panel.xMax - 12f;
            if (MapButton(new Rect(right - 140f, panel.y + 9f, 140f, 36f), "Geri (ESC)", true, MapSlate))
            {
                _screenStack.TryPop(out _);
            }

            if (MapButton(new Rect(right - 332f, panel.y + 9f, 184f, 36f), "İleri Al (Ctrl+Y)", _history.CanRedo, MapSlate))
            {
                _history.Redo();
            }

            if (MapButton(new Rect(right - 524f, panel.y + 9f, 184f, 36f), "Son Durağı Çıkar", _routePlan.EdgeCount > 0, MapSlate))
            {
                _history.Do(new RemoveLastStopCommand(_routePlan));
            }

            bool canClear = _routePlan.IsDocked && (_routePlan.EdgeCount > 0 || _waypointCount > 0);
            if (MapButton(new Rect(right - 708f, panel.y + 9f, 176f, 36f), "Rotayı Temizle", canClear, MapSlate))
            {
                ClearRoute();
            }

            if (MapButton(new Rect(right - 900f, panel.y + 9f, 184f, 36f), _suggestionButtonText, true, MapTurquoise))
            {
                SuggestRoute();
            }

            float y = panel.y + 56f;
            MapText(new Rect(x, y, textWidth, routeHeight), _mapRouteText, _mapTextStyle, MapOffWhite);
            y += routeHeight + 4f;
            MapText(new Rect(x, y, textWidth, fuelHeight), _mapFuelText, _mapTextStyle, MapOffWhite);
            y += fuelHeight + 4f;
            if (selectionHeight > 0f)
            {
                MapText(new Rect(x, y, textWidth, selectionHeight), selection, _mapTextStyle,
                    _confirmedRouteHash != 0 ? MapTurquoise : MapOffWhite);
                y += selectionHeight + 4f;
            }

            if (noticeHeight > 0f)
            {
                MapText(new Rect(x, y, textWidth, noticeHeight), notice, _mapTextStyle,
                    _topWarningTimer > 0f ? MapWarning : MapMuted);
                y += noticeHeight + 4f;
            }

            if (repairHeight > 0f)
            {
                MapText(new Rect(x, y, textWidth, repairHeight), repair, _mapTextStyle, MapMuted);
            }
        }

        private void EnsureMenuStyles()
        {
            if (_pauseTitleStyle != null)
            {
                return;
            }

            _pauseTitleStyle = new GUIStyle(_mapTitleStyle) { fontSize = 30, alignment = TextAnchor.MiddleLeft };
            _pauseHintStyle = new GUIStyle(_pauseTitleStyle) { fontSize = 18 };
            _pauseStatusStyle = new GUIStyle(_pauseHintStyle) { alignment = TextAnchor.MiddleRight };
            _scoreStyle = new GUIStyle(_pauseHintStyle) { fontSize = 19 };
            _scoreRightStyle = new GUIStyle(_scoreStyle) { alignment = TextAnchor.MiddleRight };
        }

        private bool IsFuelOfferOpen() => !_isGameOver && _rescue.Phase == FuelRescuePhase.Offer;

        /// <summary>Tanker modelini sahne başında bir kez kurar; yakıt vagonu modeli istasyonda satılan vagondan gelir.</summary>
        private void BuildTanker()
        {
            ModuleDefinition wagon = _stationScreen != null ? _stationScreen.FindPurchasable(ModuleKind.FuelCryo) : null;
            if (wagon == null || wagon.Prefab == null)
            {
                Debug.LogWarning("[StarMapAndHudController] Tanker için yakıt vagonu modeli bulunamadı.", this);
            }

            _tanker.Build(
                shipController != null ? shipController.transform : null,
                wagon != null ? wagon.Prefab : null,
                wagon != null ? wagon.ToSpec(0).Spacing : 0f);
        }

        /// <summary>Yakıt bitince teklifi açar; çağrılan tankeri ilerletir, depoyu doldurur ve bitince uğurlar. O(1), 0 GC.</summary>
        private void TickFuelRescue()
        {
            if (_isGameOver || shipController == null || shipController.Simulation == null)
            {
                return;
            }

            if (_rescue.TryOffer(GameOverRules.IsStranded(_routePlan.IsDocked, shipController.CurrentState.Fuel)))
            {
                CloseStarMapIfOpen();
                _screenStack.Push(GameScreen.FuelRescue);
                return;
            }

            if (!_rescue.IsActive || _rescue.Phase == FuelRescuePhase.Offer)
            {
                return;
            }

            bool wasHeld = _rescue.HoldsShip;
            float fuel = _rescue.Step(Time.deltaTime, shipController.CurrentState.MaxFuel);
            if (fuel > 0f)
            {
                shipController.Simulation.Refuel(fuel);
            }

            _tanker.SetOffset(_rescue.TankerOffset);
            if (wasHeld && !_rescue.HoldsShip)
            {
                shipController.SetHeld(false);
                _statusNotice = "Depo doldu, sefer devam ediyor.";
            }

            if (!_rescue.IsActive)
            {
                _tanker.Hide();
                if (defenseController != null)
                {
                    defenseController.SetSheltered(false);
                }
            }
        }

        /// <summary>Ücreti öder ve tankeri çağırır; kredi yetmezse panel açık kalır. O(n), 0 GC.</summary>
        private void AcceptFuelOffer()
        {
            if (!_rescue.TryAccept(_wallet))
            {
                return;
            }

            _screenStack.TryPop(out _);
            shipController.SetHeld(true);
            _timeCompass.ForgetRecords();
            if (defenseController != null)
            {
                defenseController.SetSheltered(true);
            }

            _tanker.Show(shipController.transform.position, shipController.transform.rotation, _rescue.TankerOffset);
            _statusNotice = "Acil yakıt tankeri yolda.";
        }

        private void DeclineFuelOffer()
        {
            _rescue.Decline();
            TriggerGameOver();
        }

        private static string TankerPhaseText(FuelRescuePhase phase) => phase switch
        {
            FuelRescuePhase.Approaching => "YAKIT TANKERİ YOLDA",
            FuelRescuePhase.Refueling => "DEPO DOLDURULUYOR",
            _ => "TANKER AYRILIYOR",
        };

        /// <summary>Yakıt bitince çıkan soru; duraklatma menüsüyle aynı panel. O(1), 0 GC.</summary>
        private void DrawFuelOfferWindow()
        {
            bool affordable = _wallet.CanAfford(_rescue.Price);
            Matrix4x4 oldMatrix = GUI.matrix;
            Rect panel = BeginMenuPanel("YAKIT BİTTİ", string.Empty, MapMuted, FuelOfferHeight);
            float x = panel.x + 28f;
            float width = panel.width - 48f;

            MapText(new Rect(x, panel.y + 98f, width, 28f), "Acil yakıt tankeri çağrılsın mı?", _pauseHintStyle, MapOffWhite);
            var row = new Rect(x, panel.y + 136f, width, 42f);
            MapFill(row, MapRow);
            MapText(new Rect(row.x + 14f, row.y, 160f, row.height), "Ücret", _pauseHintStyle, MapMuted);
            MapText(new Rect(row.x, row.y, row.width - 14f, row.height), _tankerPriceText, _pauseStatusStyle,
                affordable ? MapTurquoise : MapWarning);

            if (MapButton(new Rect(x, panel.y + 194f, width, 52f), _tankerAcceptText, affordable, MapTurquoise))
            {
                AcceptFuelOffer();
            }

            if (MapButton(new Rect(x, panel.y + 256f, width, 52f), "Hayır, seferi bitir", true, MapSlate))
            {
                DeclineFuelOffer();
            }

            if (!affordable)
            {
                MapText(new Rect(x, panel.yMax - 42f, width, 28f), "Yetersiz kredi", _pauseHintStyle, MapWarning);
            }

            GUI.matrix = oldMatrix;
        }

        private bool IsVictoryOpen() => _screenStack.TryPeek(out GameScreen top) && top == GameScreen.Victory;

        /// <summary>Teslimatı kazanma hedefine işler; hedef o an dolduysa zafer ekranını bir kez açar. O(1).</summary>
        private void RecordDelivery(int stationId, int pay)
        {
            bool won = _victory.RecordDelivery(stationId, pay);
            RefreshGoalText();
            if (won)
            {
                _victoryEarningsText = _victory.Earnings + " kr";
                _screenStack.Push(GameScreen.Victory);
            }
        }

        private void RefreshGoalText()
        {
            _goalText = "İstasyon " + _victory.StationsServed + "/" + _victory.RequiredStations
                + " · " + _victory.Earnings + "/" + _victory.RequiredEarnings + " kr";
        }

        /// <summary>Hedef dolunca çıkan ekran; duraklatma menüsüyle aynı panel. O(1), 0 GC.</summary>
        private void DrawVictoryWindow()
        {
            Matrix4x4 oldMatrix = GUI.matrix;
            Rect panel = BeginMenuPanel("HAT YENİDEN KURULDU", string.Empty, MapMuted, VictoryHeight);
            float x = panel.x + 28f;
            float width = panel.width - 48f;

            var row = new Rect(x, panel.y + 102f, width, 46f);
            MapFill(row, MapRow);
            MapText(new Rect(row.x + 14f, row.y, 220f, row.height), "Teslimat kazancı", _pauseHintStyle, MapOffWhite);
            MapText(new Rect(row.x, row.y, row.width - 14f, row.height), _victoryEarningsText, _pauseStatusStyle, MapTurquoise);

            if (MapButton(new Rect(x, panel.y + 164f, width, 52f), "Liderlik Tablosu", true, MapSlate))
            {
                OpenLeaderboard();
            }

            if (MapButton(new Rect(x, panel.y + 228f, width, 52f), "Devam Et", true, MapTurquoise))
            {
                _screenStack.TryPop(out _);
            }

            if (MapButton(new Rect(x, panel.y + 292f, width, 52f), "Yeniden Başla", true, MapSlate))
            {
                RestartScene();
            }

            MapText(new Rect(x, panel.yMax - 42f, width, 28f), "ESC: oyuna dön", _pauseHintStyle, MapMuted);
            GUI.matrix = oldMatrix;
        }

        private bool IsLeaderboardOpen() => _screenStack.TryPeek(out GameScreen top) && top == GameScreen.Leaderboard;

        /// <summary>
        /// Liderlik tablosunu oyuncunun şu anki kazancıyla açar. İlk açılışta 10.000 rakip üretilir; sonrakilerde
        /// yalnızca yeniden sıralanır. Ortalama O(n log n); yazılar burada bir kez kurulur, çizim 0 GC.
        /// </summary>
        public void OpenLeaderboard()
        {
            if ((!_routePlan.IsDocked && !_isGameOver) || IsLeaderboardOpen())
            {
                return;
            }

            _leaderboard ??= new Leaderboard();
            _leaderboard.SetPlayerEarnings(_wallet.CargoEarnings);

            _leaderboardRows = Mathf.Min(LeaderboardTopRows, _leaderboard.Count);
            for (int i = 0; i < _leaderboardRows; i++)
            {
                SetLeaderboardRow(i, i);
            }

            // Son yuva oyuncunun kendi satırıdır
            SetLeaderboardRow(LeaderboardTopRows, _leaderboard.PlayerRank - 1);
            _leaderboardStatus = _leaderboard.Count + " kaptan";
            _screenStack.Push(GameScreen.Leaderboard);
        }

        private void SetLeaderboardRow(int slot, int index)
        {
            LeaderboardEntry entry = _leaderboard[index];
            _rankTexts[slot] = (index + 1) + ".";
            _captainTexts[slot] = Leaderboard.GetName(entry.CaptainId);
            _earningTexts[slot] = entry.Earnings + " kr";
        }

        /// <summary>İlk 10 kaptan ve altta oyuncunun sırası; oyuncu ilk 10'daysa satırı da turkuazdır. O(1), 0 GC.</summary>
        private void DrawLeaderboardWindow()
        {
            Matrix4x4 oldMatrix = GUI.matrix;
            Rect panel = BeginMenuPanel("LİDERLİK TABLOSU", _leaderboardStatus, MapMuted, LeaderboardHeight);
            float x = panel.x + 28f;
            float width = panel.width - 48f;
            float y = panel.y + 98f;

            MapText(new Rect(x + 12f, y, 60f, 24f), "Sıra", _pauseHintStyle, MapMuted);
            MapText(new Rect(x + 86f, y, 200f, 24f), "Kaptan", _pauseHintStyle, MapMuted);
            MapText(new Rect(x, y, width - 12f, 24f), "Yük kazancı", _pauseStatusStyle, MapMuted);
            y += 28f;

            for (int i = 0; i < _leaderboardRows; i++)
            {
                DrawLeaderboardRow(new Rect(x, y, width, 30f), i, _leaderboard.PlayerRank == i + 1);
                y += 33f;
            }

            y += 6f;
            MapText(new Rect(x, y, width, 24f), "Senin sıran", _pauseHintStyle, MapTurquoise);
            y += 27f;
            DrawLeaderboardRow(new Rect(x, y, width, 36f), LeaderboardTopRows, true);

            if (MapButton(new Rect(x, panel.yMax - 47f, width, 40f), "Geri (ESC)", true, MapSlate))
            {
                _screenStack.TryPop(out _);
            }

            GUI.matrix = oldMatrix;
        }

        private void DrawLeaderboardRow(Rect rect, int slot, bool isPlayer)
        {
            Color text = isPlayer ? MapNavy : MapOffWhite;
            MapFill(rect, isPlayer ? MapTurquoise : MapRow);
            MapText(new Rect(rect.x + 12f, rect.y, 74f, rect.height), _rankTexts[slot], _scoreStyle, text);
            MapText(new Rect(rect.x + 86f, rect.y, rect.width - 206f, rect.height), _captainTexts[slot], _scoreStyle, text);
            MapText(new Rect(rect.xMax - 132f, rect.y, 120f, rect.height), _earningTexts[slot], _scoreRightStyle, text);
        }

        /// <summary>Duraklatma menüsü: arkası karartılmış, T menüsü görünümünde ortalanmış panel. O(1), doku yok.</summary>
        private void DrawPauseMenuWindow()
        {
            bool docked = _routePlan.IsDocked;
            Matrix4x4 oldMatrix = GUI.matrix;
            Rect panel = BeginMenuPanel("DURAKLATILDI", docked ? "İstasyonda" : "Seferde", MapMuted, PauseMenuHeight);
            float x = panel.x + 28f;
            float width = panel.width - 48f;

            if (MapButton(new Rect(x, panel.y + 104f, width, 52f), "Devam Et", true, MapTurquoise))
            {
                _screenStack.TryPop(out _);
            }

            if (MapButton(new Rect(x, panel.y + 168f, width, 52f),
                docked ? "Yıldız Haritası" : "Yıldız Haritası (seferde kilitli)", docked, MapSlate))
            {
                _screenStack.Push(GameScreen.StarMapEditor);
            }

            bool muted = _audio != null && _audio.IsMuted;
            if (MapButton(new Rect(x, panel.y + 232f, width, 52f), muted ? LabelAudioOff : LabelAudioOn, true, MapSlate))
            {
                if (_audio != null)
                {
                    _audio.ToggleMuted();
                    if (!_audio.IsMuted)
                    {
                        _audio.Play(SfxKind.Click);
                    }
                }
            }

            if (MapButton(new Rect(x, panel.y + 296f, width, 52f), "Çıkış", true, MapSlate))
            {
                QuitGame();
            }

            MapText(new Rect(x, panel.yMax - 42f, width, 28f), "ESC: oyuna dön", _pauseHintStyle, MapMuted);
            GUI.matrix = oldMatrix;
        }

        /// <summary>
        /// Arkayı karartır, ölçeği kurar ve başlıklı menü panelini çizer. <c>GUI.matrix</c> değerini çağıran geri yükler. O(1).
        /// </summary>
        private Rect BeginMenuPanel(string title, string status, Color statusColor, float height = MenuHeight)
        {
            EnsureMenuStyles();
            MapFill(new Rect(0f, 0f, Screen.width, Screen.height), PauseDim);

            float scale = Mathf.Max(0.6f, Mathf.Min(Screen.height / 900f, Screen.width / 1000f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var panel = new Rect(
                ((Screen.width / scale) - MenuWidth) * 0.5f, ((Screen.height / scale) - height) * 0.5f,
                MenuWidth, height);
            DrawPanel(panel);

            // Üst şeritte istasyondaki gibi bir pencere sırası, altında panel derzleri
            float x = panel.x + 28f;
            float width = panel.width - 48f;
            float step = width / PauseWindowCount;
            for (int i = 0; i < PauseWindowCount; i++)
            {
                bool lit = ((PauseWindowPattern >> i) & 1) != 0;
                MapFill(new Rect(x + (i * step) + ((step - 11f) * 0.5f), panel.y + 15f, 11f, 6f), lit ? PauseWindow : MapSlate);
            }

            MapFill(new Rect(panel.x + 6f, panel.y + 34f, panel.width - 6f, 2f), PauseSeam);
            MapFill(new Rect(panel.x + 6f, panel.yMax - 54f, panel.width - 6f, 2f), PauseSeam);

            MapText(new Rect(x, panel.y + 48f, width, 40f), title, _pauseTitleStyle, MapTurquoise);
            MapText(new Rect(x, panel.y + 48f, width, 40f), status, _pauseStatusStyle, statusColor);
            return panel;
        }

        private void TriggerGameOver()
        {
            _isGameOver = true;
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

        /// <summary>Oyun sonu ekranı: duraklatma menüsüyle aynı panel, tekrar oyna ve liderlik tablosu düğmeleri. O(1), 0 GC.</summary>
        private void DrawGameOverOverlay()
        {
            Matrix4x4 oldMatrix = GUI.matrix;
            Rect panel = BeginMenuPanel("OYUN BİTTİ", "Yakıt tükendi", MapWarning, GameOverMenuHeight);
            float x = panel.x + 28f;
            float width = panel.width - 48f;

            MapText(new Rect(x, panel.y + 108f, width, 30f), "Mekik uzayda yakıtsız kaldı.", _mapTextStyle, MapOffWhite);
            if (MapButton(new Rect(x, panel.y + 168f, width, 52f), "Tekrar Oyna", true, MapTurquoise))
            {
                RestartScene();
            }

            if (MapButton(new Rect(x, panel.y + 232f, width, 52f), "Liderlik Tablosu", true, MapSlate))
            {
                OpenLeaderboard();
            }

            MapText(new Rect(x, panel.yMax - 42f, width, 28f), "Enter: tekrar oyna", _pauseHintStyle, MapMuted);
            GUI.matrix = oldMatrix;
        }
    }
}
