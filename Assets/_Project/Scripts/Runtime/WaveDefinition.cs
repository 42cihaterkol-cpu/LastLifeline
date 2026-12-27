using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tek asteroit ve asteroid yağmuru dalgalarının ayarları. Katman: <c>Game.Runtime</c>. Çalışma zamanında yalnızca okunur; sayaçlar burada tutulmaz. O(1), 0 GC.
    /// </summary>
    [CreateAssetMenu(fileName = "WaveDefinition", menuName = "Last Lifeline/Asteroid Wave Definition")]
    public sealed class WaveDefinition : ScriptableObject
    {
        [Header("Tek asteroit")]
        [SerializeField, Min(1f)] private float spawnIntervalSeconds = 4f;
        [SerializeField, Min(0.2f)] private float warningSeconds = 1.2f;
        [SerializeField, Min(1f)] private float threatSpeed = 7.5f;
        [SerializeField, Min(1f)] private float threatHitPoints = 60f;
        [SerializeField, Min(1f)] private float threatDamage = 45f;

        [Header("Yağmur olasılığı (etap başına)")]
        [SerializeField, Range(0f, 1f)] private float safeShowerChance = 0.2f;
        [SerializeField, Range(0f, 1f)] private float shortcutShowerChance = 0.7f;
        [SerializeField, Min(0f)] private float showerGraceSeconds = 10f;
        [SerializeField, Range(0f, 1f)] private float stormShowerChance = 0.8f;
        [SerializeField, Range(0.2f, 1f)] private float stormSpawnIntervalScale = 0.4f;
        [Tooltip("Fırtına yağmuru, tren alana girdikten bu kadar sonra başlar (sn).")]
        [SerializeField, Min(0f)] private float stormGraceSeconds = 1f;

        [Header("Yağmur dalgaları")]
        [SerializeField, Min(1f)] private float showerHazardFactor = 2f;
        [SerializeField, Min(1)] private int waveCount = 3;
        [SerializeField, Min(1)] private int asteroidsPerWave = 3;
        [SerializeField, Min(0.1f)] private float waveGapSeconds = 2.2f;
        [SerializeField, Min(0.1f)] private float showerSpeedFactor = 1.1f;
        [SerializeField, Min(1f)] private float showerHitPoints = 40f;
        [SerializeField, Min(0f)] private float showerDamage = 35f;
        [SerializeField, Min(1f)] private float showerZoneHalfWidth = 8f;

        [Header("Kestirme ve yüksek tehlikede yoğunlaşma")]
        [SerializeField, Min(0)] private int shortcutExtraWaves = 2;
        [SerializeField, Min(0)] private int shortcutExtraAsteroids = 2;
        [SerializeField, Min(1f)] private float highHazardThreshold = 2f;
        [SerializeField, Min(0)] private int highHazardExtraAsteroids = 1;
        [SerializeField, Min(0.1f)] private float shortcutGapScale = 0.75f;
        [SerializeField, Min(0.1f)] private float minWaveGapSeconds = 0.8f;

        [Header("Zaman ve yer")]
        [Tooltip("Yağmur yolun en erken bu oranında başlar.")]
        [SerializeField, Range(0f, 1f)] private float showerEarliestStart = 0.2f;
        [Tooltip("Yağmur yolun en geç bu oranında başlar.")]
        [SerializeField, Range(0f, 1f)] private float showerLatestStart = 0.6f;
        [Tooltip("Her kaçıncı tekil asteroit sırası boş geçilir.")]
        [SerializeField, Min(1)] private int skippedTurn = 3;
        [Tooltip("İstasyona bu kadar yol kala yeni korsan baskını başlamaz. Asteroitleri durdurmaz.")]
        [SerializeField, Min(0f)] private float stationClearDistance = 60f;

        [Header("Taşların hızı, boyu, ve yana kayması")]
        [SerializeField] private AsteroidTuning asteroid = AsteroidTuning.Default;

        [Header("Parçalanma görüntüsü (hasar vermez)")]
        [SerializeField] private DebrisSettings debris = DebrisSettings.Rock;
        [Tooltip("Parlama, halka, kıvılcım ve duman: halkanın yarıçapı, süre (sn) ve kıvılcım sayısı (en çok 24).")]
        [SerializeField] private BlastSettings blast = BlastSettings.Rock;

        public float SpawnIntervalSeconds => spawnIntervalSeconds;
        public float WarningSeconds => warningSeconds;
        public float ThreatSpeed => threatSpeed;
        public float ThreatHitPoints => threatHitPoints;
        public float ThreatDamage => threatDamage;
        public float SafeShowerChance => safeShowerChance;
        public float ShortcutShowerChance => shortcutShowerChance;
        public float ShowerGraceSeconds => showerGraceSeconds;
        public float StormShowerChance => stormShowerChance;
        public float StormSpawnIntervalScale => stormSpawnIntervalScale;
        public float StormGraceSeconds => stormGraceSeconds;
        public float ShowerHazardFactor => showerHazardFactor;
        public int WaveCount => waveCount;
        public int AsteroidsPerWave => asteroidsPerWave;
        public float WaveGapSeconds => waveGapSeconds;
        public float ShowerSpeedFactor => showerSpeedFactor;
        public float ShowerHitPoints => showerHitPoints;
        public float ShowerDamage => showerDamage;
        public float ShowerZoneHalfWidth => showerZoneHalfWidth;
        public int ShortcutExtraWaves => shortcutExtraWaves;
        public int ShortcutExtraAsteroids => shortcutExtraAsteroids;
        public float HighHazardThreshold => highHazardThreshold;
        public int HighHazardExtraAsteroids => highHazardExtraAsteroids;
        public float ShortcutGapScale => shortcutGapScale;
        public float MinWaveGapSeconds => minWaveGapSeconds;
        public float ShowerEarliestStart => showerEarliestStart;
        public float ShowerLatestStart => showerLatestStart;
        public int SkippedTurn => skippedTurn;
        public float StationClearDistance => stationClearDistance;
        public AsteroidTuning Asteroid => asteroid;
        public ref readonly DebrisSettings Debris => ref debris;
        public ref readonly BlastSettings Blast => ref blast;

        /// <summary>Simülasyona aktarılacak yoğunlaşma değerleri. O(1), 0 GC.</summary>
        public ShowerScaling Scaling => new ShowerScaling
        {
            ShortcutExtraWaves = shortcutExtraWaves,
            ShortcutExtraAsteroids = shortcutExtraAsteroids,
            HighHazardThreshold = highHazardThreshold,
            HighHazardExtraAsteroids = highHazardExtraAsteroids,
            ShortcutGapScale = shortcutGapScale,
            MinWaveGapSeconds = minWaveGapSeconds,
        };
    }
}
