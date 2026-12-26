using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Sistem uyarısı türleri; küçük değer daha acildir (üstte görünür). Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum SystemAlertKind
    {
        /// <summary>TOPLU BASKIN başladı; kısa süre görünür.</summary>
        MassRaid = 0,
        WagonDestroyed = 1,
        WagonDetached = 2,

        /// <summary>Sonraki korsan isabeti bu vagonu koparır.</summary>
        CouplingAtRisk = 3,
        FuelLow = 4,
        WagonHealthCritical = 5,
        BioCargoExpiring = 6,
        TurretAmmoLow = 7,
    }

    /// <summary>Ekranda gösterilecek tek bir aktif sistem uyarısı (<c>readonly struct</c>, 0 GC). Katman: <c>Game.Simulation</c>.</summary>
    public readonly struct SystemAlertEntry
    {
        public readonly SystemAlertKind Kind;
        public readonly int ModuleId;
        public readonly ModuleKind ModuleKind;

        /// <summary>Ana trendeki vagon sırası (<c>0</c> = Kokpit / genel, <c>1..11</c> = bağlı vagon, <c>-1</c> = kopuk/patlamış).</summary>
        public readonly int WagonIndex;

        public SystemAlertEntry(SystemAlertKind kind, int moduleId, ModuleKind moduleKind, int wagonIndex)
        {
            Kind = kind;
            ModuleId = moduleId;
            ModuleKind = moduleKind;
            WagonIndex = wagonIndex;
        }
    }

    /// <summary>
    /// Telgraftan bağımsız kırmızı sistem uyarılarını değerlendiren, aciliyetine göre sıralayan (en fazla
    /// <see cref="MaxVisibleAlerts"/> satır) ve her uyarı için durum düzelene kadar sesi yalnızca bir kez tetikleyen
    /// saf C# simülasyon sınıfı. Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık: <see cref="Evaluate"/> O(n + k²) (n ≤ 12 vagon, k ≤ 56 aktif uyarı),
    /// <see cref="NotifyWagonDestroyed"/> O(1), <see cref="GetVisible"/> O(1). Kurucudan sonra 0 GC.
    /// </para>
    /// </summary>
    public sealed class SystemAlerts
    {
        public const int MaxVisibleAlerts = 3;

        /// <summary>Varsayılan süre; oyunda asset'ten gelen <see cref="AlertTuning"/> geçerlidir.</summary>
        public const float DestroyedAlertDurationSeconds = 5f;

        private const int MaxTrackedAlerts = 56;
        private const int MaxDestroyedRecords = 8;

        private readonly struct AlertKey : IEquatable<AlertKey>
        {
            public readonly SystemAlertKind Kind;
            public readonly int ModuleId;

            public AlertKey(SystemAlertKind kind, int moduleId)
            {
                Kind = kind;
                ModuleId = moduleId;
            }

            public bool Equals(AlertKey other) => Kind == other.Kind && ModuleId == other.ModuleId;
        }

        private struct DestroyedRecord
        {
            public int ModuleId;
            public ModuleKind Kind;
            public float RemainingSeconds;
        }

        private readonly SystemAlertEntry[] _candidates = new SystemAlertEntry[MaxTrackedAlerts];
        private readonly SystemAlertEntry[] _visible = new SystemAlertEntry[MaxVisibleAlerts];
        private readonly AlertKey[] _previousKeys = new AlertKey[MaxTrackedAlerts];
        private readonly AlertKey[] _currentKeys = new AlertKey[MaxTrackedAlerts];
        private readonly DestroyedRecord[] _destroyed = new DestroyedRecord[MaxDestroyedRecords];

        private readonly AlertTuning _tuning;
        private readonly float _lowFuelRatio;
        private readonly float _lowHealthRatio;
        private readonly float _lowAmmoRatio;
        private int _candidateCount;
        private int _visibleCount;
        private int _previousKeyCount;
        private int _currentKeyCount;
        private int _destroyedCount;
        private float _massRaidSeconds;

        /// <summary>Varsayılan eşiklerle kurar. O(1).</summary>
        public SystemAlerts()
            : this(AlertTuning.Default)
        {
        }

        /// <param name="tuning">Asset'ten gelen eşikler ve süreler.</param>
        public SystemAlerts(in AlertTuning tuning)
        {
            _tuning = tuning;
            _lowFuelRatio = tuning.LowFuelPercent / 100f;
            _lowHealthRatio = tuning.LowHealthPercent / 100f;
            _lowAmmoRatio = tuning.LowAmmoPercent / 100f;
        }

        /// <summary>Şu an görünür (en acil en fazla <see cref="MaxVisibleAlerts"/>) uyarı sayısı. O(1).</summary>
        public int VisibleCount => _visibleCount;

        /// <summary>Aciliyet sırasındaki (<c>0</c> = en acil) görünür uyarıyı döndürür. O(1), 0 GC.</summary>
        public SystemAlertEntry GetVisible(int index)
        {
            if ((uint)index >= (uint)_visibleCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _visible[index];
        }

        /// <summary>TOPLU BASKIN uyarısını <see cref="AlertTuning.MassRaidSeconds"/> boyunca gösterir. O(1), 0 GC.</summary>
        public void NotifyMassRaid() => _massRaidSeconds = _tuning.MassRaidSeconds;

        /// <summary>Patlayan vagonu kısa süreli acil sistem uyarısı listesine ekler. O(1), 0 GC.</summary>
        public void NotifyWagonDestroyed(int moduleId, ModuleKind moduleKind)
        {
            for (int i = 0; i < _destroyedCount; i++)
            {
                if (_destroyed[i].ModuleId == moduleId)
                {
                    _destroyed[i].Kind = moduleKind;
                    _destroyed[i].RemainingSeconds = _tuning.DestroyedSeconds;
                    return;
                }
            }

            if (_destroyedCount == MaxDestroyedRecords)
            {
                // En eski kaydı kaydırıp yenisine yer aç (sabit dizi, 0 GC)
                for (int i = 1; i < MaxDestroyedRecords; i++)
                {
                    _destroyed[i - 1] = _destroyed[i];
                }

                _destroyedCount = MaxDestroyedRecords - 1;
            }

            _destroyed[_destroyedCount++] = new DestroyedRecord
            {
                ModuleId = moduleId,
                Kind = moduleKind,
                RemainingSeconds = _tuning.DestroyedSeconds,
            };
        }

        /// <summary>Tüm aktif uyarı ve ses geçmişini temizler (örn. geri sarma / yeniden başlama). O(1), 0 GC.</summary>
        public void Clear()
        {
            _candidateCount = 0;
            _visibleCount = 0;
            _previousKeyCount = 0;
            _currentKeyCount = 0;
            _destroyedCount = 0;
            _massRaidSeconds = 0f;
        }

        /// <summary>
        /// Mevcut tren ve yakıt durumundan tüm aktif sistem uyarılarını üretir, aciliyetine göre sıralar ve en fazla
        /// <see cref="MaxVisibleAlerts"/> tanesini görünür listeye yazar. O(n + k²), 0 GC.
        /// </summary>
        /// <returns>
        /// Bu adımda en az bir yeni uyarı durumu başladıysa <c>true</c> (uyarı sesi çalınmalıdır);
        /// yalnızca önceden aktif olan durumlar sürüyorsa <c>false</c>.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public bool Evaluate(ShipChain chain, float fuel, float maxFuel, float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            _candidateCount = 0;
            _currentKeyCount = 0;

            _massRaidSeconds -= deltaTime;
            if (_massRaidSeconds > 0f)
            {
                AddCandidate(SystemAlertKind.MassRaid, moduleId: -1, ModuleKind.Hull, wagonIndex: 0);
            }
            else
            {
                _massRaidSeconds = 0f;
            }

            TickDestroyedRecords(deltaTime);

            if (maxFuel > 0f && (fuel / maxFuel) < _lowFuelRatio)
            {
                AddCandidate(SystemAlertKind.FuelLow, moduleId: -1, ModuleKind.Hull, wagonIndex: 0);
            }

            if (chain != null)
            {
                int wagonIndex = 0;
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next, wagonIndex++)
                {
                    ref readonly ShipModuleState s = ref n.Value;
                    if (s.Integrity <= 0f)
                    {
                        continue;
                    }

                    if (chain.IsCouplingAtRisk(in s))
                    {
                        AddCandidate(SystemAlertKind.CouplingAtRisk, s.ModuleId, s.Kind, wagonIndex);
                    }

                    if (s.IntegrityRatio <= _lowHealthRatio)
                    {
                        AddCandidate(SystemAlertKind.WagonHealthCritical, s.ModuleId, s.Kind, wagonIndex);
                    }

                    if (s.Kind == ModuleKind.BioCargo
                        && s.HasPayload
                        && !s.IsSpoiled
                        && !s.IsUninspectedDerelict
                        && s.RemainingDecaySeconds > 0f
                        && s.RemainingDecaySeconds < _tuning.LowBioSeconds)
                    {
                        AddCandidate(SystemAlertKind.BioCargoExpiring, s.ModuleId, s.Kind, wagonIndex);
                    }

                    if (s.Kind == ModuleKind.Turret
                        && s.AmmoLeft < (int)MathF.Round(s.AmmoCapacity * _lowAmmoRatio))
                    {
                        AddCandidate(SystemAlertKind.TurretAmmoLow, s.ModuleId, s.Kind, wagonIndex);
                    }
                }

                int slotCount = chain.MaxDetachedSegmentSlots;
                for (int s = 0; s < slotCount; s++)
                {
                    if (!chain.IsDetachedSegmentActive(s) || chain.IsDetachedSegmentDerelict(s))
                    {
                        continue;
                    }

                    DLNode<ShipModuleState> detachedHead = chain.GetDetachedSegment(s).Head;
                    if (detachedHead != null)
                    {
                        AddCandidate(
                            SystemAlertKind.WagonDetached,
                            detachedHead.Value.ModuleId,
                            detachedHead.Value.Kind,
                            wagonIndex: -1);
                    }
                }
            }

            bool hasNewAlert = false;
            for (int i = 0; i < _currentKeyCount; i++)
            {
                if (!WasPreviouslyActive(_currentKeys[i]))
                {
                    hasNewAlert = true;
                    break;
                }
            }

            for (int i = 0; i < _currentKeyCount; i++)
            {
                _previousKeys[i] = _currentKeys[i];
            }

            _previousKeyCount = _currentKeyCount;

            SortCandidatesByUrgency();

            _visibleCount = _candidateCount < MaxVisibleAlerts ? _candidateCount : MaxVisibleAlerts;
            for (int i = 0; i < _visibleCount; i++)
            {
                _visible[i] = _candidates[i];
            }

            return hasNewAlert;
        }

        private void TickDestroyedRecords(float deltaTime)
        {
            int kept = 0;
            for (int i = 0; i < _destroyedCount; i++)
            {
                float left = _destroyed[i].RemainingSeconds - deltaTime;
                if (left <= 0f)
                {
                    continue;
                }

                _destroyed[i].RemainingSeconds = left;
                _destroyed[kept] = _destroyed[i];
                AddCandidate(
                    SystemAlertKind.WagonDestroyed,
                    _destroyed[kept].ModuleId,
                    _destroyed[kept].Kind,
                    wagonIndex: -1);
                kept++;
            }

            _destroyedCount = kept;
        }

        private void AddCandidate(SystemAlertKind kind, int moduleId, ModuleKind moduleKind, int wagonIndex)
        {
            if (_candidateCount >= MaxTrackedAlerts)
            {
                return;
            }

            _candidates[_candidateCount++] = new SystemAlertEntry(kind, moduleId, moduleKind, wagonIndex);
            _currentKeys[_currentKeyCount++] = new AlertKey(kind, moduleId);
        }

        private bool WasPreviouslyActive(AlertKey key)
        {
            for (int i = 0; i < _previousKeyCount; i++)
            {
                if (_previousKeys[i].Equals(key))
                {
                    return true;
                }
            }

            return false;
        }

        // Küçük sabit dizi (k <= 56) üzerinde Insertion Sort: hazır API yok, 0 GC.
        private void SortCandidatesByUrgency()
        {
            for (int i = 1; i < _candidateCount; i++)
            {
                SystemAlertEntry key = _candidates[i];
                int j = i - 1;
                while (j >= 0 && CompareUrgency(in key, in _candidates[j]) < 0)
                {
                    _candidates[j + 1] = _candidates[j];
                    j--;
                }

                _candidates[j + 1] = key;
            }
        }

        private static int CompareUrgency(in SystemAlertEntry a, in SystemAlertEntry b)
        {
            int byKind = ((int)a.Kind).CompareTo((int)b.Kind);
            if (byKind != 0)
            {
                return byKind;
            }

            int byIndex = a.WagonIndex.CompareTo(b.WagonIndex);
            return byIndex != 0 ? byIndex : a.ModuleId.CompareTo(b.ModuleId);
        }
    }
}
