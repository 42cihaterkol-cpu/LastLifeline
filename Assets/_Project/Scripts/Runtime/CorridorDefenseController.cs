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
        [SerializeField, Min(4f)] private float laneEdgeOffsetZ = 24f;
        [SerializeField, Min(0.5f)] private float spawnOffscreenMargin = 2.0f;
        [SerializeField, Min(0.2f)] private float warningSeconds = 1.2f;
        [SerializeField, Min(1f)] private float threatSpeed = 7.5f;
        [SerializeField, Min(1f)] private float threatHitPoints = 60f;
        [SerializeField, Min(1f)] private float threatDamage = 45f;
        [SerializeField, Min(1f)] private float showerHazardFactor = 2.0f;
        [SerializeField] private bool showerShortcutDensity = true;
        [SerializeField] private bool showWarningOverlay = true;

        private CorridorCombatSimulation _combat;
        private PooledEntity[] _threatViews;
        private int[] _threatViewIds;
        private Vector3 _asteroidBaseScale = Vector3.one;
        private bool _hasCachedAsteroidBaseScale;
        private float _topOffscreenOffsetZ;
        private float _bottomOffscreenOffsetZ;
        private float _topVisibleOffsetZ;
        private float _bottomVisibleOffsetZ;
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
            _threatViewIds = new int[maxThreats];
            _spawnTimer = spawnIntervalSeconds;
            ComputeCameraOffscreenBounds();
        }

        private void Start()
        {
            ComputeCameraOffscreenBounds();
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

                // SpawnDelay / Warning aşamasında havuz görselini sahneye çıkarma (Attacking olunca dışarıdan akarak görünür)
                if (!state.IsActive || state.Phase != ThreatPhase.Attacking)
                {
                    if (view != null)
                    {
                        if (_hasCachedAsteroidBaseScale)
                        {
                            view.transform.localScale = _asteroidBaseScale;
                        }

                        poolManager.ReturnAsteroid(view);
                        _threatViews[i] = null;
                        _threatViewIds[i] = 0;
                    }

                    continue;
                }

                if (view == null)
                {
                    var spawnPos = new Vector3(state.Position.X, planeY, state.Position.Z);
                    // Hız 0 ve uzun ömür: hareketi CorridorCombatSimulation yönetir, havuzdan 0 GC çekilir
                    view = poolManager.SpawnAsteroid(spawnPos, Quaternion.identity, Vector3.zero, 999f);
                    _threatViews[i] = view;
                    _threatViewIds[i] = 0;

                    if (view != null && !_hasCachedAsteroidBaseScale)
                    {
                        _asteroidBaseScale = view.transform.localScale;
                        _hasCachedAsteroidBaseScale = true;
                    }
                }

                if (view != null)
                {
                    // Aynı slot aynı karede yeni küçük bir parçayla yeniden kullanıldıysa ölçeği hemen güncelle (0 GC)
                    if (_threatViewIds[i] != state.ThreatId)
                    {
                        float sizeScale = state.SizeScale > 0f ? state.SizeScale : 1f;
                        view.transform.localScale = _asteroidBaseScale * sizeScale;
                        _threatViewIds[i] = state.ThreatId;
                    }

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

                // Alt kenar uyarıları dar görüş mesafesi nedeniyle SpawnDelay sırasında da alt sınırda net gösterilir
                if (t.IsPendingSpawnDelay && t.Side != ThreatSide.Bottom)
                {
                    continue;
                }

                Vector3 screenPos = mainCamera.WorldToScreenPoint(new Vector3(t.Position.X, planeY, t.Position.Z));
                if (screenPos.z <= 0f)
                {
                    continue;
                }

                float guiX = Mathf.Clamp(screenPos.x - 45f, 10f, Screen.width - 110f);
                float guiY = t.Phase == ThreatPhase.Warning && t.Side == ThreatSide.Bottom
                    ? Screen.height - 62f
                    : Mathf.Clamp(Screen.height - screenPos.y - 24f, 106f, Screen.height - 62f);

                if (t.Phase == ThreatPhase.Warning)
                {
                    GUI.color = t.Side == ThreatSide.Bottom ? new Color(1f, 0.72f, 0.15f, 1f) : Color.yellow;
                    GUI.Box(new Rect(guiX, guiY, 102f, 24f), t.Kind == ThreatKind.Pirate ? "! PIRATE !" : "! ASTEROID !");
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
            _combat.GetSidePacing(side, warningSeconds, out float spawnOffsetZ, out float pacedWarning, out float speedMult);
            float effectiveSpeed = threatSpeed * speedMult;
            float speedLeadX = hull.Speed > 0.1f
                ? Mathf.Clamp(hull.Speed * (pacedWarning + (spawnOffsetZ / Mathf.Max(1f, effectiveSpeed))) * 0.80f, 0f, 80f)
                : 0f;
            float leadOffsetX = ((_spawnCounter % 3 - 1) * 4f) + speedLeadX;
            var spawnPos = new FlightVector2(hull.Position.X + leadOffsetX, hull.Position.Z + (sideSign * spawnOffsetZ));
            float diagonalX = kind == ThreatKind.Pirate ? -1.8f : 0f;
            var velocity = new FlightVector2(diagonalX, -sideSign * effectiveSpeed);

            _combat.SpawnSideThreat(
                kind,
                side,
                spawnPos,
                velocity,
                pacedWarning,
                lifetimeSeconds: (spawnOffsetZ * 2.5f) / Mathf.Max(1f, effectiveSpeed),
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
            float baseAheadX = hull.Speed > 0.5f ? 2f : 6f;
            _combat.TriggerAsteroidShower(
                zoneCenterX: hull.Position.X + baseAheadX,
                zoneCenterZ: hull.Position.Z,
                laneEdgeOffsetZ: -1f, // Seçilen üst/alt kenara göre simülasyondaki asimetrik doğuş mesafesi kullanılır
                hazardFactor: showerHazardFactor,
                isShortcutRoute: showerShortcutDensity,
                warningSeconds: warningSeconds,
                asteroidSpeed: threatSpeed * 1.1f,
                trainSpeed: hull.Speed);
        }

        private void ComputeCameraOffscreenBounds()
        {
            float fallback = Mathf.Max(laneEdgeOffsetZ, CorridorCombatSimulation.DefaultLateralSpawnDistance);
            _topVisibleOffsetZ = Mathf.Max(4f, fallback - spawnOffscreenMargin);
            _bottomVisibleOffsetZ = Mathf.Max(4f, fallback - spawnOffscreenMargin);
            _topOffscreenOffsetZ = fallback;
            _bottomOffscreenOffsetZ = fallback;

            Camera cam = mainCamera != null ? mainCamera : Camera.main;
            if (cam != null)
            {
                float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
                float corridorZ = shipController != null ? shipController.CurrentState.Position.Z : 0f;
                var flightPlane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));

                bool hasTop = false;
                bool hasBottom = false;
                float maxTopZ = float.MinValue;
                float minBottomZ = float.MaxValue;

                // Üst ve alt görünür kenarların (sol, orta, sağ) koridor düzlemiyle kesişimi (0 GC)
                for (int s = 0; s < 3; s++)
                {
                    float vx = s * 0.5f;
                    Ray topRay = cam.ViewportPointToRay(new Vector3(vx, 1f, 0f));
                    if (flightPlane.Raycast(topRay, out float topEnter) && topEnter > 0f)
                    {
                        float hitZ = topRay.GetPoint(topEnter).z;
                        if (hitZ > maxTopZ) maxTopZ = hitZ;
                        hasTop = true;
                    }

                    Ray bottomRay = cam.ViewportPointToRay(new Vector3(vx, 0f, 0f));
                    if (flightPlane.Raycast(bottomRay, out float bottomEnter) && bottomEnter > 0f)
                    {
                        float hitZ = bottomRay.GetPoint(bottomEnter).z;
                        if (hitZ < minBottomZ) minBottomZ = hitZ;
                        hasBottom = true;
                    }
                }

                if (hasTop)
                {
                    _topVisibleOffsetZ = Mathf.Max(2f, maxTopZ - corridorZ);
                    _topOffscreenOffsetZ = Mathf.Max(4f, _topVisibleOffsetZ + spawnOffscreenMargin);
                }

                if (hasBottom)
                {
                    _bottomVisibleOffsetZ = Mathf.Max(2f, corridorZ - minBottomZ);
                    _bottomOffscreenOffsetZ = Mathf.Max(4f, _bottomVisibleOffsetZ + spawnOffscreenMargin);
                }
            }

            if (_combat != null)
            {
                _combat.SetLateralSpawnBounds(
                    _topOffscreenOffsetZ,
                    _bottomOffscreenOffsetZ,
                    _topVisibleOffsetZ,
                    _bottomVisibleOffsetZ);
            }
        }

        private void OnDrawGizmosSelected()
        {
            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            float centerX = shipController != null ? shipController.transform.position.x : transform.position.x;
            float centerZ = shipController != null ? shipController.transform.position.z : transform.position.z;
            float topOffset = _topOffscreenOffsetZ > 0f ? _topOffscreenOffsetZ : Mathf.Max(laneEdgeOffsetZ, CorridorCombatSimulation.DefaultLateralSpawnDistance);
            float bottomOffset = _bottomOffscreenOffsetZ > 0f ? _bottomOffscreenOffsetZ : Mathf.Max(laneEdgeOffsetZ, CorridorCombatSimulation.DefaultLateralSpawnDistance);

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.85f);
            Gizmos.DrawLine(new Vector3(centerX - 30f, planeY, centerZ + topOffset), new Vector3(centerX + 30f, planeY, centerZ + topOffset));
            Gizmos.DrawLine(new Vector3(centerX - 30f, planeY, centerZ - bottomOffset), new Vector3(centerX + 30f, planeY, centerZ - bottomOffset));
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
                if (!t.IsActive || t.IsPendingSpawnDelay)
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
