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

        public bool IsActive => Phase != ThreatPhase.Inactive;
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
        public float WaveTimer;
        public float WarningSeconds;
        public float AsteroidSpeed;
        public float HitPoints;
        public float Damage;
        public float HazardFactor;
        public bool IsShortcutRoute;
    }

    /// <summary>Bir taret vagonunun ateşleme olayı verisi. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct TurretShotEvent
    {
        public readonly int TurretModuleId;
        public readonly int TargetThreatId;
        public readonly float Damage;
        public readonly bool TargetDestroyed;

        public TurretShotEvent(int turretModuleId, int targetThreatId, float damage, bool targetDestroyed)
        {
            TurretModuleId = turretModuleId;
            TargetThreatId = targetThreatId;
            Damage = damage;
            TargetDestroyed = targetDestroyed;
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
    public sealed class CorridorCombatSimulation
    {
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
        private readonly float _turretRange;
        private readonly float _turretDamage;
        private readonly float _turretFireInterval;

        private AsteroidShowerState _shower;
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

        /// <summary>Tıkla-Odaklan hedefi değiştiğinde (<c>0</c> = odak temizlendi) tetiklenir.</summary>
        public event Action<int> FocusTargetChanged;

        /// <summary>Çok dalgalı bölgesel Asteroid Yağmuru başladığında tetiklenir.</summary>
        public event Action<AsteroidShowerState> AsteroidShowerStarted;

        /// <summary>Asteroid Yağmuru içinde yeni bir dalga üretildiğinde (1 tabanlı dalga numarasıyla) tetiklenir.</summary>
        public event Action<int> AsteroidShowerWaveSpawned;

        /// <summary>Asteroid Yağmurunun tüm dalgaları tamamlandığında tetiklenir.</summary>
        public event Action AsteroidShowerEnded;

        public CorridorCombatSimulation(
            int maxThreats = 64,
            float turretRange = 7.0f,
            float turretDamage = 25f,
            float turretFireInterval = 0.5f,
            int initialModuleCapacity = 32)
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

            _threats = new SideThreatState[maxThreats];
            _detachedTargets = new DetachedCollisionTarget[64];
            _turretCooldownsByModuleId = new float[initialModuleCapacity > 0 ? initialModuleCapacity : 16];
            _turretRange = turretRange;
            _turretDamage = turretDamage;
            _turretFireInterval = turretFireInterval;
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

        /// <summary>Şu anda çok dalgalı bir Asteroid Yağmuru aktifse <c>true</c>. O(1).</summary>
        public bool IsAsteroidShowerActive => _shower.IsActive;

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
            float hitRadius = 1.2f)
        {
            if (warningSeconds < 0f || lifetimeSeconds <= 0f || hitPoints <= 0f || damage < 0f || hitRadius <= 0f)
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
            ThreatPhase initialPhase = warningSeconds > 0f ? ThreatPhase.Warning : ThreatPhase.Attacking;
            var state = new SideThreatState
            {
                ThreatId = id,
                Kind = kind,
                Side = side,
                Phase = initialPhase,
                Position = spawnPosition,
                Velocity = velocity,
                WarningRemaining = warningSeconds,
                RemainingLifetime = lifetimeSeconds,
                HitPoints = hitPoints,
                MaxHitPoints = hitPoints,
                Damage = damage,
                HitRadius = hitRadius,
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
            float laneEdgeOffsetZ = 14f,
            float hazardFactor = 1f,
            bool isShortcutRoute = false,
            int baseWaves = 3,
            int baseAsteroidsPerWave = 3,
            float baseWaveGapSeconds = 2.2f,
            float warningSeconds = 1.0f,
            float asteroidSpeed = 8.5f,
            float hitPoints = 40f,
            float damage = 35f,
            float zoneHalfWidth = 8f)
        {
            if (hazardFactor < 1f || baseWaves <= 0 || baseAsteroidsPerWave <= 0 || baseWaveGapSeconds <= 0f || asteroidSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException("Asteroid yağmuru parametreleri geçersiz.");
            }

            // Kestirme rotalarda ve yüksek HazardFactor'da dalga sayısı ve yoğunluğu artar, boşluk daralır
            int extraWaves = (isShortcutRoute ? 2 : 0) + (int)MathF.Floor(hazardFactor - 1f);
            int totalWaves = baseWaves + extraWaves;
            int asteroidsPerWave = baseAsteroidsPerWave + (isShortcutRoute ? 2 : 0) + (hazardFactor >= 2f ? 1 : 0);
            float gapScale = isShortcutRoute ? 0.75f : 1f;
            float waveGap = MathF.Max(0.8f, (baseWaveGapSeconds * gapScale) / MathF.Sqrt(hazardFactor));

            _shower = new AsteroidShowerState
            {
                IsActive = true,
                ZoneCenterX = zoneCenterX,
                ZoneCenterZ = zoneCenterZ,
                LaneEdgeOffsetZ = laneEdgeOffsetZ,
                ZoneHalfWidth = zoneHalfWidth,
                TotalWaves = totalWaves,
                WavesSpawned = 0,
                AsteroidsPerWave = asteroidsPerWave,
                WaveGapSeconds = waveGap,
                WaveTimer = waveGap,
                WarningSeconds = warningSeconds,
                AsteroidSpeed = asteroidSpeed,
                HitPoints = hitPoints,
                Damage = damage,
                HazardFactor = hazardFactor,
                IsShortcutRoute = isShortcutRoute,
            };

            AsteroidShowerStarted?.Invoke(_shower);
            SpawnNextShowerWave();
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
        /// değilse menzildeki en yakın <see cref="ThreatPhase.Attacking"/> tehdidi döndürür. O(C), 0 GC.
        /// </summary>
        public bool TrySelectTarget(FlightVector2 turretPosition, float range, out int selectedSlotIndex)
        {
            float rangeSq = range * range;
            int nearestIndex = -1;
            float nearestDistSq = float.MaxValue;

            for (int i = 0; i < _threats.Length; i++)
            {
                ref readonly SideThreatState t = ref _threats[i];
                if (t.Phase != ThreatPhase.Attacking)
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

            // 0. Çok dalgalı Asteroid Yağmuru zamanlayıcısı (WaveTimer + WaveGap)
            StepAsteroidShower(deltaTime);

            // 1. Yan tehdit fazları, doğrusal hareket ve vagon çarpışma kontrolü
            for (int i = 0; i < _threats.Length; i++)
            {
                ref SideThreatState threat = ref _threats[i];
                if (threat.Phase == ThreatPhase.Inactive)
                {
                    continue;
                }

                if (threat.Phase == ThreatPhase.Warning)
                {
                    threat.WarningRemaining -= deltaTime;
                    if (threat.WarningRemaining <= 0f)
                    {
                        threat.WarningRemaining = 0f;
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

                if (threat.RemainingLifetime <= 0f)
                {
                    DeactivateThreat(i);
                }
            }

            // 2. Bağlı taret vagonlarının kendi konumu merkezli sınırlı yarıçaplı savunma ateşlemesi (> %30 aktif olmalı)
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (!n.Value.IsTurretOperational)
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
                    target.HitPoints = MathF.Max(0f, target.HitPoints - _turretDamage);
                    bool destroyed = target.HitPoints <= 0f;

                    if (destroyed)
                    {
                        DeactivateThreat(targetSlot);
                    }

                    _turretCooldownsByModuleId[moduleId] = _turretFireInterval;
                    TurretFired?.Invoke(new TurretShotEvent(moduleId, targetId, _turretDamage, destroyed));
                }
                else
                {
                    _turretCooldownsByModuleId[moduleId] = 0f;
                }
            }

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
            _activeThreatCount = 0;
            ClearFocusTarget();
        }

        private void StepAsteroidShower(float deltaTime)
        {
            if (!_shower.IsActive)
            {
                return;
            }

            if (_shower.WavesSpawned < _shower.TotalWaves)
            {
                _shower.WaveTimer -= deltaTime;
                if (_shower.WaveTimer <= 0f)
                {
                    _shower.WaveTimer += _shower.WaveGapSeconds;
                    SpawnNextShowerWave();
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

        private void SpawnNextShowerWave()
        {
            int waveNumber = ++_shower.WavesSpawned;
            ThreatSide side = (waveNumber % 2 == 1) ? ThreatSide.Top : ThreatSide.Bottom;
            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            float lifetime = (_shower.LaneEdgeOffsetZ * 2.4f) / _shower.AsteroidSpeed;
            int count = _shower.AsteroidsPerWave;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (((float)i / (count - 1)) * 2f) - 1f;
                float x = _shower.ZoneCenterX + (t * _shower.ZoneHalfWidth);
                float z = _shower.ZoneCenterZ + (sideSign * _shower.LaneEdgeOffsetZ);
                var spawnPos = new FlightVector2(x, z);
                var velocity = new FlightVector2(0f, -sideSign * _shower.AsteroidSpeed);

                SpawnSideThreat(
                    ThreatKind.ShowerAsteroid,
                    side,
                    spawnPos,
                    velocity,
                    _shower.WarningSeconds,
                    lifetime,
                    _shower.HitPoints,
                    _shower.Damage);
            }

            AsteroidShowerWaveSpawned?.Invoke(waveNumber);
        }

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
                    FlightVector2 drift = new FlightVector2(-forward.X * 1.5f, -forward.Z * 1.5f);

                    // Ön/arka %20 uç bağlantı bölgesi darbesi mi yoksa merkez %60 gövde darbesi mi?
                    float halfLength = n.Value.Spacing * 0.5f;
                    float along = (dx * forward.X) + (dz * forward.Z);
                    float normalizedAlong = halfLength > 1e-4f ? along / halfLength : 0f;

                    ModuleHitZone hitZone = ModuleHitZone.CenterBody;
                    bool detached = false;
                    float appliedDamage = threat.Damage;

                    if (normalizedAlong >= 0.6f && n.Prev != null)
                    {
                        // Ön %20 bağlantı noktası -> patlama olmadan SplitAfter kopması
                        hitZone = ModuleHitZone.FrontCoupling;
                        appliedDamage = 0f;
                        detached = chain.TryBreakAfter(n.Prev, drift);
                    }
                    else if (normalizedAlong <= -0.6f && n.Next != null)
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

            // Kopuk / sürüklenen vagonlara çarpışma kontrolü (0 GC)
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
                    FlightVector2 forward = target.Forward;
                    FlightVector2 drift = new FlightVector2(-forward.X * 1.5f, -forward.Z * 1.5f);

                    float halfLength = target.Spacing * 0.5f;
                    float along = (dx * forward.X) + (dz * forward.Z);
                    float normalizedAlong = halfLength > 1e-4f ? along / halfLength : 0f;

                    bool isFrontCoupling = normalizedAlong >= 0.6f && target.Node.Prev != null;
                    bool isRearCoupling = !isFrontCoupling && normalizedAlong <= -0.6f && target.Node.Next != null;
                    bool isCouplingHit = isFrontCoupling || isRearCoupling;

                    ModuleHitZone hitZone = isFrontCoupling
                        ? ModuleHitZone.FrontCoupling
                        : (isRearCoupling ? ModuleHitZone.RearCoupling : ModuleHitZone.CenterBody);
                    float appliedDamage = isCouplingHit ? 0f : threat.Damage;
                    int hitModuleId = target.Node.Value.ModuleId;

                    ModuleDamageResult result = chain.ApplyDamageToDetachedModule(
                        target.SlotIndex,
                        target.Node,
                        appliedDamage,
                        isCouplingHit,
                        isFrontCoupling,
                        drift);

                    if (result.Detached || result.Destroyed)
                    {
                        SyncDetachedModulePositions(chain);
                    }

                    ThreatImpactedModule?.Invoke(new ThreatImpactEvent(
                        threat.ThreatId,
                        hitModuleId,
                        appliedDamage,
                        result.Detached,
                        hitZone));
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
