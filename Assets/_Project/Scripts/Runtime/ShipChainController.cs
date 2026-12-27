using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="ShipChain"/> simülasyonunu sahnedeki 7 vagon tipine, 3 aşamalı hasar döngüsüne,
    /// zincirleme bölünmeye, sabit durarak tamire (<c>R</c>) ve enkaz avcılığına bağlayan
    /// ince <c>MonoBehaviour</c> köprüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yaşam döngüsü: <c>Awake</c> (referans önbellekleme + zincir kurulumu) →
    /// <c>OnEnable</c>/<c>OnDisable</c> (eşli event abonelikleri) → <c>Start</c> (başlangıç vagonları) →
    /// <c>Update</c> (test tuşları) → <c>FixedUpdate</c> (50 Hz bozulma, tamir, sürüklenme, kenetlenme) →
    /// <c>LateUpdate</c> (<c>Prev</c> bağlantısı üzerinden vagon takibi ve görsel senkronizasyon).
    /// </para>
    /// </summary>
    public sealed class ShipChainController : MonoBehaviour
    {
        [SerializeField] private ShipController shipController;
        [SerializeField] private ModuleDefinition[] initialModules;
        [SerializeField] private bool loadInitialModules = true;
        [SerializeField, Min(0.5f)] private float recoupleDistance = 3.5f;
        [SerializeField, Min(0f)] private float recoupleCooldown = 0.75f;
        [SerializeField, Min(0f)] private float detachedLinearDrag = 1.8f;
        [SerializeField] private bool logEvents = true;

        /// <summary>Trenden parça kopunca, kopan ilk vagonun türüyle tetiklenir.</summary>
        public event Action<ModuleKind> WagonDetached;

        /// <summary>Bir vagon %0 canda patladığında kimliği ve türüyle tetiklenir.</summary>
        public event Action<int, ModuleKind> WagonDestroyed;

        /// <summary>Enkaz çekme bitince tetiklenir: bağlandı veya iptal oldu.</summary>
        public event Action<SalvageStep> SalvageEnded;

        /// <summary>Kokpit veya vagon onarılınca yeriyle tetiklenir (yolda, istasyonda veya yardım gemisiyle).</summary>
        public event Action<Vector3> ModuleRepaired;

        private const string ClosedWagonPath = "Wagons/Wagon_Closed";

        private Transform _shipTransform;
        private Transform _closedWagon;
        private TrainThrusters _thrusters;
        private ModuleView _hullView;
        private WagonBellows _bellows;
        private bool _bellowsHidden;
        private bool _hullViewReady;
        private ShipChain _chain;
        private bool _wasRecoupleBlocked;
        private ModuleView[] _viewsById = new ModuleView[16];
        private ModuleDefinition[] _definitionsById = new ModuleDefinition[16];
        private ModuleDefinition[] _knownDefinitions = new ModuleDefinition[8];
        private int _knownDefinitionCount;

        // FixedUpdate içinde yazı birleştirmemek için baştan kurulur; dizin = kalan kit
        private string[] _repairDoneTexts;
        private bool _repairRequested;
        private bool _wasRepairing;
        private bool _rewinding;

        /// <summary>Arka plandaki saf C# modüler vagon zinciri. O(1).</summary>
        public ShipChain Chain => _chain;

        /// <summary>Vagonların arasındaki körüklü geçişler. O(1).</summary>
        public WagonBellows Bellows => _bellows;

        /// <summary>Tren patladığında geçişleri vagonlarla birlikte gizler. O(1).</summary>
        public void HideBellows() => _bellowsHidden = true;

        /// <summary>Kokpitin ve vagonların itici alevleri. O(1).</summary>
        public TrainThrusters Thrusters => _thrusters;

        /// <summary>Yok olan vagonun patlama görüntüsü; asset'ten gelir. O(1).</summary>
        public BlastSettings WagonBlast { get; private set; } = BlastSettings.Wagon;

        /// <summary>Oyuna yüklü başlayan vagonun birim ücreti; HUD, <c>Awake</c> içinde ekonomi asset'inden verir. O(1).</summary>
        public float StartingCargoValuePerUnit { get; set; } = EconomyRules.Default.FallbackValuePerUnit;

        /// <summary>Başlangıç yükünün birimi; HUD, <c>Awake</c> içinde kurallar asset'inden verir. O(1).</summary>
        public int StartingCargoUnits { get; set; } = GrowthTuning.Default.StartCargoUnits;

        /// <summary>Son sabit durarak tamir işleminin kullanıcıya dönen mesajı.</summary>
        public string LastRepairMessage { get; private set; } = string.Empty;

        private void Awake()
        {
            if (shipController == null)
            {
                shipController = GetComponent<ShipController>();
            }

            _shipTransform = shipController != null ? shipController.transform : transform;
            Vector3 startPos = _shipTransform.position;
            float startHeadingRad = shipController != null
                ? shipController.CurrentState.HeadingRadians
                : _shipTransform.eulerAngles.y * Mathf.Deg2Rad;

            _chain = new ShipChain(
                shipController != null ? shipController.HullSpec : ModuleSpec.CreateHull(),
                recoupleDistance,
                recoupleCooldown,
                new FlightVector2(startPos.x, startPos.z),
                startHeadingRad);
            _thrusters = new TrainThrusters();
            _hullView = _shipTransform.gameObject.AddComponent<ModuleView>();
            _hullView.SetFlame(_thrusters.Attach(_shipTransform));

            // Kopmuş parçaların kendi içindeki geçişler de sayılır
            _bellows = new WagonBellows(new GameObject("WagonBellowsRoot").transform, ShipChain.MaxChainLength * 2);
            BuildRepairTexts();
        }

        /// <summary>Tamir, enkaz ve vagon kurallarını, alev ve patlama görüntüsünü asset'ten alır; HUD oyun açılırken bir kez çağırır. O(n + kit).</summary>
        public void Configure(GameRulesDefinition rules)
        {
            _chain.ConfigureService(rules.RepairSeconds, rules.Salvage);
            _chain.ConfigureWagons(rules.Wagons);
            _thrusters.Configure(rules.Thrusters);
            WagonBlast = rules.WagonBlast;
            BuildRepairTexts();
        }

        private void BuildRepairTexts()
        {
            _repairDoneTexts = new string[_chain.KitLimit + 1];
            for (int i = 0; i < _repairDoneTexts.Length; i++)
            {
                _repairDoneTexts[i] = "Tamir tamamlandı (%100). Kalan tamir kiti: " + i + "/" + _chain.KitLimit;
            }
        }

        private void OnEnable()
        {
            if (_chain == null)
            {
                return;
            }

            _chain.SegmentDetached += HandleSegmentDetached;
            _chain.SegmentRecoupled += HandleSegmentRecoupled;
            _chain.BioCargoSpoiled += HandleBioCargoSpoiled;
            _chain.ModuleMalfunctioned += HandleModuleMalfunctioned;
            _chain.ModuleDestroyed += HandleModuleDestroyed;
            _chain.ModuleRemoved += HandleModuleRemoved;
            _chain.AttachBlocked += HandleAttachBlocked;
            _chain.ModuleRepaired += HandleModuleRepaired;
            _chain.DerelictInspected += HandleDerelictInspected;
        }

        private void Start()
        {
            BuildClosedWagon();

            // Awake sırası derlenmiş oyunda değişebilir: vagonlar eklenmeden önce kokpitin gerçek yönü alınır
            SyncChainPositionsForCombat();
            if (initialModules != null)
            {
                bool startingCargoLoaded = !loadInitialModules;
                for (int i = 0; i < initialModules.Length; i++)
                {
                    if (initialModules[i] != null)
                    {
                        DLNode<ShipModuleState> node = AttachModuleLast(initialModules[i]);
                        // Yük taşıyan ilk vagon hedefli yükle başlar; ilk sefer boş geçmesin
                        if (!startingCargoLoaded && node != null && MarketRules.CarriesCargo(node.Value.Kind))
                        {
                            startingCargoLoaded = true;
                            _chain.LoadPayload(node, StartingCargoUnits);
                            node.Value.CargoValue = node.Value.CurrentLoad * StartingCargoValuePerUnit;
                            node.Value.CargoDestinationId = StationContracts.CeresOutpost;
                            node.Value.CargoOriginId = StationContracts.AlphaDock;
                            node.Value.CargoOriginValue = node.Value.CargoValue;
                        }
                    }
                }
            }

            if (shipController != null)
            {
                shipController.SyncFuelCapacity(refill: true);
            }
        }

        private void Update()
        {
            // Duraklatmada basılan tuş, devam edince gecikmeli çalışmasın
            if (Time.timeScale == 0f)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.rKey.wasPressedThisFrame) _repairRequested = true;
        }

        /// <summary>Zaman Pusulası geri sararken bozulma, sürüklenme ve kenetlenmeyi bekletir; yarım tamiri iptal eder. O(1), 0 GC.</summary>
        public void SetRewinding(bool rewinding)
        {
            _rewinding = rewinding;
            _repairRequested = false;
            if (rewinding && _chain != null && _chain.CancelRepair())
            {
                _wasRepairing = false;
                LastRepairMessage = "Tamir iptal edildi (kit harcanmadı).";
            }
        }

        /// <summary>
        /// Geri yüklenen zincire göre vagon görsellerini açar veya kapatır: patlayan geri gelir, kayıtta olmayan
        /// gizlenir. O(V · n), 0 GC.
        /// </summary>
        public void SyncViewsAfterRewind()
        {
            for (int id = 0; id < _viewsById.Length; id++)
            {
                ModuleView view = _viewsById[id];
                if (view == null)
                {
                    continue;
                }

                bool present = _chain.ContainsModule(id);
                if (view.gameObject.activeSelf != present)
                {
                    view.gameObject.SetActive(present);
                }
            }
        }

        private void FixedUpdate()
        {
            if (_rewinding)
            {
                _repairRequested = false;
                return;
            }

            float dt = Time.fixedDeltaTime;
            float speed = shipController != null ? shipController.CurrentState.Speed : 0f;

            if (_chain.StepRepair(dt, speed, out RepairResult repairDone))
            {
                _wasRepairing = false;
                LastRepairMessage = _repairDoneTexts[Mathf.Clamp(repairDone.RemainingSpareParts, 0, _chain.KitLimit)];
                if (logEvents)
                {
                    Debug.Log(LastRepairMessage, this);
                }
            }
            else if (_wasRepairing && !_chain.IsRepairing)
            {
                _wasRepairing = false;
                LastRepairMessage = repairDone.FailReason == RepairFailReason.ShipMoving
                    ? "Tren hareket etti: tamir iptal (kit harcanmadı)."
                    : "Tamir iptal edildi (kit harcanmadı).";
                if (logEvents)
                {
                    Debug.Log(LastRepairMessage, this);
                }
            }

            if (_repairRequested)
            {
                _repairRequested = false;
                TryRepairStationary();
            }

            // Bio süresi istasyonda beklerken işlemez; hareket (sefer) başlayınca akar.
            if (shipController == null || !shipController.IsDocked)
            {
                _chain.TickCargoDecay(dt);
            }

            _chain.StepDetached(dt, detachedLinearDrag);

            SalvageStep salvage = _chain.StepSalvage(dt, speed);
            if (salvage != SalvageStep.None)
            {
                SalvageEnded?.Invoke(salvage);
            }

            if (_chain.CanRecouple)
            {
                _chain.TryRecouple();
            }

            bool recoupleBlocked = _chain.IsRecoupleBlockedByLength;
            if (recoupleBlocked && !_wasRecoupleBlocked)
            {
                HandleAttachBlocked();
            }

            _wasRecoupleBlocked = recoupleBlocked;
        }

        private void LateUpdate()
        {
            if (shipController == null)
            {
                return;
            }

            ShipFlightState hull = shipController.CurrentState;
            _chain.UpdateFollow(hull.Position, hull.HeadingRadians, hull.CorridorDistance);

            FlightVector2 ahead = hull.Forward;
            float forwardSpeed = (hull.Velocity.X * ahead.X) + (hull.Velocity.Z * ahead.Z);
            _thrusters.Tick(forwardSpeed, shipController.IsBoosting, Time.deltaTime);

            float planeY = shipController.FlightPlaneY;

            for (DLNode<ShipModuleState> n = _chain.Attached.Head.Next; n != null; n = n.Next)
            {
                ApplyView(in n.Value, planeY, isDetached: false);
            }

            if (_hullViewReady)
            {
                // Parçalanan kokpit onarılana kadar arızalı görünür
                bool broken = _chain.Hull.Value.Integrity <= 0f;
                _hullView.ApplyLook(broken ? ModuleHealthStage.Malfunctioning : ModuleHealthStage.Active, isDetached: false);
            }

            _bellows.Begin();
            if (!_bellowsHidden)
            {
                _bellows.Place(_chain.Attached.Head, planeY);
            }

            int maxSlots = _chain.MaxDetachedSegmentSlots;
            for (int s = 0; s < maxSlots; s++)
            {
                if (!_chain.IsDetachedSegmentActive(s) || _chain.IsDetachedSegmentDerelict(s))
                {
                    continue;
                }

                for (DLNode<ShipModuleState> n = _chain.GetDetachedSegment(s).Head; n != null; n = n.Next)
                {
                    ApplyView(in n.Value, planeY, isDetached: true);
                }

                if (!_bellowsHidden)
                {
                    _bellows.Place(_chain.GetDetachedSegment(s).Head, planeY);
                }
            }

            _bellows.End();

            SyncClosedWagon(planeY);
        }

        private void OnDestroy()
        {
            _thrusters?.Dispose();
            _bellows?.Dispose();
        }

        /// <summary>Bağlanmamış enkazın türü belli olmayan ortak modelini sahne başında bir kez kurar.</summary>
        private void BuildClosedWagon()
        {
            GameObject model = Resources.Load<GameObject>(ClosedWagonPath);
            if (model == null)
            {
                Debug.LogWarning("[ShipChainController] Kapalı enkaz modeli bulunamadı: " + ClosedWagonPath, this);
                return;
            }

            _closedWagon = new GameObject("ClosedWreck").transform;
            Instantiate(model, _closedWagon);
            _closedWagon.gameObject.SetActive(false);
        }

        /// <summary>
        /// Enkaz bağlanana kadar kendi modelini gizler, yerine kapalı vagonu gösterir. Her kare zincirin o anki hâline
        /// baktığı için geri sarmadan sonra da doğru görünür. O(S), 0 GC.
        /// </summary>
        private void SyncClosedWagon(float planeY)
        {
            DLNode<ShipModuleState> wreck = _chain.FreeWreck;
            if (wreck != null)
            {
                ModuleView view = GetView(wreck.Value.ModuleId);
                if (view != null && view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(false);
                }
            }

            if (_closedWagon == null)
            {
                return;
            }

            if (_closedWagon.gameObject.activeSelf != (wreck != null))
            {
                _closedWagon.gameObject.SetActive(wreck != null);
            }

            if (wreck != null)
            {
                _closedWagon.position = new Vector3(wreck.Value.Position.X, planeY, wreck.Value.Position.Z);
                _closedWagon.rotation = Quaternion.Euler(0f, wreck.Value.HeadingRadians * Mathf.Rad2Deg, 0f);
            }
        }

        private void OnDisable()
        {
            if (_chain == null)
            {
                return;
            }

            _chain.SegmentDetached -= HandleSegmentDetached;
            _chain.SegmentRecoupled -= HandleSegmentRecoupled;
            _chain.BioCargoSpoiled -= HandleBioCargoSpoiled;
            _chain.ModuleMalfunctioned -= HandleModuleMalfunctioned;
            _chain.ModuleDestroyed -= HandleModuleDestroyed;
            _chain.ModuleRemoved -= HandleModuleRemoved;
            _chain.AttachBlocked -= HandleAttachBlocked;
            _chain.ModuleRepaired -= HandleModuleRepaired;
            _chain.DerelictInspected -= HandleDerelictInspected;
        }

        /// <summary>Savaş çarpışma kontrolü öncesinde bağlı vagon konumlarını kokpitle senkronize eder. O(n), 0 GC.</summary>
        public void SyncChainPositionsForCombat()
        {
            if (shipController == null || _chain == null)
            {
                return;
            }

            ShipFlightState hull = shipController.CurrentState;
            _chain.UpdateFollow(hull.Position, hull.HeadingRadians, hull.CorridorDistance);
        }

        /// <summary>
        /// Mekik duruyorken (<c>|Speed| &lt;= 0.05</c>) en hasarlı vagon için 5 saniyelik tamir başlatır.
        /// Aynı anda tek tamir sürer; kit tamir bitince harcanır.
        /// </summary>
        public RepairResult TryRepairStationary()
        {
            if (_chain.IsRepairing)
            {
                return default;
            }

            float speed = shipController != null ? shipController.CurrentState.Speed : 0f;
            RepairResult result = _chain.TryStartRepair(speed);

            if (result.Succeeded)
            {
                _wasRepairing = true;
                LastRepairMessage = "Tamir başladı (5 sn)...";
            }
            else
            {
                LastRepairMessage = result.FailReason switch
                {
                    RepairFailReason.ShipMoving => "Tamir için mekik tamamen durmalı!",
                    RepairFailReason.NoMalfunctioningModule => "Hasarlı vagon yok.",
                    RepairFailReason.NoSpareParts => "Tamir kiti kalmadı!",
                    _ => string.Empty,
                };
            }

            if (logEvents && !string.IsNullOrEmpty(LastRepairMessage))
            {
                Debug.Log(LastRepairMessage, this);
            }

            return result;
        }

        /// <summary>Verilen vagon tanımını zincirin sonuna ekler ve görsel prefabını oluşturur. O(1).</summary>
        public DLNode<ShipModuleState> AttachModuleLast(ModuleDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            int definitionId = ResolveDefinitionId(definition);
            DLNode<ShipModuleState> node = _chain.AddModuleLast(definition.ToSpec(definitionId));
            if (node == null)
            {
                return null;
            }

            RegisterModuleVisual(node, definition);
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            return node;
        }

        /// <summary>
        /// <see cref="StationServices.BuyModule"/> gibi simülasyona doğrudan eklenen bir vagon düğümünün
        /// görsel örneğini oluşturur ve yakıt kapasitesini günceller (<c>AddModuleLast</c> çağırmaz). O(1).
        /// </summary>
        public void RegisterPurchasedModule(DLNode<ShipModuleState> node, ModuleDefinition definition)
        {
            if (node == null || definition == null)
            {
                return;
            }

            ResolveDefinitionId(definition);
            RegisterModuleVisual(node, definition);
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
                // Yeni alınan yakıt tankı dolu gelir.
                if (node.Value.Kind == ModuleKind.FuelCryo && shipController.Simulation != null)
                {
                    shipController.Simulation.Refuel(node.Value.FuelCapacity);
                }
            }
        }

        /// <summary>Verilen vagon tanımını ana kokpitin hemen arkasına araya ekler. O(n) konum hizalama.</summary>
        public DLNode<ShipModuleState> InsertModuleAfterHull(ModuleDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            int definitionId = ResolveDefinitionId(definition);
            DLNode<ShipModuleState> node = _chain.InsertModuleAfter(_chain.Hull, definition.ToSpec(definitionId));
            if (node == null)
            {
                return null;
            }

            RegisterModuleVisual(node, definition);
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            return node;
        }

        /// <summary>Trenin <paramref name="ahead"/> metre önüne, yan şeride gizli içerikli enkaz bırakır; görselini kurar.</summary>
        /// <param name="definition">Enkazın vagon türü.</param>
        /// <param name="ahead">Trenin ne kadar önüne (m).</param>
        /// <param name="outcome">Gizli içerik.</param>
        /// <param name="preferTop">Üst şerit mi isteniyor.</param>
        /// <param name="stations">Enkazın içinde belirmemesi ve çekilirken geçmemesi gereken istasyonlar; o taraf doluysa öbürü seçilir.</param>
        /// <returns>Enkaz bırakılamadıysa <c>null</c>.</returns>
        public DLNode<ShipModuleState> SpawnWreck(
            ModuleDefinition definition, float ahead, DerelictRevealOutcome outcome, bool preferTop = false,
            StationObstacles stations = null)
        {
            if (definition == null || shipController == null)
            {
                return null;
            }

            ShipFlightState hull = shipController.CurrentState;

            // Çekilen enkaz kendi şeridinde trenin arkasına kadar gider; en uzun trende bile yolu boş olmalı
            SalvageTuning salvage = _chain.Salvage;
            FlightVector2 place = SideLane.PointAt(hull.Position, hull.HeadingRadians, 0f, preferTop, ahead);
            float pull = (_chain.WagonLimit * definition.Spacing) + salvage.AlignMargin;
            bool isTop = SideLane.PickTop(
                stations, null, place, hull.HeadingRadians, salvage.LaneOffset, pull, definition.Spacing, preferTop);
            DLNode<ShipModuleState> node = _chain.SpawnWreckInLane(
                definition.ToSpec(ResolveDefinitionId(definition)), hull.Position, hull.HeadingRadians, ahead,
                outcome, WreckSchedule.HintOf(outcome), isTop);
            if (node != null)
            {
                RegisterModuleVisual(node, definition);
            }

            return node;
        }

        private int ResolveDefinitionId(ModuleDefinition definition)
        {
            for (int i = 0; i < _knownDefinitionCount; i++)
            {
                if (ReferenceEquals(_knownDefinitions[i], definition))
                {
                    return i + 1;
                }
            }

            if (_knownDefinitionCount == _knownDefinitions.Length)
            {
                Array.Resize(ref _knownDefinitions, _knownDefinitions.Length * 2);
            }

            _knownDefinitions[_knownDefinitionCount] = definition;
            _knownDefinitionCount++;
            return _knownDefinitionCount;
        }

        /// <summary>Vagonun görsel bileşeni; yoksa <c>null</c>. O(1), 0 GC.</summary>
        public ModuleView GetView(int moduleId)
            => (uint)moduleId < (uint)_viewsById.Length ? _viewsById[moduleId] : null;

        private void RegisterModuleVisual(DLNode<ShipModuleState> node, ModuleDefinition definition)
        {
            int moduleId = node.Value.ModuleId;
            if (moduleId >= _viewsById.Length)
            {
                int newSize = _viewsById.Length * 2;
                Array.Resize(ref _viewsById, newSize);
                Array.Resize(ref _definitionsById, newSize);
            }

            _definitionsById[moduleId] = definition;

            if (definition.Prefab == null)
            {
                Debug.LogWarning($"[ShipChainController] '{definition.name}' için Prefab atanmamış.", definition);
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : _shipTransform.position.y;
            var pos = new Vector3(node.Value.Position.X, planeY, node.Value.Position.Z);
            Quaternion rot = Quaternion.Euler(0f, node.Value.HeadingRadians * Mathf.Rad2Deg, 0f);
            GameObject instance = Instantiate(definition.Prefab, pos, rot);

            ModuleView view = instance.GetComponent<ModuleView>();
            if (view == null)
            {
                view = instance.AddComponent<ModuleView>();
            }

            view.SetFlame(_thrusters.Attach(view.transform));
            _viewsById[moduleId] = view;
            if (!_hullViewReady)
            {
                _hullViewReady = _hullView.UseStateMaterialsOf(view);
            }

            view.ApplyState(in node.Value, planeY, isDetached: false);
        }

        private void ApplyView(in ShipModuleState state, float planeY, bool isDetached)
        {
            int id = state.ModuleId;
            if ((uint)id >= (uint)_viewsById.Length)
            {
                return;
            }

            ModuleView view = _viewsById[id];
            if (view != null)
            {
                if (state.HealthStage == ModuleHealthStage.Destroyed)
                {
                    if (view.gameObject.activeSelf)
                    {
                        view.gameObject.SetActive(false);
                    }

                    return;
                }

                // Yeni bağlanan enkazın gerçek modeli burada görünür olur
                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                }

                view.ApplyState(in state, planeY, isDetached);
            }
        }

        private void HandleSegmentDetached(DLNode<ShipModuleState> detachedHead)
        {
            AudioFeedback.Current?.PlayAt(SfxKind.WagonDetach, detachedHead.Value.Position);

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            WagonDetached?.Invoke(detachedHead.Value.Kind);

            if (logEvents)
            {
                Debug.Log($"[ShipChainController] Arka vagon koptu (ModuleId: {detachedHead.Value.ModuleId}, Tür: {detachedHead.Value.Kind}).");
            }
        }

        private void HandleSegmentRecoupled()
        {
            AudioFeedback.Current?.Play(SfxKind.TowDock);

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            if (logEvents)
            {
                Debug.Log($"[ShipChainController] Kopan vagon/enkaz yeniden kenetlendi. Bağlı vagon sayısı: {_chain.AttachedCount}.");
            }
        }

        private void HandleBioCargoSpoiled(DLNode<ShipModuleState> bioNode)
        {
            if (logEvents)
            {
                Debug.LogWarning($"[ShipChainController] Biyo-Kargo bozuldu (ModuleId: {bioNode.Value.ModuleId})!");
            }
        }

        private void HandleModuleMalfunctioned(DLNode<ShipModuleState> node)
        {
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            if (logEvents)
            {
                Debug.LogWarning($"[ShipChainController] Vagon arızalandı: #{node.Value.ModuleId} ({node.Value.Kind}). Tamir için durup R'ye basın.");
            }
        }

        private void HandleModuleDestroyed(DLNode<ShipModuleState> destroyedNode)
        {
            AudioFeedback.Current?.PlayAt(SfxKind.Explosion, destroyedNode.Value.Position);

            int id = destroyedNode.Value.ModuleId;
            if ((uint)id < (uint)_viewsById.Length && _viewsById[id] != null)
            {
                _viewsById[id].gameObject.SetActive(false);
            }

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            WagonDestroyed?.Invoke(id, destroyedNode.Value.Kind);

            if (logEvents)
            {
                Debug.LogWarning($"[ShipChainController] Vagon patladı (%0): #{id} ({destroyedNode.Value.Kind})!");
            }
        }

        private void HandleModuleRemoved(DLNode<ShipModuleState> removedNode)
        {
            int id = removedNode.Value.ModuleId;
            if ((uint)id < (uint)_viewsById.Length && _viewsById[id] != null)
            {
                _viewsById[id].gameObject.SetActive(false);
            }

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }
        }

        private void HandleAttachBlocked()
        {
            if (logEvents)
            {
                Debug.LogWarning("[ShipChainController] Tren dolu (en fazla " + _chain.WagonLimit + " vagon, kokpit dahil): vagon eklenemedi.");
            }
        }

        private void HandleModuleRepaired(DLNode<ShipModuleState> repairedNode)
        {
            AudioFeedback.Current?.Play(SfxKind.RepairDone);
            float planeY = shipController != null ? shipController.FlightPlaneY : _shipTransform.position.y;
            ModuleRepaired?.Invoke(new Vector3(repairedNode.Value.Position.X, planeY, repairedNode.Value.Position.Z));

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }
        }

        private void HandleDerelictInspected(DLNode<ShipModuleState> derelictNode)
        {
            if (logEvents)
            {
                Debug.Log($"[ShipChainController] Enkaz içeriği istasyonda açığa çıktı (#{derelictNode.Value.ModuleId}): {derelictNode.Value.RevealedDerelictOutcome}");
            }
        }
    }
}
