using System.Text;
using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Güvenli istasyonlarda (<c>IsDocked</c>) açılan İstasyon ekranının ince IMGUI köprüsü.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Oyun matematiği içermez; yalnızca <see cref="StationServices"/> ve <see cref="ShipChain"/>
    /// çağrılarını tetikler. <c>OnGUI</c>/<c>Update</c> içinde Zero-GC için tüm etiketler durum
    /// değiştiğinde önceden ayrılmış dizilerde yenilenir.
    /// </para>
    /// </summary>
    public sealed class StationScreenController : MonoBehaviour
    {
        private const int MaxPurchasableSlots = 8;
        private const int BuyCardColumns = 3;
        private const float BuyCardHeight = 100f;
        private const float BuyCardGap = 8f;
        private const int MaxMarketOffers = 16;
        // Son teklif yuvası VIP yolcuya ayrılmıştır
        private const int VipOfferId = MaxMarketOffers;
        private const string VipName = "VIP Vali";
        private const string VipCargoKey = "Cargo_PassengerDiplomats";

        private const int PanelWagons = 0;
        private const int PanelMarket = 1;
        private const string LabelWagonPanel = "VAGON BAKIM";
        private const string LabelTacticalSort = "Taktiksel Diz";
        private const string LabelReverse = "Ters Çevir";
        private const string LabelAutoLoad = "Otomatik Yükle";
        private const string LabelClose = "Kapat (T / ESC)";
        private const string LabelBuyHeader = "VAGON SATIN AL";
        private const string LabelNoWagons = "Kokpit dışında bağlı vagon yok.";
        private const string LabelNoOffers = "Pazarda teklif bulunmuyor.";
        private const string IdleMessage = "İşlem seçin.";
        private const string PromptSell = "Satmak için aynı düğmeye tekrar tıkla.";
        private const string PromptDrop = "Yükü burada bırakmak için aynı düğmeye tekrar tıkla.";
        private const string PromptScrap = "Hurdaya ayırmak için aynı düğmeye tekrar tıkla.";
        private const string LabelDockRoute = "ROTA";
        private const string LabelDockMarket = "PAZAR";
        private const string LabelDockWagons = "VAGON ve\nGELİŞTİRME";
        private const float DockRouteSize = 150f;
        private const float DockSideWidth = 210f;
        private const float DockSideHeight = 84f;
        private const float DockGap = 18f;
        private const float DockScoreWidth = 150f;
        private const string LabelDockScores = "LİDERLİK\nTABLOSU";
        private const float DockBottomMargin = 56f;
        private const int CircleTextureSize = 128;
        private const float ReferenceHeight = 1080f;
        private const float ReferenceWidth = 1280f;

        // Panelin yanındaki PAZAR / VAGON BAKIM / ROTA düğmeleri; üç ekranda da aynı yerde durur
        private const float PanelWidth = 1240f;
        private const float ScreenMargin = 20f;
        private const float RailWidth = 190f;
        private const float RailTop = 24f;
        private const float RailButtonHeight = 78f;
        private const float RailGap = 12f;
        private const float RailPanelGap = 14f;
        private const float WagonRowHeight = 54f;
        private const float AskWidth = 720f;
        private const float AskHeight = 260f;
        private const string LabelAskSell = "YİNE DE SAT";
        private const string LabelAskScrap = "YİNE DE AYIR";
        private const string LabelAskCancel = "VAZGEÇ";
        private const float ConfirmSeconds = 4f;
        private const int ColumnCount = 8;
        private const float BuyColumnWidth = 0.10f;
        private const int MaxHeldCargo = 96;
        private const int AllWagons = -1;
        private const float StripHeight = 104f;
        private const float StripGap = 6f;
        private const float MarketRowHeight = 52f;
        private const float IconSize = 44f;
        private const string LabelAll = "TÜMÜ";
        private const string LabelInWagon = "VAGONDAKİ YÜK";
        private const string LabelForWagon = "BU VAGONA UYGUN YÜKLER";
        private const string LabelWagonEmpty = "Bu vagon boş.";
        private const string LabelNoCargoWagon = "Bu vagon yük taşımaz.";
        private const string LabelNoOffersForWagon = "Bu istasyonda bu vagona uygun yük yok.";
        private const string RepairKitIconPath = "Icons/Cargo_FreightRepairKit";
        private const string LabelRepairKit = "Tamir Kiti";
        private const string LabelRepairKitPrice = "150 kr";
        private const string LabelRepairKitTarget = "Envanter";
        private const string LabelRepairKitNote = "Özel • Durunca R: %100";
        private const string LabelRepairKitBuy = "Satın al";
        private const string LabelRepairKitFull = "Dolu";
        private const string LabelRepairKitNoCredit = "Kredi yok";

        // Arayüz paleti (sarı yalnızca arızalı vagonlara ayrıldığı için burada kullanılmaz).
        private static readonly Color Navy = new Color(0.05f, 0.08f, 0.16f, 1f);
        private static readonly Color Row = new Color(0.09f, 0.13f, 0.23f, 1f);
        private static readonly Color Slate = new Color(0.17f, 0.23f, 0.36f, 1f);
        private static readonly Color Turquoise = new Color(0.25f, 0.82f, 0.88f, 1f);
        private static readonly Color OffWhite = new Color(0.92f, 0.94f, 0.97f, 1f);
        private static readonly Color Muted = new Color(0.62f, 0.68f, 0.78f, 1f);
        private static readonly Color Warning = new Color(0.95f, 0.5f, 0.32f, 1f);
        private static readonly Color Danger = new Color(0.55f, 0.2f, 0.2f, 1f);
        private static readonly Color StormOrange = new Color(1f, 0.48f, 0.12f, 1f);

        private static readonly string[] ColumnTitles = { "Ad", "Teslim ücreti", "Hedef", "Kütle", "Oran", "Kriz", "Nadirlik", "Vagon" };
        private static readonly float[] ColumnWidths = { 0.2f, 0.12f, 0.13f, 0.055f, 0.055f, 0.12f, 0.095f, 0.125f };

        [SerializeField] private StarMapAndHudController hudController;
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private CorridorDefenseController defenseController;
        [Tooltip("Boşsa sahnede bulunur.")]
        [SerializeField] private StationDockController dockController;
        [SerializeField] private ModuleDefinition[] purchasableModules;
        [SerializeField] private CargoDefinition[] cargoCatalog;
        [Tooltip("İş listeleri bu asset'lerden okunur (Data/Stations).")]
        [SerializeField] private StationDefinition[] stations;
        [Tooltip("VIP yolcu, Diplomatik Heyet ücretinin bu kadar katını öder.")]
        [SerializeField, Min(1f)] private float vipRewardFactor = 1.5f;

        private readonly DLNode<ShipModuleState>[] _wagonNodes = new DLNode<ShipModuleState>[ShipChain.MaxChainLength];
        private readonly string[] _wagonNames = new string[ShipChain.MaxChainLength];
        private readonly string[] _wagonHealth = new string[ShipChain.MaxChainLength];
        private readonly string[] _wagonLoads = new string[ShipChain.MaxChainLength];
        private readonly string[] _sellLabels = new string[ShipChain.MaxChainLength];
        private readonly string[] _scrapLabels = new string[ShipChain.MaxChainLength];
        private readonly string[] _sellConfirmLabels = new string[ShipChain.MaxChainLength];
        private readonly string[] _scrapConfirmLabels = new string[ShipChain.MaxChainLength];
        private readonly string[] _wagonTargets = new string[ShipChain.MaxChainLength];
        private readonly string[] _dropLabels = new string[ShipChain.MaxChainLength];
        private readonly string[] _dropConfirmLabels = new string[ShipChain.MaxChainLength];
        private readonly bool[] _canSell = new bool[ShipChain.MaxChainLength];
        private readonly bool[] _wagonDamaged = new bool[ShipChain.MaxChainLength];

        private int _confirmModuleId = -1;
        private bool _confirmScrap;
        private bool _confirmDrop;
        private float _confirmUntil;

        // Yüklü vagonun satış / hurda sorusu; -1 = kapalı
        private int _askModuleId = -1;
        private bool _askScrap;
        private string _askTitle = string.Empty;
        private string _askText = string.Empty;
        private GUIStyle _askStyle;

        private string _creditText = string.Empty;
        private string _fuelText = string.Empty;
        private string _capacityText = string.Empty;
        private string _repairKitCardText = string.Empty;
        private string _repairKitStockText = string.Empty;
        private string _repairKitBuyLabel = LabelRepairKitBuy;
        private bool _canBuyRepairKit;
        private Texture2D _repairKitIcon;
        private readonly string[] _repairKitCardTexts = new string[ShipChain.MaxRepairKits + 1];
        private readonly string[] _repairKitStockTexts = new string[ShipChain.MaxRepairKits + 1];
        private string _refuelLabel = string.Empty;
        private string _ammoLabel = string.Empty;
        private string _repairLabel = string.Empty;
        private bool _canRefuel;
        private bool _canRefillAmmo;
        private bool _canRepair;

        private Texture2D _circleTexture;
        private GUIStyle _titleStyle;
        private GUIStyle _titleStyleCentered;
        private GUIStyle _cardValueStyle;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _smallStyleCentered;
        private GUIStyle _buttonStyle;
        private GUIStyle _cardNoteStyle;
        private int _wagonRowCount;

        private readonly string[] _buyNames = new string[MaxPurchasableSlots];
        private readonly string[] _buyPrices = new string[MaxPurchasableSlots];
        private readonly string[] _buyCapacities = new string[MaxPurchasableSlots];
        private readonly string[] _buyDescriptions = new string[MaxPurchasableSlots];
        private readonly bool[] _canBuy = new bool[MaxPurchasableSlots];
        private readonly ModuleDefinition[] _buyButtonDefs = new ModuleDefinition[MaxPurchasableSlots];
        private int _buyButtonCount;

        private StationContractBook _contractBook;
        private MarketBoard _marketBoard;
        private StationPrices[] _pricesByStation;
        private GreedyCargoLoader _greedyLoader;
        private readonly string[,] _marketCells = new string[MaxMarketOffers, ColumnCount];
        private readonly string[] _marketBuyLabels = new string[MaxMarketOffers];
        private readonly bool[] _marketCanBuy = new bool[MaxMarketOffers];
        private readonly int[] _marketOfferIds = new int[MaxMarketOffers];
        private readonly CargoDefinition[] _offerSources = new CargoDefinition[MaxMarketOffers];
        private readonly Texture2D[] _offerIcons = new Texture2D[MaxMarketOffers];
        private readonly Texture2D[] _marketIcons = new Texture2D[MaxMarketOffers];
        // Peronda bekleyen yolcu grupları; dizin OfferId - 1
        private readonly PassengerTicket[] _offerTickets = new PassengerTicket[MaxMarketOffers];
        private readonly CargoOffer[] _loadedOffers = new CargoOffer[MaxMarketOffers];

        // Vagon şeridi: -1 = TÜMÜ, diğerleri vagonun ModuleId'si
        private readonly Texture2D[] _silhouettes = new Texture2D[7];
        private readonly string[] _stripNumbers = new string[ShipChain.MaxChainLength];
        private readonly string[] _stripLoads = new string[ShipChain.MaxChainLength];
        private int _selectedModuleId = AllWagons;
        private int _selectedRow = -1;
        private string _stripAllText = string.Empty;

        // Vagonlardaki yüklerin kalemleri: simülasyon yalnızca toplamı tutar, ad ve ikon burada izlenir
        private readonly HeldCargo[] _held = new HeldCargo[MaxHeldCargo];
        private int _heldCount;
        private readonly int[] _loadsBefore = new int[ShipChain.MaxChainLength];
        private readonly int[] _loadsLeft = new int[ShipChain.MaxChainLength];

        private readonly string[] _itemNames = new string[MaxHeldCargo + 1];
        private readonly string[] _itemRewards = new string[MaxHeldCargo + 1];
        private readonly string[] _itemUnits = new string[MaxHeldCargo + 1];
        private readonly Texture2D[] _itemIcons = new Texture2D[MaxHeldCargo + 1];
        private int _itemCount;
        private string _itemTarget = string.Empty;

        private string _marketHint = string.Empty;
        private int _marketRowCount;
        private MarketSortColumn _sortColumn = MarketSortColumn.ValuePerMass;
        private bool _sortDescending = true;
        private bool _marketDirty = true;
        private bool _wasDockedForMarket;
        private int _activePanel;

        private readonly StringBuilder _sb = new StringBuilder(160);
        private string _statusMessage = IdleMessage;

        private bool _cacheDirty = true;
        private Vector2 _wagonScrollPos;
        private Vector2 _marketScrollPos;
        private int _lastCredits = -1;
        private int _lastRepInt = -1;
        private int _lastFuelInt = -1;
        private int _lastMaxFuelInt = -1;
        private int _lastAttachedCount = -1;
        private int _lastRepairKits = -1;
        private int _lastWagonStateHash;

        /// <summary>Bir vagona yüklenmiş tek yük kalemi (yalnızca ekranda göstermek için).</summary>
        private struct HeldCargo
        {
            public int ModuleId;
            public string Name;
            public Texture2D Icon;
            public float Value;
            public int Volume;
        }

        /// <summary>Haritanın istasyonlarını bağlı asset'lerden kurar. HUD, <c>Awake</c> içinde bir kez çağırır. O(istasyon).</summary>
        public StarNode[] BuildMapNodes() => StationDefinition.BuildNodes(stations);

        /// <summary>Bulunulan istasyonun fiyatları; seferdeyse son kalkılan istasyonunkiler. O(1), 0 GC.</summary>
        public StationPrices Prices
        {
            get
            {
                _pricesByStation ??= StationDefinition.BuildPrices(stations, purchasableModules);
                return _pricesByStation[hudController.Plan.StartNodeId] ?? StationPrices.Default;
            }
        }

        /// <summary>Satılan vagonlardan verilen türdeki ilk tanım; yoksa <c>null</c>. O(n), 0 GC.</summary>
        public ModuleDefinition FindPurchasable(ModuleKind kind)
        {
            for (int i = 0; purchasableModules != null && i < purchasableModules.Length; i++)
            {
                if (purchasableModules[i] != null && purchasableModules[i].Kind == kind)
                {
                    return purchasableModules[i];
                }
            }

            return null;
        }

        private void Awake()
        {
            if (hudController == null)
            {
                hudController = GetComponent<StarMapAndHudController>();
            }

            if (defenseController == null)
            {
                defenseController = FindAnyObjectByType<CorridorDefenseController>();
            }

            if (dockController == null)
            {
                dockController = FindAnyObjectByType<StationDockController>();
            }

            _contractBook = StationDefinition.BuildBook(stations);
            for (int id = 1; id <= StationContracts.StationCount; id++)
            {
                if (_contractBook.GetCount(id) == 0)
                {
                    Debug.LogWarning("[StationScreen] İş listesi boş veya asset atanmamış, istasyon: " + id, this);
                }
            }

            _marketBoard = new MarketBoard(MaxMarketOffers);
            _greedyLoader = new GreedyCargoLoader(MaxMarketOffers);

            for (int i = 0; i < _silhouettes.Length; i++)
            {
                _silhouettes[i] = Resources.Load<Texture2D>("Hud/Silhouette_" + (ModuleKind)i);
            }

            for (int i = 0; i < _repairKitCardTexts.Length; i++)
            {
                _repairKitCardTexts[i] = i + " / " + ShipChain.MaxRepairKits;
                _repairKitStockTexts[i] = "Stok " + i + "/" + ShipChain.MaxRepairKits;
            }

            _repairKitCardText = _repairKitCardTexts[0];
            _repairKitStockText = _repairKitStockTexts[0];
            _repairKitIcon = Resources.Load<Texture2D>(RepairKitIconPath);
        }

        private DockQueue Platform => dockController != null ? dockController.Queue : null;

        private void OnEnable()
        {
            DockQueue platform = Platform;
            if (platform != null)
            {
                platform.PassengerBoarded += HandlePassengerBoarded;
                platform.PassengerCanceled += HandlePassengerCanceled;
            }
        }

        private void OnDisable()
        {
            DockQueue platform = Platform;
            if (platform != null)
            {
                platform.PassengerBoarded -= HandlePassengerBoarded;
                platform.PassengerCanceled -= HandlePassengerCanceled;
            }
        }

        private void HandlePassengerBoarded(PassengerTicket ticket)
        {
            _offerTickets[ticket.Id - 1] = null;
            _marketDirty = true;
        }

        /// <summary>Sabrı dolan grubu pazardan çıkarır; sıra arkasındakine geçer. O(k).</summary>
        private void HandlePassengerCanceled(PassengerTicket ticket)
        {
            _offerTickets[ticket.Id - 1] = null;
            if (_marketBoard.TryGetOffer(ticket.Id, out CargoOffer offer))
            {
                _statusMessage = GetOfferLabel(in offer) + " beklemekten vazgeçti.";
                _marketBoard.TryRemoveOffer(ticket.Id);
            }

            _marketDirty = true;
        }

        private void Start()
        {
            CargoDefinition vip = FindCargo(VipCargoKey);
            _offerSources[VipOfferId - 1] = vip;
            _offerIcons[VipOfferId - 1] = vip != null ? Resources.Load<Texture2D>("Icons/" + vip.name) : null;
            bool isDocked = hudController != null && hudController.Plan != null && hudController.Plan.IsDocked;
            _wasDockedForMarket = isDocked;
            if (isDocked)
            {
                RefreshMarketForDock();
            }
        }

        private void Update()
        {
            bool isDocked = hudController != null && hudController.Plan != null && hudController.Plan.IsDocked;
            if (isDocked && !_wasDockedForMarket)
            {
                RefreshMarketForDock();
            }
            else if (!isDocked && _wasDockedForMarket)
            {
                ClearPlatform();
            }

            _wasDockedForMarket = isDocked;
            if (isDocked)
            {
                SyncVipOffer();
            }
        }

        /// <summary>VIP yolcuyu geldiği istasyonun pazarına ekler, süresi dolunca çıkarır. O(n), 0 GC.</summary>
        private void SyncVipOffer()
        {
            WorldEvents events = hudController.WorldEvents;
            CargoDefinition source = _offerSources[VipOfferId - 1];
            if (events == null || source == null)
            {
                return;
            }

            int station = hudController.Plan.StartNodeId;
            bool shouldShow = events.IsVipWaiting && events.VipStationId == station;
            if (shouldShow == _marketBoard.TryGetOffer(VipOfferId, out _))
            {
                return;
            }

            if (shouldShow)
            {
                var offer = new CargoOffer(
                    VipOfferId, VipName, source.BaseValue * vipRewardFactor, source.Mass, source.Volume,
                    source.RequiredModuleKind, source.CrisisTag, events.VipDestinationId, station, source.Rarity);
                _marketBoard.TryAddOffer(in offer);
                if (dockController != null)
                {
                    _offerTickets[VipOfferId - 1] = dockController.EnqueueVip(VipOfferId);
                }
            }
            else
            {
                Platform?.CancelPassenger(_offerTickets[VipOfferId - 1]);
                _marketBoard.TryRemoveOffer(VipOfferId);
            }

            _marketDirty = true;
        }

        private void OnGUI()
        {
            if (!IsStationScreenVisible())
            {
                ClearConfirm();
                _askModuleId = -1;
                DrawDockMenu();
                DrawRailOnRouteScreen();
                return;
            }

            EnsureStyles();
            RefreshCachedLabelsIfNeeded();
            RefreshMarketLabelsIfNeeded();

            if (_confirmModuleId >= 0 && Time.unscaledTime > _confirmUntil)
            {
                ClearConfirm();
            }

            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            float scale = PanelScale();
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -10; // Uçuş HUD'unun üstünde çizilir ve tıklamayı önce alır.

            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            float h = Mathf.Min(960f, screenHeight - 40f);
            const float w = PanelWidth;
            var panel = new Rect(PanelLeft(screenWidth), (screenHeight - h) * 0.5f, w, h);

            // Satış / hurda sorusu açıkken alttaki hiçbir düğme tıklanamaz
            bool asking = _askModuleId >= 0;
            GUI.enabled = !asking;

            Fill(panel, Navy);
            Fill(new Rect(panel.x, panel.y, 6f, panel.height), Turquoise);

            float x = panel.x + 28f;
            float y = panel.y + 14f;
            float contentW = w - 48f;

            Text(new Rect(x, y, contentW, 40f), _activePanel == PanelMarket ? LabelDockMarket : LabelWagonPanel, _titleStyle, Turquoise);
            Text(new Rect(x + contentW - 360f, y + 8f, 360f, 24f), hudController.GoalText, _smallStyle, Turquoise);
            string storm = hudController.StormText;
            if (storm != null)
            {
                float stormX = x + 370f;
                Text(new Rect(stormX, y - 2f, 440f, 22f), storm, _cardNoteStyle, StormOrange);
                Text(new Rect(stormX, y + 18f, 34f, 22f), hudController.SecondsText(hudController.WorldEvents.StormSecondsLeft),
                    _cardNoteStyle, OffWhite);
                Text(new Rect(stormX + 34f, y + 18f, 300f, 22f),
                    hudController.WorldEvents.Storm == StormPhase.Warning ? "sn sonra başlıyor" : "sn sonra bitiyor",
                    _cardNoteStyle, OffWhite);
            }

            y += 50f;

            float cardW = (contentW - 36f) / 4f;
            DrawCard(new Rect(x, y, cardW, 84f), "KREDİ", _creditText);
            DrawCard(new Rect(x + cardW + 12f, y, cardW, 84f), "YAKIT", _fuelText);
            DrawCard(new Rect(x + ((cardW + 12f) * 2f), y, cardW, 84f), "TREN KAPASİTESİ", _capacityText);
            DrawCard(new Rect(x + ((cardW + 12f) * 3f), y, cardW, 84f), "TAMİR KİTİ", _repairKitCardText);
            y += 96f;

            float footerY = panel.yMax - 62f;
            if (_activePanel == PanelWagons)
            {
                DrawMaintenancePanel(x, y, contentW, footerY - 8f);
            }
            else
            {
                DrawMarketPanel(x, y, contentW, footerY - 8f);
            }

            // Alt durum bildirimi ve kapat düğmesi
            Text(new Rect(x, footerY, contentW - 240f, 46f), _statusMessage, _textStyle, OffWhite);
            if (Button(new Rect(x + contentW - 220f, footerY, 220f, 46f), LabelClose, true, Slate))
            {
                ClearConfirm();
                hudController.ToggleStationScreen();
            }

            // En son: tıklama paneli değiştirse de bu karenin çizimi tek panelle tamamlanmış olur
            DrawRail(screenWidth, _activePanel == PanelMarket ? LabelDockMarket : LabelWagonPanel);

            GUI.enabled = true;
            if (asking)
            {
                DrawSellAsk(screenWidth, screenHeight, panel);
            }

            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
        }

        /// <summary>Yüklü vagon satılmadan veya hurdaya ayrılmadan önceki soru; arkası karartılır. O(1), 0 GC.</summary>
        private void DrawSellAsk(float screenWidth, float screenHeight, Rect panel)
        {
            Fill(new Rect(0f, 0f, screenWidth, screenHeight), new Color(0f, 0f, 0f, 0.6f));
            var box = new Rect(panel.center.x - (AskWidth * 0.5f), panel.center.y - (AskHeight * 0.5f), AskWidth, AskHeight);
            Fill(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), Turquoise);
            Fill(box, Navy);

            float x = box.x + 28f;
            float width = box.width - 56f;
            Text(new Rect(x, box.y + 18f, width, 40f), _askTitle, _titleStyle, Turquoise);
            Text(new Rect(x, box.y + 66f, width, 96f), _askText, _askStyle, OffWhite);

            float buttonWidth = (width - 14f) * 0.5f;
            float buttonY = box.yMax - 76f;
            if (Button(new Rect(x, buttonY, buttonWidth, 52f), _askScrap ? LabelAskScrap : LabelAskSell, true, Danger))
            {
                ShipChain chain = chainController != null ? chainController.Chain : null;
                DLNode<ShipModuleState> node = chain != null ? FindWagon(chain, _askModuleId) : null;
                _askModuleId = -1;
                if (_askScrap)
                {
                    ExecuteScrap(node);
                }
                else
                {
                    ExecuteSell(node);
                }
            }
            else if (Button(new Rect(x + buttonWidth + 14f, buttonY, buttonWidth, 52f), LabelAskCancel, true, Slate))
            {
                _askModuleId = -1;
            }
        }

        /// <summary>Yükün adını yazıp satış veya hurda sorusunu açar. Yalnızca tıklamada çağrılır; O(k²), k = vagondaki yük kalemi.</summary>
        private void OpenSellAsk(int row, DLNode<ShipModuleState> node, bool scrap)
        {
            ClearConfirm();
            _askScrap = scrap;
            _askModuleId = node.Value.ModuleId;
            _askTitle = _wagonNames[row];
            _sb.Clear();
            _sb.Append("Bu vagonda ");
            AppendCargoNames(in node.Value);
            _sb.Append(scrap ? " var. Hurdaya ayırırsan yük de gider." : " var. Satarsan yük de gider.");
            _askText = _sb.ToString();
        }

        /// <summary>Vagondaki farklı yüklerin adını ekler; ikiden fazlaysa kalanını sayıyla yazar.</summary>
        private void AppendCargoNames(in ShipModuleState state)
        {
            const int MaxNames = 2;
            int names = 0;
            int restUnits = state.CurrentLoad;
            for (int i = 0; i < _heldCount; i++)
            {
                if (_held[i].ModuleId != state.ModuleId)
                {
                    continue;
                }

                restUnits -= _held[i].Volume;
                bool repeated = false;
                for (int j = 0; j < i && !repeated; j++)
                {
                    repeated = _held[j].ModuleId == state.ModuleId && _held[j].Name == _held[i].Name;
                }

                if (!repeated && ++names <= MaxNames)
                {
                    _sb.Append(names > 1 ? ", " : string.Empty).Append(_held[i].Name);
                }
            }

            if (restUnits > 0 && ++names <= MaxNames)
            {
                _sb.Append(names > 1 ? ", " : string.Empty).Append(GetGenericCargoName(state.Kind));
            }

            if (names > MaxNames)
            {
                _sb.Append(" ve ").Append(names - MaxNames).Append(" yük daha");
            }
        }

        private static string GetGenericCargoName(ModuleKind kind) =>
            kind == ModuleKind.Passenger ? "yolcular" : kind == ModuleKind.BioCargo ? "biyo yük" : "karışık yük";

        /// <summary><c>ESC</c> için: açık satış / hurda sorusunu kapatır. Soru yoksa <c>false</c>. O(1), 0 GC.</summary>
        public bool TryCancelSellAsk()
        {
            if (_askModuleId < 0)
            {
                return false;
            }

            _askModuleId = -1;
            return true;
        }

        /// <summary>Panel ile yan düğmeler dar ekranda da yan yana sığacak ölçek. O(1).</summary>
        private static float PanelScale()
        {
            const float NeededWidth = PanelWidth + RailWidth + RailPanelGap + (2f * ScreenMargin);
            return Mathf.Min(Screen.height / ReferenceHeight, Screen.width / NeededWidth);
        }

        /// <summary>Panel ortada durur; solunda düğmelere yer kalmıyorsa gerektiği kadar sağa kayar. O(1).</summary>
        private static float PanelLeft(float screenWidth) =>
            Mathf.Max((screenWidth - PanelWidth) * 0.5f, ScreenMargin + RailWidth + RailPanelGap);

        /// <summary>ROTA ekranı açıkken aynı yan düğmeleri aynı yere çizer. O(1), 0 GC.</summary>
        private void DrawRailOnRouteScreen()
        {
            if (hudController == null || hudController.IsGameOver || hudController.Plan == null || !hudController.Plan.IsDocked
                || hudController.ScreenStack == null || !hudController.ScreenStack.TryPeek(out GameScreen top)
                || top != GameScreen.StarMapEditor)
            {
                return;
            }

            EnsureStyles();
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            float scale = PanelScale();
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -10;
            DrawRail(Screen.width / scale, LabelDockRoute);
            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
        }

        /// <summary>PAZAR, VAGON BAKIM ve ROTA düğmelerini alt alta çizer; açık olan turkuaz dolguludur. O(1), 0 GC.</summary>
        private void DrawRail(float screenWidth, string open)
        {
            var rect = new Rect(PanelLeft(screenWidth) - RailPanelGap - RailWidth, RailTop, RailWidth, RailButtonHeight);
            if (RailButton(rect, LabelDockMarket, open))
            {
                OpenStationPanel(PanelMarket);
            }

            rect.y += RailButtonHeight + RailGap;
            if (RailButton(rect, LabelWagonPanel, open))
            {
                OpenStationPanel(PanelWagons);
            }

            rect.y += RailButtonHeight + RailGap;
            if (RailButton(rect, LabelDockRoute, open))
            {
                ClearConfirm();
                hudController.ShowDockScreen(GameScreen.StarMapEditor);
            }
        }

        /// <summary>Yan düğme; zaten açık olan ekranınkine basmak bir şey değiştirmez.</summary>
        private bool RailButton(Rect rect, string label, string open)
        {
            bool isOpen = ReferenceEquals(label, open);
            Fill(rect, Turquoise);
            return Button(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), label, true, isOpen ? Turquoise : Navy)
                && !isOpen;
        }

        /// <summary>
        /// Kenetliyken ve hiçbir menü açık değilken alt ortada ROTA / PAZAR / VAGON / LİDERLİK giriş düğmelerini çizer. O(1), 0 GC.
        /// </summary>
        private void DrawDockMenu()
        {
            if (!IsDockMenuVisible())
            {
                return;
            }

            EnsureStyles();
            EnsureCircleTexture();

            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.height / ReferenceHeight, Screen.width / ReferenceWidth);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float centerX = Screen.width / scale * 0.5f;
            float centerY = (Screen.height / scale) - DockBottomMargin - (DockRouteSize * 0.5f);
            float sideY = centerY - (DockSideHeight * 0.5f);
            float sideOffset = (DockRouteSize * 0.5f) + DockGap;

            if (DockSideButton(new Rect(centerX - sideOffset - DockSideWidth, sideY, DockSideWidth, DockSideHeight), LabelDockMarket))
            {
                OpenStationPanel(PanelMarket);
            }

            if (DockSideButton(new Rect(centerX + sideOffset, sideY, DockSideWidth, DockSideHeight), LabelDockWagons))
            {
                OpenStationPanel(PanelWagons);
            }

            if (DockSideButton(
                new Rect(centerX + sideOffset + DockSideWidth + DockGap, sideY, DockScoreWidth, DockSideHeight), LabelDockScores))
            {
                hudController.OpenLeaderboard();
            }

            var goalRect = new Rect(centerX - 170f, centerY - (DockRouteSize * 0.5f) - 46f, 340f, 32f);
            Fill(goalRect, Navy);
            Text(goalRect, hudController.GoalText, _smallStyleCentered, Turquoise);

            if (DockRoundButton(new Vector2(centerX, centerY), DockRouteSize, LabelDockRoute))
            {
                hudController.ToggleStarMapScreen();
            }

            GUI.matrix = oldMatrix;
        }

        private bool IsDockMenuVisible()
        {
            if (hudController == null || hudController.IsGameOver
                || hudController.Plan == null || !hudController.Plan.IsDocked || hudController.ScreenStack == null)
            {
                return false;
            }

            return !hudController.ScreenStack.TryPeek(out GameScreen top) || top == GameScreen.FlightHud;
        }

        private void OpenStationPanel(int panel)
        {
            if (_activePanel != panel)
            {
                // Diğer panelin onayı ve mesajı bu panele taşınmaz
                ClearConfirm();
                _statusMessage = IdleMessage;
                _activePanel = panel;
            }

            hudController.ShowDockScreen(GameScreen.Station);
        }

        private bool DockSideButton(Rect rect, string label)
        {
            Fill(rect, Turquoise);
            return Button(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), label, true, Navy);
        }

        private bool DockRoundButton(Vector2 center, float size, string label)
        {
            var rect = new Rect(center.x - (size * 0.5f), center.y - (size * 0.5f), size, size);
            bool hover = (Event.current.mousePosition - center).sqrMagnitude <= size * size * 0.25f;

            Color old = GUI.color;
            GUI.color = OffWhite;
            GUI.DrawTexture(rect, _circleTexture);
            GUI.color = hover ? Color.Lerp(Turquoise, Color.white, 0.3f) : Turquoise;
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f, size - 8f, size - 8f), _circleTexture);
            GUI.color = old;

            Text(rect, label, _titleStyleCentered, Navy);

            // Köşelerdeki tıklamalar daireye sayılmaz.
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && hover)
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>Kenarı yumuşatılmış beyaz daire dokusunu yalnızca bir kez üretir. O(n²), sonraki çağrılarda O(1).</summary>
        private void EnsureCircleTexture()
        {
            if (_circleTexture != null)
            {
                return;
            }

            _circleTexture = new Texture2D(CircleTextureSize, CircleTextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[CircleTextureSize * CircleTextureSize];
            float radius = CircleTextureSize * 0.5f;
            for (int py = 0; py < CircleTextureSize; py++)
            {
                for (int px = 0; px < CircleTextureSize; px++)
                {
                    float dx = px + 0.5f - radius;
                    float dy = py + 0.5f - radius;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt((dx * dx) + (dy * dy)));
                    pixels[(py * CircleTextureSize) + px] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            _circleTexture.SetPixels32(pixels);
            _circleTexture.Apply(false, true);
        }

        private void OnDestroy()
        {
            if (_circleTexture != null)
            {
                Destroy(_circleTexture);
            }
        }

        private void DrawMaintenancePanel(float x, float y, float contentW, float bottom)
        {
            // Üst işlem düğmeleri
            const float gap = 10f;
            float smallW = (contentW - (gap * 4f)) * 0.14f;
            float bigW = (contentW - (gap * 4f) - (smallW * 2f)) / 3f;
            float bx = x;

            if (Button(new Rect(bx, y, smallW, 50f), LabelTacticalSort, true, Slate))
            {
                ExecuteTacticalSort();
            }

            bx += smallW + gap;
            if (Button(new Rect(bx, y, smallW, 50f), LabelReverse, true, Slate))
            {
                ExecuteReverse();
            }

            bx += smallW + gap;
            if (Button(new Rect(bx, y, bigW, 50f), _refuelLabel, _canRefuel, Slate))
            {
                ExecuteRefuel();
            }

            bx += bigW + gap;
            if (Button(new Rect(bx, y, bigW, 50f), _ammoLabel, _canRefillAmmo, Slate))
            {
                ExecuteRefillAmmo();
            }

            bx += bigW + gap;
            if (Button(new Rect(bx, y, bigW, 50f), _repairLabel, _canRepair, Slate))
            {
                ExecuteRepairAll();
            }

            y += 62f;

            int buyRows = (_buyButtonCount + BuyCardColumns - 1) / BuyCardColumns;
            float buyStartY = bottom - 34f - (buyRows * (BuyCardHeight + BuyCardGap));

            // Sütun başlıkları
            float nameW = contentW * 0.27f;
            float healthW = contentW * 0.2f;
            float sellW = contentW * 0.17f;
            const float arrowW = 44f;
            Text(new Rect(x + 14f, y, nameW, 28f), "VAGON", _smallStyle, Muted);
            Text(new Rect(x + 14f + nameW, y, healthW, 28f), "CAN", _smallStyle, Muted);
            y += 30f;

            float listHeight = Mathf.Max(54f, buyStartY - y - 10f);
            float innerWidth = contentW - 22f;
            float contentHeight = Mathf.Max(listHeight, _wagonRowCount * WagonRowHeight);

            _wagonScrollPos = GUI.BeginScrollView(
                new Rect(x, y, contentW, listHeight),
                _wagonScrollPos,
                new Rect(0f, 0f, innerWidth, contentHeight));

            if (_wagonRowCount == 0)
            {
                Text(new Rect(14f, 8f, innerWidth - 28f, 36f), LabelNoWagons, _textStyle, Muted);
            }

            for (int i = 0; i < _wagonRowCount; i++)
            {
                float rowY = i * WagonRowHeight;
                DLNode<ShipModuleState> node = _wagonNodes[i];
                Fill(new Rect(0f, rowY, innerWidth, WagonRowHeight - 4f), Row);
                Text(new Rect(14f, rowY + 7f, nameW, 36f), _wagonNames[i], _textStyle, OffWhite);
                Text(new Rect(14f + nameW, rowY + 7f, healthW, 36f), _wagonHealth[i], _textStyle,
                    _wagonDamaged[i] ? Warning : OffWhite);

                var downRect = new Rect(innerWidth - (sellW * 2f) - 28f - arrowW, rowY + 4f, arrowW, 42f);
                var upRect = new Rect(downRect.x - arrowW - 6f, rowY + 4f, arrowW, 42f);
                if (Button(upRect, "▲", i > 0, Slate))
                {
                    ExecuteMove(node, towardFront: true);
                    break;
                }

                if (Button(downRect, "▼", i < _wagonRowCount - 1, Slate))
                {
                    ExecuteMove(node, towardFront: false);
                    break;
                }

                bool armed = node.Value.ModuleId == _confirmModuleId;
                var sellRect = new Rect(innerWidth - (sellW * 2f) - 16f, rowY + 4f, sellW, 42f);
                var scrapRect = new Rect(innerWidth - sellW - 8f, rowY + 4f, sellW, 42f);
                bool sellArmed = armed && !_confirmScrap && !_confirmDrop;
                bool scrapArmed = armed && _confirmScrap;

                if (Button(sellRect, sellArmed ? _sellConfirmLabels[i] : _sellLabels[i], _canSell[i], sellArmed ? Danger : Slate))
                {
                    if (node.Value.HasPayload)
                    {
                        OpenSellAsk(i, node, scrap: false);
                    }
                    else if (sellArmed)
                    {
                        _confirmModuleId = -1;
                        ExecuteSell(node);
                        break;
                    }
                    else
                    {
                        ArmConfirm(node.Value.ModuleId, scrap: false);
                    }
                }

                if (Button(scrapRect, scrapArmed ? _scrapConfirmLabels[i] : _scrapLabels[i], true, scrapArmed ? Danger : Slate))
                {
                    if (node.Value.HasPayload)
                    {
                        OpenSellAsk(i, node, scrap: true);
                    }
                    else if (scrapArmed)
                    {
                        _confirmModuleId = -1;
                        ExecuteScrap(node);
                        break;
                    }
                    else
                    {
                        ArmConfirm(node.Value.ModuleId, scrap: true);
                    }
                }
            }

            GUI.EndScrollView();

            // Vagon satın alma kartları
            Text(new Rect(x, buyStartY, contentW, 30f), LabelBuyHeader, _smallStyle, Turquoise);
            float buyY = buyStartY + 34f;
            float cardW = (contentW - (BuyCardGap * (BuyCardColumns - 1))) / BuyCardColumns;

            for (int i = 0; i < _buyButtonCount; i++)
            {
                int col = i % BuyCardColumns;
                int row = i / BuyCardColumns;
                var rect = new Rect(x + (col * (cardW + BuyCardGap)), buyY + (row * (BuyCardHeight + BuyCardGap)), cardW, BuyCardHeight);
                if (DrawBuyCard(rect, i))
                {
                    _confirmModuleId = -1;
                    ExecuteBuy(_buyButtonDefs[i], i + 1);
                    break;
                }
            }
        }

        /// <summary>Tek vagon kartı; alınamıyorsa soluk çizilir ve tıklanamaz. O(1), 0 GC.</summary>
        private bool DrawBuyCard(Rect rect, int index)
        {
            bool enabled = _canBuy[index];
            bool hover = enabled && GUI.enabled && rect.Contains(Event.current.mousePosition);
            float fade = enabled ? 0f : 0.6f;

            Fill(rect, hover ? Turquoise : Row);
            Fill(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), hover ? Slate : Row);

            int kind = (int)_buyButtonDefs[index].Kind;
            Icon(new Rect(rect.x + 10f, rect.y + 20f, 112f, 56f),
                kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null,
                Color.Lerp(OffWhite, Row, fade));

            float textX = rect.x + 132f;
            float textW = rect.width - 140f;
            Text(new Rect(textX, rect.y + 8f, textW, 28f), _buyNames[index], _textStyle, Color.Lerp(OffWhite, Row, fade));
            Text(new Rect(textX, rect.y + 38f, textW, 24f), _buyPrices[index], _smallStyle, Color.Lerp(Turquoise, Row, fade));
            Text(new Rect(textX, rect.y + 62f, textW, 22f), _buyCapacities[index], _cardNoteStyle, Color.Lerp(OffWhite, Row, fade));
            Text(new Rect(rect.x + 10f, rect.y + 79f, rect.width - 14f, 20f), _buyDescriptions[index], _cardNoteStyle, Color.Lerp(Muted, Row, fade));

            if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        private static string GetCapacityText(ModuleDefinition def) => def.Kind switch
        {
            ModuleKind.BioCargo => "Kapasite: " + def.CargoCapacity + " birim",
            ModuleKind.Passenger => "Kapasite: " + def.CargoCapacity + " yolcu",
            ModuleKind.Freight => "Kapasite: " + def.CargoCapacity + " birim",
            ModuleKind.Turret => "Kapasite: " + ShipModuleState.TurretAmmoCapacity + " mermi",
            ModuleKind.FuelCryo => "Kapasite: " + Mathf.RoundToInt(def.FuelCapacity) + " yakıt",
            ModuleKind.Thruster => "Hız bonusu: +" + Mathf.RoundToInt(def.MaxSpeedBonus),
            _ => string.Empty,
        };

        private static string GetDescription(ModuleKind kind) => kind switch
        {
            ModuleKind.BioCargo => "Biyo yük taşır; yük zamanla bozulur.",
            ModuleKind.Passenger => "İstasyonlar arasında yolcu taşır.",
            ModuleKind.Freight => "Ağır yük ve malzeme taşır.",
            ModuleKind.Turret => "Tehditlere kendiliğinden ateş eder.",
            ModuleKind.FuelCryo => "Depoyu büyütür, komşu biyoyu korur.",
            ModuleKind.Thruster => "Hızı artırır, daha çok yakıt harcar.",
            _ => string.Empty,
        };

        private void DrawMarketPanel(float x, float y, float contentW, float bottom)
        {
            DrawWagonStrip(x, y, contentW);
            y += StripHeight + 10f;

            if (Button(new Rect(x, y, 280f, 50f), LabelAutoLoad, true, Slate))
            {
                ExecuteAutoLoad();
            }

            Text(new Rect(x + 300f, y, contentW - 300f, 50f), _marketHint, _textStyle, Muted);
            y += 62f;
            float innerWidth = contentW - 22f;

            // Sütun başlığı düğmeleri (SortBy); seçili sütun turkuaz.
            float cx = x;
            for (int c = 0; c < ColumnCount; c++)
            {
                float cw = innerWidth * ColumnWidths[c];
                bool sortable = c < ColumnCount - 1;
                bool selected = sortable && _sortColumn == ColumnAt(c);
                if (Button(new Rect(cx, y, cw - 4f, 42f), ColumnTitles[c], true, selected ? Turquoise : Row) && sortable)
                {
                    SortMarketBy(ColumnAt(c));
                }

                cx += cw;
            }

            y += 50f;

            // Tıklama bu karede listeyi değiştirebilir; çizim tek bir seçimle tamamlanır
            int wagon = _selectedRow;
            bool showRepairKit = wagon < 0;
            float repairKitHeight = showRepairKit ? MarketRowHeight : 0f;
            float wagonHeight = wagon < 0 ? 0f
                : 32f + 52f + (_itemCount * MarketRowHeight) + 40f + (_marketRowCount == 0 ? 44f : 0f);
            float listHeight = Mathf.Max(80f, bottom - y);
            float contentHeight = Mathf.Max(listHeight, wagonHeight + repairKitHeight + (_marketRowCount * MarketRowHeight));

            _marketScrollPos = GUI.BeginScrollView(
                new Rect(x, y, contentW, listHeight),
                _marketScrollPos,
                new Rect(0f, 0f, innerWidth, contentHeight));

            float rowY = 0f;
            if (wagon >= 0)
            {
                rowY = DrawWagonContents(wagon, innerWidth);
            }
            else
            {
                DrawRepairKitMarketRow(innerWidth, ref rowY);
            }

            if (_marketRowCount == 0)
            {
                string empty = wagon < 0 ? LabelNoOffers
                    : CarriesCargo(_wagonNodes[wagon].Value.Kind) ? LabelNoOffersForWagon : LabelNoCargoWagon;
                Text(new Rect(14f, rowY + 4f, innerWidth - 28f, 36f), empty, _textStyle, Muted);
            }

            for (int i = 0; i < _marketRowCount; i++)
            {
                Fill(new Rect(0f, rowY, innerWidth, MarketRowHeight - 4f), Row);
                Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), _marketIcons[i], Color.white);
                float tx = 0f;
                bool isVip = _marketOfferIds[i] == VipOfferId;
                PassengerTicket ticket = isVip ? null : _offerTickets[_marketOfferIds[i] - 1];
                for (int c = 0; c < ColumnCount; c++)
                {
                    float cw = innerWidth * ColumnWidths[c];
                    float indent = c == 0 ? IconSize + 18f : 12f;
                    Text(new Rect(tx + indent, rowY + (ticket != null && c == 5 ? -3f : 6f), cw - indent - 2f, 36f), _marketCells[i, c],
                        c == 5 || c == 6 ? _smallStyle : _textStyle, isVip ? Turquoise : OffWhite);
                    if (isVip && c == 5)
                    {
                        // Kriz sütununda VIP'in kalan süresi
                        Text(new Rect(tx + indent, rowY + 6f, 40f, 36f),
                            hudController.SecondsText(hudController.WorldEvents.VipSecondsLeft), _textStyle, Turquoise);
                        Text(new Rect(tx + indent + 44f, rowY + 6f, cw - indent - 46f, 36f), "sn kaldı", _smallStyle, Turquoise);
                    }

                    if (ticket != null && c == 5)
                    {
                        // Krizin altında yolcu grubunun perondaki kalan sabrı
                        Text(new Rect(tx + indent, rowY + 25f, 30f, 20f),
                            hudController.SecondsText(ticket.RemainingPatience), _cardNoteStyle, Turquoise);
                        Text(new Rect(tx + indent + 32f, rowY + 25f, cw - indent - 34f, 20f), "sn bekler", _cardNoteStyle, Muted);
                    }

                    tx += cw;
                }

                var buyRect = new Rect(tx + 2f, rowY + 5f, (innerWidth * BuyColumnWidth) - 6f, 38f);
                if (Button(buyRect, _marketBuyLabels[i], _marketCanBuy[i], Slate))
                {
                    ExecuteLoadOffer(_marketOfferIds[i]);
                    break;
                }

                rowY += MarketRowHeight;
            }

            GUI.EndScrollView();
        }

        /// <summary>
        /// Her istasyon pazarında listenin üstünde yer alan, VIP gibi turkuaz işaretli Tamir Kiti satırını çizer.
        /// Vagona yük olarak girmez, envanterde sayılır. O(1), 0 GC.
        /// </summary>
        private void DrawRepairKitMarketRow(float innerWidth, ref float rowY)
        {
            Fill(new Rect(0f, rowY, innerWidth, MarketRowHeight - 4f), Row);
            Fill(new Rect(0f, rowY, 4f, MarketRowHeight - 4f), Turquoise);
            Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), _repairKitIcon, Color.white);

            float tx = 0f;
            for (int c = 0; c < ColumnCount; c++)
            {
                float cw = innerWidth * ColumnWidths[c];
                float indent = c == 0 ? IconSize + 18f : 12f;
                string cell = c switch
                {
                    0 => LabelRepairKit,
                    1 => LabelRepairKitPrice,
                    2 => LabelRepairKitTarget,
                    3 => "-",
                    4 => "-",
                    5 => LabelRepairKitNote,
                    6 => "-",
                    _ => _repairKitStockText,
                };
                Text(new Rect(tx + indent, rowY + 6f, cw - indent - 2f, 36f), cell, c == 5 ? _smallStyle : _textStyle, Turquoise);
                tx += cw;
            }

            var buyRect = new Rect(tx + 2f, rowY + 5f, (innerWidth * BuyColumnWidth) - 6f, 38f);
            if (Button(buyRect, _repairKitBuyLabel, _canBuyRepairKit, Slate))
            {
                ExecuteBuyRepairKit();
            }

            rowY += MarketRowHeight;
        }

        private void ExecuteBuyRepairKit()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out _))
            {
                return;
            }

            StationServiceStatus status = chain.TryBuyRepairKit(hudController.Plan.IsDocked, wallet);
            switch (status)
            {
                case StationServiceStatus.Success:
                    _sb.Clear();
                    _sb.Append("Tamir Kiti satın alındı (-").Append(ShipChain.RepairKitPrice)
                        .Append(" kr). Envanter: ").Append(chain.RepairKits).Append('/').Append(ShipChain.MaxRepairKits).Append('.');
                    _statusMessage = _sb.ToString();
                    break;
                case StationServiceStatus.NothingToDo:
                    _statusMessage = "Tamir kiti stoğu dolu (en fazla 5 adet).";
                    break;
                case StationServiceStatus.InsufficientCredits:
                    _statusMessage = "Tamir Kiti için yetersiz kredi (150 kr).";
                    break;
                default:
                    _statusMessage = "Tamir Kiti yalnızca istasyonda satın alınabilir.";
                    break;
            }

            _cacheDirty = true;
            _marketDirty = true;
        }

        /// <summary>Üst şerit: TÜMÜ ve tren sırasıyla vagon silüetleri, can barları ve yükleri. O(n), 0 GC.</summary>
        private void DrawWagonStrip(float x, float y, float contentW)
        {
            float cellW = Mathf.Min(112f, (contentW - (StripGap * (ShipChain.MaxChainLength - 1))) / ShipChain.MaxChainLength);

            var allRect = new Rect(x, y, cellW, StripHeight);
            if (StripCell(allRect, _selectedRow < 0))
            {
                SelectWagon(AllWagons);
            }

            Text(new Rect(allRect.x, allRect.y + 22f, cellW, 32f), LabelAll, _buttonStyle, OffWhite);
            Text(new Rect(allRect.x, allRect.y + 58f, cellW, 26f), _stripAllText, _smallStyleCentered, Muted);

            for (int i = 0; i < _wagonRowCount; i++)
            {
                var rect = new Rect(x + ((i + 1) * (cellW + StripGap)), y, cellW, StripHeight);
                if (StripCell(rect, i == _selectedRow))
                {
                    SelectWagon(_wagonNodes[i].Value.ModuleId);
                }

                Color health = _wagonDamaged[i] ? Warning : Turquoise;
                float imageW = cellW - 14f;
                int kind = (int)_wagonNodes[i].Value.Kind;
                Icon(new Rect(rect.x + 7f, rect.y + 18f, imageW, imageW * 0.5f),
                    kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null,
                    _wagonDamaged[i] ? Warning : OffWhite);
                Text(new Rect(rect.x + 8f, rect.y + 5f, 30f, 20f), _stripNumbers[i], _smallStyle, Muted);

                var track = new Rect(rect.x + 8f, rect.y + 70f, cellW - 16f, 7f);
                Fill(track, Navy);
                Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(_wagonNodes[i].Value.IntegrityRatio), track.height), health);
                Text(new Rect(rect.x, rect.y + 78f, cellW, 24f), _stripLoads[i], _smallStyleCentered, OffWhite);
            }
        }

        private static bool StripCell(Rect rect, bool selected)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Fill(rect, selected ? Turquoise : Row);
            var inner = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f);
            Fill(inner, selected || hover ? Slate : Row);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>Seçili vagonun yükü, "Burada bırak" düğmesi ve yük kalemleri. Sonraki satırın y'sini döndürür. O(k), 0 GC.</summary>
        private float DrawWagonContents(int wagon, float innerWidth)
        {
            float rowY = 0f;
            Text(new Rect(14f, rowY, innerWidth - 28f, 28f), LabelInWagon, _smallStyle, Turquoise);
            rowY += 32f;

            DLNode<ShipModuleState> node = _wagonNodes[wagon];
            bool hasCargo = _wagonTargets[wagon] != null;
            Fill(new Rect(0f, rowY, innerWidth, 48f), Slate);
            Text(new Rect(14f, rowY + 6f, 170f, 36f), _wagonNames[wagon], _textStyle, OffWhite);
            Text(new Rect(190f, rowY + 6f, 210f, 36f), _wagonLoads[wagon], _textStyle, _wagonDamaged[wagon] ? Warning : OffWhite);
            Text(new Rect(410f, rowY + 6f, innerWidth - 410f - 356f, 36f),
                hasCargo ? _wagonTargets[wagon] : LabelWagonEmpty, _textStyle, hasCargo ? Turquoise : Muted);

            if (hasCargo)
            {
                bool armed = _confirmDrop && node.Value.ModuleId == _confirmModuleId;
                var dropRect = new Rect(innerWidth - 346f, rowY + 5f, 340f, 38f);
                if (Button(dropRect, armed ? _dropConfirmLabels[wagon] : _dropLabels[wagon], true, armed ? Danger : Row))
                {
                    if (armed)
                    {
                        _confirmModuleId = -1;
                        ExecuteDrop(node);
                    }
                    else
                    {
                        ArmConfirm(node.Value.ModuleId, scrap: false, drop: true);
                    }
                }
            }

            rowY += 52f;
            for (int i = 0; i < _itemCount; i++)
            {
                Fill(new Rect(0f, rowY, innerWidth, MarketRowHeight - 4f), Row);
                Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), _itemIcons[i], Color.white);
                float feeX = innerWidth * ColumnWidths[0];
                float targetX = feeX + (innerWidth * ColumnWidths[1]);
                float unitX = innerWidth * (1f - BuyColumnWidth - ColumnWidths[ColumnCount - 1]);
                Text(new Rect(IconSize + 18f, rowY + 6f, feeX - IconSize - 20f, 36f), _itemNames[i], _textStyle, OffWhite);
                Text(new Rect(feeX + 12f, rowY + 6f, targetX - feeX - 14f, 36f), _itemRewards[i], _textStyle, OffWhite);
                Text(new Rect(targetX + 12f, rowY + 6f, unitX - targetX - 14f, 36f), _itemTarget, _textStyle, OffWhite);
                Text(new Rect(unitX + 12f, rowY + 6f, innerWidth - unitX - 14f, 36f), _itemUnits[i], _textStyle, OffWhite);
                rowY += MarketRowHeight;
            }

            Text(new Rect(14f, rowY + 6f, innerWidth - 28f, 28f), LabelForWagon, _smallStyle, Turquoise);
            return rowY + 40f;
        }

        private void SelectWagon(int moduleId)
        {
            ClearConfirm();
            _selectedModuleId = moduleId;
            _marketScrollPos = Vector2.zero;
            _marketDirty = true;
        }

        private static bool CarriesCargo(ModuleKind kind)
        {
            return kind == ModuleKind.BioCargo || kind == ModuleKind.Passenger || kind == ModuleKind.Freight;
        }

        private static MarketSortColumn ColumnAt(int index) => index switch
        {
            0 => MarketSortColumn.Name,
            1 => MarketSortColumn.Value,
            2 => MarketSortColumn.Destination,
            3 => MarketSortColumn.Mass,
            4 => MarketSortColumn.ValuePerMass,
            5 => MarketSortColumn.CrisisTag,
            _ => MarketSortColumn.Rarity,
        };

        private void ArmConfirm(int moduleId, bool scrap, bool drop = false)
        {
            _confirmModuleId = moduleId;
            _confirmScrap = scrap;
            _confirmDrop = drop;
            _confirmUntil = Time.unscaledTime + ConfirmSeconds;
            _statusMessage = drop ? PromptDrop : scrap ? PromptScrap : PromptSell;
        }

        /// <summary>Bekleyen satış onayını iptal eder; yalnızca "tekrar tıkla" mesajını siler, diğer mesajlara dokunmaz. O(1).</summary>
        private void ClearConfirm()
        {
            _confirmModuleId = -1;
            if (ReferenceEquals(_statusMessage, PromptSell) || ReferenceEquals(_statusMessage, PromptScrap)
                || ReferenceEquals(_statusMessage, PromptDrop))
            {
                _statusMessage = IdleMessage;
            }
        }

        private void EnsureStyles()
        {
            if (_textStyle != null)
            {
                return;
            }

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _textStyle.normal.textColor = Color.white;
            _textStyle.hover.textColor = Color.white;
            _textStyle.active.textColor = Color.white;
            _askStyle = new GUIStyle(_textStyle) { wordWrap = true };
            _titleStyle = new GUIStyle(_textStyle) { fontSize = 30, fontStyle = FontStyle.Bold };
            _titleStyleCentered = new GUIStyle(_titleStyle) { alignment = TextAnchor.MiddleCenter };
            _cardValueStyle = new GUIStyle(_textStyle) { fontSize = 34, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(_textStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
            _cardNoteStyle = new GUIStyle(_textStyle) { fontSize = 16 };
            _smallStyleCentered = new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleCenter };
            _buttonStyle = new GUIStyle(_textStyle) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Icon(Rect rect, Texture2D texture, Color tint)
        {
            if (texture == null)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        private static void Text(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = old;
        }

        /// <summary>Düz renkli düğme; kapalıyken soluk çizilir ve tıklanamaz. O(1).</summary>
        private bool Button(Rect rect, string label, bool enabled, Color background)
        {
            bool hover = enabled && GUI.enabled && rect.Contains(Event.current.mousePosition);
            Color fill = enabled
                ? (hover ? Color.Lerp(background, Color.white, 0.18f) : background)
                : Color.Lerp(background, Navy, 0.65f);
            Fill(rect, fill);

            Color textColor = !enabled
                ? Color.Lerp(Muted, Navy, 0.35f)
                : (background == Turquoise ? Navy : OffWhite);
            Text(rect, label, _buttonStyle, textColor);
            if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        private void DrawCard(Rect rect, string title, string value)
        {
            Fill(rect, Row);
            Text(new Rect(rect.x + 16f, rect.y + 8f, rect.width - 24f, 24f), title, _smallStyle, Turquoise);
            Text(new Rect(rect.x + 16f, rect.y + 34f, rect.width - 24f, 42f), value, _cardValueStyle, OffWhite);
        }

        private bool IsStationScreenVisible()
        {
            if (hudController == null || hudController.IsGameOver)
            {
                return false;
            }

            if (hudController.Plan == null || !hudController.Plan.IsDocked)
            {
                return false;
            }

            if (hudController.ScreenStack == null || !hudController.ScreenStack.TryPeek(out GameScreen top))
            {
                return false;
            }

            return top == GameScreen.Station;
        }

        private void ExecuteTacticalSort()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _))
            {
                return;
            }

            if (defenseController == null || defenseController.Combat == null)
            {
                _statusMessage = "Taret menzili okunamadı; dizilim değiştirilmedi.";
                return;
            }

            int unprotected = chain.ApplyTacticalOrder(defenseController.Combat.TurretRange);
            _statusMessage = unprotected == 0
                ? "Vagonlar dizildi: hepsi taret menzilinde."
                : "Vagonlar dizildi: " + unprotected + " vagon taret menzili dışında.";
            _cacheDirty = true;
        }

        private void ExecuteMove(DLNode<ShipModuleState> node, bool towardFront)
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _))
            {
                return;
            }

            if (chain.TryMoveModule(node, towardFront, hudController.Plan.IsDocked))
            {
                ClearConfirm();
                _statusMessage = towardFront ? "Vagon bir sıra öne alındı." : "Vagon bir sıra arkaya alındı.";
                _cacheDirty = true;
            }
        }

        private void ExecuteReverse()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _))
            {
                return;
            }

            chain.ReverseModules();
            _statusMessage = "Kokpit hariç vagon dizilimi ters çevrildi.";
            _cacheDirty = true;
        }

        private void ExecuteRefuel()
        {
            if (!CanExecuteStationAction(out _, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            if (shipController == null || shipController.Simulation == null)
            {
                _statusMessage = "Uçuş simülasyonu bağlı değil.";
                return;
            }

            StationServiceStatus status = StationServices.RefuelShip(
                hudController.Plan.IsDocked,
                wallet,
                shipController.Simulation,
                rep,
                out float added,
                out int spent,
                Prices);

            _statusMessage = FormatRefuelStatus(status, added, spent);
            _cacheDirty = true;
        }

        private void ExecuteRefillAmmo()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            StationServiceStatus status = StationServices.RefillAmmo(
                hudController.Plan.IsDocked, wallet, chain, rep, out int rounds, out int spent);

            _statusMessage = status == StationServiceStatus.Success || status == StationServiceStatus.Partial
                ? "Cephane: +" + rounds + " mermi, -" + spent + " kr"
                : status == StationServiceStatus.NothingToDo ? "Cephane zaten dolu." : "Cephane için kredi yetersiz.";
            _cacheDirty = true;
        }

        private void ExecuteRepairAll()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            StationServiceStatus status = StationServices.RepairAllMalfunctioning(
                hudController.Plan.IsDocked,
                wallet,
                chain,
                rep,
                out int repaired,
                out int spent,
                Prices);

            _statusMessage = FormatRepairStatus(status, repaired, spent);
            _cacheDirty = true;
        }

        private void ExecuteBuy(ModuleDefinition definition, int definitionId)
        {
            if (definition == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            ModuleSpec spec = definition.ToSpec(definitionId);
            StationServiceStatus status = StationServices.BuyModule(
                hudController.Plan.IsDocked,
                wallet,
                chain,
                rep,
                in spec,
                out DLNode<ShipModuleState> addedNode,
                out int spent,
                Prices);

            if (status == StationServiceStatus.Success && addedNode != null)
            {
                chainController.RegisterPurchasedModule(addedNode, definition);
            }

            _statusMessage = FormatBuyStatus(status, GetKindLabel(definition.Kind), spent);
            _cacheDirty = true;
        }

        private void ExecuteSell(DLNode<ShipModuleState> node)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out _))
            {
                return;
            }

            if (IsIntact(in node.Value))
            {
                UnloadPassengers(chain, node);
            }

            StationServiceStatus status = StationServices.SellModule(
                hudController.Plan.IsDocked,
                wallet,
                chain,
                node,
                out int earned,
                out ModuleTradeResult tradeResult,
                Prices);

            if (status == StationServiceStatus.Success && earned > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _statusMessage = FormatTradeStatus(status, tradeResult, isScrap: false, earned);
            _cacheDirty = true;
        }

        private void ExecuteScrap(DLNode<ShipModuleState> node)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out _))
            {
                return;
            }

            UnloadPassengers(chain, node);
            StationServiceStatus status = StationServices.ScrapModule(
                hudController.Plan.IsDocked,
                wallet,
                chain,
                node,
                out int earned,
                out ModuleTradeResult tradeResult,
                Prices);

            if (status == StationServiceStatus.Success && earned > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _statusMessage = FormatTradeStatus(status, tradeResult, isScrap: true, earned);
            _cacheDirty = true;
        }

        /// <summary>
        /// Zincir, içinde yolcu olan vagonu satmaz ve hurdaya ayırmaz; oyuncu soruyu onayladıysa yolcular ücretsiz indirilir. O(1).
        /// </summary>
        private void UnloadPassengers(ShipChain chain, DLNode<ShipModuleState> node)
        {
            if (node.Value.Kind == ModuleKind.Passenger && node.Value.HasPayload && hudController.Plan.IsDocked)
            {
                chain.UnloadPayload(node, node.Value.CurrentLoad);
            }
        }

        private void ClearPlatform()
        {
            System.Array.Clear(_offerTickets, 0, _offerTickets.Length);
            if (dockController != null)
            {
                dockController.ClearPlatform();
            }
        }

        private void RefreshMarketForDock()
        {
            if (_marketBoard == null)
            {
                return;
            }

            _cacheDirty = true; // fiyatlar istasyona göre değişebilir
            _marketBoard.Clear();
            ClearPlatform();
            int station = hudController.Plan.StartNodeId;
            int count = Mathf.Min(_contractBook.GetCount(station), _marketBoard.Capacity);
            for (int i = 0; i < count; i++)
            {
                StationContract contract = _contractBook.Get(station, i);
                CargoDefinition source = FindCargo(contract.CargoKey);
                _offerSources[i] = source;
                _offerIcons[i] = source != null ? Resources.Load<Texture2D>("Icons/" + source.name) : null;
                if (source == null)
                {
                    Debug.LogWarning("[StationScreen] Kargo kataloğunda yok: " + contract.CargoKey, this);
                    continue;
                }

                var offer = new CargoOffer(
                    i + 1,
                    string.IsNullOrEmpty(source.DisplayName) ? source.name : source.DisplayName,
                    StationContracts.GetReward(station, source.RequiredModuleKind, source.BaseValue),
                    source.Mass,
                    source.Volume,
                    source.RequiredModuleKind,
                    source.CrisisTag,
                    contract.DestinationNodeId,
                    station,
                    source.Rarity);
                _marketBoard.TryAddOfferUnsorted(in offer);
                if (dockController != null && offer.RequiredModuleKind == ModuleKind.Passenger)
                {
                    _offerTickets[i] = dockController.EnqueueGroup(offer.OfferId, StationContracts.GetPassengerRole(contract.CargoKey));
                }
            }

            _marketHint = station == StationContracts.VegaColony ? "Yük almak bedava. Vega yolcuları +%25 öder; hedef dışı istasyon %40."
                : station == StationContracts.HeliosBioLab ? "Yük almak bedava. Helios biyo yükü +%25 öder; hedef dışı istasyon %40."
                : "Yük almak bedava. Hedefte tam ücret, başka istasyonda %40.";

            _marketBoard.SortBy(_sortColumn, _sortDescending);
            _marketDirty = true;
        }

        private CargoDefinition FindCargo(string key)
        {
            if (cargoCatalog != null)
            {
                for (int i = 0; i < cargoCatalog.Length; i++)
                {
                    if (cargoCatalog[i] != null && cargoCatalog[i].name == key)
                    {
                        return cargoCatalog[i];
                    }
                }
            }

            return null;
        }

        private void SortMarketBy(MarketSortColumn column)
        {
            if (!CanExecuteStationAction(out _, out _, out _))
            {
                return;
            }

            if (_sortColumn == column)
            {
                _sortDescending = !_sortDescending;
            }
            else
            {
                _sortColumn = column;
                _sortDescending = column == MarketSortColumn.Value || column == MarketSortColumn.ValuePerMass
                    || column == MarketSortColumn.Rarity;
            }

            _marketBoard.SortBy(_sortColumn, _sortDescending);
            _marketDirty = true;
        }

        private void ExecuteAutoLoad()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _))
            {
                return;
            }

            PruneHeldCargo(chain);
            SnapshotLoads(chain);
            GreedyLoadResult result = _greedyLoader.AutoLoad(chain, _marketBoard, _loadedOffers, Platform);
            int loaded = Mathf.Min(result.LoadedOfferCount, _loadedOffers.Length);
            RecordLoadedOffers(chain, loaded);
            for (int i = 0; i < loaded; i++)
            {
                TakeVipIfLoaded(_loadedOffers[i].OfferId);
            }

            if (result.LoadedOfferCount > 0)
            {
                _sb.Clear();
                _sb.Append("Otomatik yükleme: ").Append(result.LoadedOfferCount)
                    .Append(" teklif yüklendi (").Append(result.TotalLoadedUnits)
                    .Append(" birim, ").Append(Mathf.RoundToInt(result.TotalLoadedValue)).Append(" kr teslim ücreti).");
                _statusMessage = _sb.ToString();
            }
            else
            {
                _statusMessage = "Alınabilecek yük yok: uygun vagon yok, dolu veya başka hedefe yük taşıyor.";
            }

            _cacheDirty = true;
        }

        private void ExecuteLoadOffer(int offerId)
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _)
                || !_marketBoard.TryGetOffer(offerId, out CargoOffer offer))
            {
                return;
            }

            PruneHeldCargo(chain);
            SnapshotLoads(chain);
            DLNode<ShipModuleState> wagon = FindWagon(chain, _selectedModuleId);
            CargoFit fit = wagon != null
                ? LoadIntoWagon(chain, wagon, in offer)
                : GreedyCargoLoader.LoadOffer(chain, _marketBoard, offerId, Platform);
            if (fit == CargoFit.Ok)
            {
                _loadedOffers[0] = offer;
                RecordLoadedOffers(chain, 1);
                TakeVipIfLoaded(offerId);
            }

            _statusMessage = fit == CargoFit.Ok
                ? GetOfferLabel(in offer) + " yüklendi. Hedef: " + hudController.GetStationName(offer.DestinationNodeId) + "."
                : GetFitLabel(fit) + ": yük alınamadı.";
            _cacheDirty = true;
        }

        private void TakeVipIfLoaded(int offerId)
        {
            if (offerId == VipOfferId)
            {
                hudController.WorldEvents.TakeVip();
            }
        }

        private static DLNode<ShipModuleState> FindWagon(ShipChain chain, int moduleId)
        {
            if (moduleId == AllWagons || chain == null || chain.Attached.Head == null)
            {
                return null;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == moduleId)
                {
                    return n;
                }
            }

            return null;
        }

        /// <summary>Teklif bu vagona sığar mı; <see cref="GreedyCargoLoader.CheckFit"/> kurallarının tek vagonluk hâli. O(1), 0 GC.</summary>
        private static CargoFit CheckWagonFit(in ShipModuleState state, in CargoOffer offer)
        {
            if (state.Kind != offer.RequiredModuleKind || !state.IsOperational || state.IsUninspectedDerelict
                || state.IsSpoiled || state.IsCriticalLost)
            {
                return CargoFit.NoWagon;
            }

            if (state.CargoCapacity - state.CurrentLoad < offer.Volume)
            {
                return CargoFit.NoRoom;
            }

            return state.HasPayload && state.CargoDestinationId != offer.DestinationNodeId
                ? CargoFit.OtherDestination
                : CargoFit.Ok;
        }

        /// <summary>Teklifi oyuncunun seçtiği vagona yükler; kayıt kuralları <see cref="GreedyCargoLoader"/> ile aynıdır. O(k), 0 GC.</summary>
        private CargoFit LoadIntoWagon(ShipChain chain, DLNode<ShipModuleState> wagon, in CargoOffer offer)
        {
            CargoFit fit = GreedyCargoLoader.IsAtFront(in offer, Platform)
                ? CheckWagonFit(in wagon.Value, in offer)
                : CargoFit.Waiting;
            if (fit != CargoFit.Ok)
            {
                return fit;
            }

            if (chain.LoadPayload(wagon, offer.Volume) <= 0)
            {
                return CargoFit.NoRoom;
            }

            if (wagon.Value.CargoOriginId != offer.OriginNodeId)
            {
                wagon.Value.CargoOriginId = offer.OriginNodeId;
                wagon.Value.CargoOriginValue = 0f;
            }

            wagon.Value.CargoValue += offer.Value;
            wagon.Value.CargoOriginValue += offer.Value;
            wagon.Value.CargoDestinationId = offer.DestinationNodeId;
            _marketBoard.TryRemoveOffer(offer.OfferId);
            GreedyCargoLoader.BoardFront(in offer, Platform);
            return CargoFit.Ok;
        }

        private void SnapshotLoads(ShipChain chain)
        {
            int i = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && i < _loadsBefore.Length; n = n.Next)
            {
                _loadsBefore[i++] = n.Value.CurrentLoad;
            }
        }

        /// <summary>
        /// <see cref="_loadedOffers"/> içindeki yeni yüklerin hangi vagona girdiğini, yükleyicinin seçim sırasını
        /// (önce aynı hedefli dolu vagon, sonra boş vagon) yük farklarına uygulayarak kaydeder. O(k × n), 0 GC.
        /// </summary>
        private void RecordLoadedOffers(ShipChain chain, int count)
        {
            int slot = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && slot < _loadsLeft.Length; n = n.Next)
            {
                _loadsLeft[slot] = n.Value.CurrentLoad - _loadsBefore[slot];
                slot++;
            }

            for (int i = 0; i < count && _heldCount < _held.Length; i++)
            {
                ref readonly CargoOffer offer = ref _loadedOffers[i];
                DLNode<ShipModuleState> target = null;
                int targetSlot = -1;
                slot = 0;
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && slot < _loadsLeft.Length; n = n.Next, slot++)
                {
                    if (n.Value.Kind != offer.RequiredModuleKind || n.Value.CargoDestinationId != offer.DestinationNodeId
                        || _loadsLeft[slot] < offer.Volume)
                    {
                        continue;
                    }

                    bool alreadyLoaded = n.Value.CurrentLoad > _loadsLeft[slot];
                    if (target == null || alreadyLoaded)
                    {
                        target = n;
                        targetSlot = slot;
                    }

                    if (alreadyLoaded)
                    {
                        break;
                    }
                }

                if (target == null)
                {
                    continue;
                }

                _loadsLeft[targetSlot] -= offer.Volume;
                int source = offer.OfferId - 1;
                _held[_heldCount++] = new HeldCargo
                {
                    ModuleId = target.Value.ModuleId,
                    Name = GetOfferLabel(in offer),
                    Icon = source >= 0 && source < _offerIcons.Length ? _offerIcons[source] : null,
                    Value = offer.Value,
                    Volume = offer.Volume,
                };
            }
        }

        /// <summary>Boşalan, satılan veya kopan vagonların yük kalemlerini listeden atar. O(k × n), 0 GC.</summary>
        private void PruneHeldCargo(ShipChain chain)
        {
            int kept = 0;
            for (int i = 0; i < _heldCount; i++)
            {
                DLNode<ShipModuleState> wagon = FindWagon(chain, _held[i].ModuleId);
                if (wagon != null && wagon.Value.HasPayload)
                {
                    _held[kept++] = _held[i];
                }
            }

            for (int i = kept; i < _heldCount; i++)
            {
                _held[i] = default;
            }

            _heldCount = kept;
        }

        private void ExecuteDrop(DLNode<ShipModuleState> node)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            int pay = TripEconomy.DropCargo(chain, node, wallet, rep, hudController.Plan.StartNodeId);
            if (pay > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _statusMessage = pay > 0 ? "Yük burada bırakıldı: +" + pay + " kr." : "Yük burada bırakıldı, ücret ödenmedi.";
            _cacheDirty = true;
        }

        private static string GetFitLabel(CargoFit fit) => fit switch
        {
            CargoFit.Ok => "Al",
            CargoFit.NoRoom => "Yer yok",
            CargoFit.OtherDestination => "Hedef farklı",
            CargoFit.Waiting => "Sırada",
            _ => "Vagon yok",
        };

        private void RefreshMarketLabelsIfNeeded()
        {
            if (!_marketDirty || _marketBoard == null)
            {
                return;
            }

            _marketDirty = false;
            ShipChain chain = chainController != null ? chainController.Chain : null;
            RefreshStrip(chain);
            RefreshItems(chain);

            bool filtered = _selectedRow >= 0;
            _marketRowCount = 0;
            int offers = Mathf.Min(_marketBoard.Count, MaxMarketOffers);
            int vipIndex = 0;
            while (vipIndex < offers && _marketBoard[vipIndex].OfferId != VipOfferId)
            {
                vipIndex++;
            }

            for (int o = 0; o < offers; o++)
            {
                // Sıralama ne olursa olsun VIP en üstte durur
                int boardIndex = vipIndex == offers || o > vipIndex ? o : o == 0 ? vipIndex : o - 1;
                CargoOffer offer = _marketBoard[boardIndex];
                if (filtered && offer.RequiredModuleKind != _wagonNodes[_selectedRow].Value.Kind)
                {
                    continue;
                }

                int i = _marketRowCount++;
                int source = offer.OfferId - 1;
                _marketIcons[i] = source >= 0 && source < _offerIcons.Length ? _offerIcons[source] : null;
                _marketCells[i, 0] = GetOfferLabel(in offer);
                _marketCells[i, 1] = Mathf.RoundToInt(offer.Value) + " kr";
                _marketCells[i, 2] = hudController.GetStationName(offer.DestinationNodeId);
                _marketCells[i, 3] = offer.Mass.ToString("F1");
                _marketCells[i, 4] = offer.ValuePerMass.ToString("F0");
                _marketCells[i, 5] = offer.OfferId == VipOfferId ? string.Empty : GetCrisisLabel(offer.CrisisTag);
                _marketCells[i, 6] = GetRarityLabel(offer.Rarity);
                _marketCells[i, 7] = GetKindLabel(offer.RequiredModuleKind) + " x" + offer.Volume;

                CargoFit fit = !GreedyCargoLoader.IsAtFront(in offer, Platform) ? CargoFit.Waiting
                    : filtered ? CheckWagonFit(in _wagonNodes[_selectedRow].Value, in offer)
                    : chain != null ? GreedyCargoLoader.CheckFit(chain, in offer)
                    : CargoFit.NoWagon;
                _marketOfferIds[i] = offer.OfferId;
                _marketCanBuy[i] = fit == CargoFit.Ok;
                _marketBuyLabels[i] = filtered && fit == CargoFit.NoWagon ? "Arızalı" : GetFitLabel(fit);
            }
        }

        /// <summary>Şerit yazıları ve seçili vagonun satırı; vagon artık trende değilse TÜMÜ'ye döner. O(n).</summary>
        private void RefreshStrip(ShipChain chain)
        {
            _selectedRow = -1;
            for (int i = 0; i < _wagonRowCount; i++)
            {
                ref readonly ShipModuleState state = ref _wagonNodes[i].Value;
                _stripNumbers[i] = (i + 1).ToString();
                _stripLoads[i] = CarriesCargo(state.Kind) ? state.CurrentLoad + "/" + state.CargoCapacity
                    : state.Kind == ModuleKind.Turret ? "Taret"
                    : state.Kind == ModuleKind.FuelCryo ? "Kriyo"
                    : "İtici";
                if (state.ModuleId == _selectedModuleId)
                {
                    _selectedRow = i;
                }
            }

            if (_selectedRow < 0)
            {
                _selectedModuleId = AllWagons;
            }

            _stripAllText = _marketBoard.Count + " yük";
        }

        /// <summary>Seçili vagondaki yük kalemlerini yazar; adı bilinmeyen kısım tek satırda toplanır. O(k).</summary>
        private void RefreshItems(ShipChain chain)
        {
            _itemCount = 0;
            PruneHeldCargo(chain);
            if (_selectedRow < 0)
            {
                return;
            }

            ref readonly ShipModuleState state = ref _wagonNodes[_selectedRow].Value;
            ReputationModel rep = hudController.ReputationModel;
            if (!state.HasPayload || rep == null)
            {
                return;
            }

            // Her kalem, vagonun hasar ve itibar dahil toplam ücretinden kendi payını gösterir
            TripEconomy.EstimateWagon(in state, out float current, out float full);
            float rate = full > 0f ? rep.CalculateReward(current) / full : 0f;
            _itemTarget = state.CargoDestinationId == 0 ? "her istasyon" : hudController.GetStationName(state.CargoDestinationId);

            float restValue = full;
            int restUnits = state.CurrentLoad;
            for (int i = 0; i < _heldCount; i++)
            {
                if (_held[i].ModuleId != state.ModuleId)
                {
                    continue;
                }

                AddItem(_held[i].Name, _held[i].Icon, _held[i].Value * rate, _held[i].Volume);
                restValue -= _held[i].Value;
                restUnits -= _held[i].Volume;
            }

            if (restUnits > 0)
            {
                int kind = (int)state.Kind;
                AddItem(
                    state.Kind == ModuleKind.Passenger ? "Yolcular" : state.Kind == ModuleKind.BioCargo ? "Biyo yük" : "Karışık yük",
                    kind < _silhouettes.Length ? _silhouettes[kind] : null,
                    Mathf.Max(0f, restValue) * rate,
                    restUnits);
            }
        }

        private void AddItem(string itemName, Texture2D icon, float reward, int units)
        {
            _itemNames[_itemCount] = itemName;
            _itemIcons[_itemCount] = icon;
            _itemRewards[_itemCount] = Mathf.RoundToInt(reward) + " kr";
            _itemUnits[_itemCount] = units + " birim";
            _itemCount++;
        }

        /// <summary>
        /// Yalnızca ekran adı: veri dosyasındaki <c>displayName</c> pazar sıralamasında karşılaştırıldığı için
        /// değiştirilmez. Teklif, katalog varlığının adıyla Türkçeye eşlenir.
        /// </summary>
        private string GetOfferLabel(in CargoOffer offer)
        {
            if (offer.OfferId == VipOfferId)
            {
                return VipName;
            }

            int index = offer.OfferId - 1;
            if (index < 0 || index >= _offerSources.Length || _offerSources[index] == null)
            {
                return offer.Name;
            }

            return _offerSources[index].name switch
            {
                "Cargo_BioOrgans" => "Kriyo Doku Kapsülü",
                "Cargo_BioSeeds" => "Hidroponik Tohumlar",
                "Cargo_BioVaccine" => "Antiviral Serum",
                "Cargo_FreightAlloy" => "Titanyum Kirişler",
                "Cargo_FreightReactor" => "Reaktör Parçaları",
                "Cargo_FreightTools" => "Endüstri Dronları",
                "Cargo_PassengerEvac" => "Koloni Tahliyecileri",
                "Cargo_PassengerMedics" => "Revir Ekibi",
                _ => offer.Name,
            };
        }

        private static string GetRarityLabel(CargoRarity rarity) => rarity switch
        {
            CargoRarity.Rare => "Nadir",
            CargoRarity.Uncommon => "Az bulunur",
            _ => "Yaygın",
        };

        private static string GetCrisisLabel(ColonyCrisisTag tag) => tag switch
        {
            ColonyCrisisTag.OutbreakAlert => "Salgın Uyarısı",
            ColonyCrisisTag.ConstructionDrive => "İnşaat Seferberliği",
            ColonyCrisisTag.FuelShortage => "Yakıt Kıtlığı",
            ColonyCrisisTag.EvacuationOrder => "Tahliye Emri",
            _ => "-",
        };

        private bool CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep)
        {
            chain = chainController != null ? chainController.Chain : null;
            wallet = hudController != null ? hudController.Wallet : null;
            rep = hudController != null ? hudController.ReputationModel : null;

            if (hudController == null || hudController.IsGameOver || hudController.Plan == null || !hudController.Plan.IsDocked)
            {
                _statusMessage = "İşlem yalnızca istasyonda ve oyun aktifken yapılabilir.";
                return false;
            }

            return chain != null && wallet != null && rep != null;
        }

        private void RefreshCachedLabelsIfNeeded()
        {
            int credits = hudController.Credits;
            int repInt = Mathf.RoundToInt(hudController.Reputation);
            int fuelInt = shipController != null ? Mathf.RoundToInt(shipController.CurrentState.Fuel) : 0;
            int maxFuelInt = shipController != null ? Mathf.RoundToInt(shipController.CurrentState.MaxFuel) : 0;

            ShipChain chain = chainController != null ? chainController.Chain : null;
            int attachedCount = chain != null ? chain.AttachedCount : 0;
            int repairKits = chain != null ? chain.RepairKits : 0;
            int wagonHash = ComputeWagonStateHash(chain);

            if (!_cacheDirty
                && credits == _lastCredits
                && repInt == _lastRepInt
                && fuelInt == _lastFuelInt
                && maxFuelInt == _lastMaxFuelInt
                && attachedCount == _lastAttachedCount
                && repairKits == _lastRepairKits
                && wagonHash == _lastWagonStateHash)
            {
                return;
            }

            _cacheDirty = false;
            _marketDirty = true;
            _lastCredits = credits;
            _lastRepInt = repInt;
            _lastFuelInt = fuelInt;
            _lastMaxFuelInt = maxFuelInt;
            _lastAttachedCount = attachedCount;
            _lastRepairKits = repairKits;
            _lastWagonStateHash = wagonHash;

            ReputationModel rep = hudController.ReputationModel;
            float priceMult = rep != null ? rep.PriceMultiplier : 1f;

            _creditText = credits + " kr";
            _fuelText = fuelInt + " / " + maxFuelInt;
            _capacityText = attachedCount + " / " + ShipChain.MaxChainLength;
            int clampedKits = Mathf.Clamp(repairKits, 0, ShipChain.MaxRepairKits);
            _repairKitCardText = _repairKitCardTexts[clampedKits];
            _repairKitStockText = _repairKitStockTexts[clampedKits];
            _canBuyRepairKit = chain != null && repairKits < ShipChain.MaxRepairKits && credits >= ShipChain.RepairKitPrice;
            _repairKitBuyLabel = repairKits >= ShipChain.MaxRepairKits
                ? LabelRepairKitFull
                : credits < ShipChain.RepairKitPrice ? LabelRepairKitNoCredit : LabelRepairKitBuy;

            RefreshServiceLabels(chain, rep, credits);
            RefreshWagonRows(chain, rep);

            _buyButtonCount = 0;
            if (purchasableModules != null)
            {
                int limit = Mathf.Min(purchasableModules.Length, MaxPurchasableSlots);
                for (int i = 0; i < limit; i++)
                {
                    ModuleDefinition def = purchasableModules[i];
                    if (def == null || !Prices.TryGetBaseValue(def.Kind, out int baseVal))
                    {
                        continue;
                    }

                    int price = StationPriceList.ScalePrice(baseVal, priceMult);
                    bool hasRoom = chain != null && chain.HasRoomForModule;
                    _buyButtonDefs[_buyButtonCount] = def;
                    _canBuy[_buyButtonCount] = hasRoom && credits >= price;
                    _buyNames[_buyButtonCount] = GetKindLabel(def.Kind);
                    _buyPrices[_buyButtonCount] = hasRoom ? price + " kr" : price + " kr  (tren dolu)";
                    _buyCapacities[_buyButtonCount] = GetCapacityText(def);
                    _buyDescriptions[_buyButtonCount] = GetDescription(def.Kind);
                    _buyButtonCount++;
                }
            }
        }

        /// <summary>Yakıt, cephane ve onarım düğmeleri. Bakiye kısmi alıma yetiyorsa düğme ödenecek tutarı yazar. O(n).</summary>
        private void RefreshServiceLabels(ShipChain chain, ReputationModel rep, int credits)
        {
            _canRefuel = false;
            _canRefillAmmo = false;
            _canRepair = false;
            if (chain == null || rep == null)
            {
                return;
            }

            int fuelCost = shipController != null && shipController.Simulation != null
                ? StationServices.GetRefuelCost(shipController.Simulation, rep, Prices)
                : 0;
            _canRefuel = fuelCost > 0 && credits > 0;
            _refuelLabel = fuelCost <= 0 ? "Yakıt Dolu"
                : credits <= 0 || credits >= fuelCost ? "Yakıt Doldur  " + fuelCost + " kr"
                : "Kısmi Yakıt  " + credits + " kr";

            int ammoCost = StationServices.GetAmmoRefillCost(chain, rep);
            _canRefillAmmo = ammoCost > 0 && credits >= Mathf.CeilToInt(rep.PriceMultiplier);
            _ammoLabel = ammoCost <= 0 ? "Cephane Dolu"
                : !_canRefillAmmo || credits >= ammoCost ? "Cephane Doldur  " + ammoCost + " kr"
                : "Kısmi Cephane  " + credits + " kr";

            int broken = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.HealthStage == ModuleHealthStage.Malfunctioning)
                {
                    broken++;
                }
            }

            int each = StationPriceList.ScalePrice(Prices.RepairPricePerModule, rep.PriceMultiplier);
            _canRepair = broken > 0 && credits >= each;
            int affordable = each > 0 ? Mathf.Min(broken, credits / each) : broken;
            _repairLabel = broken == 0 ? "Onarım Gerekmiyor"
                : affordable == 0 || affordable == broken ? "Tümünü Onar  " + (broken * each) + " kr"
                : "Onar " + affordable + "/" + broken + "  " + (affordable * each) + " kr";
        }

        private void RefreshWagonRows(ShipChain chain, ReputationModel rep)
        {
            _wagonRowCount = 0;
            if (chain == null || chain.Attached.Head == null)
            {
                return;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null && _wagonRowCount < _wagonNodes.Length; n = n.Next)
            {
                int i = _wagonRowCount;
                ShipModuleState state = n.Value;
                Prices.TryGetBaseValue(state.Kind, out int baseValue);
                int sellValue = (int)((long)baseValue * ShipChain.SellRatePercent / 100L);
                int scrapValue = (int)((long)baseValue * ShipChain.ScrapRatePercent / 100L);

                bool passengersAboard = state.Kind == ModuleKind.Passenger && state.HasPayload && !state.IsCriticalLost;
                bool intact = IsIntact(in state);

                _wagonNodes[i] = n;
                _wagonNames[i] = (i + 1) + ". " + GetKindLabel(state.Kind);
                _wagonHealth[i] = "%" + Mathf.RoundToInt(state.IntegrityRatio * 100f)
                    + (state.HealthStage == ModuleHealthStage.Malfunctioning ? "  (arızalı)" : string.Empty);
                _wagonDamaged[i] = !intact;

                string load = state.CargoCapacity > 0 ? state.CurrentLoad + " / " + state.CargoCapacity : "-";
                if (passengersAboard)
                {
                    load += "  (yolcu var)";
                }
                else if (state.IsSpoiled)
                {
                    load += "  (bozuk)";
                }
                else if (state.HealthStage == ModuleHealthStage.Malfunctioning)
                {
                    load += "  (arızalı)";
                }

                _wagonLoads[i] = load;
                RefreshCargoTarget(i, in state, rep);
                _canSell[i] = intact;
                _sellLabels[i] = "Sat  +" + sellValue + " kr";
                _scrapLabels[i] = "Hurda  +" + scrapValue + " kr";
                _sellConfirmLabels[i] = "Onayla  +" + sellValue + " kr";
                _scrapConfirmLabels[i] = "Onayla  +" + scrapValue + " kr";
                _wagonRowCount++;
            }
        }

        private static bool IsIntact(in ShipModuleState state) =>
            state.HealthStage == ModuleHealthStage.Active && !state.IsSpoiled && !state.IsCriticalLost;

        /// <summary>Yüklü vagonun hedef satırı ve "burada bırak" düğmesi; yüksüzse satır gizlenir. O(1).</summary>
        private void RefreshCargoTarget(int i, in ShipModuleState state, ReputationModel rep)
        {
            _wagonTargets[i] = null;
            if (!state.HasPayload || state.IsUninspectedDerelict || rep == null)
            {
                return;
            }

            int station = hudController.Plan.StartNodeId;
            int pay = TripEconomy.GetDropPay(in state, station, rep);
            TripEconomy.EstimateWagon(in state, out float reward, out _);
            string target = state.CargoDestinationId == 0 ? "her istasyon" : hudController.GetStationName(state.CargoDestinationId);
            _wagonTargets[i] = "Hedef: " + target + "   Ücret: " + Mathf.RoundToInt(rep.CalculateReward(reward)) + " kr";
            _dropLabels[i] = pay > 0
                ? "Burada bırak (%40)  +" + pay + " kr"
                : "Burada bırak  0 kr";
            _dropConfirmLabels[i] = "Onayla  +" + pay + " kr";
        }

        private static int ComputeWagonStateHash(ShipChain chain)
        {
            if (chain == null || chain.Attached.Head == null)
            {
                return 0;
            }

            unchecked
            {
                int hash = 17;
                for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
                {
                    hash = (hash * 31) + n.Value.ModuleId;
                    hash = (hash * 31) + (int)n.Value.Kind;
                    hash = (hash * 31) + Mathf.RoundToInt(n.Value.Integrity);
                    hash = (hash * 31) + n.Value.CurrentLoad;
                    hash = (hash * 31) + (int)n.Value.HealthStage;
                    hash = (hash * 31) + n.Value.ShotsFired;
                    hash = (hash * 31) + n.Value.CargoDestinationId;
                    hash = (hash * 31) + Mathf.RoundToInt(n.Value.CargoValue);
                    hash = (hash * 31) + (n.Value.IsSpoiled ? 1 : 0) + (n.Value.IsCriticalLost ? 2 : 0);
                }

                return hash;
            }
        }

        private string FormatBuyStatus(StationServiceStatus status, string name, int spent)
        {
            switch (status)
            {
                case StationServiceStatus.Success:
                    _sb.Clear();
                    _sb.Append(name).Append(" satın alındı (-").Append(spent).Append(" kr).");
                    return _sb.ToString();
                case StationServiceStatus.ChainFull:
                    return "Tren dolu (en fazla 12 vagon): yeni vagon alınamadı.";
                case StationServiceStatus.InsufficientCredits:
                    return "Yetersiz kredi: vagon satın alınamadı.";
                case StationServiceStatus.NotDocked:
                    return "Vagon alımı yalnızca istasyonda yapılabilir.";
                default:
                    return "Geçersiz vagon seçimi.";
            }
        }

        private string FormatRefuelStatus(StationServiceStatus status, float added, int spent)
        {
            switch (status)
            {
                case StationServiceStatus.Success:
                    _sb.Clear();
                    _sb.Append("Depo tamamen dolduruldu (+").Append(Mathf.RoundToInt(added)).Append(" yakıt, -").Append(spent).Append(" kr).");
                    return _sb.ToString();
                case StationServiceStatus.Partial:
                    _sb.Clear();
                    _sb.Append("Kısmi yakıt ikmali (+").Append(Mathf.RoundToInt(added)).Append(" yakıt, -").Append(spent).Append(" kr).");
                    return _sb.ToString();
                case StationServiceStatus.NothingToDo:
                    return "Yakıt deposu zaten dolu.";
                case StationServiceStatus.InsufficientCredits:
                    return "Yakıt ikmali için yetersiz kredi.";
                default:
                    return "Yakıt ikmali yalnızca istasyonda yapılabilir.";
            }
        }

        private string FormatRepairStatus(StationServiceStatus status, int repaired, int spent)
        {
            switch (status)
            {
                case StationServiceStatus.Success:
                    _sb.Clear();
                    _sb.Append(repaired).Append(" arızalı vagon onarıldı (-").Append(spent).Append(" kr).");
                    return _sb.ToString();
                case StationServiceStatus.Partial:
                    _sb.Clear();
                    _sb.Append("Kısmi onarım: ").Append(repaired).Append(" vagon onarıldı (-").Append(spent).Append(" kr).");
                    return _sb.ToString();
                case StationServiceStatus.NothingToDo:
                    return "Arızalı (<= %30) vagon bulunmuyor.";
                case StationServiceStatus.InsufficientCredits:
                    return "Onarım için yetersiz kredi.";
                default:
                    return "Onarım yalnızca istasyonda yapılabilir.";
            }
        }

        private string FormatTradeStatus(StationServiceStatus status, ModuleTradeResult tradeResult, bool isScrap, int earned)
        {
            if (status == StationServiceStatus.Success)
            {
                _sb.Clear();
                _sb.Append(isScrap ? "Vagon hurdaya ayrıldı (+" : "Vagon satıldı (+").Append(earned).Append(" kr).");
                return _sb.ToString();
            }

            if (status == StationServiceStatus.NotDocked)
            {
                return "Sat/Hurda yalnızca istasyonda yapılabilir.";
            }

            switch (tradeResult)
            {
                case ModuleTradeResult.NotIntact:
                    return "Hasarlı/bozuk vagon satılamaz; Hurda kullanın.";
                case ModuleTradeResult.PassengersAboard:
                    return "İçinde yolcu bulunan vagon çıkarılamaz.";
                case ModuleTradeResult.HullNotTradable:
                    return "Kokpit satılamaz veya hurdaya ayrılamaz.";
                default:
                    return "Vagon işleme alınamadı.";
            }
        }

        private static string GetKindLabel(ModuleKind kind) => kind switch
        {
            ModuleKind.BioCargo => "Biyo Kargo",
            ModuleKind.Passenger => "Yolcu",
            ModuleKind.Freight => "Yük",
            ModuleKind.Turret => "Taret",
            ModuleKind.FuelCryo => "Yakıt / Kriyo",
            ModuleKind.Thruster => "İtici",
            _ => "Kokpit",
        };
    }
}
