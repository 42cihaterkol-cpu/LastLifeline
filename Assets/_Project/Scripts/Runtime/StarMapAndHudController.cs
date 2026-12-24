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
    }

    /// <summary>
    /// Yıldız Haritası rota planlayıcısını, istasyon kenetlenme kilidini (<c>IsDocked</c>), sefer sırasındaki
    /// <b>Tek Seçenekli Acil Durum Şalterini</b>, önceden ayrılmış sabit boyutlu <b>Parçalı Vagon Telemetri
    /// Çubuğunu</b> ve enkaz açığa çıkarma (<c>InspectDerelictsOnDock</c>) bildirimlerini yöneten ince HUD/UI köprüsü.
    /// Katman: <c>Game.Runtime</c>.
    /// </summary>
    public sealed class StarMapAndHudController : MonoBehaviour
    {
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private CorridorDefenseController defenseController;
        [SerializeField] private bool startDocked = true;
        [SerializeField] private float startingReputation = 100f;
        [SerializeField, Min(0)] private int startingCredits = CreditWallet.DefaultStartingCredits;
        [SerializeField] private float pendingMissionReward = 500f;
        [SerializeField] private bool showOverlay = true;

        private StarMap _starMap;
        private RoutePlan _routePlan;
        private RouteEditHistory _history;
        private UIScreenStack<GameScreen> _screenStack;

        private ReputationModel _reputationModel;
        private CreditWallet _wallet;
        private float _pendingReward;
        private bool _isGameOver;
        private string _statusNotice = string.Empty;
        private string _topWarningMessage = string.Empty;
        private float _topWarningTimer;
        private bool _wasDocked;

        private readonly RouteEdge[] _outgoingBuffer = new RouteEdge[8];
        private readonly WagonTelemetryEntry[] _telemetrySlots = new WagonTelemetryEntry[16];
        private int _telemetryCount;
        private readonly StringBuilder _hudBuilder = new StringBuilder(320);

        public StarMap Map => _starMap;
        public RoutePlan Plan => _routePlan;
        public RouteEditHistory History => _history;
        public UIScreenStack<GameScreen> ScreenStack => _screenStack;
        public ReputationModel ReputationModel => _reputationModel;
        public CreditWallet Wallet => _wallet;
        public int Credits => _wallet != null ? _wallet.Balance : 0;
        public float Reputation => _reputationModel != null ? _reputationModel.Value : 0f;
        public float PendingReward => _pendingReward;
        public float EffectivePendingReward => _reputationModel != null ? _reputationModel.CalculateReward(_pendingReward) : _pendingReward;
        public bool IsGameOver => _isGameOver;

        private void Awake()
        {
            _starMap = BuildDefaultStarMap();
            _routePlan = new RoutePlan(_starMap, startNodeId: 1, initialCapacity: 32, isDocked: startDocked);
            _history = new RouteEditHistory(initialCapacity: 64);
            _screenStack = new UIScreenStack<GameScreen>(8);
            _screenStack.Push(GameScreen.FlightHud);

            _reputationModel = new ReputationModel(startingReputation);
            _wallet = new CreditWallet(startingCredits);
            _pendingReward = pendingMissionReward;
            _isGameOver = false;
            _wasDocked = startDocked;
        }

        private void Update()
        {
            if (!_isGameOver && shipController != null && GameOverRules.IsStranded(_routePlan.IsDocked, shipController.CurrentState.Fuel))
            {
                TriggerGameOver();
            }

            if (_isGameOver)
            {
                Keyboard gameOverKb = Keyboard.current;
                if (gameOverKb != null && (gameOverKb.enterKey.wasPressedThisFrame || gameOverKb.numpadEnterKey.wasPressedThisFrame))
                {
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                }

                return;
            }

            if (_topWarningTimer > 0f)
            {
                _topWarningTimer = Mathf.Max(0f, _topWarningTimer - Time.deltaTime);
            }

            if (_wasDocked && !_routePlan.IsDocked)
            {
                CloseStarMapIfOpen();
            }

            _wasDocked = _routePlan.IsDocked;

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.kKey.wasPressedThisFrame)
            {
                ToggleDockedState();
            }

            if (kb.mKey.wasPressedThisFrame)
            {
                ToggleStarMapScreen();
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                HandleBackOrPause();
            }

            if (!_routePlan.IsDocked && kb.backspaceKey.wasPressedThisFrame)
            {
                ExecuteEmergencyEscape();
            }

            if (_routePlan.IsDocked)
            {
                bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                if (ctrlHeld && kb.zKey.wasPressedThisFrame)
                {
                    _history.Undo();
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

            GameScreen current = _screenStack.TryPeek(out GameScreen top) ? top : GameScreen.FlightHud;

            DrawTopFlightHud(current);

            if (_isGameOver)
            {
                DrawGameOverOverlay();
                return;
            }

            if (current == GameScreen.StarMapEditor && _routePlan.IsDocked)
            {
                DrawStarMapEditorWindow();
            }
            else if (current == GameScreen.PauseMenu)
            {
                DrawPauseMenuWindow();
            }
        }

        /// <summary>İstasyona kenetlenme / sefere çıkma durumunu değiştirir; istasyonda bağlı enkazları inceler.</summary>
        public void ToggleDockedState()
        {
            bool nextDocked = !_routePlan.IsDocked;
            _routePlan.SetDocked(nextDocked);
            if (!nextDocked)
            {
                CloseStarMapIfOpen();
                _statusNotice = "Sefer basladi: Rota menusu kilitli. Acil durum icin Backspace.";
            }
            else
            {
                int inspected = chainController != null && chainController.Chain != null
                    ? chainController.Chain.InspectDerelictsOnDock()
                    : 0;
                _statusNotice = inspected > 0
                    ? $"Istasyona kenetlenildi: {inspected} gizli enkaz vagonunun icerigi aciga cikarildi!"
                    : "Istasyona kenetlenildi: Rota duzenleme ve ticaret acik.";
            }

            _wasDocked = nextDocked;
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

        /// <summary>Sefer sırasında Tek Seçenekli Acil Durum Kaçışını tetikler.</summary>
        public void ExecuteEmergencyEscape()
        {
            if (_isGameOver || _routePlan.IsDocked)
            {
                return;
            }

            float currentFuel = shipController != null ? shipController.CurrentState.Fuel : 0f;
            EmergencyEscapeResult result = EmergencyEscapeProtocol.TriggerEmergencyEscape(
                _routePlan,
                currentFuel,
                _pendingReward);

            if (!result.Succeeded)
            {
                return;
            }

            _pendingReward = 0f;
            _reputationModel.ApplyPenalty(result.ReputationPenalty);
            _history.Clear();

            if (shipController != null)
            {
                shipController.ApplyEmergencyEscapeFuelCost(result.FuelCost);
            }

            if (defenseController != null && defenseController.Combat != null)
            {
                defenseController.Combat.Clear();
            }

            string stationName = _starMap.TryGetNode(result.SafeDestinationNodeId, out StarNode node)
                ? node.Name
                : result.SafeDestinationNodeId.ToString();
            _statusNotice = $"ACIL KACIS -> {stationName} | Yakit: -{result.FuelCost:F0} | Odul Yandi: -{result.ForfeitedReward:F0} | Itibar: -{result.ReputationPenalty:F0}";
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

        private void DrawTopFlightHud(GameScreen current)
        {
            _hudBuilder.Clear();
            _hudBuilder.Append("LAST LIFELINE | ").Append(_routePlan.IsDocked ? "ISTASYON" : "SEFERDE");
            _hudBuilder.Append(" | Ekran: ").Append(current);

            if (shipController != null)
            {
                ShipFlightState flight = shipController.CurrentState;
                _hudBuilder.Append(" | Hiz: ").Append(flight.Speed.ToString("F1"))
                    .Append(" m/s | Yakit: ").Append(flight.Fuel.ToString("F0"))
                    .Append('/').Append(flight.MaxFuel.ToString("F0"));
            }

            if (chainController != null && chainController.Chain != null)
            {
                ShipChain chain = chainController.Chain;
                _hudBuilder.Append(" | Kutle: ").Append(chain.CalculateTotalMass().ToString("F0"))
                    .Append(" | Vagon: ").Append(chain.AttachedCount)
                    .Append(" | YedekParca: ").Append(chain.CalculateTotalSpareParts());
                if (chain.HasDetachedSegment)
                {
                    _hudBuilder.Append(" (KOPUK: ").Append(chain.TotalDetachedModuleCount).Append(')');
                }

                float minDecay = FindMinBioCargoDecay(chain);
                if (minDecay >= 0f)
                {
                    _hudBuilder.Append(" | BioDecay: ").Append(minDecay.ToString("F1")).Append('s');
                }
            }

            _hudBuilder.Append(" | Kredi: ").Append(Credits)
                .Append(" | Itibar: ").Append(Reputation.ToString("F0"))
                .Append(" | Odul: ").Append(EffectivePendingReward.ToString("F0"));

            if (defenseController != null && defenseController.Combat != null)
            {
                _hudBuilder.Append(" | Tehdit: ").Append(defenseController.Combat.ActiveThreatCount);
                if (defenseController.Combat.FocusedThreatId > 0)
                {
                    _hudBuilder.Append(" [Odak #").Append(defenseController.Combat.FocusedThreatId).Append(']');
                }
            }

            GUI.Box(new Rect(10f, 10f, Screen.width - 20f, 28f), _hudBuilder.ToString());
            GUI.Label(new Rect(16f, 40f, Screen.width - 32f, 22f),
                "A/D: Fren/Gaz | Shift: Boost | R: Sabit Tamir | U: Enkaz | Sol Tik: Odak | H/J: Tehdit/Yagmur | K: Istasyon | M: Harita | Backspace: Acil Kacis | ESC: Geri");

            DrawTelemetryBar();

            float bannerY = 104f;

            // Seferde M tuşuyla harita açma girişimi için üst HUD uyarı kutusu
            if (_topWarningTimer > 0f && !string.IsNullOrEmpty(_topWarningMessage))
            {
                GUI.color = new Color(1f, 0.8f, 0.2f, 1f);
                GUI.Box(new Rect(10f, bannerY, 410f, 28f), _topWarningMessage);
                GUI.color = Color.white;
            }

            // Çok dalgalı Asteroid Yağmuru uyarısı
            if (defenseController != null && defenseController.Combat != null && defenseController.Combat.IsAsteroidShowerActive)
            {
                AsteroidShowerState shower = defenseController.Combat.CurrentShower;
                GUI.color = new Color(1f, 0.55f, 0.1f, 1f);
                GUI.Box(new Rect((Screen.width - 340f) * 0.5f, bannerY, 340f, 28f),
                    $"! ASTEROID YAGMURU: Dalga {shower.WavesSpawned}/{shower.TotalWaves} ({(shower.IsShortcutRoute ? "KESTIRME" : "GUVENLI")}) !");
                GUI.color = Color.white;
            }

            // Sefer sırasında Tek Seçenekli Acil Durum Şalteri butonu
            if (!_routePlan.IsDocked && !_isGameOver)
            {
                GUI.color = new Color(1f, 0.35f, 0.35f, 1f);
                if (GUI.Button(new Rect(Screen.width - 250f, bannerY, 240f, 30f), "ACIL DURUM KACISI (Backspace)"))
                {
                    ExecuteEmergencyEscape();
                }

                GUI.color = Color.white;
            }

            string footer = !string.IsNullOrEmpty(chainController != null ? chainController.LastRepairMessage : null)
                ? $"{_statusNotice}  |  {chainController.LastRepairMessage}"
                : _statusNotice;
            if (!string.IsNullOrEmpty(footer))
            {
                GUI.Label(new Rect(16f, Screen.height - 30f, Screen.width - 32f, 24f), footer);
            }
        }

        private void DrawTelemetryBar()
        {
            if (chainController == null || chainController.Chain == null)
            {
                return;
            }

            PopulateTelemetrySlots(chainController.Chain);
            float startX = 12f;
            float y = 64f;
            float slotWidth = 92f;
            float slotHeight = 32f;
            float gap = 6f;

            for (int i = 0; i < _telemetryCount; i++)
            {
                ref readonly WagonTelemetryEntry slot = ref _telemetrySlots[i];
                float x = startX + (i * (slotWidth + gap));
                if (x + slotWidth > Screen.width - 12f)
                {
                    break;
                }

                _hudBuilder.Clear();
                _hudBuilder.Append(GetShortKindLabel(slot.Kind));

                if (slot.IsUninspectedDerelict || slot.IsDetached)
                {
                    GUI.color = new Color(0.75f, 0.75f, 0.8f, 1f);
                    _hudBuilder.Append(" [?]");
                }
                else if (slot.HealthStage == ModuleHealthStage.Malfunctioning)
                {
                    GUI.color = new Color(1f, 0.85f, 0.15f, 1f);
                    _hudBuilder.Append(" [REPAIR]");
                }
                else
                {
                    GUI.color = Color.Lerp(new Color(0.95f, 0.25f, 0.2f, 1f), new Color(0.25f, 0.9f, 0.35f, 1f), slot.IntegrityRatio);
                    _hudBuilder.Append(' ').Append(Mathf.RoundToInt(slot.IntegrityRatio * 100f)).Append('%');
                }

                GUI.Box(new Rect(x, y, slotWidth, slotHeight), _hudBuilder.ToString());
                GUI.color = Color.white;
            }
        }

        private void PopulateTelemetrySlots(ShipChain chain)
        {
            _telemetryCount = chain.FillTelemetryOrder(_telemetrySlots);
        }

        private static string GetShortKindLabel(ModuleKind kind) => kind switch
        {
            ModuleKind.Hull => "HUL",
            ModuleKind.BioCargo => "BIO",
            ModuleKind.Passenger => "PAS",
            ModuleKind.Freight => "FRT",
            ModuleKind.Turret => "TUR",
            ModuleKind.FuelCryo => "CRY",
            ModuleKind.Thruster => "THR",
            _ => "MOD",
        };

        private void DrawStarMapEditorWindow()
        {
            float w = 560f;
            float h = 400f;
            var rect = new Rect((Screen.width - w) * 0.5f, 138f, w, h);
            GUI.Box(rect, "YILDIZ HARITASI & ROTA EDITORU (Yalnizca Istasyonda Acik)");

            float x = rect.x + 15f;
            float y = rect.y + 32f;

            _hudBuilder.Clear();
            _hudBuilder.Append("Rota: ");
            for (int i = 0; i < _routePlan.StopCount; i++)
            {
                int stopId = _routePlan.GetStopAt(i);
                if (_starMap.TryGetNode(stopId, out StarNode node))
                {
                    _hudBuilder.Append(node.Name);
                }

                if (i < _routePlan.EdgeCount)
                {
                    int edgeId = _routePlan.GetEdgeIdAt(i);
                    bool isShortcut = _starMap.TryGetEdge(edgeId, out RouteEdge e) && e.Kind == RouteEdgeKind.Shortcut;
                    _hudBuilder.Append(isShortcut ? " =[KESTIRME]=> " : " -[GUVENLI]-> ");
                }
            }

            GUI.Label(new Rect(x, y, w - 30f, 42f), _hudBuilder.ToString());
            y += 46f;

            GUI.Label(new Rect(x, y, w - 30f, 22f),
                $"Toplam Mesafe: {_routePlan.CalculateTotalDistance():F0} | Risk Maliyeti: {_routePlan.CalculateTotalHazardCost():F0} | Undo: {_history.UndoCount} | Redo: {_history.RedoCount}");
            y += 28f;

            int outCount = _starMap.GetOutgoingEdges(_routePlan.CurrentEndNodeId, _outgoingBuffer);
            GUI.Label(new Rect(x, y, w - 30f, 22f), "Sonraki Durak Ekle (Guvenli / Kestirme):");
            y += 24f;

            for (int i = 0; i < outCount; i++)
            {
                RouteEdge edge = _outgoingBuffer[i];
                string targetName = _starMap.TryGetNode(edge.ToNodeId, out StarNode target) ? target.Name : edge.ToNodeId.ToString();
                string kindLabel = edge.Kind == RouteEdgeKind.Shortcut ? "KESTIRME" : "GUVENLI";
                string derelictTag = edge.HasDerelictSignal ? " [ENKAZ SINYALI]" : string.Empty;
                string btnLabel = $"+ {targetName} [{kindLabel}]{derelictTag} (Mesafe: {edge.Distance:F0}, Risk: x{edge.HazardFactor:F1})";

                if (GUI.Button(new Rect(x, y, w - 30f, 28f), btnLabel))
                {
                    _history.Do(new AddStopCommand(_routePlan, edge.EdgeId));
                }

                y += 32f;
            }

            y += 6f;

            if (_routePlan.EdgeCount > 0)
            {
                int lastLeg = _routePlan.EdgeCount - 1;
                int from = _routePlan.GetStopAt(lastLeg);
                int to = _routePlan.GetStopAt(lastLeg + 1);
                int currentEdge = _routePlan.GetEdgeIdAt(lastLeg);

                if (_starMap.TryFindAlternateEdge(from, to, currentEdge, out RouteEdge alt))
                {
                    string altLabel = alt.Kind == RouteEdgeKind.Shortcut
                        ? "Son Etapi KESTIRME Yap"
                        : "Son Etapi GUVENLI Yap";
                    if (GUI.Button(new Rect(x, y, 255f, 28f), altLabel))
                    {
                        _history.Do(new SwitchRouteEdgeCommand(_routePlan, lastLeg, alt.EdgeId));
                    }
                }

                if (GUI.Button(new Rect(x + 265f, y, 265f, 28f), "Son Duragi Cikar"))
                {
                    _history.Do(new RemoveLastStopCommand(_routePlan));
                }
            }

            GUI.enabled = _history.CanUndo;
            if (GUI.Button(new Rect(x, rect.yMax - 42f, 150f, 30f), "Geri Al (Ctrl+Z)"))
            {
                _history.Undo();
            }

            GUI.enabled = _history.CanRedo;
            if (GUI.Button(new Rect(x + 160f, rect.yMax - 42f, 150f, 30f), "Ileri Al (Ctrl+Y)"))
            {
                _history.Redo();
            }

            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 375f, rect.yMax - 42f, 155f, 30f), "Geri (ESC)"))
            {
                _screenStack.TryPop(out _);
            }
        }

        private void DrawPauseMenuWindow()
        {
            float w = 300f;
            float h = 160f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(rect, "DURAKLATILDI (UIScreenStack)");

            GUI.enabled = _routePlan.IsDocked;
            if (GUI.Button(new Rect(rect.x + 25f, rect.y + 42f, w - 50f, 34f),
                _routePlan.IsDocked ? "Yildiz Haritasini Ac (Push)" : "Harita Seferde Kilitli"))
            {
                _screenStack.Push(GameScreen.StarMapEditor);
            }

            GUI.enabled = true;
            if (GUI.Button(new Rect(rect.x + 25f, rect.y + 92f, w - 50f, 34f), "Devam Et / Geri (ESC)"))
            {
                _screenStack.TryPop(out _);
            }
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

        private void DrawGameOverOverlay()
        {
            float w = 420f;
            float h = 130f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.color = new Color(0.95f, 0.25f, 0.2f, 1f);
            GUI.Box(rect, "GAME OVER - Yakit tukendi");
            GUI.color = Color.white;

            GUI.Label(new Rect(rect.x + 24f, rect.y + 48f, w - 48f, 26f),
                "Mekik uzayda yakitsiz kaldi.");
            GUI.Label(new Rect(rect.x + 24f, rect.y + 80f, w - 48f, 26f),
                "Sahneyi yeniden baslatmak icin Enter tusuna basin.");
        }

        private static float FindMinBioCargoDecay(ShipChain chain)
        {
            float min = float.MaxValue;
            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
            {
                if (!n.Value.IsUninspectedDerelict && n.Value.HasPayload && n.Value.HasDecayTimer && n.Value.RemainingDecaySeconds < min)
                {
                    min = n.Value.RemainingDecaySeconds;
                }
            }

            return min == float.MaxValue ? -1f : min;
        }

        private static StarMap BuildDefaultStarMap()
        {
            var map = new StarMap(8, 16);
            map.AddNode(new StarNode(1, "Alpha Dock", 0f, 0f));
            map.AddNode(new StarNode(2, "Ceres Outpost", 12f, 4f));
            map.AddNode(new StarNode(3, "Helios BioLab", 24f, -3f, hasDerelictSignal: true));
            map.AddNode(new StarNode(4, "Kepler Refinery", 36f, 5f));
            map.AddNode(new StarNode(5, "Vega Colony", 48f, 0f, hasDerelictSignal: true));

            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 120f, 1.0f));
            map.AddEdge(new RouteEdge(102, 1, 2, RouteEdgeKind.Shortcut, 70f, 2.2f, hasDerelictSignal: true));
            map.AddEdge(new RouteEdge(201, 2, 3, RouteEdgeKind.Safe, 140f, 1.1f));
            map.AddEdge(new RouteEdge(202, 2, 3, RouteEdgeKind.Shortcut, 80f, 2.4f, hasDerelictSignal: true));
            map.AddEdge(new RouteEdge(301, 3, 4, RouteEdgeKind.Safe, 130f, 1.0f));
            map.AddEdge(new RouteEdge(302, 3, 4, RouteEdgeKind.Shortcut, 75f, 2.3f, hasDerelictSignal: true));
            map.AddEdge(new RouteEdge(401, 4, 5, RouteEdgeKind.Safe, 110f, 1.0f));
            map.AddEdge(new RouteEdge(402, 4, 5, RouteEdgeKind.Shortcut, 60f, 2.5f, hasDerelictSignal: true));
            map.AddEdge(new RouteEdge(501, 5, 1, RouteEdgeKind.Safe, 160f, 1.0f));
            map.AddEdge(new RouteEdge(502, 5, 1, RouteEdgeKind.Shortcut, 95f, 2.1f, hasDerelictSignal: true));

            return map;
        }
    }
}
