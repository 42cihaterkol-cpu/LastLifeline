using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="CorridorCombatSimulation"/> yan saldırı ve taret savunma çekirdeğini sahneye bağlayan
    /// ince <c>MonoBehaviour</c> köprüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Üst/alt kenarlardan uyarı işaretiyle gelen asteroid/korsan tehditlerini <see cref="SectorPoolManager"/>
    /// havuzundan çeker (0 <c>Instantiate</c>/<c>Destroy</c>), taret atışlarını mermi havuzuyla görselleştirir
    /// ve sol tıkla <b>Tıkla-Odaklan (Click-to-Focus)</b> hedef önceliği sağlar.
    /// </para>
    /// </summary>
    public sealed class CorridorDefenseController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private SectorPoolManager poolManager;
        [SerializeField] private RadioSignalFeed radioFeed;
        [SerializeField] private Camera mainCamera;

        [Header("Combat Settings")]
        [SerializeField, Min(4)] private int maxThreats = 48;
        [SerializeField, Min(1f)] private float turretRange = 7.0f;
        [SerializeField, Min(1f)] private float turretDamage = 30f;
        [SerializeField, Min(0.1f)] private float turretFireInterval = 0.45f;
        [SerializeField, Min(1f)] private float tracerSpeed = 48f;
        [SerializeField, Min(0.5f)] private float clickSelectRadius = 3f;

        [Header("Side-Lane Wave & Shower Spawner")]
        [SerializeField] private bool autoSpawnThreats = true;
        [SerializeField, Min(1f)] private float spawnIntervalSeconds = 4f;
        [SerializeField, Min(4f)] private float laneEdgeOffsetZ = 14f;
        [SerializeField, Min(0.2f)] private float warningSeconds = 1.2f;
        [SerializeField, Min(1f)] private float threatSpeed = 7.5f;
        [SerializeField, Min(1f)] private float threatHitPoints = 60f;
        [SerializeField, Min(1f)] private float threatDamage = 45f;
        [SerializeField, Min(1f)] private float showerHazardFactor = 2.0f;
        [SerializeField] private bool showerShortcutDensity = true;
        [SerializeField] private bool showWarningOverlay = true;

        private CorridorCombatSimulation _combat;
        private PooledEntity[] _threatViews;
        private float _spawnTimer;
        private int _spawnCounter;
        private bool _spawnRequested;
        private bool _showerRequested;
        private bool _clickRequested;
        private Vector2 _pendingClickScreenPos;

        /// <summary>Arka plandaki saf C# yan tehdit ve taret savunma simülasyonu. O(1).</summary>
        public CorridorCombatSimulation Combat => _combat;

        private void Awake()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            _combat = new CorridorCombatSimulation(maxThreats, turretRange, turretDamage, turretFireInterval);
            _threatViews = new PooledEntity[maxThreats];
            _spawnTimer = spawnIntervalSeconds;
        }

        private void OnEnable()
        {
            if (_combat == null)
            {
                return;
            }

            _combat.ThreatWarningStarted += HandleThreatWarningStarted;
            _combat.TurretFired += HandleTurretFired;
            _combat.ThreatImpactedModule += HandleThreatImpactedModule;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame) _spawnRequested = true;
                if (kb.jKey.wasPressedThisFrame) _showerRequested = true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                _pendingClickScreenPos = mouse.position.ReadValue();
                _clickRequested = true;
            }
        }

        private void FixedUpdate()
        {
            if (chainController == null || chainController.Chain == null)
            {
                return;
            }

            if (_clickRequested)
            {
                _clickRequested = false;
                TryFocusThreatAtScreenPoint(_pendingClickScreenPos);
            }

            if (autoSpawnThreats)
            {
                _spawnTimer -= Time.fixedDeltaTime;
                if (_spawnTimer <= 0f)
                {
                    _spawnTimer = spawnIntervalSeconds;
                    _spawnRequested = true;
                }
            }

            if (_spawnRequested)
            {
                _spawnRequested = false;
                SpawnSideThreatWave();
            }

            if (_showerRequested)
            {
                _showerRequested = false;
                TriggerAsteroidShowerAhead();
            }

            chainController.SyncChainPositionsForCombat();
            _combat.SyncDetachedModulePositions(chainController.Chain);
            _combat.Step(chainController.Chain, Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (poolManager == null || _combat == null)
            {
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;

            for (int i = 0; i < _threatViews.Length; i++)
            {
                ref readonly SideThreatState state = ref _combat.GetThreatSlot(i);
                PooledEntity view = _threatViews[i];

                if (!state.IsActive)
                {
                    if (view != null)
                    {
                        poolManager.ReturnAsteroid(view);
                        _threatViews[i] = null;
                    }

                    continue;
                }

                if (view == null)
                {
                    var spawnPos = new Vector3(state.Position.X, planeY, state.Position.Z);
                    // Hız 0 ve uzun ömür: hareketi CorridorCombatSimulation yönetir, havuzdan 0 GC çekilir
                    view = poolManager.SpawnAsteroid(spawnPos, Quaternion.identity, Vector3.zero, 999f);
                    _threatViews[i] = view;
                }

                if (view != null)
                {
                    view.transform.position = new Vector3(state.Position.X, planeY, state.Position.Z);
                }
            }
        }

        private void OnDisable()
        {
            if (_combat == null)
            {
                return;
            }

            _combat.ThreatWarningStarted -= HandleThreatWarningStarted;
            _combat.TurretFired -= HandleTurretFired;
            _combat.ThreatImpactedModule -= HandleThreatImpactedModule;
        }

        private void OnGUI()
        {
            if (!showWarningOverlay || _combat == null || mainCamera == null)
            {
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            int focusedId = _combat.FocusedThreatId;

            for (int i = 0; i < _combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (!t.IsActive)
                {
                    continue;
                }

                Vector3 screenPos = mainCamera.WorldToScreenPoint(new Vector3(t.Position.X, planeY, t.Position.Z));
                if (screenPos.z <= 0f)
                {
                    continue;
                }

                float guiX = Mathf.Clamp(screenPos.x - 45f, 10f, Screen.width - 100f);
                float guiY = Mathf.Clamp(Screen.height - screenPos.y - 24f, 40f, Screen.height - 40f);

                if (t.Phase == ThreatPhase.Warning)
                {
                    GUI.color = Color.yellow;
                    GUI.Box(new Rect(guiX, guiY, 95f, 24f), t.Kind == ThreatKind.Pirate ? "! PIRATE !" : "! ASTEROID !");
                    GUI.color = Color.white;
                }
                else if (t.ThreatId == focusedId)
                {
                    GUI.color = Color.red;
                    GUI.Box(new Rect(guiX, guiY, 95f, 24f), "[FOCUS LOCK]");
                    GUI.color = Color.white;
                }
            }
        }

        /// <summary>Üst veya alt koridor kenarından tekil yan tehdit (<c>SingleAsteroid</c> / <c>Pirate</c>) üretir. O(C), 0 GC.</summary>
        public void SpawnSideThreatWave()
        {
            if (shipController == null)
            {
                return;
            }

            _spawnCounter++;
            ShipFlightState hull = shipController.CurrentState;
            ThreatSide side = (_spawnCounter % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom;
            ThreatKind kind = (_spawnCounter % 3 == 0) ? ThreatKind.Pirate : ThreatKind.SingleAsteroid;

            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            float leadOffsetX = (_spawnCounter % 3 - 1) * 4f;
            var spawnPos = new FlightVector2(hull.Position.X + leadOffsetX, hull.Position.Z + (sideSign * laneEdgeOffsetZ));
            float diagonalX = kind == ThreatKind.Pirate ? -1.8f : 0f;
            var velocity = new FlightVector2(diagonalX, -sideSign * threatSpeed);

            _combat.SpawnSideThreat(
                kind,
                side,
                spawnPos,
                velocity,
                warningSeconds,
                lifetimeSeconds: (laneEdgeOffsetZ * 2.5f) / threatSpeed,
                hitPoints: threatHitPoints,
                damage: threatDamage);
        }

        /// <summary>Mekiğin ilerisindeki koridor bölgesinde çok dalgalı Asteroid Yağmuru başlatır. O(W × C), 0 GC.</summary>
        public void TriggerAsteroidShowerAhead()
        {
            if (shipController == null || _combat == null)
            {
                return;
            }

            ShipFlightState hull = shipController.CurrentState;
            _combat.TriggerAsteroidShower(
                zoneCenterX: hull.Position.X + 8f,
                zoneCenterZ: hull.Position.Z,
                laneEdgeOffsetZ: laneEdgeOffsetZ,
                hazardFactor: showerHazardFactor,
                isShortcutRoute: showerShortcutDensity,
                warningSeconds: warningSeconds,
                asteroidSpeed: threatSpeed * 1.1f);
        }

        private void TryFocusThreatAtScreenPoint(Vector2 screenPoint)
        {
            if (mainCamera == null || _combat == null)
            {
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            Ray ray = mainCamera.ScreenPointToRay(screenPoint);
            var plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
            if (!plane.Raycast(ray, out float enter))
            {
                return;
            }

            Vector3 hitPoint = ray.GetPoint(enter);
            float bestDistSq = clickSelectRadius * clickSelectRadius;
            int bestThreatId = 0;

            for (int i = 0; i < _combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (!t.IsActive)
                {
                    continue;
                }

                float dx = t.Position.X - hitPoint.x;
                float dz = t.Position.Z - hitPoint.z;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    bestThreatId = t.ThreatId;
                }
            }

            if (bestThreatId > 0)
            {
                _combat.SetFocusTarget(bestThreatId);
            }
        }

        private void HandleThreatWarningStarted(SideThreatState threat)
        {
            if (radioFeed != null)
            {
                radioFeed.PublishSignal(SignalPriority.Hazard, senderSectorId: 1, messageCode: 3000 + threat.ThreatId);
            }
        }

        private void HandleTurretFired(TurretShotEvent shot)
        {
            if (poolManager == null || chainController == null || chainController.Chain == null)
            {
                return;
            }

            // Ateşleyen taretin ve hedef tehdidin konumunu bulup havuzdan mermi izi fırlat (0 GC)
            FlightVector2 turretPos = default;
            bool foundTurret = false;
            for (DLNode<ShipModuleState> n = chainController.Chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == shot.TurretModuleId)
                {
                    turretPos = n.Value.Position;
                    foundTurret = true;
                    break;
                }
            }

            if (!foundTurret)
            {
                return;
            }

            FlightVector2 targetPos = default;
            bool foundTarget = false;
            for (int i = 0; i < _combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (t.IsActive && t.ThreatId == shot.TargetThreatId)
                {
                    targetPos = t.Position;
                    foundTarget = true;
                    break;
                }
            }

            if (!foundTarget)
            {
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            var origin = new Vector3(turretPos.X, planeY, turretPos.Z);
            var target = new Vector3(targetPos.X, planeY, targetPos.Z);
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance < 0.01f)
            {
                return;
            }

            Vector3 dir = delta / distance;
            float travelTime = Mathf.Clamp(distance / tracerSpeed, 0.05f, 1.5f);
            poolManager.SpawnProjectile(origin, Quaternion.LookRotation(dir, Vector3.up), dir * tracerSpeed, travelTime);

            // Havuzlanmış parçalanma kıvılcımları (0 Instantiate / Destroy, 0 GC)
            if (shot.TargetDestroyed)
            {
                SpawnPooledShatterBurst(target);
            }
        }

        private void SpawnPooledShatterBurst(Vector3 center)
        {
            const float sparkSpeed = 11f;
            const float sparkLifetime = 0.28f;
            poolManager.SpawnProjectile(center, Quaternion.identity, new Vector3(sparkSpeed, 0f, sparkSpeed), sparkLifetime);
            poolManager.SpawnProjectile(center, Quaternion.identity, new Vector3(-sparkSpeed, 0f, sparkSpeed), sparkLifetime);
            poolManager.SpawnProjectile(center, Quaternion.identity, new Vector3(sparkSpeed, 0f, -sparkSpeed), sparkLifetime);
            poolManager.SpawnProjectile(center, Quaternion.identity, new Vector3(-sparkSpeed, 0f, -sparkSpeed), sparkLifetime);
        }

        private void HandleThreatImpactedModule(ThreatImpactEvent impact)
        {
            if (impact.SegmentDetached && radioFeed != null)
            {
                radioFeed.PublishSignal(SignalPriority.Distress, senderSectorId: 1, messageCode: 4000 + impact.HitModuleId);
            }
        }
    }
}
