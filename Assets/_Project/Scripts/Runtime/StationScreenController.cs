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
        private const string VipCargoKey = "Cargo_PassengerDiplomats";

        private const string LabelClose = "Kapat (T / ESC)";
        private const string IdleMessage = "İşlem seçin.";
        private const string PromptSell = "Satmak için aynı düğmeye tekrar tıkla.";
        private const string PromptDrop = "Yükü burada bırakmak için aynı düğmeye tekrar tıkla.";
        private const string PromptScrap = "Hurdaya ayırmak için aynı düğmeye tekrar tıkla.";
        private const int MaxHeldCargo = 96;
        private const string RepairKitIconPath = "Icons/Cargo_FreightRepairKit";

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
        private string[] _repairKitCardTexts;

        private GUIStyle _titleStyle;
        private GUIStyle _cardValueStyle;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _cardNoteStyle;

        private StationContractBook _contractBook;
        private StationMarket _market;
        private CargoOffer _vipCargo;
        private StationPrices[] _pricesByStation;

        private readonly Texture2D[] _silhouettes = new Texture2D[7];

        private bool _marketDirty = true;
        private bool _wasDockedForMarket;
        private StationTab _activeTab;
        private readonly StationRail _rail = new StationRail();
        private readonly ConfirmTimer _confirm = new ConfirmTimer();
        private readonly SellAskWindow _sellAsk = new SellAskWindow();
        private readonly OfferLabels _offerLabels = new OfferLabels();
        private WagonPanelTexts _wagonTexts;
        private WagonPanel _wagonPanel;
        private RepairFlash _repairFlash;
        private MarketActions _marketActions;
        private MarketPanelTexts _marketTexts;
        private MarketPanel _marketPanel;

        private string _statusMessage = IdleMessage;

        private bool _cacheDirty = true;
        private int _lastCredits = -1;
        private int _lastRepInt = -1;
        private int _lastFuelInt = -1;
        private int _lastMaxFuelInt = -1;
        private int _lastAttachedCount = -1;
        private int _lastRepairKits = -1;
        private int _lastWagonStateHash;

        /// <summary>Haritanın istasyonlarını bağlı asset'lerden kurar. HUD, <c>Awake</c> içinde bir kez çağırır. O(istasyon).</summary>
        public StarNode[] BuildMapNodes() => StationDefinition.BuildNodes(stations);

        /// <summary>Oyuna kilitli başlayan istasyonlar, haritadaki sırayla. HUD bir kez çağırır. O(istasyon).</summary>
        public bool[] BuildLocks() => StationDefinition.BuildLocks(stations);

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

            if (dockController != null)
            {
                dockController.Patience = hudController.Rules.PassengerPatience;
            }

            _market = dockController != null
                ? new StationMarket(dockController.Queue, dockController.EnqueueGroup, dockController.EnqueueVip, hudController.Economy)
                : new StationMarket(economy: hudController.Economy);

            for (int i = 0; i < _silhouettes.Length; i++)
            {
                _silhouettes[i] = Resources.Load<Texture2D>("Hud/Silhouette_" + (ModuleKind)i);
            }

            _wagonTexts = new WagonPanelTexts(hudController.Economy);
            RepairShowTuning show = hudController.Rules.RepairShow;
            _repairFlash = new RepairFlash(ShipChain.MaxChainLength, show.RowFlashSeconds, show.RowFlashBlinks);
            _wagonPanel = new WagonPanel(_wagonTexts, _confirm, _silhouettes, _repairFlash);
            var cargo = new CargoManifest<CargoLabel>(MaxHeldCargo);
            _marketActions = new MarketActions(_market, _offerLabels, cargo, Platform, hudController.Tracks);
            _marketTexts = new MarketPanelTexts(
                _market, _offerLabels, cargo, MaxHeldCargo, _wagonTexts, Platform, _silhouettes, hudController.Economy,
                hudController.Tracks, hudController.Rules.Wagons.MaxRepairKits);
            _marketPanel = new MarketPanel(_marketTexts, _wagonTexts, _market, _confirm, _silhouettes,
                Resources.Load<Texture2D>(RepairKitIconPath), SecondsText);

            int maxKits = hudController.Rules.Wagons.MaxRepairKits;
            _repairKitCardTexts = new string[maxKits + 1];
            for (int i = 0; i < _repairKitCardTexts.Length; i++)
            {
                _repairKitCardTexts[i] = i + " / " + maxKits;
            }

            _repairKitCardText = _repairKitCardTexts[0];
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
                _statusMessage = _offerLabels.NameOf(in offer) + " beklemekten vazgeçti.";
            }

            _marketDirty = true;
        }

        /// <summary>Tek, toplu veya kitle yapılan her onarımda o vagonun satırını yakar. O(k), 0 GC.</summary>
        private void HandleModuleRepaired(DLNode<ShipModuleState> node)
            => _repairFlash.Show(node.Value.ModuleId, Time.unscaledTime);

        /// <summary>Onarılan satırın çerçevesinin şu anki parlaklığı (0..1). O(k), 0 GC.</summary>
        public float RowFlashOf(int moduleId) => _repairFlash.AlphaAt(moduleId, Time.unscaledTime);

        private void OnDestroy()
        {
            if (chainController != null && chainController.Chain != null)
            {
                chainController.Chain.ModuleRepaired -= HandleModuleRepaired;
            }
        }

        private void Start()
        {
            if (chainController != null && chainController.Chain != null)
            {
                chainController.Chain.ModuleRepaired += HandleModuleRepaired;
            }

            CargoDefinition vip = FindCargo(VipCargoKey);
            _offerLabels.Set(StationMarket.VipOfferId, vip);
            _vipCargo = vip != null ? vip.ToOffer(StationMarket.VipOfferId) : default;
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
            if (isDocked != _wasDockedForMarket)
            {
                // Seferde peron bekler: aynı istasyona dönen oyuncu pazarı bıraktığı gibi bulur
                SetPlatformRunning(isDocked);
                if (isDocked)
                {
                    RefreshMarketForDock();
                }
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
            if (events == null || !_offerLabels.Has(StationMarket.VipOfferId))
            {
                return;
            }

            if (_market.SyncVip(
                events.IsVipWaiting, events.VipStationId, events.VipDestinationId, OfferLabels.VipName,
                hudController.Rules.VipRewardFactor, in _vipCargo))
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
                    HandleDockAction(_rail.Draw(null));
                }
                else if (IsRouteScreenVisible())
                {
                    HandleDockAction(_rail.Draw(StationTab.Route));
                }

                return;
            }

            EnsureStyles();
            RefreshCachedLabelsIfNeeded();
            if (_marketDirty)
            {
                _marketDirty = false;
                _marketTexts.Refresh(
                    chainController != null ? chainController.Chain : null, hudController.ReputationModel, hudController.Map);
            }

            if (_confirm.HasExpired(Time.unscaledTime))
            {
                ClearConfirm();
            }

            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            var layout = new StationPanelLayout(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(layout.Scale, layout.Scale, 1f));
            GUI.depth = -10; // Uçuş HUD'unun üstünde çizilir ve tıklamayı önce alır.

            Rect panel = layout.Panel;

            // Satış / hurda sorusu açıkken alttaki hiçbir düğme tıklanamaz
            bool asking = _sellAsk.IsOpen;
            GUI.enabled = !asking;

            Panel(panel);

            float x = panel.x + 28f;
            float y = panel.y + 14f;
            float contentW = panel.width - 48f;

            Text(new Rect(x, y, contentW, 40f), StationRail.Title(_activeTab), _titleStyle, Turquoise);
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
                HandleMarketAction(
                    _marketPanel.Draw(x, y, contentW, footerY - 8f, hudController.WorldEvents, out int value), value);
            }

            // Alt durum bildirimi ve kapat düğmesi
            Text(new Rect(x, footerY, contentW - 240f, 46f), _statusMessage, _textStyle, OffWhite);
            if (Button(new Rect(x + contentW - 220f, footerY, 220f, 46f), LabelClose, true, Slate))
            {
                ClearConfirm();
                hudController.ToggleStationScreen();
            }

            // En son: tıklama paneli değiştirse de bu karenin çizimi tek panelle tamamlanmış olur
            HandleDockAction(_rail.Draw(_activeTab));

            GUI.enabled = true;
            if (asking)
            {
                HandleSellAnswer(_sellAsk.Draw(layout.Width, layout.Height, panel));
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
                case WagonAction.Repair:
                    RepairWagon(_wagonTexts.GetRow(index).Node);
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
                    _sellAsk.Open(row.Name, in wagon, _marketActions.Cargo, scrap);
                    break;
                case ConfirmStep.Execute:
                    ExecuteTrade(row.Node, scrap);
                    break;
                case ConfirmStep.Wait:
                    _statusMessage = scrap ? PromptScrap : PromptSell;
                    break;
            }
        }

        /// <summary>Pazar panelinde basılan düğmenin işini yapar; panel çizildikten hemen sonra çağrılır.</summary>
        /// <param name="action">Basılan düğme.</param>
        /// <param name="value">Düğmenin değeri; anlamı <see cref="MarketAction"/> içinde yazar.</param>
        private void HandleMarketAction(MarketAction action, int value)
        {
            if (action == MarketAction.None)
            {
                return;
            }

            if (action == MarketAction.SelectWagon)
            {
                ClearConfirm();
                _marketTexts.Select(value);
                _marketDirty = true;
                return;
            }

            if (action == MarketAction.Drop)
            {
                PressDrop(_wagonTexts.GetRow(_marketTexts.SelectedRow).Node);
                return;
            }

            if (!CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out _))
            {
                return;
            }

            switch (action)
            {
                case MarketAction.Sort:
                    _market.SelectSortColumn((MarketSortColumn)value);
                    _marketDirty = true;
                    break;
                case MarketAction.AutoLoad:
                    ShowResult(_marketActions.AutoLoad(chain, hudController.WorldEvents));
                    break;
                case MarketAction.LoadOffer:
                    ShowResult(_marketActions.LoadOffer(
                        chain, value, _marketTexts.SelectedModuleId, hudController.Map, hudController.WorldEvents));
                    break;
                case MarketAction.BuyRepairKit:
                    ShowResult(MarketActions.BuyRepairKit(chain, hudController.Plan.IsDocked, wallet, hudController.Economy));
                    break;
            }
        }

        /// <summary>Yükü bırakma düğmesi ikinci tıklamayı bekler.</summary>
        private void PressDrop(DLNode<ShipModuleState> wagon)
        {
            if (_confirm.Press(wagon.Value.ModuleId, ConfirmKind.Drop, Time.unscaledTime) == ConfirmStep.Execute)
            {
                ExecuteDrop(wagon);
            }
            else
            {
                _statusMessage = PromptDrop;
            }
        }

        /// <summary>İşlemin sonucunu yazar ve yazıları yeniletir; <c>null</c> ise hiçbir şey değişmemiştir.</summary>
        private void ShowResult(string message)
        {
            if (message != null)
            {
                _statusMessage = message;
                _cacheDirty = true;
            }
        }

        private string SecondsText(float seconds) => hudController.SecondsText(seconds);

        private void HandleSellAnswer(SellAskAnswer answer)
        {
            if (answer == SellAskAnswer.None)
            {
                return;
            }

            ShipChain chain = chainController != null ? chainController.Chain : null;
            DLNode<ShipModuleState> wagon = MarketRules.FindWagon(chain, _sellAsk.ModuleId);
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

        /// <summary>İstasyonda rota haritası açıkken <c>true</c>. O(1), 0 GC.</summary>
        private bool IsRouteScreenVisible()
            => hudController != null && !hudController.IsGameOver && hudController.Plan != null && hudController.Plan.IsDocked
                && hudController.ScreenStack != null && hudController.ScreenStack.TryPeek(out GameScreen top)
                && top == GameScreen.StarMapEditor;

        /// <summary>Sağdaki düğmelerin işini yapar. O(k), 0 GC.</summary>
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
            _cardValueStyle = new GUIStyle(_textStyle) { fontSize = 34, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(_textStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
            _cardNoteStyle = new GUIStyle(_textStyle) { fontSize = 16 };
            var smallCentered = new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleCenter };
            _buttonStyle = new GUIStyle(_textStyle) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _marketPanel.SetStyles(_textStyle, _smallStyle, smallCentered, _cardNoteStyle, _buttonStyle);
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

            bool hullDamaged = chain.NeedsStationRepair(chain.Hull);
            StationServiceStatus status = StationServices.RepairAllMalfunctioning(
                hudController.Plan.IsDocked,
                wallet,
                chain,
                rep,
                out int repaired,
                out int spent,
                Prices);

            _statusMessage = WagonMessages.Repair(
                status, repaired, spent, hudController.Rules.Wagons.MalfunctionPercent,
                hullDamaged && !chain.NeedsStationRepair(chain.Hull));
            _cacheDirty = true;
        }

        /// <summary>Yalnızca verilen vagonu onarır; satırdaki Onar düğmesi çağırır. O(n).</summary>
        public void RepairWagon(DLNode<ShipModuleState> node)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            StationServiceStatus status = StationServices.RepairModule(
                hudController.Plan.IsDocked, wallet, chain, node, rep, out int spent, Prices);
            ClearConfirm();
            _statusMessage = WagonMessages.RepairOne(
                status, WagonPanelTexts.KindLabel(node.Value.Kind) + " vagonu", spent, hudController.Rules.Wagons.MalfunctionPercent);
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

            _statusMessage = WagonMessages.Buy(status, WagonPanelTexts.KindLabel(definition.Kind), spent,
                hudController.Rules.Wagons.MaxWagons);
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
            EconomyRules economy = hudController.Economy;
            int earned;
            ModuleTradeResult result;
            StationServiceStatus status = scrap
                ? StationServices.ScrapConfirmed(isDocked, wallet, chain, node, out earned, out result, Prices, economy)
                : StationServices.SellConfirmed(isDocked, wallet, chain, node, out earned, out result, Prices, economy);

            if (status == StationServiceStatus.Success && earned > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _statusMessage = WagonMessages.Trade(status, result, scrap, earned);
            _cacheDirty = true;
        }

        /// <summary>Yolcuların sabrı yalnızca istasyondayken işler. O(1), 0 GC.</summary>
        private void SetPlatformRunning(bool running)
        {
            if (dockController != null)
            {
                dockController.enabled = running;
            }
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
            _cacheDirty = true; // fiyatlar istasyona göre değişebilir
            int station = hudController.Plan.StartNodeId;
            if (station == _market.StationNodeId)
            {
                _marketDirty = true;
                return;
            }

            _market.PayPercent = hudController.PayPercent;
            _market.Open(station);
            ClearPlatform();
            int count = Mathf.Min(_contractBook.GetCount(station), StationMarket.VipOfferId - 1);
            for (int i = 0; i < count; i++)
            {
                StationContract contract = _contractBook.Get(station, i);
                CargoDefinition source = FindCargo(contract.CargoKey);
                _offerLabels.Set(i + 1, source);
                if (source == null)
                {
                    Debug.LogWarning("[StationScreen] Kargo kataloğunda yok: " + contract.CargoKey, this);
                    continue;
                }

                _market.AddContract(in contract, source.ToOffer(i + 1));
            }

            _marketTexts.SetStation(station);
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

        private void ExecuteDrop(DLNode<ShipModuleState> node)
        {
            if (node == null || !CanExecuteStationAction(out ShipChain chain, out CreditWallet wallet, out ReputationModel rep))
            {
                return;
            }

            _statusMessage = MarketActions.Drop(
                chain, node, wallet, rep, hudController.Plan.StartNodeId, out int pay, hudController.Economy);
            if (pay > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.Money);
            }

            _cacheDirty = true;
        }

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
            _capacityText = attachedCount + " / " + hudController.Rules.Wagons.MaxWagons;
            _repairKitCardText = _repairKitCardTexts[Mathf.Clamp(repairKits, 0, _repairKitCardTexts.Length - 1)];
            _marketTexts.RefreshRepairKit(chain, credits);

            ShipFlightSimulation flight = shipController != null ? shipController.Simulation : null;
            _wagonTexts.RefreshServices(chain, flight, credits, rep, Prices);
            _wagonTexts.RefreshRows(chain, rep, Prices, hudController.Map, hudController.Plan.StartNodeId);
            _wagonTexts.RefreshRowRepairs(chain, credits, rep, Prices);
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
                int hash = (17 * 31) + Mathf.RoundToInt(chain.Hull.Value.Integrity);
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
