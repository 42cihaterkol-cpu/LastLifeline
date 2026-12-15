using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Yan koridor saldırısı tehdit türü. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum ThreatKind
    {
        Asteroid = 0,
        Pirate = 1,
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

    /// <summary>Yan tehdidin bir vagona çarpma olayı verisi. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct ThreatImpactEvent
    {
        public readonly int ThreatId;
        public readonly int HitModuleId;
        public readonly float Damage;
        public readonly bool SegmentDetached;

        public ThreatImpactEvent(int threatId, int hitModuleId, float damage, bool segmentDetached)
        {
            ThreatId = threatId;
            HitModuleId = hitModuleId;
            Damage = damage;
            SegmentDetached = segmentDetached;
        }
    }

    /// <summary>
    /// Yatay koridora üst/alt kenarlardan sabit yan hatlarla gelen asteroid/korsan tehditlerini ve
    /// taret vagonlarının otomatik en yakın hedef + <b>Tıkla-Odaklan (Click-to-Focus)</b> öncelikli
    /// savunma sistemini yöneten saf C# simülasyon sınıfı.
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>SpawnSideThreat</c>: O(C) (C = sabit tehdit kapasitesi), 0 GC.</item>
    /// <item><c>SetFocusTarget</c> / <c>TrySelectTarget</c>: O(C), 0 GC.</item>
    /// <item><c>Step</c>: O(C × M) (M = bağlı vagon sayısı), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class CorridorCombatSimulation
    {
        private readonly SideThreatState[] _threats;
        private float[] _turretCooldownsByModuleId;
        private readonly float _turretRange;
        private readonly float _turretDamage;
        private readonly float _turretFireInterval;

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

        public CorridorCombatSimulation(
            int maxThreats = 64,
            float turretRange = 18f,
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
            _turretCooldownsByModuleId = new float[initialModuleCapacity > 0 ? initialModuleCapacity : 16];
            _turretRange = turretRange;
            _turretDamage = turretDamage;
            _turretFireInterval = turretFireInterval;
        }

        public int MaxThreats => _threats.Length;
        public int ActiveThreatCount => _activeThreatCount;
        public int FocusedThreatId => _focusedThreatId;
        public float TurretRange => _turretRange;
        public float TurretDamage => _turretDamage;
        public float TurretFireInterval => _turretFireInterval;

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
        /// Bir taret için menzildeki hedefi seçer: önce <b>Tıkla-Odaklan</b> hedefi menzildeyse onu,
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

                // Tıkla-Odaklan önceliği: odaklanan hedef menzildeyse anında seçilir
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
        /// Tüm yan tehditlerin uyarı/saldırı hareketini, vagon çarpışmalarını (<c>SplitAfter</c>) ve
        /// bağlı <see cref="ModuleKind.Turret"/> vagonlarının ateşlemesini ilerletir. O(C × M), 0 GC.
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

            // 2. Bağlı taret vagonlarının otomatik + Tıkla-Odaklan öncelikli savunma ateşlemesi
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.Kind != ModuleKind.Turret || n.Value.Integrity <= 0f)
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
        }

        /// <summary>Tüm aktif tehditleri ve odak hedefini temizler. O(C), 0 GC.</summary>
        public void Clear()
        {
            Array.Clear(_threats, 0, _threats.Length);
            Array.Clear(_turretCooldownsByModuleId, 0, _turretCooldownsByModuleId.Length);
            _activeThreatCount = 0;
            ClearFocusTarget();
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
                    FlightVector2 drift = new FlightVector2(-n.Value.Forward.X * 1.5f, -n.Value.Forward.Z * 1.5f);
                    ModuleDamageResult result = chain.ApplyDamage(n, threat.Damage, drift);
                    ThreatImpactedModule?.Invoke(new ThreatImpactEvent(
                        threat.ThreatId,
                        n.Value.ModuleId,
                        threat.Damage,
                        result.Detached));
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
