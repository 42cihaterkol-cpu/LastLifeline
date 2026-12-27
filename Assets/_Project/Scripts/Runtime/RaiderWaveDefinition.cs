using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Korsan baskını ayarları. Katman: <c>Game.Runtime</c>. Çalışma zamanında yalnızca okunur; sayaçlar burada tutulmaz. O(1), 0 GC.
    /// </summary>
    [CreateAssetMenu(fileName = "RaiderWaveDefinition", menuName = "Last Lifeline/Raider Wave Definition")]
    public sealed class RaiderWaveDefinition : ScriptableObject
    {
        [Header("Baskın (etap başına)")]
        [SerializeField, Range(0f, 1f)] private float safeRaidChance = 0.1f;
        [SerializeField, Range(0f, 1f)] private float shortcutRaidChance = 0.4f;
        [SerializeField, Range(1, 4)] private int maxShips = 2;
        [SerializeField, Range(0f, 1f)] private float heavyShare = 0.7f;
        [SerializeField, Min(0f)] private float graceSeconds = 2.5f;
        [Tooltip("İstasyon bölgesine bu kadar yol kala yeni baskın başlamaz; başlamış baskın varışa kadar sürer.")]
        [SerializeField, Min(0f)] private float stationMargin = 10f;
        [SerializeField, Min(0.2f)] private float warningSeconds = 1.2f;
        [SerializeField, Min(0f)] private float shipStaggerSeconds = 0.6f;
        [Tooltip("Baskın yolun en erken bu oranında başlar.")]
        [SerializeField, Range(0f, 1f)] private float earliestStart = 0.1f;
        [Tooltip("Baskın yolun en geç bu oranında başlar.")]
        [SerializeField, Range(0f, 1f)] private float latestStart = 0.45f;

        [Header("TOPLU BASKIN (kestirme ve fırtınalı hat)")]
        [Tooltip("Bu hatlarda başlayan baskının toplu olma olasılığı. Güvenli hattaki baskınlar hiç toplu olmaz.")]
        [SerializeField, Range(0f, 1f)] private float massRaidChance = 0.3f;
        [SerializeField, Range(2, 4)] private int massRaidShips = 3;
        [Tooltip("Toplu baskında aynı vagona bu kadar isabet gelince vagon arkasındakilerle kopar.")]
        [SerializeField, Min(1)] private int massHitsToDetach = 4;

        [Header("Gemi")]
        [Tooltip("Korsanı düşüren taret mermisi sayısı; taret hasarından bağımsızdır.")]
        [SerializeField, Min(1)] private int turretHitsToKill = 3;
        [Tooltip("Vurulan korsan bu süre yeniden vurulamaz; çok taret olsa da hemen ölmez.")]
        [SerializeField, Min(0f)] private float hitPauseSeconds = 1.3f;
        [SerializeField, Min(0f)] private float shotDamage = 8f;
        [SerializeField, Min(1), Tooltip("Aynı vagona bu kadar isabet gelince vagon arkasındakilerle kopar.")] private int hitsToDetach = 3;
        [SerializeField, Min(0.1f)] private float fireInterval = 2f;
        [SerializeField, Min(1f)] private float fireRange = 7f;
        [SerializeField, Min(1f)] private float shotSpeed = 26f;
        [SerializeField, Min(2f)] private float sideDistance = 4.5f;
        [Tooltip("Aynı yandaki ikinci geminin fazladan uzaklığı.")]
        [SerializeField, Min(0f)] private float laneGap = 1.6f;
        [SerializeField, Min(1f)] private float approachSpeed = 12f;
        [SerializeField, Min(1f)] private float heavySpeedFactor = 1.15f;
        [SerializeField, Min(1f)] private float hunterSpeedFactor = 1.9f;
        [SerializeField, Min(0.1f)] private float heavyScale = 1.25f;
        [SerializeField, Min(0.1f)] private float hunterScale = 0.85f;
        [SerializeField] private RaiderFlight flight = RaiderFlight.Default;

        [Header("Patlama görüntüsü (hasar vermez)")]
        [SerializeField] private DebrisSettings debris = DebrisSettings.Metal;
        [Tooltip("Parlama, halka, kıvılcım ve duman: halkanın yarıçapı, süre (sn) ve kıvılcım sayısı (en çok 24).")]
        [SerializeField] private BlastSettings blast = BlastSettings.Raider;

        public ref readonly DebrisSettings Debris => ref debris;
        public ref readonly BlastSettings Blast => ref blast;
        public float SafeRaidChance => safeRaidChance;
        public float ShortcutRaidChance => shortcutRaidChance;
        public int MaxShips => maxShips;
        public float HeavyShare => heavyShare;
        public float GraceSeconds => graceSeconds;
        public float StationMargin => stationMargin;
        public float WarningSeconds => warningSeconds;
        public float ShipStaggerSeconds => shipStaggerSeconds;
        public float MassRaidChance => massRaidChance;
        public int MassRaidShips => massRaidShips;
        public int MassHitsToDetach => massHitsToDetach;
        public int TurretHitsToKill => turretHitsToKill;
        public float HitPauseSeconds => hitPauseSeconds;
        public float LaneGap => laneGap;
        public float ShotDamage => shotDamage;
        public int HitsToDetach => hitsToDetach;
        public float FireInterval => fireInterval;
        public float FireRange => fireRange;
        public float ShotSpeed => shotSpeed;
        public float SideDistance => sideDistance;
        public float ApproachSpeed => approachSpeed;
        public float HeavySpeedFactor => heavySpeedFactor;
        public float HunterSpeedFactor => hunterSpeedFactor;
        public float HeavyScale => heavyScale;
        public float HunterScale => hunterScale;
        public float EarliestStart => earliestStart;
        public float LatestStart => latestStart;

        /// <summary>
        /// Simülasyon ayarını kurar. Hız sınırları trenin o anki seyir hızıyla (<paramref name="cruise"/>) ölçeklenir.
        /// TOPLU BASKIN'da (<paramref name="massRaid"/>) gemi sınırı ve koparan isabet sayısı değişir. O(1), 0 GC.
        /// </summary>
        public RaiderSettings ToSettings(float cruise, bool massRaid = false) => new RaiderSettings
        {
            MaxShips = massRaid ? massRaidShips : maxShips,
            TurretHitsToKill = turretHitsToKill,
            HitPauseSeconds = hitPauseSeconds,
            ShotDamage = shotDamage,
            FireInterval = fireInterval,
            FireRange = fireRange,
            SideDistance = sideDistance,
            LaneGap = laneGap,
            ApproachSpeed = approachSpeed,
            HeavyMaxSpeed = cruise * heavySpeedFactor,
            HunterMaxSpeed = cruise * hunterSpeedFactor,
            HeavySizeScale = heavyScale,
            HunterSizeScale = hunterScale,
            HitsToDetach = massRaid ? massHitsToDetach : hitsToDetach,
            Flight = flight,
        };
    }
}
