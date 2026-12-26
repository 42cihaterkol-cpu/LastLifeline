using System.Text;
using UnityEngine;
using Game.Collections;
using Game.Simulation;
using static Game.Runtime.UiPainter;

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
        private const int MaxMarketOffers = StationMarket.MaxOffers;
        private const int VipOfferId = StationMarket.VipOfferId;
        private const string VipName = "VIP Vali";
        private const string VipCargoKey = "Cargo_PassengerDiplomats";

        private const string LabelAutoLoad = "Otomatik Yükle";
        private const string LabelClose = "Kapat (T / ESC)";
        private const string LabelNoOffers = "Pazarda teklif bulunmuyor.";
        private const string IdleMessage = "İşlem seçin.";
        private const string PromptSell = "Satmak için aynı düğmeye tekrar tıkla.";
        private const string PromptDrop = "Yükü burada bırakmak için aynı düğmeye tekrar tıkla.";
        private const string PromptScrap = "Hurdaya ayırmak için aynı düğmeye tekrar tıkla.";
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

        private GUIStyle _titleStyle;
        private GUIStyle _cardValueStyle;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _smallStyleCentered;
        private GUIStyle _buttonStyle;
        private GUIStyle _cardNoteStyle;

        private StationContractBook _contractBook;
        private StationMarket _market;
        private CargoOffer _vipCargo;
        private StationPrices[] _pricesByStation;
        private GreedyCargoLoader _greedyLoader;
        private readonly string[,] _marketCells = new string[MaxMarketOffers, ColumnCount];
        private readonly string[] _marketBuyLabels = new string[MaxMarketOffers];
        private readonly bool[] _marketCanBuy = new bool[MaxMarketOffers];
        private readonly int[] _marketOfferIds = new int[MaxMarketOffers];
        private readonly CargoDefinition[] _offerSources = new CargoDefinition[MaxMarketOffers];
        private readonly Texture2D[] _offerIcons = new Texture2D[MaxMarketOffers];
        private readonly Texture2D[] _marketIcons = new Texture2D[MaxMarketOffers];
        private readonly CargoOffer[] _loadedOffers = new CargoOffer[MaxMarketOffers];

        // Vagon şeridi: -1 = TÜMÜ, diğerleri vagonun ModuleId'si
        private readonly Texture2D[] _silhouettes = new Texture2D[7];
        private readonly string[] _stripNumbers = new string[ShipChain.MaxChainLength];
        private readonly string[] _stripLoads = new string[ShipChain.MaxChainLength];
        private int _selectedModuleId = AllWagons;
        private int _selectedRow = -1;
        private string _stripAllText = string.Empty;

        // Vagonlardaki yük kalemleri; ad ve ikon yalnızca ekranda göstermek için iliştirilir
        private readonly CargoManifest<CargoLabel> _manifest = new CargoManifest<CargoLabel>(MaxHeldCargo);
        private readonly CargoLabel[] _loadedLabels = new CargoLabel[MaxMarketOffers];

        private readonly string[] _itemNames = new string[MaxHeldCargo + 1];
        private readonly string[] _itemRewards = new string[MaxHeldCargo + 1];
        private readonly string[] _itemUnits = new string[MaxHeldCargo + 1];
        private readonly Texture2D[] _itemIcons = new Texture2D[MaxHeldCargo + 1];
        private int _itemCount;
        private string _itemTarget = string.Empty;

        private string _marketHint = string.Empty;
        private int _marketRowCount;
        private bool _marketDirty = true;
        private bool _wasDockedForMarket;
        private StationTab _activeTab;
        private readonly DockMenuScreen _dockMenu = new DockMenuScreen();
        private readonly StationRail _rail = new StationRail();
        private readonly WagonPanelTexts _wagonTexts = new WagonPanelTexts();
        private readonly ConfirmTimer _confirm = new ConfirmTimer();
        private readonly SellAskWindow _sellAsk = new SellAskWindow();
        private WagonPanel _wagonPanel;

        private readonly StringBuilder _sb = new StringBuilder(160);
        private string _statusMessage = IdleMessage;

        private bool _cacheDirty = true;
        private Vector2 _marketScrollPos;
        private int _lastCredits = -1;
        private int _lastRepInt = -1;
        private int _lastFuelInt = -1;
        private int _lastMaxFuelInt = -1;
        private int _lastAttachedCount = -1;
        private int _lastRepairKits = -1;
        private int _lastWagonStateHash;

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

            _market = dockController != null
                ? new StationMarket(dockController.Queue, dockController.EnqueueGroup, dockController.EnqueueVip)
                : new StationMarket();
            _greedyLoader = new GreedyCargoLoader(MaxMarketOffers);

            for (int i = 0; i < _silhouettes.Length; i++)
            {
                _silhouettes[i] = Resources.Load<Texture2D>("Hud/Silhouette_" + (ModuleKind)i);
            }

            _wagonPanel = new WagonPanel(_wagonTexts, _confirm, _silhouettes);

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
            _market.HandleBoarded(ticket.Id);
            _marketDirty = true;
        }

        /// <summary>Sabrı dolan grubu pazardan çıkarır; sıra arkasındakine geçer. O(k).</summary>
        private void HandlePassengerCanceled(PassengerTicket ticket)
        {
            if (_market.HandleCanceled(ticket.Id, out CargoOffer offer))
            {
                _statusMessage = GetOfferLabel(in offer) + " beklemekten vazgeçti.";
            }

            _marketDirty = true;
        }

        private void Start()
        {
            CargoDefinition vip = FindCargo(VipCargoKey);
            _offerSources[VipOfferId - 1] = vip;
            _vipCargo = vip != null ? vip.ToOffer(VipOfferId) : default;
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
            if (events == null || _offerSources[VipOfferId - 1] == null)
            {
                return;
            }

            if (_market.SyncVip(
                events.IsVipWaiting, events.VipStationId, events.VipDestinationId, VipName, hudController.Rules.VipRewardFactor,
                in _vipCargo))
            {
                _marketDirty = true;
            }
        }

        private void OnGUI()
        {
            if (!IsStationScreenVisible())
            {
                ClearConfirm();
                _sellAsk.Close();
                if (IsDockMenuVisible())
                {
                    EnsureStyles();
                    HandleDockAction(_dockMenu.Draw(hudController.GoalText));
                }

                DrawRailOnRouteScreen();
                return;
            }

            EnsureStyles();
            RefreshCachedLabelsIfNeeded();
            RefreshMarketLabelsIfNeeded();

            if (_confirm.HasExpired(Time.unscaledTime))
            {
                ClearConfirm();
            }

            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            float scale = StationRail.ScaleFor(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -10; // Uçuş HUD'unun üstünde çizilir ve tıklamayı önce alır.

            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            float h = Mathf.Min(960f, screenHeight - 40f);
            const float w = StationRail.PanelWidth;
            var panel = new Rect(StationRail.PanelLeft(screenWidth), (screenHeight - h) * 0.5f, w, h);

            // Satış / hurda sorusu açıkken alttaki hiçbir düğme tıklanamaz
            bool asking = _sellAsk.IsOpen;
            GUI.enabled = !asking;

            Panel(panel);

            float x = panel.x + 28f;
            float y = panel.y + 14f;
            float contentW = w - 48f;

            Text(new Rect(x, y, contentW, 40f), StationRail.Title(_activeTab), _titleStyle, Turquoise);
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
            if (_activeTab == StationTab.Wagons)
            {
                HandleWagonAction(_wagonPanel.Draw(x, y, contentW, footerY - 8f, out int index), index);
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
            HandleDockAction(_rail.Draw(screenWidth, _activeTab));

            GUI.enabled = true;
            if (asking)
            {
                HandleSellAnswer(_sellAsk.Draw(screenWidth, screenHeight, panel));
            }

            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
        }

        /// <summary>Vagon panelinde basılan düğmenin işini yapar; panel çizildikten hemen sonra çağrılır.</summary>
        /// <param name="action">Basılan düğme.</param>
        /// <param name="index">Vagon satırı veya satın alma kartı.</param>
        private void HandleWagonAction(WagonAction action, int index)
        {
            switch (action)
            {
                case WagonAction.TacticalSort:
                    ExecuteTacticalSort();
                    break;
                case WagonAction.Reverse:
                    ExecuteReverse();
                    break;
                case WagonAction.Refuel:
                    ExecuteRefuel();
                    break;
                case WagonAction.RefillAmmo:
                    ExecuteRefillAmmo();
                    break;
                case WagonAction.RepairAll:
                    ExecuteRepairAll();
                    break;
                case WagonAction.MoveForward:
                case WagonAction.MoveBack:
                    ExecuteMove(_wagonTexts.GetRow(index).Node, action == WagonAction.MoveForward);
                    break;
                case WagonAction.Sell:
                case WagonAction.Scrap:
                    PressTrade(in _wagonTexts.GetRow(index), action == WagonAction.Scrap);
                    break;
                case WagonAction.Buy:
                    _confirm.Clear();
                    ExecuteBuy(_wagonTexts.GetCard(index).Definition, index + 1);
                    break;
            }
        }

        /// <summary>Boş vagonda ikinci tıklamayı bekler, yüklü vagonda soru penceresini açar.</summary>
        private void PressTrade(in WagonRow row, bool scrap)
        {
            ref readonly ShipModuleState wagon = ref row.Node.Value;
            switch (_confirm.PressTrade(
                wagon.ModuleId, scrap ? ConfirmKind.Scrap : ConfirmKind.Sell, wagon.HasPayload, Time.unscaledTime))
            {
                case ConfirmStep.Ask:
                    ClearConfirm();
                    _sellAsk.Open(row.Name, in wagon, _manifest, scrap);
                    break;
                case ConfirmStep.Execute:
                    ExecuteTrade(row.Node, scrap);
                    break;
                case ConfirmStep.Wait:
                    _statusMessage = scrap ? PromptScrap : PromptSell;
                    break;
            }
        }

        private void HandleSellAnswer(SellAskAnswer answer)
        {
            if (answer == SellAskAnswer.None)
            {
                return;
            }

            ShipChain chain = chainController != null ? chainController.Chain : null;
            DLNode<ShipModuleState> wagon = chain != null ? FindWagon(chain, _sellAsk.ModuleId) : null;
            _sellAsk.Close();
            if (answer == SellAskAnswer.Confirm)
            {
                ExecuteTrade(wagon, _sellAsk.IsScrap);
            }
        }

        /// <summary><c>ESC</c> için: açık satış / hurda sorusunu kapatır. Soru yoksa <c>false</c>. O(1), 0 GC.</summary>
        public bool TryCancelSellAsk()
        {
            bool wasOpen = _sellAsk.IsOpen;
            _sellAsk.Close();
            return wasOpen;
        }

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
            float scale = StationRail.ScaleFor(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -10;
            HandleDockAction(_rail.Draw(Screen.width / scale, StationTab.Route));
            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
        }

        /// <summary>Giriş ve yan düğmelerin işini yapar. O(k), 0 GC.</summary>
        private void HandleDockAction(DockAction action)
        {
            switch (action)
            {
                case DockAction.OpenMarket:
                    OpenStationPanel(StationTab.Market);
                    break;
                case DockAction.OpenWagons:
                    OpenStationPanel(StationTab.Wagons);
                    break;
                case DockAction.OpenRoute:
                    ClearConfirm();
                    hudController.ShowDockScreen(GameScreen.StarMapEditor);
                    break;
                case DockAction.ToggleRoute:
                    hudController.ToggleStarMapScreen();
                    break;
                case DockAction.OpenLeaderboard:
                    hudController.OpenLeaderboard();
                    break;
            }
        }

        /// <summary>Kenetliyken ve hiçbir menü açık değilken <c>true</c>. O(1), 0 GC.</summary>
        private bool IsDockMenuVisible()
        {
            if (hudController == null || hudController.IsGameOver
                || hudController.Plan == null || !hudController.Plan.IsDocked || hudController.ScreenStack == null)
            {
                return false;
            }

            return !hudController.ScreenStack.TryPeek(out GameScreen top) || top == GameScreen.FlightHud;
        }

        private void OpenStationPanel(StationTab tab)
        {
            if (_activeTab != tab)
            {
                // Diğer panelin onayı ve mesajı bu panele taşınmaz
                ClearConfirm();
                _statusMessage = IdleMessage;
                _activeTab = tab;
            }

            hudController.ShowDockScreen(GameScreen.Station);
        }

        private void OnDestroy()
        {
            _dockMenu.Release();
        }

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
                bool selected = sortable && _market.SortColumn == ColumnAt(c);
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
                    : CarriesCargo(_wagonTexts.GetRow(wagon).Node.Value.Kind) ? LabelNoOffersForWagon : LabelNoCargoWagon;
                Text(new Rect(14f, rowY + 4f, innerWidth - 28f, 36f), empty, _textStyle, Muted);
            }

            for (int i = 0; i < _marketRowCount; i++)
            {
                Fill(new Rect(0f, rowY, innerWidth, MarketRowHeight - 4f), Row);
                Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), _marketIcons[i], Color.white);
                float tx = 0f;
                bool isVip = _marketOfferIds[i] == VipOfferId;
                PassengerTicket ticket = isVip ? null : _market.GetTicket(_marketOfferIds[i]);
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

            for (int i = 0; i < _wagonTexts.RowCount; i++)
            {
                ref readonly WagonRow row = ref _wagonTexts.GetRow(i);
                var rect = new Rect(x + ((i + 1) * (cellW + StripGap)), y, cellW, StripHeight);
                if (StripCell(rect, i == _selectedRow))
                {
                    SelectWagon(row.Node.Value.ModuleId);
                }

                Color health = row.IsDamaged ? Warning : Turquoise;
                float imageW = cellW - 14f;
                int kind = (int)row.Node.Value.Kind;
                Icon(new Rect(rect.x + 7f, rect.y + 18f, imageW, imageW * 0.5f),
                    kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null,
                    row.IsDamaged ? Warning : OffWhite);
                Text(new Rect(rect.x + 8f, rect.y + 5f, 30f, 20f), _stripNumbers[i], _smallStyle, Muted);

                var track = new Rect(rect.x + 8f, rect.y + 70f, cellW - 16f, 7f);
                Fill(track, Navy);
                Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(row.Node.Value.IntegrityRatio), track.height), health);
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

            ref readonly WagonRow row = ref _wagonTexts.GetRow(wagon);
            bool hasCargo = row.Target != null;
            Fill(new Rect(0f, rowY, innerWidth, 48f), Slate);
            Text(new Rect(14f, rowY + 6f, 170f, 36f), row.Name, _textStyle, OffWhite);
            Text(new Rect(190f, rowY + 6f, 210f, 36f), row.Load, _textStyle, row.IsDamaged ? Warning : OffWhite);
            Text(new Rect(410f, rowY + 6f, innerWidth - 410f - 356f, 36f),
                hasCargo ? row.Target : LabelWagonEmpty, _textStyle, hasCargo ? Turquoise : Muted);

            if (hasCargo)
            {
                bool armed = _confirm.IsArmed(row.Node.Value.ModuleId, ConfirmKind.Drop);
                var dropRect = new Rect(innerWidth - 346f, rowY + 5f, 340f, 38f);
                if (Button(dropRect, armed ? row.DropConfirmLabel : row.DropLabel, true, armed ? WagonPanel.Danger : Row))
                {
                    if (_confirm.Press(row.Node.Value.ModuleId, ConfirmKind.Drop, Time.unscaledTime) == ConfirmStep.Execute)
                    {
                        ExecuteDrop(row.Node);
                    }
                    else
                    {
                        _statusMessage = PromptDrop;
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

        /// <summary>Bekleyen satış onayını iptal eder; yalnızca "tekrar tıkla" mesajını siler, diğer mesajlara dokunmaz. O(1).</summary>
        private void ClearConfirm()
        {
            _confirm.Clear();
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
            _titleStyle = new GUIStyle(_textStyle) { fontSize = 30, fontStyle = FontStyle.Bold };
            var titleCentered = new GUIStyle(_titleStyle) { alignment = TextAnchor.MiddleCenter };
            _cardValueStyle = new GUIStyle(_textStyle) { fontSize = 34, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(_textStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
            _cardNoteStyle = new GUIStyle(_textStyle) { fontSize = 16 };
            _smallStyleCentered = new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleCenter };
            _buttonStyle = new GUIStyle(_textStyle) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _dockMenu.SetStyles(titleCentered, _smallStyleCentered, _buttonStyle);
            _rail.SetStyles(_buttonStyle);
            _wagonPanel.SetStyles(_textStyle, _smallStyle, _cardNoteStyle, _buttonStyle);
            _sellAsk.SetStyles(_titleStyle, new GUIStyle(_textStyle) { wordWrap = true }, _buttonStyle);
        }

        private bool Button(Rect rect, string label, bool enabled, Color background)
            => UiPainter.Button(rect, label, enabled, background, _buttonStyle);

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
            _statusMessage = WagonMessages.TacticalOrder(unprotected);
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
                _statusMessage = WagonMessages.Move(towardFront);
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

            _statusMessage = WagonMessages.Refuel(status, added, spent);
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

            _statusMessage = WagonMessages.Ammo(status, rounds, spent);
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

            _statusMessage = WagonMessages.Repair(status, repaired, spent);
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

            _statusMessage = WagonMessages.Buy(status, WagonPanelTexts.KindLabel(definition.Kind), spent);
            _cacheDirty = true;
        }

        /// <summary>Onaylanmış satışı veya hurdayı yapar. O(n).</summary>
        private void ExecuteTrade(DLNode<ShipModuleState> node, bool scrap)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out _))
            {
                return;
            }

            bool isDocked = hudController.Plan.IsDocked;
            int earned;
            ModuleTradeResult result;
            StationServiceStatus status = scrap
                ? StationServices.ScrapConfirmed(isDocked, wallet, chain, node, out earned, out result, Prices)
                : StationServices.SellConfirmed(isDocked, wallet, chain, node, out earned, out result, Prices);

            if (status == StationServiceStatus.Success && earned > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _statusMessage = WagonMessages.Trade(status, result, scrap, earned);
            _cacheDirty = true;
        }

        private void ClearPlatform()
        {
            _market.ClearTickets();
            if (dockController != null)
            {
                dockController.ClearPlatform();
            }
        }

        private void RefreshMarketForDock()
        {
            if (_market == null)
            {
                return;
            }

            _cacheDirty = true; // fiyatlar istasyona göre değişebilir
            int station = hudController.Plan.StartNodeId;
            _market.Open(station);
            ClearPlatform();
            int count = Mathf.Min(_contractBook.GetCount(station), VipOfferId - 1);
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

                _market.AddContract(in contract, source.ToOffer(i + 1));
            }

            _marketHint = station == StationContracts.VegaColony ? "Yük almak bedava. Vega yolcuları +%25 öder; hedef dışı istasyon %40."
                : station == StationContracts.HeliosBioLab ? "Yük almak bedava. Helios biyo yükü +%25 öder; hedef dışı istasyon %40."
                : "Yük almak bedava. Hedefte tam ücret, başka istasyonda %40.";

            _market.Sort();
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

            _market.SelectSortColumn(column);
            _marketDirty = true;
        }

        private void ExecuteAutoLoad()
        {
            if (!CanExecuteStationAction(out ShipChain chain, out _, out _))
            {
                return;
            }

            _manifest.BeginLoading(chain);
            GreedyLoadResult result = _greedyLoader.AutoLoad(chain, _market.Board, _loadedOffers, Platform);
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
                || !_market.Board.TryGetOffer(offerId, out CargoOffer offer))
            {
                return;
            }

            _manifest.BeginLoading(chain);
            DLNode<ShipModuleState> wagon = FindWagon(chain, _selectedModuleId);
            CargoFit fit = wagon != null
                ? GreedyCargoLoader.LoadOfferInto(chain, wagon, _market.Board, offerId, Platform)
                : GreedyCargoLoader.LoadOffer(chain, _market.Board, offerId, Platform);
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

        /// <summary>Yüklenen tekliflerin adını ve ikonunu ekleyip kayda geçirir. O(k × n), 0 GC.</summary>
        private void RecordLoadedOffers(ShipChain chain, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int source = _loadedOffers[i].OfferId - 1;
                _loadedLabels[i] = new CargoLabel
                {
                    Name = GetOfferLabel(in _loadedOffers[i]),
                    Icon = source >= 0 && source < _offerIcons.Length ? _offerIcons[source] : null,
                };
            }

            _manifest.EndLoading(chain, _loadedOffers, _loadedLabels, count);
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
            if (!_marketDirty || _market == null)
            {
                return;
            }

            _marketDirty = false;
            ShipChain chain = chainController != null ? chainController.Chain : null;
            RefreshStrip(chain);
            RefreshItems(chain);

            bool filtered = _selectedRow >= 0;
            _marketRowCount = 0;
            for (int row = 0; row < _market.Board.Count; row++)
            {
                CargoOffer offer = _market.GetRow(row);
                if (filtered && offer.RequiredModuleKind != _wagonTexts.GetRow(_selectedRow).Node.Value.Kind)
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
                _marketCells[i, 7] = WagonPanelTexts.KindLabel(offer.RequiredModuleKind) + " x" + offer.Volume;

                CargoFit fit = !GreedyCargoLoader.IsAtFront(in offer, Platform) ? CargoFit.Waiting
                    : filtered ? GreedyCargoLoader.CheckWagonFit(in _wagonTexts.GetRow(_selectedRow).Node.Value, in offer)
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
            for (int i = 0; i < _wagonTexts.RowCount; i++)
            {
                ref readonly ShipModuleState state = ref _wagonTexts.GetRow(i).Node.Value;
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

            _stripAllText = _market.Board.Count + " yük";
        }

        /// <summary>Seçili vagondaki yük kalemlerini yazar; adı bilinmeyen kısım tek satırda toplanır. O(k).</summary>
        private void RefreshItems(ShipChain chain)
        {
            _itemCount = 0;
            _manifest.Prune(chain);
            if (_selectedRow < 0)
            {
                return;
            }

            ref readonly ShipModuleState state = ref _wagonTexts.GetRow(_selectedRow).Node.Value;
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
            for (int i = 0; i < _manifest.Count; i++)
            {
                if (_manifest[i].ModuleId != state.ModuleId)
                {
                    continue;
                }

                AddItem(_manifest[i].Label.Name, _manifest[i].Label.Icon, _manifest[i].Value * rate, _manifest[i].Volume);
                restValue -= _manifest[i].Value;
                restUnits -= _manifest[i].Volume;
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

            _creditText = credits + " kr";
            _fuelText = fuelInt + " / " + maxFuelInt;
            _capacityText = attachedCount + " / " + ShipChain.MaxChainLength;
            int clampedKits = Mathf.Clamp(repairKits, 0, ShipChain.MaxRepairKits);
            _repairKitCardText = _repairKitCardTexts[clampedKits];
            _repairKitStockText = _repairKitStockTexts[clampedKits];
            StationServiceStatus kit = StationServices.CheckBuyRepairKit(repairKits, credits);
            _canBuyRepairKit = chain != null && kit == StationServiceStatus.Success;
            _repairKitBuyLabel = kit == StationServiceStatus.NothingToDo ? LabelRepairKitFull
                : kit == StationServiceStatus.InsufficientCredits ? LabelRepairKitNoCredit
                : LabelRepairKitBuy;

            ShipFlightSimulation flight = shipController != null ? shipController.Simulation : null;
            _wagonTexts.RefreshServices(chain, flight, credits, rep, Prices);
            _wagonTexts.RefreshRows(chain, rep, Prices, hudController.Map, hudController.Plan.StartNodeId);
            _wagonTexts.RefreshCards(purchasableModules, chain, credits, rep, Prices);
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
    }
}
