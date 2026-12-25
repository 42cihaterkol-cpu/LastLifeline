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

        [Header("Rastgele Asteroit Yağmuru (etap başına)")]
        [SerializeField, Range(0f, 1f)] private float safeShowerChance = 0.2f;
        [SerializeField, Range(0f, 1f)] private float shortcutShowerChance = 0.7f;
        [SerializeField, Min(0f)] private float showerGraceSeconds = 10f;
        [SerializeField] private bool showWarningOverlay = true;

        [Header("Güneş Fırtınası (fırtınalı hatta)")]
        [SerializeField, Range(0f, 1f)] private float stormShowerChance = 0.9f;
        [Tooltip("Tekil asteroitlerin geliş aralığı bu oranla çarpılır; 0.5 iki kat sık demektir.")]
        [SerializeField, Range(0.2f, 1f)] private float stormSpawnIntervalScale = 0.5f;

        [Header("Korsan Baskını (etap başına)")]
        [SerializeField, Range(0f, 1f)] private float safeRaidChance = 0.1f;
        [SerializeField, Range(0f, 1f)] private float shortcutRaidChance = 0.4f;
        [Tooltip("Aynı anda en fazla gemi. Baskında 1 ile bu sayı arasında gemi gelir.")]
        [SerializeField, Range(1, 4)] private int raidMaxShips = 2;
        [Tooltip("Gelen geminin ağır akıncı olma olasılığı; kalanı hızlı avcıdır.")]
        [SerializeField, Range(0f, 1f)] private float heavyRaiderShare = 0.7f;
        [Tooltip("Trenin Shift'siz hızına oranı. Trenin Shift hızı 1.5 kattır; altında kalan gemi geride kalır.")]
        [SerializeField, Min(1f)] private float heavySpeedFactor = 1.15f;
        [SerializeField, Min(1f)] private float hunterSpeedFactor = 1.9f;
        [SerializeField, Min(1f)] private float raiderHitPoints = 60f;
        [SerializeField, Min(0f)] private float raiderShotDamage = 8f;
        [SerializeField, Min(0.1f)] private float raiderFireInterval = 2f;
        [SerializeField, Min(1f)] private float raiderFireRange = 7f;
        [SerializeField, Min(1f)] private float raiderShotSpeed = 26f;
        [Tooltip("Gemi bu süre içinde yok edilemezse çekilip gider.")]
        [SerializeField, Min(1f)] private float raidDurationSeconds = 20f;
        [SerializeField, Min(2f)] private float raiderSideDistance = 4.5f;
        [SerializeField, Min(1f)] private float raiderApproachSpeed = 12f;
        [SerializeField, Min(0.1f)] private float heavyRaiderScale = 1.25f;
        [SerializeField, Min(0.1f)] private float hunterRaiderScale = 0.85f;
        [Tooltip("Kalkıştan sonra baskın gelmeyen süre (sn).")]
        [SerializeField, Min(0f)] private float raidGraceSeconds = 2.5f;
        [Tooltip("İstasyon bölgesine bu mesafe kala korsanlar çekilir.")]
        [SerializeField, Min(0f)] private float raidStationMargin = 10f;

        [Header("İstasyon Güvenli Bölgesi")]
        [SerializeField, Min(0f)] private float stationShatterDistance = 60f;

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
        private XorShift32 _showerRng;
        private bool _showerPending;
        private bool _showerOnShortcut;
        private float _showerAtProgress;
        private bool _legStorm;
        private bool _showerFromStorm;
        private XorShift32 _raidRng;
        private bool _raidPending;
        private float _raidAtFraction;
        private float _legSeconds;
        private bool _clickRequested;
        private Vector2 _pendingClickScreenPos;

        /// <summary>Arka plandaki saf C# yan tehdit ve taret savunma simülasyonu. O(1).</summary>
        public CorridorCombatSimulation Combat => _combat;

        /// <summary>Güvenli etapta yağmur olasılığı (yüzde). O(1).</summary>
        public int SafeShowerPercent => Mathf.RoundToInt(safeShowerChance * 100f);

        /// <summary>Kestirme etapta yağmur olasılığı (yüzde). O(1).</summary>
        public int ShortcutShowerPercent => Mathf.RoundToInt(shortcutShowerChance * 100f);

        /// <summary>Fırtınalı hatta yağmur olasılığı (yüzde); hattın kendi riskinden düşük olamaz. O(1).</summary>
        public int GetStormShowerPercent(bool shortcut)
        {
            return Mathf.RoundToInt(Mathf.Max(stormShowerChance, shortcut ? shortcutShowerChance : safeShowerChance) * 100f);
        }

        /// <summary>
        /// Gidilen hatta güneş fırtınası olup olmadığını bildirir; her kare çağrılabilir. Başlayınca tekil asteroitler
        /// sıklaşır ve yağmur olasılığı fırtına değerine çıkar, bitince bekleyen fırtına yağmuru iptal olur. O(1), 0 GC.
        /// </summary>
        public void SetLegStorm(bool active)
        {
            if (active == _legStorm)
            {
                return;
            }

            _legStorm = active;
            if (!active)
            {
                _showerPending &= !_showerFromStorm;
                _showerFromStorm = false;
                return;
            }

            _spawnTimer = Mathf.Min(_spawnTimer, spawnIntervalSeconds * stormSpawnIntervalScale);
            if (_showerPending || _combat == null || _combat.IsAsteroidShowerActive)
            {
                return;
            }

            // Kalkışta yağmur çıkmadıysa yalnızca aradaki fark kadar yeniden şans verilir
            float baseChance = _showerOnShortcut ? shortcutShowerChance : safeShowerChance;
            float extra = baseChance >= 1f ? 0f : (stormShowerChance - baseChance) / (1f - baseChance);
            _showerPending = _showerFromStorm = _showerRng.NextFloat01() < extra;
        }

        /// <summary>
        /// Zaman Pusulası sararken fırtına durumunu kayda uydurur; <see cref="SetLegStorm"/> gibi yeni yağmur şansı
        /// çekmez, fırtına yeniden başlayınca o bir kez çeker. O(1), 0 GC.
        /// </summary>
        public void RestoreLegStorm(bool active)
        {
            _legStorm = active;
            if (!active)
            {
                _showerPending &= !_showerFromStorm;
                _showerFromStorm = false;
            }
        }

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
            _showerRng = new XorShift32((uint)System.Environment.TickCount);
            _raidRng = new XorShift32((uint)System.Environment.TickCount * 0x9E3779B9u);
            ApplyRaiderSettings();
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
            _combat.AsteroidShowerStarted += HandleAsteroidShowerStartedAudio;
            _combat.AsteroidDestroyed += HandleAsteroidDestroyed;
            _combat.RaiderFired += HandleRaiderFired;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                _pendingClickScreenPos = mouse.position.ReadValue();
                _clickRequested = true;
            }
        }

        private bool _safeZone;
        private bool _nearStation;
        private bool _rewinding;
        private bool _sheltered;

        /// <summary>Hedef istasyona bu mesafe kala tehditler parçalanır. O(1).</summary>
        public float StationShatterDistance => stationShatterDistance;

        /// <summary>
        /// Trenin istasyon yaklaşma bölgesinde olup olmadığını bildirir. Bölgeye girerken sahadaki tehditler
        /// parçalanır, içeride yenisi üretilmez. O(n), 0 GC.
        /// </summary>
        public void SetStationApproach(bool near)
        {
            if (near == _nearStation)
            {
                return;
            }

            _nearStation = near;
            if (!near || _combat == null)
            {
                return;
            }

            // Mermi havuzu taşmasın diye aynı anda en fazla 12 tehdit için kıvılcım çıkar
            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            int bursts = 0;
            for (int i = 0; i < _combat.MaxThreats && bursts < 12 && poolManager != null; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (t.IsActive && t.Phase == ThreatPhase.Attacking && t.Raider == RaiderType.None)
                {
                    SpawnPooledShatterBurst(new Vector3(t.Position.X, planeY, t.Position.Z));
                    bursts++;
                }
            }

            if (bursts > 0)
            {
                AudioFeedback.Current?.Play(SfxKind.AsteroidBreak);
            }

            _showerPending = false;
            _raidPending = false;
            _combat.Clear();
        }

        /// <summary>
        /// Zaman Pusulası geri sarmaya başlayınca sahadaki asteroit, korsan ve yağmuru temizler; sürerken yenisi
        /// üretilmez. Bitince ilk asteroit tam aralık sonra gelir. O(n), 0 GC.
        /// </summary>
        public void SetRewinding(bool rewinding)
        {
            _rewinding = rewinding;
            if (rewinding)
            {
                _combat?.Clear();
            }

            _clickRequested = false;
            _spawnRequested = false;
            _spawnTimer = spawnIntervalSeconds * (_legStorm ? stormSpawnIntervalScale : 1f);
        }

        /// <summary>
        /// Yakıt tankeri yanımızdayken sahadaki tehditleri temizler ve yenisini durdurur; bekleyen yağmur ve baskın
        /// tanker gittikten sonra gelebilir. O(n), 0 GC.
        /// </summary>
        public void SetSheltered(bool sheltered)
        {
            _sheltered = sheltered;
            if (sheltered)
            {
                _combat?.Clear();
            }

            _clickRequested = false;
            _spawnRequested = false;
            _spawnTimer = spawnIntervalSeconds * (_legStorm ? stormSpawnIntervalScale : 1f);
        }

        /// <summary>İstasyon güvenli bölgesi: açıkken tehditler temizlenir ve yenisi üretilmez. O(n), 0 GC.</summary>
        public void SetSafeZone(bool safe)
        {
            _safeZone = safe;
            _nearStation = false;
            if (safe)
            {
                _legStorm = false;
                _showerFromStorm = false;
                _showerPending = false;
                _raidPending = false;
                _combat?.Clear();
            }
        }

        /// <summary>Yeni etap başlarken yağmur ve korsan baskını olup olmayacağını, yolun neresinde başlayacaklarını çeker. O(1), 0 GC.</summary>
        public void BeginLeg(bool shortcut)
        {
            _legSeconds = 0f;
            _legStorm = false;
            _showerFromStorm = false;
            _showerOnShortcut = shortcut;
            _showerPending = _showerRng.NextFloat01() < (shortcut ? shortcutShowerChance : safeShowerChance);
            _showerAtProgress = _showerRng.NextRange(0.2f, 0.6f);
            _raidPending = _raidRng.NextFloat01() < (shortcut ? shortcutRaidChance : safeRaidChance);
            _raidAtFraction = _raidRng.NextRange(0.1f, 0.45f);
        }

        /// <summary>
        /// Bekleyen baskını, yolun çekilen noktası geçildiyse başlatır; yağmur sürüyorsa bitmesini bekler. İstasyon
        /// bölgesine yaklaşınca sahadaki korsanları çeker. O(C + M), 0 GC.
        /// </summary>
        public void UpdateLegRaid(float progress, float legLength)
        {
            if (_safeZone || _nearStation || _sheltered || _combat == null)
            {
                return;
            }

            float usable = legLength - stationShatterDistance - raidStationMargin;
            if (progress >= usable)
            {
                _raidPending = false;
                _combat.WithdrawRaiders();
                return;
            }

            if (!_raidPending || _legSeconds < raidGraceSeconds || progress < usable * _raidAtFraction
                || _combat.IsAsteroidShowerActive || chainController == null || chainController.Chain == null)
            {
                return;
            }

            _raidPending = false;
            ApplyRaiderSettings();
            int ships = 1 + Mathf.Min(raidMaxShips - 1, (int)(_raidRng.NextFloat01() * raidMaxShips));
            bool top = _raidRng.NextBool();
            for (int i = 0; i < ships; i++)
            {
                // İkinci gemi karşı yandan gelir
                ThreatSide side = top == (i % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom;
                RaiderType type = _raidRng.NextFloat01() < heavyRaiderShare ? RaiderType.Heavy : RaiderType.Hunter;
                _combat.SpawnRaider(chainController.Chain, type, side, warningSeconds + (i * 0.6f));
            }
        }

        private void ApplyRaiderSettings()
        {
            // Hız sınırları trenin o anki dizilimine göre hesaplanır; ağır trende de Shift aynı işe yarar
            float cruise = Mathf.Max(1f, shipController != null ? shipController.EstimateCruiseSpeed() : 0f);
            _combat.ConfigureRaiders(new RaiderSettings
            {
                MaxShips = raidMaxShips,
                HitPoints = raiderHitPoints,
                ShotDamage = raiderShotDamage,
                FireInterval = raiderFireInterval,
                FireRange = raiderFireRange,
                DurationSeconds = raidDurationSeconds,
                SideDistance = raiderSideDistance,
                ApproachSpeed = raiderApproachSpeed,
                HeavyMaxSpeed = cruise * heavySpeedFactor,
                HunterMaxSpeed = cruise * hunterSpeedFactor,
                HeavySizeScale = heavyRaiderScale,
                HunterSizeScale = hunterRaiderScale,
            });
        }

        private const float AsteroidAudioRange = 22f;
        private const float RaiderAudioRange = 28f;

        /// <summary>
        /// Yakındaki düşman gemileri için tek motor döngüsünün hedef ses düzeyini (<c>0 .. 0.20</c>) hesaplar.
        /// O(M), 0 GC.
        /// </summary>
        public float CalculateRaiderAudioVolume()
        {
            if (_combat == null || _safeZone || _nearStation || _rewinding || _sheltered)
            {
                return 0f;
            }

            ShipChain chain = chainController != null ? chainController.Chain : null;
            if (chain == null || chain.Hull == null)
            {
                return 0f;
            }

            FlightVector2 headPos = chain.Hull.Value.Position;
            FlightVector2 tailPos = chain.Attached.Tail != null ? chain.Attached.Tail.Value.Position : headPos;
            float minX = headPos.X < tailPos.X ? headPos.X : tailPos.X;
            float maxX = headPos.X > tailPos.X ? headPos.X : tailPos.X;
            float trainZ = headPos.Z;

            float nearestSq = RaiderAudioRange * RaiderAudioRange;
            bool found = false;
            int maxThreats = _combat.MaxThreats;
            for (int i = 0; i < maxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (!t.IsActive || t.Phase != ThreatPhase.Attacking || t.Kind != ThreatKind.Pirate)
                {
                    continue;
                }

                float clampedX = Mathf.Clamp(t.Position.X, minX, maxX);
                float dx = t.Position.X - clampedX;
                float dz = t.Position.Z - trainZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq < nearestSq)
                {
                    nearestSq = distSq;
                    found = true;
                }
            }

            if (!found)
            {
                return 0f;
            }

            float proximity = 1f - (Mathf.Sqrt(nearestSq) / RaiderAudioRange);
            return AudioFeedback.RaiderEngineMaxVolume * proximity;
        }

        /// <summary>
        /// Asteroit yağmuru veya yakındaki tekil asteroitler için hedef döngü ses düzeyini (<c>0 .. 0.35</c>) hesaplar.
        /// Yağmurda <c>0.35</c>; yakındaki asteroitlerde trene en yakın mesafeye göre daha kısık (<c>0 .. 0.22</c>).
        /// O(M), 0 GC.
        /// </summary>
        public float CalculateAsteroidAudioVolume()
        {
            if (_combat == null || _safeZone || _nearStation || _rewinding || _sheltered)
            {
                return 0f;
            }

            if (_combat.IsAsteroidShowerActive)
            {
                return AudioFeedback.AsteroidShowerVolume;
            }

            ShipChain chain = chainController != null ? chainController.Chain : null;
            if (chain == null || chain.Hull == null)
            {
                return 0f;
            }

            FlightVector2 headPos = chain.Hull.Value.Position;
            FlightVector2 tailPos = chain.Attached.Tail != null ? chain.Attached.Tail.Value.Position : headPos;
            float minX = headPos.X < tailPos.X ? headPos.X : tailPos.X;
            float maxX = headPos.X > tailPos.X ? headPos.X : tailPos.X;
            float trainZ = headPos.Z;

            float nearestSq = AsteroidAudioRange * AsteroidAudioRange;
            bool found = false;
            int maxThreats = _combat.MaxThreats;
            for (int i = 0; i < maxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (!t.IsActive || t.Phase != ThreatPhase.Attacking || t.Kind == ThreatKind.Pirate)
                {
                    continue;
                }

                float clampedX = Mathf.Clamp(t.Position.X, minX, maxX);
                float dx = t.Position.X - clampedX;
                float dz = t.Position.Z - trainZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq < nearestSq)
                {
                    nearestSq = distSq;
                    found = true;
                }
            }

            if (!found)
            {
                return 0f;
            }

            float proximity = 1f - (Mathf.Sqrt(nearestSq) / AsteroidAudioRange);
            return AudioFeedback.AsteroidNearbyMaxVolume * proximity;
        }

        /// <summary>
        /// Bekleyen yağmuru, yolun çekilen noktası geçildiyse ve kalkıştan beri bekleme süresi dolduysa başlatır.
        /// <paramref name="travelled"/> etabın tamamlanan oranıdır (0..1). O(W × C), 0 GC.
        /// </summary>
        public void TryStartLegShower(float travelled)
        {
            if (!_showerPending || _safeZone || _nearStation || _sheltered || _legSeconds < showerGraceSeconds || travelled < _showerAtProgress
                || _combat.CountRaiders() > 0)
            {
                return;
            }

            _showerPending = false;
            TriggerAsteroidShowerAhead(_showerOnShortcut);
        }

        private void FixedUpdate()
        {
            if (_safeZone || _nearStation || _rewinding || _sheltered)
            {
                _spawnRequested = false;
                return;
            }

            if (chainController == null || chainController.Chain == null)
            {
                return;
            }

            _legSeconds += Time.fixedDeltaTime;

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
                    _spawnTimer = spawnIntervalSeconds * (_legStorm ? stormSpawnIntervalScale : 1f);
                    _spawnRequested = true;
                }
            }

            if (_spawnRequested)
            {
                _spawnRequested = false;
                SpawnSideThreatWave();
            }

            chainController.SyncChainPositionsForCombat();
            _combat.SyncDetachedModulePositions(chainController.Chain);
            ApplyRaiderSettings();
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
                        int model = state.Kind == ThreatKind.Pirate ? SectorPoolManager.RaiderModel : state.ThreatId % 3;
                        poolManager.SetThreatModel(
                            view, model, new Vector3(state.Velocity.X, 0f, state.Velocity.Z), (state.ThreatId * 67) % 360);

                        float sizeScale = state.SizeScale > 0f ? state.SizeScale : 1f;
                        view.transform.localScale = _asteroidBaseScale * sizeScale;
                        _threatViewIds[i] = state.ThreatId;
                    }

                    view.transform.position = new Vector3(state.Position.X, planeY, state.Position.Z);

                    if (state.Raider != RaiderType.None)
                    {
                        // Burun ileri bakar; yana kayarken hafifçe o yöne döner
                        poolManager.AimRaiderModel(view, new Vector3(Mathf.Max(8f, state.Velocity.X), 0f, state.Velocity.Z));
                    }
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
            _combat.AsteroidShowerStarted -= HandleAsteroidShowerStartedAudio;
            _combat.AsteroidDestroyed -= HandleAsteroidDestroyed;
            _combat.RaiderFired -= HandleRaiderFired;
        }

        private static readonly Color AsteroidLabelColor = new Color(1f, 0.55f, 0.1f, 1f);
        private static readonly Color RaiderLabelColor = new Color(0.95f, 0.5f, 0.32f, 1f);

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

                if (t.Raider != RaiderType.None)
                {
                    if (t.Phase == ThreatPhase.Warning || t.ThreatId == focusedId)
                    {
                        GUI.color = RaiderLabelColor;
                        GUI.Box(new Rect(guiX, guiY, 102f, 24f), t.Phase == ThreatPhase.Warning ? "! KORSAN !" : "HEDEF");
                        GUI.color = Color.white;
                    }
                }
                else if (t.Phase == ThreatPhase.Warning)
                {
                    GUI.color = AsteroidLabelColor;
                    GUI.Box(new Rect(guiX, guiY, 102f, 24f), "! ASTEROİT !");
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

        /// <summary>Üst veya alt koridor kenarından tekil asteroit üretir; korsanlar <see cref="UpdateLegRaid"/> ile gelir. O(C), 0 GC.</summary>
        public void SpawnSideThreatWave()
        {
            if (shipController == null)
            {
                return;
            }

            _spawnCounter++;
            if (_spawnCounter % 3 == 0)
            {
                // Bu sıra eskiden çarpan korsanındı; asteroit sıklığı aynı kalsın diye boş geçilir
                return;
            }

            ShipFlightState hull = shipController.CurrentState;
            ThreatSide side = (_spawnCounter % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom;

            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            _combat.GetSidePacing(side, warningSeconds, out float spawnOffsetZ, out float pacedWarning, out float speedMult);
            float effectiveSpeed = threatSpeed * speedMult;
            float speedLeadX = hull.Speed > 0.1f
                ? Mathf.Clamp(hull.Speed * (pacedWarning + (spawnOffsetZ / Mathf.Max(1f, effectiveSpeed))) * 0.80f, 0f, 80f)
                : 0f;
            float leadOffsetX = ((_spawnCounter % 3 - 1) * 4f) + speedLeadX;
            var spawnPos = new FlightVector2(hull.Position.X + leadOffsetX, hull.Position.Z + (sideSign * spawnOffsetZ));
            var velocity = new FlightVector2(0f, -sideSign * effectiveSpeed);

            _combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid,
                side,
                spawnPos,
                velocity,
                pacedWarning,
                lifetimeSeconds: (spawnOffsetZ * 2.5f) / Mathf.Max(1f, effectiveSpeed),
                hitPoints: threatHitPoints,
                damage: threatDamage);
        }

        /// <summary>Mekiğin ilerisindeki koridor bölgesinde çok dalgalı Asteroid Yağmuru başlatır. O(W × C), 0 GC.</summary>
        private void TriggerAsteroidShowerAhead(bool shortcut)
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
                isShortcutRoute: shortcut,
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
            // Telgrafta yalnızca korsan gemileri duyurulur; asteroit/yağmur uyarıları ekranda gösterilir.
            if (threat.Kind != ThreatKind.Pirate)
            {
                return;
            }

            AudioFeedback.Current?.Play(SfxKind.Warning);

            if (radioFeed != null)
            {
                radioFeed.PublishSignal(SignalPriority.Hazard, 0,
                    TelegraphCode.Encode(TelegraphKind.Raider, (int)threat.Side));
            }
        }

        private void HandleAsteroidShowerStartedAudio(AsteroidShowerState shower)
        {
            AudioFeedback.Current?.Play(SfxKind.Warning);
        }

        private void HandleAsteroidDestroyed()
        {
            AudioFeedback.Current?.Play(SfxKind.AsteroidBreak);
        }

        private void HandleThreatImpactedModule(ThreatImpactEvent impact)
        {
            AudioFeedback.Current?.Play(SfxKind.Impact);
        }

        private void HandleTurretFired(TurretShotEvent shot)
        {
            AudioFeedback.Current?.Play(SfxKind.TurretShot);
            if (shot.TargetKind == ThreatKind.Pirate)
            {
                AudioFeedback.Current?.Play(SfxKind.Impact);
            }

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

            FlightVector2 targetPos = shot.TargetPosition;
            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            var origin = new Vector3(turretPos.X, planeY, turretPos.Z);
            var target = new Vector3(targetPos.X, planeY, targetPos.Z);

            // Taret kafası hedefe döner; iz namlu ucundan çıkar
            ModuleView view = chainController.GetView(shot.TurretModuleId);
            if (view != null && view.AimTurretAt(target, out Vector3 muzzle))
            {
                origin = muzzle;
            }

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

        private void HandleRaiderFired(RaiderShotEvent shot)
        {
            AudioFeedback.Current?.Play(SfxKind.EnemyShot);
            AudioFeedback.Current?.Play(SfxKind.Impact);

            if (poolManager == null)
            {
                return;
            }

            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            var origin = new Vector3(shot.Origin.X, planeY, shot.Origin.Z);
            Vector3 delta = new Vector3(shot.Target.X, planeY, shot.Target.Z) - origin;
            float distance = delta.magnitude;
            if (distance < 0.01f)
            {
                return;
            }

            // Mermi trenle birlikte ilerler ki hareket halindeki vagona ulaşsın
            Vector3 dir = delta / distance;
            Vector3 velocity = (dir * raiderShotSpeed) + new Vector3(_combat.TrainVelocityX, 0f, 0f);
            poolManager.SpawnRaiderShot(origin, Quaternion.LookRotation(dir, Vector3.up), velocity, distance / raiderShotSpeed);
        }
    }
}
