using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="ShipChain"/> simülasyonunu sahnedeki 6 vagon tipine (<c>Hull</c>, <c>BioCargo</c>,
    /// <c>Passenger</c>, <c>Freight</c>, <c>Turret</c>, <c>FuelCryo</c>) ve <see cref="ShipController"/>
    /// yatay koridor hareketine bağlayan ince <c>MonoBehaviour</c> köprüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yaşam döngüsü: <c>Awake</c> (referans önbellekleme + zincir kurulumu) →
    /// <c>OnEnable</c>/<c>OnDisable</c> (eşli event abonelikleri) → <c>Start</c> (başlangıç vagonları) →
    /// <c>Update</c> (test tuşları) → <c>FixedUpdate</c> (50 Hz bozulma sayacı, sürüklenme, kenetlenme) →
    /// <c>LateUpdate</c> (<c>Prev</c> bağlantısı üzerinden vagon takibi ve görsel senkronizasyon).
    /// </para>
    /// </summary>
    public sealed class ShipChainController : MonoBehaviour
    {
        [SerializeField] private ShipController shipController;
        [SerializeField] private ModuleDefinition[] initialModules;
        [SerializeField] private ModuleDefinition insertableModule;
        [SerializeField, Min(0.5f)] private float recoupleDistance = 3.5f;
        [SerializeField, Min(0f)] private float recoupleCooldown = 0.75f;
        [SerializeField, Min(0f)] private float detachedLinearDrag = 1.8f;
        [SerializeField] private bool enableDebugHotkeys = true;
        [SerializeField] private bool logEvents = true;

        private Transform _shipTransform;
        private ShipChain _chain;
        private ModuleView[] _viewsById = new ModuleView[16];
        private ModuleDefinition[] _definitionsById = new ModuleDefinition[16];
        private ModuleDefinition[] _knownDefinitions = new ModuleDefinition[8];
        private int _knownDefinitionCount;

        private bool _breakRequested;
        private bool _insertRequested;
        private bool _reverseRequested;

        /// <summary>Arka plandaki saf C# modüler vagon zinciri. O(1).</summary>
        public ShipChain Chain => _chain;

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
        }

        private void Start()
        {
            if (initialModules != null)
            {
                for (int i = 0; i < initialModules.Length; i++)
                {
                    if (initialModules[i] != null)
                    {
                        AttachModuleLast(initialModules[i]);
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
            if (kb.rKey.wasPressedThisFrame) _reverseRequested = true;
        }

        private void FixedUpdate()
        {
            if (_breakRequested)
            {
                _breakRequested = false;
                if (!_chain.HasDetachedSegment && _chain.AttachedCount > 1)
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

            if (_reverseRequested)
            {
                _reverseRequested = false;
                _chain.ReverseModules();
            }

            float dt = Time.fixedDeltaTime;
            _chain.TickCargoDecay(dt);
            _chain.StepDetached(dt, detachedLinearDrag);

            if (_chain.CanRecouple)
            {
                _chain.TryRecouple();
            }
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

            if (_chain.HasDetachedSegment)
            {
                for (DLNode<ShipModuleState> n = _chain.Detached.Head; n != null; n = n.Next)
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
            RegisterModuleVisual(node, definition);
            if (shipController != null)
            {
                shipController.SyncFuelCapacity();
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
                Debug.Log($"[ShipChainController] Kopan vagon yeniden kenetlendi. Bağlı vagon sayısı: {_chain.AttachedCount}.");
            }
        }

        private void HandleBioCargoSpoiled(DLNode<ShipModuleState> bioNode)
        {
            if (logEvents)
            {
                Debug.LogWarning($"[ShipChainController] Biyo-Kargo bozuldu (ModuleId: {bioNode.Value.ModuleId})!");
            }
        }
    }
}
