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
        [SerializeField, Min(1f)] private float tracerSpeed = 48f;
        [SerializeField, Min(0.5f)] private float clickSelectRadius = 3f;

        [Header("Dalga Tanımları")]
        [SerializeField] private WaveDefinition asteroidWaves;
        [SerializeField] private RaiderWaveDefinition raiderWaves;

        [Header("Yan Hat Üretimi")]
        [SerializeField] private bool autoSpawnThreats = true;
        [SerializeField, Min(4f)] private float laneEdgeOffsetZ = 24f;
        [SerializeField, Min(0.5f)] private float spawnOffscreenMargin = 2.0f;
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
        private ShowerSchedule _showers;
        private RaidSchedule _raids;
        private float _legSeconds;
        private bool _legIsShortcut;
        private bool _legStorm;
        private bool _isStormShower;
        private bool _clickRequested;
        private Vector2 _pendingClickScreenPos;

        /// <summary>TOPLU BASKIN başlayınca, ilk gemi görünmeden önce tetiklenir.</summary>
        public event System.Action MassRaidStarted;

        /// <summary>Tehdit yazılarının girmeyeceği ekran alanı (mini harita, piksel); boşsa her yere yazılır.</summary>
        public Rect LabelFreeArea { get; set; }

        /// <summary>Arka plandaki saf C# yan tehdit ve taret savunma simülasyonu. O(1).</summary>
        public CorridorCombatSimulation Combat => _combat;

        /// <summary>Güvenli etapta yağmur olasılığı (yüzde). O(1).</summary>
        public int SafeShowerPercent => ShowerSchedule.ChancePercent(shortcut: false, storm: false, CurrentShowers);

        /// <summary>Kestirme etapta yağmur olasılığı (yüzde). O(1).</summary>
        public int ShortcutShowerPercent => ShowerSchedule.ChancePercent(shortcut: true, storm: false, CurrentShowers);

        /// <summary>Fırtınalı hatta yağmur olasılığı (yüzde); hattın kendi riskinden düşük olamaz. O(1).</summary>
        public int GetStormShowerPercent(bool shortcut)
        {
            return ShowerSchedule.ChancePercent(shortcut, storm: true, CurrentShowers);
        }

        /// <summary>
        /// Trenin güneş fırtınasının içinde olup olmadığını bildirir; her kare çağrılabilir. Girince tekil asteroitler
        /// sıklaşır ve yağmur olasılığı fırtına değerine çıkar. Çıkınca fırtınanın yağmuru biter ve henüz görünmeyen taşlar
        /// silinir; fırtınadan bağımsız yağmur sürer. O(1), çıkarken O(C); 0 GC.
        /// </summary>
        public void SetLegStorm(bool active)
        {
            if (_legStorm && !active && _combat != null && (_isStormShower || !_combat.IsAsteroidShowerActive))
            {
                _combat.StopNewAsteroids();
            }

            _legStorm = active;
            _showers.SetStorm(active, isRaining: _combat == null || _combat.IsAsteroidShowerActive, CurrentShowers);
        }

        /// <summary>
        /// Zaman Pusulası sararken fırtına durumunu kayda uydurur; <see cref="SetLegStorm"/> gibi yeni yağmur şansı
        /// çekmez, fırtına yeniden başlayınca o bir kez çeker. O(1), 0 GC.
        /// </summary>
        public void RestoreLegStorm(bool active)
        {
            _legStorm = active;
            _showers.RestoreStorm(active);
        }

        // Verilmezse asset'teki tam zorluk geçerlidir
        private GrowthTuning _growth = GrowthTuning.Default;
        private float _dangerLevel = 1f;

        /// <summary>Yolun zorluk kademesini ayarlar; istasyondayken ve kalkışta çağrılır, etap boyunca değişmez. O(1), 0 GC.</summary>
        /// <param name="growth">Kademe 0'ın sayıları.</param>
        /// <param name="level">Kademe (0..1); 1'de asset'teki sayılar aynen geçerlidir.</param>
        public void SetGrowth(in GrowthTuning growth, float level)
        {
            _growth = growth;
            _dangerLevel = level;
        }

        /// <summary>Asset'teki değerler; Play Mode'da değiştirilirse hemen geçerli olur. O(1), 0 GC.</summary>
        private ShowerSettings CurrentShowers => _growth.Ease(new ShowerSettings
        {
            SpawnIntervalSeconds = asteroidWaves.SpawnIntervalSeconds,
            StormSpawnIntervalScale = asteroidWaves.StormSpawnIntervalScale,
            SafeChance = asteroidWaves.SafeShowerChance,
            ShortcutChance = asteroidWaves.ShortcutShowerChance,
            StormChance = asteroidWaves.StormShowerChance,
            GraceSeconds = asteroidWaves.ShowerGraceSeconds,
            StormGraceSeconds = asteroidWaves.StormGraceSeconds,
        }, _dangerLevel);

        /// <summary>Asset'teki baskın değerleri; Play Mode'da değiştirilirse hemen geçerli olur. O(1), 0 GC.</summary>
        private RaidSettings CurrentRaids => _growth.Ease(new RaidSettings
        {
            SafeChance = raiderWaves.SafeRaidChance,
            ShortcutChance = raiderWaves.ShortcutRaidChance,
            MaxShips = raiderWaves.MaxShips,
            HeavyShare = raiderWaves.HeavyShare,
            GraceSeconds = raiderWaves.GraceSeconds,
            StationMargin = raiderWaves.StationMargin,
            WarningSeconds = raiderWaves.WarningSeconds,
            ShipStaggerSeconds = raiderWaves.ShipStaggerSeconds,
            MassChance = raiderWaves.MassRaidChance,
            MassShips = raiderWaves.MassRaidShips,
        }, _dangerLevel);

        private void Awake()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (asteroidWaves == null || raiderWaves == null)
            {
                Debug.LogError("CorridorDefenseController: dalga tanımı bağlı değil, varsayılan değerler kullanılıyor.", this);
                asteroidWaves = asteroidWaves != null ? asteroidWaves : ScriptableObject.CreateInstance<WaveDefinition>();
                raiderWaves = raiderWaves != null ? raiderWaves : ScriptableObject.CreateInstance<RaiderWaveDefinition>();
            }

            _combat = new CorridorCombatSimulation(maxThreats);
            _combat.ConfigureAsteroids(asteroidWaves.Asteroid);
            _combat.Stations = _stations;
            ConfigureTurrets(TurretSpec.Default);
            _threatViews = new PooledEntity[maxThreats];
            _threatViewIds = new int[maxThreats];
            _showers = new ShowerSchedule((uint)System.Environment.TickCount, asteroidWaves.SpawnIntervalSeconds,
                asteroidWaves.ShowerEarliestStart, asteroidWaves.ShowerLatestStart, asteroidWaves.SkippedTurn);
            _raids = new RaidSchedule(
                (uint)System.Environment.TickCount * 0x9E3779B9u, raiderWaves.EarliestStart, raiderWaves.LatestStart);
            ApplyRaiderSettings();
            ComputeCameraOffscreenBounds();
        }

        /// <summary>Taretlerin menzilini, hasarını ve atış aralığını ayarlar; HUD oyun açılırken asset'ten verir. O(1), 0 GC.</summary>
        public void ConfigureTurrets(TurretSpec turret) => _combat.ConfigureTurrets(in turret);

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

            if (chainController != null)
            {
                chainController.WagonDestroyed += HandleWagonDestroyed;
            }

            _combat.ThreatWarningStarted += HandleThreatWarningStarted;
            _combat.TurretFired += HandleTurretFired;
            _combat.ThreatImpactedModule += HandleThreatImpactedModule;
            _combat.AsteroidShowerStarted += HandleAsteroidShowerStartedAudio;
            _combat.AsteroidHitStation += HandleAsteroidHitStation;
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

        // Her patlama farklı dağılsın
        private uint _burstSeed;

        private bool _safeZone;
        private bool _nearStation;
        private float _dockAhead = float.PositiveInfinity;
        private float _dockBehind = float.PositiveInfinity;
        private StationObstacles _stations;
        private bool _rewinding;
        private bool _sheltered;

        /// <summary>Hedef istasyona bu mesafe kala yeni korsan baskını başlamaz. O(1).</summary>
        public float StationClearDistance => asteroidWaves.StationClearDistance;

        /// <summary>
        /// Trenin istasyon yaklaşma bölgesinde olup olmadığını bildirir. Bölgede yeni korsan baskını başlamaz; başlamış olan
        /// ve asteroitler varışa kadar sürer. O(1), 0 GC.
        /// </summary>
        public void SetStationApproach(bool near)
        {
            if (near == _nearStation)
            {
                return;
            }

            _nearStation = near;
            if (near)
            {
                _raids.Cancel();
            }
        }

        /// <summary>
        /// Varılacak ve kalkılan istasyona kalan yolu bildirir. Yanaşmadan önce yetişemeyecek taş hiç başlatılmaz; böylece
        /// uyarısı çıkan taş mutlaka gelir. O(1), 0 GC.
        /// </summary>
        /// <param name="ahead">Gidilen istasyona kalan yol.</param>
        /// <param name="behind">Kalkılan istasyona kalan yol.</param>
        public void SetDockDistance(float ahead, float behind)
        {
            _dockAhead = ahead;
            _dockBehind = behind;
        }

        /// <summary>Taşların parçalanacağı, sahnede duran istasyonları verir. O(1).</summary>
        public void SetStations(StationObstacles stations)
        {
            _stations = stations;
            if (_combat != null)
            {
                _combat.Stations = stations;
            }
        }

        /// <summary>Tren bu hızla giderse, verilen süreden önce bir istasyona yanaşmış olur mu. O(1), 0 GC.</summary>
        private bool DocksWithin(float seconds, float forwardSpeed)
            => forwardSpeed >= 0f ? forwardSpeed * seconds > _dockAhead : -forwardSpeed * seconds > _dockBehind;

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
            else
            {
                // İsabet sayıları kayıttan geri geldi ama korsanlar geri gelmez: baskın bitmiş sayılır
                ResetRaiderHits();
            }

            _clickRequested = false;
            _showers.RestartSpawnTimer(CurrentShowers);
        }

        /// <summary>
        /// Yakıt tankeri yanımızdayken sahadaki tehditleri gönderir ve yenisini durdurur; bekleyen yağmur ve baskın
        /// tanker gittikten sonra gelebilir. O(n), 0 GC.
        /// </summary>
        public void SetSheltered(bool sheltered)
        {
            _sheltered = sheltered;
            if (sheltered)
            {
                EndRaidAndSendAway();
            }

            _clickRequested = false;
            _showers.RestartSpawnTimer(CurrentShowers);
        }

        /// <summary>Yeni taş gelmez, sahadakiler geçip gider, korsanlar çekilir; baskın da bittiği için isabet sayıları sıfırlanır. O(C + n), 0 GC.</summary>
        private void EndRaidAndSendAway()
        {
            if (_combat != null)
            {
                _combat.StopNewAsteroids();
                _combat.WithdrawRaiders();
            }

            ResetRaiderHits();
        }

        private void ResetRaiderHits()
        {
            if (chainController != null)
            {
                chainController.Chain?.ResetRaiderHits();
            }
        }

        /// <summary>İstasyon güvenli bölgesi: açıkken sahadakiler çarpmadan geçip gider ve yenisi üretilmez. O(n), 0 GC.</summary>
        public void SetSafeZone(bool safe)
        {
            _safeZone = safe;
            _nearStation = false;
            if (safe)
            {
                _showers?.EndLeg();
                _raids?.Cancel();
                EndRaidAndSendAway();
            }
        }

        /// <summary>Yeni etap başlarken yağmur ve korsan baskını olup olmayacağını, yolun neresinde başlayacaklarını çeker. O(1), 0 GC.</summary>
        public void BeginLeg(bool shortcut)
        {
            _legSeconds = 0f;
            _legIsShortcut = shortcut;
            SetDockDistance(float.PositiveInfinity, float.PositiveInfinity);
            _showers.BeginLeg(shortcut, CurrentShowers);
            _raids.BeginLeg(shortcut, CurrentRaids);
        }

        /// <summary>
        /// Bekleyen baskını, yolun çekilen noktası geçildiyse başlatır; yağmur sürüyorsa bitmesini bekler. İstasyona
        /// yaklaşınca yeni baskın başlatmaz; başlamış olan varışa kadar sürer. O(1), 0 GC.
        /// </summary>
        public void UpdateLegRaid(float progress, float legLength)
        {
            if (_safeZone || _nearStation || _sheltered || _combat == null)
            {
                return;
            }

            RaidSettings raids = CurrentRaids;
            if (_raids.TryEndNearStation(progress, legLength, StationClearDistance, in raids)
                || chainController == null || chainController.Chain == null
                || !_raids.TryStart(progress, legLength, StationClearDistance, _legSeconds, _combat.IsAsteroidShowerActive, in raids,
                    isDangerousLine: _legIsShortcut || _legStorm))
            {
                return;
            }

            ApplyRaiderSettings();
            if (_raids.IsMassRaid)
            {
                MassRaidStarted?.Invoke();
            }

            while (_raids.TryNextShip(in raids, out RaidOrder ship))
            {
                // Gemiler kuyruğa girer; sonraki gemi aralık kadar sonra çıkar, saldırı anı değişmez
                _combat.QueueRaider(ship.Type, ship.Side, ship.WarningSeconds, ship.DelaySeconds);
            }
        }

        private void ApplyRaiderSettings()
        {
            // Hız sınırları trenin o anki dizilimine göre hesaplanır; ağır trende de Shift aynı işe yarar
            float cruise = Mathf.Max(1f, shipController != null ? shipController.EstimateCruiseSpeed() : 0f);
            _combat.ConfigureRaiders(raiderWaves.ToSettings(cruise, _raids.IsMassRaid));
        }

        private const float AsteroidAudioRange = 22f;
        private const float RaiderAudioRange = 28f;

        /// <summary>
        /// Yakındaki düşman gemileri için tek motor döngüsünün hedef ses düzeyini (<c>0 .. 0.20</c>) hesaplar.
        /// O(M), 0 GC.
        /// </summary>
        public float CalculateRaiderAudioVolume()
        {
            if (_combat == null || _safeZone || _rewinding || _sheltered)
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
        /// İkisi de trene en yakın taşın uzaklığına göre kısılır; yağmur yakındayken <c>0.35</c>, tekil taşlar en çok <c>0.22</c>.
        /// O(M), 0 GC.
        /// </summary>
        public float CalculateAsteroidAudioVolume()
        {
            if (_combat == null || _safeZone || _rewinding || _sheltered)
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

            float nearestSq = float.MaxValue;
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
                }
            }

            float nearest = Mathf.Sqrt(nearestSq);
            if (_combat.IsAsteroidShowerActive)
            {
                return AudioFeedback.AsteroidShowerVolume * (AudioFeedback.Current != null ? AudioFeedback.Current.VolumeAt(nearest) : 1f);
            }

            return AudioFeedback.AsteroidNearbyMaxVolume * Mathf.Max(0f, 1f - (nearest / AsteroidAudioRange));
        }

        /// <summary>
        /// Bekleyen yağmuru, yolun çekilen noktası geçildiyse ve kalkıştan beri bekleme süresi dolduysa başlatır.
        /// İlk taşlar yanaşmadan önce yetişmeyecekse başlatmaz. O(W × C), 0 GC.
        /// </summary>
        /// <param name="travelled">Etabın tamamlanan oranı (0..1).</param>
        /// <param name="legLength">Etabın uzunluğu.</param>
        public void TryStartLegShower(float travelled, float legLength)
        {
            if (!_showers.IsPending || _safeZone || _sheltered || shipController == null)
            {
                return;
            }

            // Geri giden trende yalnızca yetişip yetişmeyeceğine bakılır
            float speed = shipController.ForwardSpeed;
            float arrival = _combat.ShowerArrivalSeconds(asteroidWaves.WarningSeconds, ShowerStoneSpeed);
            float latest = speed < 0f ? (DocksWithin(arrival, speed) ? 0f : 1f) : 1f - (speed * arrival / Mathf.Max(1f, legLength));

            bool raidersPresent = _combat.CountRaiders() > 0 || _combat.PendingRaiderCount > 0;
            if (_showers.TryStart(travelled, _legSeconds, raidersPresent, CurrentShowers, out bool shortcut, latest))
            {
                _isStormShower = _showers.StartedFromStorm;
                TriggerAsteroidShowerAhead(shortcut);
            }
        }

        private float ShowerStoneSpeed => asteroidWaves.ThreatSpeed * asteroidWaves.ShowerSpeedFactor;

        private void FixedUpdate()
        {
            if (_rewinding || chainController == null || chainController.Chain == null)
            {
                return;
            }

            if (_safeZone || _sheltered)
            {
                if (_combat.ActiveThreatCount > 0)
                {
                    _combat.StepDepartures(chainController.Chain, Time.fixedDeltaTime, MeasureViewReach());
                }

                return;
            }

            _legSeconds += Time.fixedDeltaTime;

            if (_clickRequested)
            {
                _clickRequested = false;
                TryFocusThreatAtScreenPoint(_pendingClickScreenPos);
            }

            if (autoSpawnThreats && _showers.StepSpawn(Time.fixedDeltaTime, CurrentShowers))
            {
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
                        int model = state.Kind == ThreatKind.Pirate ? RaiderModelOf(state.Raider) : state.ThreatId % 3;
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
                        poolManager.AimRaiderModel(
                            view, RaiderModelOf(state.Raider), new Vector3(Mathf.Max(8f, state.Velocity.X), 0f, state.Velocity.Z));
                    }
                }
            }
        }

        private static int RaiderModelOf(RaiderType type)
            => type == RaiderType.Hunter ? SectorPoolManager.HunterModel : SectorPoolManager.HeavyModel;

        private void OnDisable()
        {
            if (_combat == null)
            {
                return;
            }

            if (chainController != null)
            {
                chainController.WagonDestroyed -= HandleWagonDestroyed;
            }

            _combat.ThreatWarningStarted -= HandleThreatWarningStarted;
            _combat.TurretFired -= HandleTurretFired;
            _combat.ThreatImpactedModule -= HandleThreatImpactedModule;
            _combat.AsteroidShowerStarted -= HandleAsteroidShowerStartedAudio;
            _combat.AsteroidHitStation -= HandleAsteroidHitStation;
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

            // Uyarı yazıları alttaki panellerin arkasında kalmasın
            float lowestY = FlightHudLayout.TopInPixels(Screen.width, Screen.height) - 30f;

            for (int i = 0; i < _combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref _combat.GetThreatSlot(i);
                if (!t.IsActive)
                {
                    continue;
                }

                // Alt kenar uyarıları dar görüş mesafesi nedeniyle SpawnDelay sırasında da alt panellerin üstünde net gösterilir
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
                    ? lowestY
                    : Mathf.Clamp(Screen.height - screenPos.y - 24f, 106f, lowestY);
                guiY = MiniMapPanel.KeepClear(new Rect(guiX, guiY, 102f, 24f), LabelFreeArea);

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

            if (!_showers.TryNextSpawn(out ThreatSide side, out int column))
            {
                return;
            }

            ShipFlightState hull = shipController.CurrentState;
            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            _combat.GetSidePacing(side, asteroidWaves.WarningSeconds, out float spawnOffsetZ, out float pacedWarning, out float speedMult);

            // Shift'e basılsa bile taş, istasyon ekranı açılmadan önce görünmüş olmalı
            float forwardSpeed = shipController.ForwardSpeed;
            float fastest = shipController.IsBoosting ? forwardSpeed : forwardSpeed * shipController.BoostMultiplier;
            if (DocksWithin(pacedWarning, fastest))
            {
                return;
            }

            float effectiveSpeed = asteroidWaves.ThreatSpeed * speedMult;
            float speedLeadX = hull.Speed > 0.1f
                ? Mathf.Clamp(hull.Speed * (pacedWarning + (spawnOffsetZ / Mathf.Max(1f, effectiveSpeed))) * 0.80f, 0f, 80f)
                : 0f;
            float leadOffsetX = (column * 4f) + Mathf.Min(speedLeadX, _dockAhead);
            var spawnPos = new FlightVector2(hull.Position.X + leadOffsetX, hull.Position.Z + (sideSign * spawnOffsetZ));
            var velocity = new FlightVector2(0f, -sideSign * effectiveSpeed);

            _combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid,
                side,
                spawnPos,
                velocity,
                pacedWarning,
                lifetimeSeconds: (spawnOffsetZ * 2.5f) / Mathf.Max(1f, effectiveSpeed),
                hitPoints: asteroidWaves.ThreatHitPoints,
                damage: asteroidWaves.ThreatDamage,
                hitRadius: asteroidWaves.Asteroid.HitRadius);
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
            _combat.ConfigureShower(asteroidWaves.Scaling);
            _combat.TriggerAsteroidShower(
                zoneCenterX: hull.Position.X + baseAheadX,
                zoneCenterZ: hull.Position.Z,
                laneEdgeOffsetZ: -1f, // Seçilen üst/alt kenara göre simülasyondaki asimetrik doğuş mesafesi kullanılır
                hazardFactor: asteroidWaves.ShowerHazardFactor,
                baseWaves: asteroidWaves.WaveCount,
                baseAsteroidsPerWave: _growth.WaveStones(asteroidWaves.AsteroidsPerWave, _dangerLevel),
                baseWaveGapSeconds: asteroidWaves.WaveGapSeconds,
                hitPoints: asteroidWaves.ShowerHitPoints,
                damage: asteroidWaves.ShowerDamage,
                zoneHalfWidth: asteroidWaves.ShowerZoneHalfWidth,
                isShortcutRoute: shortcut,
                warningSeconds: asteroidWaves.WarningSeconds,
                asteroidSpeed: ShowerStoneSpeed,
                trainSpeed: hull.Speed,
                zoneLimitX: hull.Position.X + _dockAhead);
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

        /// <summary>Kameranın koridor düzleminde yana doğru gördüğü en uzak mesafe; ölçülemezse 0. O(1), 0 GC.</summary>
        private float MeasureViewReach()
        {
            if (mainCamera == null || shipController == null)
            {
                return 0f;
            }

            Ray top = mainCamera.ViewportPointToRay(new Vector3(0.5f, 1f, 0f));
            var plane = new Plane(Vector3.up, new Vector3(0f, shipController.FlightPlaneY, 0f));
            return plane.Raycast(top, out float enter) && enter > 0f
                ? top.GetPoint(enter).z - shipController.CurrentState.Position.Z + spawnOffscreenMargin
                : 0f;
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

        // Taş binanın arkasında kaldıysa patlaması da arkada kalır: patlama derinliğe bakarak çizilir
        private void HandleAsteroidHitStation(FlightVector2 position)
        {
            AudioFeedback.Current?.PlayAt(SfxKind.AsteroidBreak, position);
            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            SpawnRockBurst(new Vector3(position.X, planeY, position.Z));
        }

        private void HandleThreatImpactedModule(ThreatImpactEvent impact)
        {
            AudioFeedback.Current?.PlayAt(SfxKind.Impact, impact.Position);
            float planeY = shipController != null ? shipController.FlightPlaneY : 0f;
            SpawnRockBurst(new Vector3(impact.Position.X, planeY, impact.Position.Z));
        }

        private void HandleTurretFired(TurretShotEvent shot)
        {
            AudioFeedback.Current?.Play(SfxKind.TurretShot);
            if (shot.TargetKind == ThreatKind.Pirate)
            {
                AudioFeedback.Current?.PlayAt(SfxKind.Impact, shot.TargetPosition);
            }
            else if (shot.TargetDestroyed)
            {
                AudioFeedback.Current?.PlayAt(SfxKind.AsteroidBreak, shot.TargetPosition);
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

            if (shot.TargetDestroyed && shot.TargetKind == ThreatKind.Pirate)
            {
                // Korsan trenle birlikte uçuyordu; parçaları da bir süre onunla gider
                SpawnMetalBurst(target, new Vector3(_combat.TrainVelocityX, 0f, 0f), BlastKind.Raider, in raiderWaves.Blast);
            }
            else if (shot.TargetDestroyed)
            {
                SpawnRockBurst(target);
            }
        }

        /// <summary>Verilen noktada bir vagon patlaması gösterir: en büyük ışık ve metal parçalar. O(parça), 0 GC.</summary>
        public void SpawnExplosion(Vector3 center) => SpawnWagonBurst(center, Vector3.zero);

        private void HandleWagonDestroyed(int moduleId, ModuleKind kind)
        {
            ModuleView view = chainController.GetView(moduleId);
            if (view != null)
            {
                SpawnWagonBurst(view.transform.position, new Vector3(_combat.TrainVelocityX, 0f, 0f));
            }
        }

        private void SpawnWagonBurst(Vector3 center, Vector3 drift)
        {
            BlastSettings blast = chainController != null ? chainController.WagonBlast : BlastSettings.Wagon;
            SpawnMetalBurst(center, drift, BlastKind.Wagon, in blast);
        }

        private void SpawnMetalBurst(Vector3 center, Vector3 drift, BlastKind kind, in BlastSettings blast)
        {
            if (poolManager != null)
            {
                poolManager.SpawnDebris(DebrisKind.Metal, center, drift, in raiderWaves.Debris, ++_burstSeed);
                poolManager.SpawnBlast(kind, center, drift, in blast, _burstSeed);
            }
        }

        private void SpawnRockBurst(Vector3 center)
        {
            if (poolManager != null)
            {
                poolManager.SpawnDebris(DebrisKind.Rock, center, Vector3.zero, in asteroidWaves.Debris, ++_burstSeed);
                poolManager.SpawnBlast(BlastKind.Rock, center, Vector3.zero, in asteroidWaves.Blast, _burstSeed);
            }
        }

        private void HandleRaiderFired(RaiderShotEvent shot)
        {
            AudioFeedback.Current?.PlayAt(SfxKind.EnemyShot, shot.Origin);
            AudioFeedback.Current?.PlayAt(SfxKind.Impact, shot.Target);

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
            Vector3 velocity = (dir * raiderWaves.ShotSpeed) + new Vector3(_combat.TrainVelocityX, 0f, 0f);
            poolManager.SpawnRaiderShot(origin, Quaternion.LookRotation(dir, Vector3.up), velocity, distance / raiderWaves.ShotSpeed);
        }
    }
}
