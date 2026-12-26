using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Yan koridor saldırısı tehdit türü. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum ThreatKind
    {
        SingleAsteroid = 0,
        ShowerAsteroid = 1,
        Pirate = 2,
    }

    /// <summary>Tehdidin belirdiği koridor kenarı (üst/alt). Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum ThreatSide
    {
        Top = 0,
        Bottom = 1,
    }

    /// <summary>Yan tehdidin yaşam döngüsü fazı. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum ThreatPhase
    {
        Inactive = 0,
        Warning = 1,
        Attacking = 2,
    }

    /// <summary>
    /// Sabit yan hattan saldıran tekil tehdit durumu (<c>struct</c>, önceden ayrılmış dizide tutulur, 0 GC).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct SideThreatState
    {
        public int ThreatId;
        public ThreatKind Kind;
        public ThreatSide Side;
        public ThreatPhase Phase;
        public FlightVector2 Position;
        public FlightVector2 Velocity;
        public float WarningRemaining;
        public float RemainingLifetime;
        public float HitPoints;
        public float MaxHitPoints;
        public float Damage;
        public float HitRadius;
        public float SizeScale;
        public float SpawnDelay;
        public float SpawnDelayRemaining;
        public bool CanFragment;

        /// <summary>Yan yana uçan korsanın türü; <c>None</c> ise tehdit düz hatta ilerler.</summary>
        public RaiderType Raider;
        public RaiderStage Stage;
        public float StageTimer;
        public float FireCooldown;
        public float PatrolTime;

        /// <summary>Son taret vuruşundan sonra yeniden hedef alınabilmesine kalan süre (sn).</summary>
        public float HitPause;

        /// <summary>Trene uzaklık sırası: 0 = yakın, 1 = aynı yandaki ikinci gemi.</summary>
        public int Lane;

        public bool IsActive => Phase != ThreatPhase.Inactive;

        /// <summary><c>SpawnDelay</c> henüz dolmadıysa <c>true</c> (çarpışmaya ve görsele girmez). O(1).</summary>
        public bool IsPendingSpawnDelay => Phase == ThreatPhase.Warning && SpawnDelayRemaining > 0f;
    }

    /// <summary>
    /// Çok dalgalı bölgesel Asteroid Yağmuru çalışma zamanı durumu (<c>struct</c>, 0 GC).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct AsteroidShowerState
    {
        public bool IsActive;
        public float ZoneCenterX;
        public float ZoneCenterZ;
        public float LaneEdgeOffsetZ;
        public float ZoneHalfWidth;
        public int TotalWaves;
        public int WavesSpawned;
        public int AsteroidsPerWave;
        public float WaveGapSeconds;
        public float WarningSeconds;
        public float AsteroidSpeed;
        public float HitPoints;
        public float Damage;
        public float HazardFactor;
        public bool IsShortcutRoute;
        public ThreatSide Side;
        public uint Seed;
    }

    /// <summary>
    /// Asteroid yağmurunun Kestirme ve yüksek tehlikede nasıl yoğunlaştığı; değerler asset'ten aktarılır.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct ShowerScaling
    {
        public int ShortcutExtraWaves;
        public int ShortcutExtraAsteroids;
        public float HighHazardThreshold;
        public int HighHazardExtraAsteroids;
        public float ShortcutGapScale;
        public float MinWaveGapSeconds;

        /// <summary>Varsayılan yoğunlaşma değerleri. O(1).</summary>
        public static ShowerScaling Default => new ShowerScaling
        {
            ShortcutExtraWaves = 2,
            ShortcutExtraAsteroids = 2,
            HighHazardThreshold = 2f,
            HighHazardExtraAsteroids = 1,
            ShortcutGapScale = 0.75f,
            MinWaveGapSeconds = 0.8f,
        };
    }

    /// <summary>Bir taret vagonunun ateşleme olayı verisi. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct TurretShotEvent
    {
        public readonly int TurretModuleId;
        public readonly int TargetThreatId;
        public readonly float Damage;
        public readonly bool TargetDestroyed;
        public readonly FlightVector2 TargetPosition;
        public readonly ThreatKind TargetKind;

        public TurretShotEvent(
            int turretModuleId,
            int targetThreatId,
            float damage,
            bool targetDestroyed,
            FlightVector2 targetPosition = default,
            ThreatKind targetKind = ThreatKind.SingleAsteroid)
        {
            TurretModuleId = turretModuleId;
            TargetThreatId = targetThreatId;
            Damage = damage;
            TargetDestroyed = targetDestroyed;
            TargetPosition = targetPosition;
            TargetKind = targetKind;
        }
    }

    /// <summary>Vagon üzerindeki darbe bölgesi (merkez %60 veya ön/arka %20 bağlantı noktası). Katman: <c>Game.Simulation</c>.</summary>
    public enum ModuleHitZone
    {
        CenterBody = 0,
        FrontCoupling = 1,
        RearCoupling = 2,
    }

    /// <summary>Yan tehdidin bir vagona çarpma olayı verisi. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct ThreatImpactEvent
    {
        public readonly int ThreatId;
        public readonly int HitModuleId;
        public readonly float Damage;
        public readonly bool SegmentDetached;
        public readonly ModuleHitZone HitZone;

        public ThreatImpactEvent(int threatId, int hitModuleId, float damage, bool segmentDetached, ModuleHitZone hitZone = ModuleHitZone.CenterBody)
        {
            ThreatId = threatId;
            HitModuleId = hitModuleId;
            Damage = damage;
            SegmentDetached = segmentDetached;
            HitZone = hitZone;
        }
    }

    /// <summary>
    /// Yatay koridora üst/alt kenarlardan sabit yan hatlarla gelen <see cref="ThreatKind.SingleAsteroid"/>,
    /// <see cref="ThreatKind.Pirate"/> ve çok dalgalı <see cref="ThreatKind.ShowerAsteroid"/> (Asteroid Yağmuru)
    /// tehditlerini, ayrıca her <see cref="ModuleKind.Turret"/> vagonunun yalnızca kendi konumu merkezli sınırlı
    /// yarıçapı (~3–4 vagonluk alan) içindeki otomatik + <b>Tıkla-Odaklan</b> savunmasını yöneten saf C# simülasyon.
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>SpawnSideThreat</c>: O(C) (C = sabit tehdit kapasitesi), 0 GC.</item>
    /// <item><c>TriggerAsteroidShower</c>: O(W × C) (W = ilk dalga asteroid sayısı), 0 GC.</item>
    /// <item><c>SetFocusTarget</c> / <c>TrySelectTarget</c>: O(C), 0 GC.</item>
    /// <item><c>Step</c>: O(C × M) (M = bağlı vagon sayısı), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed partial class CorridorCombatSimulation
    {
        /// <summary>Kamera yokken veya mesafe verilmediğinde kullanılan güvenli ekran dışı doğuş mesafesi.</summary>
        public const float DefaultLateralSpawnDistance = 28f;

        // Aşağıdaki sayılar yalnızca varsayılandır; oyunda AsteroidTuning ile asset'ten gelenler geçerlidir

        /// <summary>Asteroid yağmuru <c>OffsetX</c> yayılım çarpanı (~1.8x daha geniş koridor bandı).</summary>
        public const float ShowerSpreadMultiplier = 1.8f;

        /// <summary>Asteroid yağmuru taban hız çarpanı (~%85 canlı ve okunabilir akış).</summary>
        public const float ShowerSpeedScale = 0.85f;

        /// <summary>Asimetrik kamerada üst (+Z, geniş görüş) tehdit hız çarpanı.</summary>
        public const float AsymmetricTopSpeedScale = 1.30f;

        /// <summary>Asimetrik kamerada alt (-Z, dar görüş) tehdit hız çarpanı.</summary>
        public const float AsymmetricBottomSpeedScale = 0.78f;

        /// <summary>Asimetrik kamerada üst (+Z) ön uyarı süresi (sn).</summary>
        public const float AsymmetricTopWarningSeconds = 0.90f;

        /// <summary>Asimetrik kamerada alt (-Z) ön uyarı süresi (sn).</summary>
        public const float AsymmetricBottomWarningSeconds = 2.15f;

        /// <summary>Büyük asteroidlerin çarpışmayla parçalanması için minimum ölçek eşiği.</summary>
        public const float FragmentationMinSizeScale = 1.15f;

        /// <summary>Karşılıklı çarpışma hasarı için minimum göreli yaklaşma hızı eşiği.</summary>
        public const float CollisionDamageSpeedThreshold = 2.5f;

        private const float MaxThreatLifetimeSeconds = 30f;
        private const float MaxHorizontalCullDistance = 150f;
        private const float LateralCullMargin = 18f;

        private struct DetachedCollisionTarget
        {
            public int SlotIndex;
            public DLNode<ShipModuleState> Node;
            public FlightVector2 Position;
            public FlightVector2 Forward;
            public float Spacing;
        }

        private readonly SideThreatState[] _threats;
        private readonly DetachedCollisionTarget[] _detachedTargets;
        private float[] _turretCooldownsByModuleId;
        private AsteroidTuning _tuning = AsteroidTuning.Default;
        private float _turretRange;
        private float _turretDamage;
        private float _turretFireInterval;
        private float _topSpawnDistance;
        private float _bottomSpawnDistance;
        private float _topVisibleDistance;
        private float _bottomVisibleDistance;

        private AsteroidShowerState _shower;
        private readonly WaveQueue _waves = new WaveQueue(16);
        private XorShift32 _showerRng;
        private uint _showerSeedCounter = 1u;
        private int _detachedTargetCount;
        private bool _detachedBufferSyncedExternally;
        private int _activeThreatCount;
        private int _nextThreatId = 1;
        private int _focusedThreatId;

        /// <summary>Yeni bir yan tehdit uyarı aşamasına geçtiğinde tetiklenir.</summary>
        public event Action<SideThreatState> ThreatWarningStarted;

        /// <summary>Uyarı süresi dolup tehdit sabit yan hattan saldırıya başladığında tetiklenir.</summary>
        public event Action<SideThreatState> ThreatLaunched;

        /// <summary>Bir taret vagonu hedefe ateş ettiğinde tetiklenir.</summary>
        public event Action<TurretShotEvent> TurretFired;

        /// <summary>Bir yan tehdit bir vagona çarptığında (ve gerekirse zinciri kopardığında) tetiklenir.</summary>
        public event Action<ThreatImpactEvent> ThreatImpactedModule;

        /// <summary>Bir asteroit (taret atışı veya asteroit-asteroit çarpışmasıyla) parçalandığında tetiklenir.</summary>
        public event Action AsteroidDestroyed;

        /// <summary>Tıkla-Odaklan hedefi değiştiğinde (<c>0</c> = odak temizlendi) tetiklenir.</summary>
        public event Action<int> FocusTargetChanged;

        /// <summary>Çok dalgalı bölgesel Asteroid Yağmuru başladığında tetiklenir.</summary>
        public event Action<AsteroidShowerState> AsteroidShowerStarted;

        /// <summary>Asteroid Yağmuru içinde yeni bir dalga üretildiğinde (1 tabanlı dalga numarasıyla) tetiklenir.</summary>
        public event Action<int> AsteroidShowerWaveSpawned;

        /// <summary>Asteroid Yağmurunun tüm dalgaları tamamlandığında tetiklenir.</summary>
        public event Action AsteroidShowerEnded;

        private ShowerScaling _showerScaling = ShowerScaling.Default;

        /// <summary>Sonraki yağmurlarda kullanılacak yoğunlaşma değerlerini ayarlar. O(1), 0 GC.</summary>
        public void ConfigureShower(in ShowerScaling scaling)
        {
            if (scaling.ShortcutExtraWaves < 0 || scaling.ShortcutExtraAsteroids < 0 || scaling.HighHazardExtraAsteroids < 0
                || scaling.ShortcutGapScale <= 0f || scaling.MinWaveGapSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(scaling), "Yağmur yoğunlaşma ayarları geçersiz.");
            }

            _showerScaling = scaling;
        }

        /// <summary>Sonraki asteroitlerin hız, boy, hasar ve parçalanma değerlerini ayarlar. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Boy, can, yarıçap, hız veya süre pozitif değilse.</exception>
        public void ConfigureAsteroids(in AsteroidTuning tuning)
        {
            if (!(tuning.TopSpeedScale > 0f && tuning.BottomSpeedScale > 0f && tuning.ShowerSpread > 0f && tuning.ShowerSpeedScale > 0f
                && tuning.SizeBase > 0f && tuning.HitPointsBase > 0f && tuning.HitRadius > 0f && tuning.RadiusBase > 0f
                && tuning.SpeedMin > 0f && tuning.SpeedMax >= tuning.SpeedMin && tuning.SpawnDelayMax >= 0f
                && tuning.TopWarningSeconds >= 0f && tuning.DamageBase >= 0f && tuning.FragmentDamageMin >= 0f
                && tuning.FragmentSize > 0f && tuning.FragmentRadius > 0f && tuning.FragmentHitPointsMin > 0f
                && tuning.CrowdedDelay >= 0f && tuning.FragmentLifeMin > 0f && tuning.FragmentLifeMax > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Asteroit ayarları geçersiz.");
            }

            _tuning = tuning;
        }

        /// <summary>Bütün taretlerin menzilini, hasarını ve atış aralığını ayarlar. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Değerlerden biri pozitif değilse.</exception>
        public void ConfigureTurrets(in TurretSpec turret)
        {
            if (!(turret.Range > 0f && turret.Damage > 0f && turret.FireInterval > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(turret), "Taret menzili, hasarı ve atış aralığı pozitif olmalıdır.");
            }

            _turretRange = turret.Range;
            _turretDamage = turret.Damage;
            _turretFireInterval = turret.FireInterval;
        }

        public CorridorCombatSimulation(
            int maxThreats = 64,
            float turretRange = 7.0f,
            float turretDamage = 25f,
            float turretFireInterval = 0.5f,
            int initialModuleCapacity = 32,
            float lateralSpawnDistance = DefaultLateralSpawnDistance)
        {
            if (maxThreats <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxThreats), maxThreats, "Tehdit kapasitesi pozitif olmalıdır.");
            }

            if (turretRange <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(turretRange), turretRange, "Taret menzili pozitif olmalıdır.");
            }

            if (turretDamage <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(turretDamage), turretDamage, "Taret hasarı pozitif olmalıdır.");
            }

            if (turretFireInterval <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(turretFireInterval), turretFireInterval, "Atış aralığı pozitif olmalıdır.");
            }

            if (lateralSpawnDistance < 4f)
            {
                throw new ArgumentOutOfRangeException(nameof(lateralSpawnDistance), lateralSpawnDistance, "Yan doğuş mesafesi en az 4 olmalıdır.");
            }

            _threats = new SideThreatState[maxThreats];
            _detachedTargets = new DetachedCollisionTarget[64];
            _turretCooldownsByModuleId = new float[initialModuleCapacity > 0 ? initialModuleCapacity : 16];
            _showerRng = new XorShift32(XorShift32.DefaultSeed);
            _turretRange = turretRange;
            _turretDamage = turretDamage;
            _turretFireInterval = turretFireInterval;
            SetLateralSpawnDistance(lateralSpawnDistance);
        }

        /// <summary>Üst (+Z) ekran dışı doğuş mesafesi. O(1).</summary>
        public float TopSpawnDistance => _topSpawnDistance;

        /// <summary>Alt (-Z) ekran dışı doğuş mesafesi. O(1).</summary>
        public float BottomSpawnDistance => _bottomSpawnDistance;

        /// <summary>Üst (+Z) görünür kamera mesafesi. O(1).</summary>
        public float TopVisibleDistance => _topVisibleDistance;

        /// <summary>Alt (-Z) görünür kamera mesafesi. O(1).</summary>
        public float BottomVisibleDistance => _bottomVisibleDistance;

        /// <summary>Tehditlerin koridor eksenine dik (+Z/-Z) azami ekran dışı doğuş mesafesi. O(1).</summary>
        public float LateralSpawnDistance => MathF.Max(_topSpawnDistance, _bottomSpawnDistance);

        /// <summary>Aktif doğuş mesafelerine göre güvenli yan temizleme (cull) sınırı. O(1).</summary>
        public float MaxLateralCullDistance
        {
            get
            {
                float maxSpawn = LateralSpawnDistance;
                if (_shower.IsActive && _shower.LaneEdgeOffsetZ > maxSpawn)
                {
                    maxSpawn = _shower.LaneEdgeOffsetZ;
                }

                return MathF.Max(45f, maxSpawn + LateralCullMargin);
            }
        }

        /// <summary>Üst ve alt kenar için simetrik ekran dışı doğuş mesafesi ayarlar. O(1), 0 GC.</summary>
        public void SetLateralSpawnDistance(float distance)
        {
            if (distance < 4f)
            {
                throw new ArgumentOutOfRangeException(nameof(distance), distance, "Yan doğuş mesafesi en az 4 olmalıdır.");
            }

            float visible = MathF.Max(1f, distance - 2f);
            SetLateralSpawnBounds(distance, distance, visible, visible);
        }

        /// <summary>
        /// Asimetrik izometrik kamera kadrajı için üst (+Z) ve alt (-Z) doğuş/görünür mesafelerini ayrı ayrı ayarlar.
        /// O(1), 0 GC.
        /// </summary>
        public void SetLateralSpawnBounds(float topSpawnZ, float bottomSpawnZ, float topVisibleZ, float bottomVisibleZ)
        {
            if (topSpawnZ < 4f || bottomSpawnZ < 4f || topVisibleZ <= 0f || bottomVisibleZ <= 0f)
            {
                throw new ArgumentOutOfRangeException("Üst/alt doğuş ve görünür mesafe sınırları geçersiz.");
            }

            _topSpawnDistance = topSpawnZ;
            _bottomSpawnDistance = bottomSpawnZ;
            _topVisibleDistance = topVisibleZ;
            _bottomVisibleDistance = bottomVisibleZ;
        }

        /// <summary>
        /// Verilen yan kenar (<see cref="ThreatSide.Top"/> veya <see cref="ThreatSide.Bottom"/>) için asimetrik kamera
        /// kadrajına göre dengelenmiş doğuş mesafesi, ön uyarı süresi ve hız çarpanını döndürür. O(1), 0 GC.
        /// </summary>
        public void GetSidePacing(
            ThreatSide side,
            float baseWarningSeconds,
            out float spawnDistance,
            out float pacedWarningSeconds,
            out float speedMultiplier)
        {
            spawnDistance = side == ThreatSide.Top ? _topSpawnDistance : _bottomSpawnDistance;

            bool isAsymmetric = _topVisibleDistance > (_bottomVisibleDistance + 1f);
            if (!isAsymmetric)
            {
                pacedWarningSeconds = baseWarningSeconds;
                speedMultiplier = 1f;
                return;
            }

            if (side == ThreatSide.Top)
            {
                // Geniş görünür üst alan: kısa ön uyarı + daha hızlı yaklaşma
                pacedWarningSeconds = baseWarningSeconds > 0f
                    ? MathF.Min(baseWarningSeconds, _tuning.TopWarningSeconds)
                    : _tuning.TopWarningSeconds;
                speedMultiplier = _tuning.TopSpeedScale;
            }
            else
            {
                // Dar görünür alt alan: uzun ekran kenarı uyarısı + daha yavaş yaklaşma
                pacedWarningSeconds = MathF.Max(baseWarningSeconds, _tuning.BottomWarningSeconds);
                speedMultiplier = _tuning.BottomSpeedScale;
            }
        }

        /// <summary>
        /// Kopuk/sürüklenen vagonların mevcut dünya pozisyonlarını çarpışma kontrolü için önceden ayrılmış
        /// sabit boyutlu tampona senkronize eder. O(S + k), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        public void SyncDetachedModulePositions(ShipChain chain)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            _detachedTargetCount = 0;
            int maxSlots = chain.MaxDetachedSegmentSlots;
            for (int s = 0; s < maxSlots && _detachedTargetCount < _detachedTargets.Length; s++)
            {
                if (!chain.IsDetachedSegmentActive(s))
                {
                    continue;
                }

                for (DLNode<ShipModuleState> n = chain.GetDetachedSegment(s).Head;
                     n != null && _detachedTargetCount < _detachedTargets.Length;
                     n = n.Next)
                {
                    _detachedTargets[_detachedTargetCount++] = new DetachedCollisionTarget
                    {
                        SlotIndex = s,
                        Node = n,
                        Position = n.Value.Position,
                        Forward = n.Value.Forward,
                        Spacing = n.Value.Spacing,
                    };
                }
            }

            _detachedBufferSyncedExternally = true;
        }

        public int MaxThreats => _threats.Length;
        public int ActiveThreatCount => _activeThreatCount;
        public int FocusedThreatId => _focusedThreatId;
        public float TurretRange => _turretRange;
        public float TurretDamage => _turretDamage;
        public float TurretFireInterval => _turretFireInterval;

        /// <summary>Aktif veya son Asteroid Yağmuru durumu. O(1).</summary>
        public AsteroidShowerState CurrentShower => _shower;

        /// <summary>Kuyrukta bekleyen yağmur dalgası sayısı. O(1).</summary>
        public int PendingWaveCount => _waves.PendingCount;

        /// <summary>Şu anda çok dalgalı bir Asteroid Yağmuru aktifse <c>true</c>. O(1).</summary>
        public bool IsAsteroidShowerActive => _shower.IsActive;

        /// <summary>Ekran dışı gösterge için sahada aktif bir asteroid yağmuru kümesi varsa <c>true</c>. O(1), 0 GC.</summary>
        public bool HasActiveShowerCluster => _shower.IsActive;

        /// <summary>Aktif asteroid yağmuru kümesinin merkez koordinatı (aktif değilse <see cref="FlightVector2.Zero"/>). O(1), 0 GC.</summary>
        public FlightVector2 ActiveShowerClusterCenter => _shower.IsActive
            ? new FlightVector2(_shower.ZoneCenterX, _shower.ZoneCenterZ)
            : FlightVector2.Zero;

        /// <summary>Aktif asteroid yağmuru olayının tekil geliş yönü (<c>+Z</c> / <c>-Z</c>). O(1), 0 GC.</summary>
        public ThreatSide ActiveShowerSide => _shower.Side;

        /// <summary>Dizi indeksindeki tehdit durumunu salt-okunur referans olarak döndürür. O(1), 0 GC.</summary>
        public ref readonly SideThreatState GetThreatSlot(int index) => ref _threats[index];

        /// <summary>
        /// Üst veya alt kenardan sabit doğrusal hat üzerinde yaklaşacak yeni bir yan tehdit üretir. O(C), 0 GC.
        /// Kapasite doluysa <c>0</c> döner.
        /// </summary>
        public int SpawnSideThreat(
            ThreatKind kind,
            ThreatSide side,
            FlightVector2 spawnPosition,
            FlightVector2 velocity,
            float warningSeconds,
            float lifetimeSeconds,
            float hitPoints,
            float damage,
            float hitRadius = 1.2f,
            float sizeScale = 1f,
            float spawnDelay = 0f,
            bool canFragment = true)
        {
            if (warningSeconds < 0f || lifetimeSeconds <= 0f || hitPoints <= 0f || damage < 0f || hitRadius <= 0f || sizeScale <= 0f || spawnDelay < 0f)
            {
                throw new ArgumentOutOfRangeException("Yan tehdit parametreleri geçersiz.");
            }

            int freeIndex = -1;
            for (int i = 0; i < _threats.Length; i++)
            {
                if (!_threats[i].IsActive)
                {
                    freeIndex = i;
                    break;
                }
            }

            if (freeIndex < 0)
            {
                return 0;
            }

            int id = _nextThreatId++;
            float effectiveWarning = MathF.Max(warningSeconds, spawnDelay);
            ThreatPhase initialPhase = effectiveWarning > 0f ? ThreatPhase.Warning : ThreatPhase.Attacking;
            bool isAsteroid = kind == ThreatKind.SingleAsteroid || kind == ThreatKind.ShowerAsteroid;
            var state = new SideThreatState
            {
                ThreatId = id,
                Kind = kind,
                Side = side,
                Phase = initialPhase,
                Position = spawnPosition,
                Velocity = velocity,
                WarningRemaining = effectiveWarning,
                RemainingLifetime = MathF.Min(lifetimeSeconds, MaxThreatLifetimeSeconds),
                HitPoints = hitPoints,
                MaxHitPoints = hitPoints,
                Damage = damage,
                HitRadius = hitRadius,
                SizeScale = sizeScale,
                SpawnDelay = spawnDelay,
                SpawnDelayRemaining = spawnDelay,
                CanFragment = canFragment && isAsteroid && sizeScale >= _tuning.FragmentMinSize,
            };

            _threats[freeIndex] = state;
            _activeThreatCount++;

            if (initialPhase == ThreatPhase.Warning)
            {
                ThreatWarningStarted?.Invoke(state);
            }
            else
            {
                ThreatLaunched?.Invoke(state);
            }

            return id;
        }

        /// <summary>
        /// Rota tehlike katsayısı (<paramref name="hazardFactor"/>) ve Kestirme (<paramref name="isShortcutRoute"/>)
        /// yoğunluğuna duyarlı çok dalgalı bölgesel Asteroid Yağmuru başlatır. O(W × C), 0 GC.
        /// <para>
        /// Dalgalar arasında <c>WaveGapSeconds</c> geçiş boşluğu bırakır; böylece oyuncu durup bekleyebilir,
        /// taret + <c>Freight</c> tamponuyla içinden geçebilir veya dalga aralarından sıyrılabilir.
        /// </para>
        /// </summary>
        public bool TriggerAsteroidShower(
            float zoneCenterX,
            float zoneCenterZ,
            float laneEdgeOffsetZ = -1f,
            float hazardFactor = 1f,
            bool isShortcutRoute = false,
            int baseWaves = 3,
            int baseAsteroidsPerWave = 3,
            float baseWaveGapSeconds = 2.2f,
            float warningSeconds = 1.0f,
            float asteroidSpeed = 8.5f,
            float hitPoints = 40f,
            float damage = 35f,
            float zoneHalfWidth = 8f,
            uint seed = 0u,
            float trainSpeed = 0f)
        {
            if (hazardFactor < 1f || baseWaves <= 0 || baseAsteroidsPerWave <= 0 || baseWaveGapSeconds <= 0f || asteroidSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException("Asteroid yağmuru parametreleri geçersiz.");
            }

            uint resolvedSeed = seed != 0u
                ? seed
                : (XorShift32.DefaultSeed ^ (_showerSeedCounter++ * 0x9E3779B9u));
            _showerRng = new XorShift32(resolvedSeed);

            // Her yağmur olayı için tek bir yan yön (+Z veya -Z) seçilir
            ThreatSide showerSide = _showerRng.NextBool() ? ThreatSide.Top : ThreatSide.Bottom;

            // Asimetrik kamera kadrajına göre üst/alt doğuş mesafesi, uyarı süresi ve hız çarpanı
            GetSidePacing(showerSide, warningSeconds, out float sideSpawnDist, out float effectiveWarningSeconds, out float sideSpeedMult);
            float effectiveLaneOffsetZ = laneEdgeOffsetZ > 0f ? laneEdgeOffsetZ : sideSpawnDist;

            // Kestirme rotalarda ve yüksek HazardFactor'da dalga sayısı ve yoğunluğu artar, boşluk daralır
            int extraWaves = (isShortcutRoute ? _showerScaling.ShortcutExtraWaves : 0) + (int)MathF.Floor(hazardFactor - 1f);
            int totalWaves = baseWaves + extraWaves;
            int asteroidsPerWave = baseAsteroidsPerWave
                + (isShortcutRoute ? _showerScaling.ShortcutExtraAsteroids : 0)
                + (hazardFactor >= _showerScaling.HighHazardThreshold ? _showerScaling.HighHazardExtraAsteroids : 0);
            float gapScale = isShortcutRoute ? _showerScaling.ShortcutGapScale : 1f;
            float waveGap = MathF.Max(_showerScaling.MinWaveGapSeconds, (baseWaveGapSeconds * gapScale) / MathF.Sqrt(hazardFactor));

            float effectiveBaseSpeed = asteroidSpeed * _tuning.ShowerSpeedScale * sideSpeedMult;

            // Dinamik +X önleme payı: sabit hızla giden trenin yağmur kümesinden kaçıp gitmesini önler
            float leadX = 0f;
            if (trainSpeed > 0.1f)
            {
                float avgSpawnDelay = MathF.Min(_tuning.SpawnDelayMax, waveGap * _tuning.SpawnDelayGapShare) * 0.5f;
                float showerEta = effectiveWarningSeconds + avgSpawnDelay + (effectiveLaneOffsetZ / MathF.Max(1f, effectiveBaseSpeed));
                leadX = trainSpeed * showerEta * _tuning.LeadShare;
                if (leadX > _tuning.LeadMax)
                {
                    leadX = _tuning.LeadMax;
                }
            }

            _shower = new AsteroidShowerState
            {
                IsActive = true,
                ZoneCenterX = zoneCenterX + leadX,
                ZoneCenterZ = zoneCenterZ,
                LaneEdgeOffsetZ = effectiveLaneOffsetZ,
                ZoneHalfWidth = zoneHalfWidth * _tuning.ShowerSpread,
                TotalWaves = totalWaves,
                WavesSpawned = 0,
                AsteroidsPerWave = asteroidsPerWave,
                WaveGapSeconds = waveGap,
                WarningSeconds = effectiveWarningSeconds,
                AsteroidSpeed = effectiveBaseSpeed,
                HitPoints = hitPoints,
                Damage = damage,
                HazardFactor = hazardFactor,
                IsShortcutRoute = isShortcutRoute,
                Side = showerSide,
                Seed = resolvedSeed,
            };

            _waves.Fill(totalWaves, asteroidsPerWave, waveGap);
            AsteroidShowerStarted?.Invoke(_shower);
            StepAsteroidShower(0f); // ilk dalga hemen gelir
            return true;
        }

        /// <summary>
        /// Oyuncunun sol tıkla seçtiği tehdidi (<b>Tıkla-Odaklan</b>) öncelikli hedef olarak ayarlar. O(C), 0 GC.
        /// </summary>
        public bool SetFocusTarget(int threatId)
        {
            if (threatId <= 0)
            {
                ClearFocusTarget();
                return false;
            }

            for (int i = 0; i < _threats.Length; i++)
            {
                if (_threats[i].IsActive && _threats[i].ThreatId == threatId)
                {
                    if (_focusedThreatId != threatId)
                    {
                        _focusedThreatId = threatId;
                        FocusTargetChanged?.Invoke(_focusedThreatId);
                    }

                    return true;
                }
            }

            return false;
        }

        /// <summary>Aktif Tıkla-Odaklan hedefini temizler. O(1), 0 GC.</summary>
        public void ClearFocusTarget()
        {
            if (_focusedThreatId != 0)
            {
                _focusedThreatId = 0;
                FocusTargetChanged?.Invoke(0);
            }
        }

        /// <summary>
        /// Bir taret için yalnızca kendi konumu (<paramref name="turretPosition"/>) merkezli sınırlı
        /// <paramref name="range"/> yarıçapındaki hedefi seçer: önce <b>Tıkla-Odaklan</b> hedefi menzildeyse onu,
        /// değilse menzildeki en yakın <see cref="ThreatPhase.Attacking"/> tehdidi döndürür. Yanaşan veya yeni vurulan
        /// korsan atlanır. O(C), 0 GC.
        /// </summary>
        public bool TrySelectTarget(FlightVector2 turretPosition, float range, out int selectedSlotIndex)
        {
            float rangeSq = range * range;
            int nearestIndex = -1;
            float nearestDistSq = float.MaxValue;

            for (int i = 0; i < _threats.Length; i++)
            {
                ref readonly SideThreatState t = ref _threats[i];
                if (t.Phase != ThreatPhase.Attacking || !CanTurretsHit(in t))
                {
                    continue;
                }

                float dx = t.Position.X - turretPosition.X;
                float dz = t.Position.Z - turretPosition.Z;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq > rangeSq)
                {
                    continue;
                }

                if (_focusedThreatId != 0 && t.ThreatId == _focusedThreatId)
                {
                    selectedSlotIndex = i;
                    return true;
                }

                if (distSq < nearestDistSq)
                {
                    nearestDistSq = distSq;
                    nearestIndex = i;
                }
            }

            selectedSlotIndex = nearestIndex;
            return nearestIndex >= 0;
        }

        /// <summary>
        /// Çok dalgalı Asteroid Yağmuru zamanlayıcısını, yan tehditlerin uyarı/saldırı hareketini,
        /// vagon çarpışmalarını (<c>SplitAfter</c>) ve bağlı <see cref="ModuleKind.Turret"/> vagonlarının
        /// sınırlı yarıçaplı ateşlemesini ilerletir. O(C × M), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public void Step(ShipChain chain, float deltaTime)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (deltaTime == 0f)
            {
                return;
            }

            if (!_detachedBufferSyncedExternally)
            {
                SyncDetachedModulePositions(chain);
            }

            // 0. Asteroid Yağmuru: sırası gelen dalga WaveQueue'dan çıkar
            StepAsteroidShower(deltaTime);

            // Korsan baskını: sırası gelen gemi RaidQueue'dan çıkar
            StepRaidQueue(chain, deltaTime);

            // 1. Yan tehdit fazları, doğrusal hareket ve vagon çarpışma kontrolü
            FlightVector2 hullPos = chain.Hull.Value.Position;
            TrackTrainVelocity(hullPos, deltaTime);
            float lateralCull = MaxLateralCullDistance;
            for (int i = 0; i < _threats.Length; i++)
            {
                ref SideThreatState threat = ref _threats[i];
                if (threat.Phase == ThreatPhase.Inactive)
                {
                    continue;
                }

                if (threat.Raider != RaiderType.None)
                {
                    StepRaider(chain, i, deltaTime);
                    continue;
                }

                if (threat.Phase == ThreatPhase.Warning)
                {
                    if (threat.SpawnDelayRemaining > 0f)
                    {
                        threat.SpawnDelayRemaining -= deltaTime;
                        if (threat.SpawnDelayRemaining < 0f)
                        {
                            threat.SpawnDelayRemaining = 0f;
                        }
                    }

                    threat.WarningRemaining -= deltaTime;
                    if (threat.WarningRemaining <= 0f)
                    {
                        threat.WarningRemaining = 0f;
                        threat.SpawnDelayRemaining = 0f;
                        threat.Phase = ThreatPhase.Attacking;
                        ThreatLaunched?.Invoke(threat);
                    }

                    continue;
                }

                threat.Position = new FlightVector2(
                    threat.Position.X + (threat.Velocity.X * deltaTime),
                    threat.Position.Z + (threat.Velocity.Z * deltaTime));
                threat.RemainingLifetime -= deltaTime;

                if (CheckCollisionAgainstChain(chain, ref threat))
                {
                    DeactivateThreat(i);
                    continue;
                }

                bool outOfBounds = MathF.Abs(threat.Position.X - hullPos.X) > MaxHorizontalCullDistance
                    || MathF.Abs(threat.Position.Z - hullPos.Z) > lateralCull;
                if (threat.RemainingLifetime <= 0f || outOfBounds)
                {
                    DeactivateThreat(i);
                }
            }

            // 1b. Aktif asteroid–asteroid çarpışma, pozisyon ayrıştırma, esnek sekme ve parçalanma (O(n²), 0 GC)
            ResolveAsteroidCollisions();

            // 2. Bağlı taret vagonlarının kendi konumu merkezli sınırlı yarıçaplı savunma ateşlemesi (> %30 aktif olmalı)
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (!n.Value.IsTurretOperational || n.Value.AmmoLeft <= 0)
                {
                    continue;
                }

                int moduleId = n.Value.ModuleId;
                EnsureCooldownCapacity(moduleId);

                float cd = _turretCooldownsByModuleId[moduleId] - deltaTime;
                if (cd > 0f)
                {
                    _turretCooldownsByModuleId[moduleId] = cd;
                    continue;
                }

                if (TrySelectTarget(n.Value.Position, _turretRange, out int targetSlot))
                {
                    ref SideThreatState target = ref _threats[targetSlot];
                    int targetId = target.ThreatId;
                    FlightVector2 targetPosition = target.Position;
                    ThreatKind targetKind = target.Kind;
                    float damage = TakeTurretHit(ref target);
                    target.HitPoints = MathF.Max(0f, target.HitPoints - damage);
                    bool destroyed = target.HitPoints <= 0f;

                    if (destroyed)
                    {
                        DeactivateThreat(targetSlot);
                        if (targetKind != ThreatKind.Pirate)
                        {
                            AsteroidDestroyed?.Invoke();
                        }
                    }

                    n.Value.ShotsFired++;
                    _turretCooldownsByModuleId[moduleId] = _turretFireInterval;
                    TurretFired?.Invoke(new TurretShotEvent(moduleId, targetId, damage, destroyed, targetPosition, targetKind));
                }
                else
                {
                    _turretCooldownsByModuleId[moduleId] = 0f;
                }
            }

            ResetHitsWhenRaidEnds(chain);
            _detachedBufferSyncedExternally = false;
        }

        /// <summary>Tüm aktif tehditleri, yağmur durumunu ve odak hedefini temizler. O(C), 0 GC.</summary>
        public void Clear()
        {
            Array.Clear(_threats, 0, _threats.Length);
            Array.Clear(_detachedTargets, 0, _detachedTargets.Length);
            Array.Clear(_turretCooldownsByModuleId, 0, _turretCooldownsByModuleId.Length);
            _detachedTargetCount = 0;
            _detachedBufferSyncedExternally = false;
            _shower = default;
            _waves.Clear();
            _raid.Clear();
            _hasLastHullX = false;
            _trainVelocityX = 0f;
            _activeThreatCount = 0;
            ClearFocusTarget();
        }

        private void StepAsteroidShower(float deltaTime)
        {
            if (!_shower.IsActive)
            {
                return;
            }

            if (!_waves.IsEmpty)
            {
                if (_waves.Step(deltaTime, out AsteroidWave wave))
                {
                    SpawnShowerWave(in wave);
                }

                return;
            }

            // Tüm dalgalar üretildi; sahada aktif ShowerAsteroid kalmadığında yağmur biter
            if (!HasActiveShowerAsteroids())
            {
                _shower.IsActive = false;
                AsteroidShowerEnded?.Invoke();
            }
        }

        private void SpawnShowerWave(in AsteroidWave wave)
        {
            float maxAngleJitterRadians = _tuning.AngleJitterDegrees * (MathF.PI / 180f);
            const float spawnSeparationPadding = 0.45f;
            const int maxPlacementAttempts = 8;

            _shower.WavesSpawned = wave.Number;
            ThreatSide side = _shower.Side;
            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            float maxDelay = MathF.Min(_tuning.SpawnDelayMax, _shower.WaveGapSeconds * _tuning.SpawnDelayGapShare);
            int count = wave.AsteroidCount;

            for (int i = 0; i < count; i++)
            {
                // 1. Düzensiz kısa SpawnDelay (duvar yerine bulut/sürü akışı)
                float spawnDelay = _showerRng.NextRange(0f, maxDelay);

                // 2. Boyut ve can (HP) çeşitliliği: küçük-hızlı çakıllar ile büyük-dayanıklı kayalar
                float sizeRoll = _showerRng.NextFloat01();
                float sizeScale = _tuning.SizeBase + (sizeRoll * _tuning.SizeGrowth);
                float stoneHp = _shower.HitPoints * (_tuning.HitPointsBase + (sizeRoll * _tuning.HitPointsGrowth));
                float stoneDamage = _shower.Damage * (_tuning.DamageBase + (sizeRoll * _tuning.DamageGrowth));
                float hitRadius = _tuning.HitRadius * (_tuning.RadiusBase + (sizeRoll * _tuning.RadiusGrowth));

                // 3. Merkez yoğunluklu geniş OffsetX + doğuşta çakışma ayrıştırması (rA + rB + güvenlik payı)
                float z = _shower.ZoneCenterZ + (sideSign * _shower.LaneEdgeOffsetZ);
                float x = _shower.ZoneCenterX + (_showerRng.NextCenteredTriangular() * _shower.ZoneHalfWidth);
                float effectiveWarning = _shower.WarningSeconds + spawnDelay;

                bool overlaps = HasSpawnOverlap(x, z, hitRadius, effectiveWarning, spawnSeparationPadding);
                for (int attempt = 1; overlaps && attempt < maxPlacementAttempts; attempt++)
                {
                    x = _shower.ZoneCenterX + (_showerRng.NextCenteredTriangular() * _shower.ZoneHalfWidth);
                    overlaps = HasSpawnOverlap(x, z, hitRadius, effectiveWarning, spawnSeparationPadding);
                }

                if (overlaps)
                {
                    // Yine yer bulunamazsa gecikmeyi hafifçe artırarak üst üste doğmayı engelle
                    spawnDelay += _tuning.CrowdedDelay;
                    effectiveWarning = _shower.WarningSeconds + spawnDelay;
                }

                // 4. Ana küme hızına göre SpeedJitter (küçük taşlar biraz daha hızlı eğilimli)
                float sizeSpeedBias = (0.5f - sizeRoll) * _tuning.SizeSpeedBias;
                float speedMult = 1f + sizeSpeedBias + _showerRng.NextRange(-_tuning.SpeedJitter, _tuning.SpeedJitter);
                if (speedMult < _tuning.SpeedMin)
                {
                    speedMult = _tuning.SpeedMin;
                }
                else if (speedMult > _tuning.SpeedMax)
                {
                    speedMult = _tuning.SpeedMax;
                }

                float stoneSpeed = _shower.AsteroidSpeed * speedMult;

                // 5. Dar AngleJitter (çapraz akış hız bileşeni)
                float angleJitter = _showerRng.NextRange(-maxAngleJitterRadians, maxAngleJitterRadians);
                float vx = MathF.Sin(angleJitter) * stoneSpeed;
                float vz = -sideSign * MathF.Cos(angleJitter) * stoneSpeed;

                float lifetime = MathF.Min(MaxThreatLifetimeSeconds, (_shower.LaneEdgeOffsetZ * 2.4f) / MathF.Max(1f, MathF.Abs(vz)));
                var spawnPos = new FlightVector2(x, z);
                var velocity = new FlightVector2(vx, vz);

                SpawnSideThreat(
                    ThreatKind.ShowerAsteroid,
                    side,
                    spawnPos,
                    velocity,
                    effectiveWarning,
                    lifetime,
                    stoneHp,
                    stoneDamage,
                    hitRadius,
                    sizeScale,
                    spawnDelay,
                    canFragment: sizeScale >= _tuning.FragmentMinSize);
            }

            AsteroidShowerWaveSpawned?.Invoke(wave.Number);
        }

        private bool HasSpawnOverlap(float x, float z, float radius, float effectiveWarning, float padding)
        {
            for (int i = 0; i < _threats.Length; i++)
            {
                ref readonly SideThreatState other = ref _threats[i];
                if (!other.IsActive || !IsAsteroidKind(other.Kind))
                {
                    continue;
                }

                // Farklı zamanlarda fırlatılacak bekleyen taşlar üst üste binmez
                if (other.Phase == ThreatPhase.Warning && MathF.Abs(other.WarningRemaining - effectiveWarning) >= 0.35f)
                {
                    continue;
                }

                float minDist = radius + other.HitRadius + padding;
                float dx = x - other.Position.X;
                float dz = z - other.Position.Z;
                if ((dx * dx) + (dz * dz) < (minDist * minDist))
                {
                    return true;
                }
            }

            return false;
        }

        private void ResolveAsteroidCollisions()
        {
            int len = _threats.Length;
            for (int i = 0; i < len; i++)
            {
                if (_threats[i].Phase != ThreatPhase.Attacking || !IsAsteroidKind(_threats[i].Kind))
                {
                    continue;
                }

                for (int j = i + 1; j < len; j++)
                {
                    if (_threats[j].Phase != ThreatPhase.Attacking || !IsAsteroidKind(_threats[j].Kind))
                    {
                        continue;
                    }

                    ref SideThreatState a = ref _threats[i];
                    ref SideThreatState b = ref _threats[j];

                    float dx = b.Position.X - a.Position.X;
                    float dz = b.Position.Z - a.Position.Z;
                    float minDist = a.HitRadius + b.HitRadius;
                    float distSq = (dx * dx) + (dz * dz);
                    if (distSq >= minDist * minDist)
                    {
                        continue;
                    }

                    float dist;
                    float nx;
                    float nz;
                    if (distSq > 1e-8f)
                    {
                        dist = MathF.Sqrt(distSq);
                        float invDist = 1f / dist;
                        nx = dx * invDist;
                        nz = dz * invDist;
                    }
                    else
                    {
                        dist = 0f;
                        nx = 1f;
                        nz = 0f;
                    }

                    // SizeScale kütle yaklaşık değeri: küçük taş daha belirgin ayrılır ve seker
                    float massA = MathF.Max(0.25f, a.SizeScale);
                    float massB = MathF.Max(0.25f, b.SizeScale);
                    float invMassA = 1f / massA;
                    float invMassB = 1f / massB;
                    float totalInvMass = invMassA + invMassB;

                    // 1. Pozisyon ayrıştırması (iç içe geçmeyi önle)
                    float overlap = (minDist - dist) + 0.002f;
                    float sepA = overlap * (invMassA / totalInvMass);
                    float sepB = overlap * (invMassB / totalInvMass);
                    a.Position = new FlightVector2(a.Position.X - (nx * sepA), a.Position.Z - (nz * sepA));
                    b.Position = new FlightVector2(b.Position.X + (nx * sepB), b.Position.Z + (nz * sepB));

                    // 2. Esnek hız/yön değişimi
                    float rvx = b.Velocity.X - a.Velocity.X;
                    float rvz = b.Velocity.Z - a.Velocity.Z;
                    float velAlongNormal = (rvx * nx) + (rvz * nz);

                    if (velAlongNormal < 0f)
                    {
                        float impulse = -(1f + _tuning.CollisionBounce) * velAlongNormal / totalInvMass;
                        float ix = impulse * nx;
                        float iz = impulse * nz;
                        a.Velocity = new FlightVector2(a.Velocity.X - (ix * invMassA), a.Velocity.Z - (iz * invMassA));
                        b.Velocity = new FlightVector2(b.Velocity.X + (ix * invMassB), b.Velocity.Z + (iz * invMassB));

                        // 3. Göreli çarpışma hızı eşiği aşarsa karşılıklı çarpışma hasarı
                        float impactSpeed = -velAlongNormal;
                        if (impactSpeed > _tuning.CollisionSpeed)
                        {
                            float baseDamage = (impactSpeed - _tuning.CollisionSpeed) * _tuning.CollisionDamagePerSpeed;
                            float dmgA = baseDamage * MathF.Max(_tuning.CollisionMassShareMin, massB / massA);
                            float dmgB = baseDamage * MathF.Max(_tuning.CollisionMassShareMin, massA / massB);
                            a.HitPoints -= dmgA;
                            b.HitPoints -= dmgB;
                        }
                    }

                    bool aDestroyed = a.HitPoints <= 0f;
                    bool bDestroyed = b.HitPoints <= 0f;

                    if (aDestroyed)
                    {
                        SideThreatState snapshotA = a;
                        DeactivateThreat(i);
                        TrySpawnFragments(in snapshotA, -nx, -nz);
                    }

                    if (bDestroyed)
                    {
                        SideThreatState snapshotB = b;
                        DeactivateThreat(j);
                        TrySpawnFragments(in snapshotB, nx, nz);
                    }

                    if (aDestroyed || bDestroyed)
                    {
                        AsteroidDestroyed?.Invoke();
                    }

                    if (aDestroyed)
                    {
                        break; // i slotu artık boşaldı veya yeni parçayla doldu
                    }
                }
            }
        }

        private void TrySpawnFragments(in SideThreatState parent, float scatterNormalX, float scatterNormalZ)
        {
            if (!parent.CanFragment || parent.SizeScale < _tuning.FragmentMinSize)
            {
                return;
            }

            float tangentX = -scatterNormalZ;
            float tangentZ = scatterNormalX;
            float baseSpeed = MathF.Max(_tuning.FragmentSpeedMin, parent.Velocity.Length * _tuning.FragmentSpeedShare);
            float fragHp = MathF.Max(_tuning.FragmentHitPointsMin, parent.MaxHitPoints * _tuning.FragmentHitPointsShare);
            float fragDamage = MathF.Max(_tuning.FragmentDamageMin, parent.Damage * _tuning.FragmentDamageShare);
            float fragLifetime = MathF.Min(
                _tuning.FragmentLifeMax, MathF.Max(_tuning.FragmentLifeMin, parent.RemainingLifetime * _tuning.FragmentLifeShare));

            for (int f = 0; f < 2; f++)
            {
                float sign = f == 0 ? 1f : -1f;
                float speedScale = _showerRng.NextRange(_tuning.FragmentScatterMin, _tuning.FragmentScatterMax);
                float angleJitter = _showerRng.NextRange(-_tuning.FragmentAngle, _tuning.FragmentAngle);

                // İki küçük parça çapraz zıt yönlere ayrılır ve tekrar bölünmez (canFragment: false)
                float dirX = (tangentX * sign * _tuning.FragmentSideways) + (scatterNormalX * _tuning.FragmentForward);
                float dirZ = (tangentZ * sign * _tuning.FragmentSideways) + (scatterNormalZ * _tuning.FragmentForward);
                float dirLen = MathF.Sqrt((dirX * dirX) + (dirZ * dirZ));
                if (dirLen > 1e-4f)
                {
                    dirX /= dirLen;
                    dirZ /= dirLen;
                }

                float cos = MathF.Cos(angleJitter);
                float sin = MathF.Sin(angleJitter);
                float rotX = (dirX * cos) - (dirZ * sin);
                float rotZ = (dirX * sin) + (dirZ * cos);

                var fragPos = new FlightVector2(
                    parent.Position.X + (rotX * (_tuning.FragmentRadius + 0.15f)),
                    parent.Position.Z + (rotZ * (_tuning.FragmentRadius + 0.15f)));
                var fragVel = new FlightVector2(rotX * baseSpeed * speedScale, rotZ * baseSpeed * speedScale);

                int spawnedId = SpawnSideThreat(
                    parent.Kind,
                    parent.Side,
                    fragPos,
                    fragVel,
                    warningSeconds: 0f,
                    lifetimeSeconds: fragLifetime,
                    hitPoints: fragHp,
                    damage: fragDamage,
                    hitRadius: _tuning.FragmentRadius,
                    sizeScale: _tuning.FragmentSize,
                    spawnDelay: 0f,
                    canFragment: false);

                if (spawnedId == 0)
                {
                    break; // Sabit tehdit dizisinde boş slot kalmadı
                }
            }
        }

        private static bool IsAsteroidKind(ThreatKind kind)
            => kind == ThreatKind.SingleAsteroid || kind == ThreatKind.ShowerAsteroid;

        private bool HasActiveShowerAsteroids()
        {
            for (int i = 0; i < _threats.Length; i++)
            {
                if (_threats[i].IsActive && _threats[i].Kind == ThreatKind.ShowerAsteroid)
                {
                    return true;
                }
            }

            return false;
        }

        private bool CheckCollisionAgainstChain(ShipChain chain, ref SideThreatState threat)
        {
            float hitRadiusSq = threat.HitRadius * threat.HitRadius;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                float dx = threat.Position.X - n.Value.Position.X;
                float dz = threat.Position.Z - n.Value.Position.Z;
                if ((dx * dx) + (dz * dz) <= hitRadiusSq)
                {
                    FlightVector2 forward = n.Value.Forward;
                    FlightVector2 drift = new FlightVector2(-forward.X * _tuning.CouplingDrift, -forward.Z * _tuning.CouplingDrift);

                    // Ön/arka %20 uç bağlantı bölgesi darbesi mi yoksa merkez %60 gövde darbesi mi?
                    float halfLength = n.Value.Spacing * 0.5f;
                    float along = (dx * forward.X) + (dz * forward.Z);
                    float normalizedAlong = halfLength > 1e-4f ? along / halfLength : 0f;

                    ModuleHitZone hitZone = ModuleHitZone.CenterBody;
                    bool detached = false;
                    float appliedDamage = threat.Damage;

                    if (normalizedAlong >= _tuning.CouplingZone && n.Prev != null)
                    {
                        // Ön %20 bağlantı noktası -> patlama olmadan SplitAfter kopması
                        hitZone = ModuleHitZone.FrontCoupling;
                        appliedDamage = 0f;
                        detached = chain.TryBreakAfter(n.Prev, drift);
                    }
                    else if (normalizedAlong <= -_tuning.CouplingZone && n.Next != null)
                    {
                        // Arka %20 bağlantı noktası -> patlama olmadan SplitAfter kopması
                        hitZone = ModuleHitZone.RearCoupling;
                        appliedDamage = 0f;
                        detached = chain.TryBreakAfter(n, drift);
                    }
                    else
                    {
                        ModuleDamageResult result = chain.ApplyDamage(n, threat.Damage, drift);
                        detached = result.Detached;
                    }

                    ThreatImpactedModule?.Invoke(new ThreatImpactEvent(
                        threat.ThreatId,
                        n.Value.ModuleId,
                        appliedDamage,
                        detached,
                        hitZone));
                    return true;
                }
            }

            // Kopuk / sürüklenen vagonlara çarpışma kontrolü (0 GC; alt-parçalara tekrar bölünmez)
            for (int i = 0; i < _detachedTargetCount; i++)
            {
                ref readonly DetachedCollisionTarget target = ref _detachedTargets[i];
                if (target.Node == null || !target.Node.IsLinked || !chain.IsDetachedSegmentActive(target.SlotIndex))
                {
                    continue;
                }

                float dx = threat.Position.X - target.Position.X;
                float dz = threat.Position.Z - target.Position.Z;
                if ((dx * dx) + (dz * dz) <= hitRadiusSq)
                {
                    int hitModuleId = target.Node.Value.ModuleId;
                    float appliedDamage = threat.Damage;

                    ModuleDamageResult result = chain.ApplyDamageToDetachedModule(
                        target.SlotIndex,
                        target.Node,
                        appliedDamage);

                    if (result.Destroyed)
                    {
                        SyncDetachedModulePositions(chain);
                    }

                    ThreatImpactedModule?.Invoke(new ThreatImpactEvent(
                        threat.ThreatId,
                        hitModuleId,
                        appliedDamage,
                        segmentDetached: false,
                        ModuleHitZone.CenterBody));
                    return true;
                }
            }

            return false;
        }

        private void DeactivateThreat(int slotIndex)
        {
            int deactivatedId = _threats[slotIndex].ThreatId;
            _threats[slotIndex] = default;
            if (_activeThreatCount > 0)
            {
                _activeThreatCount--;
            }

            if (_focusedThreatId != 0 && _focusedThreatId == deactivatedId)
            {
                ClearFocusTarget();
            }
        }

        private void EnsureCooldownCapacity(int moduleId)
        {
            if (moduleId >= _turretCooldownsByModuleId.Length)
            {
                int newLen = _turretCooldownsByModuleId.Length * 2;
                while (newLen <= moduleId)
                {
                    newLen *= 2;
                }

                Array.Resize(ref _turretCooldownsByModuleId, newLen);
            }
        }
    }
}
