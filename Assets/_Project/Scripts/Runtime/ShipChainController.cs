using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="ShipChain"/> simülasyonunu sahnedeki 7 vagon tipine, 3 aşamalı hasar döngüsüne,
    /// zincirleme bölünmeye, sabit durarak tamire (<c>R</c>) ve enkaz avcılığına (<c>U</c>) bağlayan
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
        [SerializeField] private ModuleDefinition insertableModule;
        [SerializeField] private ModuleDefinition derelictModule;
        [SerializeField, Min(0.5f)] private float recoupleDistance = 3.5f;
        [SerializeField, Min(0f)] private float recoupleCooldown = 0.75f;
        [SerializeField, Min(0f)] private float detachedLinearDrag = 1.8f;
        [SerializeField] private bool enableDebugHotkeys = true;
        [SerializeField] private bool logEvents = true;

        private Transform _shipTransform;
        private ShipChain _chain;
        private bool _wasRecoupleBlocked;
        private ModuleView[] _viewsById = new ModuleView[16];
        private ModuleDefinition[] _definitionsById = new ModuleDefinition[16];
        private ModuleDefinition[] _knownDefinitions = new ModuleDefinition[8];
        private int _knownDefinitionCount;

        private bool _breakRequested;
        private bool _insertRequested;
        private bool _repairRequested;
        private bool _derelictRequested;
        private int _derelictOutcomeCounter;

        /// <summary>Arka plandaki saf C# modüler vagon zinciri. O(1).</summary>
        public ShipChain Chain => _chain;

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
                ModuleSpec.CreateHull(),
                recoupleDistance,
                recoupleCooldown,
                new FlightVector2(startPos.x, startPos.z),
                startHeadingRad);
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
            if (initialModules != null)
            {
                for (int i = 0; i < initialModules.Length; i++)
                {
                    if (initialModules[i] != null)
                    {
                        DLNode<ShipModuleState> node = AttachModuleLast(initialModules[i]);
                        if (loadInitialModules && node != null)
                        {
                            _chain.LoadPayload(node, node.Value.CargoCapacity);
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
            if (!enableDebugHotkeys)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.bKey.wasPressedThisFrame) _breakRequested = true;
            if (kb.iKey.wasPressedThisFrame) _insertRequested = true;
            if (kb.rKey.wasPressedThisFrame) _repairRequested = true;
            if (kb.uKey.wasPressedThisFrame) _derelictRequested = true;
        }

        private void FixedUpdate()
        {
            if (_breakRequested)
            {
                _breakRequested = false;
                if (_chain.AttachedCount > 1)
                {
                    DLNode<ShipModuleState> breakAfter = _chain.AttachedCount > 2
                        ? _chain.Hull.Next
                        : _chain.Hull;
                    FlightVector2 forward = breakAfter.Value.Forward;
                    var drift = new FlightVector2(-forward.X * 2f, -forward.Z * 2f);
                    _chain.TryBreakAfter(breakAfter, drift);
                }
            }

            if (_insertRequested)
            {
                _insertRequested = false;
                if (insertableModule != null)
                {
                    InsertModuleAfterHull(insertableModule);
                }
            }

            if (_repairRequested)
            {
                _repairRequested = false;
                TryRepairStationary();
            }

            if (_derelictRequested)
            {
                _derelictRequested = false;
                SpawnDerelictAhead();
            }

            float dt = Time.fixedDeltaTime;
            _chain.TickCargoDecay(dt);
            _chain.StepDetached(dt, detachedLinearDrag);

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

            float planeY = shipController.FlightPlaneY;

            for (DLNode<ShipModuleState> n = _chain.Attached.Head.Next; n != null; n = n.Next)
            {
                ApplyView(in n.Value, planeY, isDetached: false);
            }

            int maxSlots = _chain.MaxDetachedSegmentSlots;
            for (int s = 0; s < maxSlots; s++)
            {
                if (!_chain.IsDetachedSegmentActive(s))
                {
                    continue;
                }

                for (DLNode<ShipModuleState> n = _chain.GetDetachedSegment(s).Head; n != null; n = n.Next)
                {
                    ApplyView(in n.Value, planeY, isDetached: true);
                }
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

        /// <summary>Mekik duruyorken (<c>Speed == 0</c>) <c>Freight</c> yedek parçasıyla sarı arızalı vagonu tamir eder.</summary>
        public RepairResult TryRepairStationary()
        {
            float speed = shipController != null ? shipController.CurrentState.Speed : 0f;
            RepairResult result = _chain.TryRepairMalfunctioningModule(speed);

            if (result.Succeeded)
            {
                LastRepairMessage = $"Tamir tamamlandi (Vagon #{result.RepairedModuleId}). Kalan yedek parca: {result.RemainingSpareParts}";
            }
            else
            {
                LastRepairMessage = result.FailReason switch
                {
                    RepairFailReason.ShipMoving => "Tamir icin mekik tamamen durmalidir (Speed == 0)!",
                    RepairFailReason.NoMalfunctioningModule => "Arizali (<= %30) vagon bulunmuyor.",
                    RepairFailReason.NoSpareParts => "Freight vagonunda tamir yedek parcasi kalmadi!",
                    _ => string.Empty,
                };
            }

            if (logEvents && !string.IsNullOrEmpty(LastRepairMessage))
            {
                Debug.Log($"[ShipChainController] {LastRepairMessage}");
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

        /// <summary>Mekiğin gerisine/ilerisine gizli içerikli sahipsiz bir enkaz vagonu (<c>Salvage</c>) bırakır.</summary>
        public DLNode<ShipModuleState> SpawnDerelictAhead(ModuleDefinition definition = null, DerelictRevealOutcome? outcome = null)
        {
            ModuleDefinition chosen = definition != null
                ? definition
                : (derelictModule != null ? derelictModule : (insertableModule != null ? insertableModule : (initialModules != null && initialModules.Length > 0 ? initialModules[0] : null)));
            if (chosen == null)
            {
                return null;
            }

            DerelictRevealOutcome hidden = outcome ?? (DerelictRevealOutcome)((_derelictOutcomeCounter++ % 4) + 1);
            ShipFlightState hull = shipController != null ? shipController.CurrentState : default;
            FlightVector2 forward = hull.Forward;
            var spawnPos = new FlightVector2(hull.Position.X - (forward.X * 11f), hull.Position.Z - (forward.Z * 11f));

            int definitionId = ResolveDefinitionId(chosen);
            DLNode<ShipModuleState> node = _chain.SpawnDerelictWagon(
                chosen.ToSpec(definitionId),
                spawnPos,
                hull.HeadingRadians,
                hidden);

            if (node != null)
            {
                RegisterModuleVisual(node, chosen);
                if (logEvents)
                {
                    Debug.Log($"[ShipChainController] Suruklenen gizli enkaz sinyali belirdi (#{node.Value.ModuleId}). Geri gidip kenetleyin.");
                }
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

            _viewsById[moduleId] = view;
            view.ApplyState(in node.Value, planeY, isDetached: node.Value.IsUninspectedDerelict);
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

                view.ApplyState(in state, planeY, isDetached);
            }
        }

        private void HandleSegmentDetached(DLNode<ShipModuleState> detachedHead)
        {
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            if (logEvents)
            {
                Debug.Log($"[ShipChainController] Arka vagon koptu (ModuleId: {detachedHead.Value.ModuleId}, Tür: {detachedHead.Value.Kind}).");
            }
        }

        private void HandleSegmentRecoupled()
        {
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
                Debug.LogWarning($"[ShipChainController] Vagon arızalandı (<= %30): #{node.Value.ModuleId} ({node.Value.Kind}). Tamir için durup R'ye basın.");
            }
        }

        private void HandleModuleDestroyed(DLNode<ShipModuleState> destroyedNode)
        {
            int id = destroyedNode.Value.ModuleId;
            if ((uint)id < (uint)_viewsById.Length && _viewsById[id] != null)
            {
                _viewsById[id].gameObject.SetActive(false);
            }

            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
            }

            if (logEvents)
            {
                Debug.LogError($"[ShipChainController] Vagon patladı (%0): #{id} ({destroyedNode.Value.Kind})!");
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
                Debug.LogWarning("[ShipChainController] Tren dolu (en fazla 12 vagon, kokpit dahil): vagon eklenemedi.");
            }
        }

        private void HandleModuleRepaired(DLNode<ShipModuleState> repairedNode)
        {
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
