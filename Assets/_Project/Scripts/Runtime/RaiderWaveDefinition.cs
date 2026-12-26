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
        [SerializeField, Min(0f)] private float stationMargin = 10f;
        [SerializeField, Min(0.2f)] private float warningSeconds = 1.2f;
        [SerializeField, Min(0f)] private float shipStaggerSeconds = 0.6f;
        [SerializeField, Min(1f)] private float durationSeconds = 20f;

        [Header("Gemi")]
        [SerializeField, Min(1f)] private float hitPoints = 60f;
        [SerializeField, Min(0f)] private float shotDamage = 8f;
        [SerializeField, Min(1), Tooltip("Aynı vagona bu kadar isabet gelince vagon arkasındakilerle kopar.")] private int hitsToDetach = 3;
        [SerializeField, Min(0.1f)] private float fireInterval = 2f;
        [SerializeField, Min(1f)] private float fireRange = 7f;
        [SerializeField, Min(1f)] private float shotSpeed = 26f;
        [SerializeField, Min(2f)] private float sideDistance = 4.5f;
        [SerializeField, Min(1f)] private float approachSpeed = 12f;
        [SerializeField, Min(1f)] private float heavySpeedFactor = 1.15f;
        [SerializeField, Min(1f)] private float hunterSpeedFactor = 1.9f;
        [SerializeField, Min(0.1f)] private float heavyScale = 1.25f;
        [SerializeField, Min(0.1f)] private float hunterScale = 0.85f;

        public float SafeRaidChance => safeRaidChance;
        public float ShortcutRaidChance => shortcutRaidChance;
        public int MaxShips => maxShips;
        public float HeavyShare => heavyShare;
        public float GraceSeconds => graceSeconds;
        public float StationMargin => stationMargin;
        public float WarningSeconds => warningSeconds;
        public float ShipStaggerSeconds => shipStaggerSeconds;
        public float DurationSeconds => durationSeconds;
        public float HitPoints => hitPoints;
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

        /// <summary>
        /// Simülasyon ayarını kurar. Hız sınırları trenin o anki seyir hızıyla (<paramref name="cruise"/>) ölçeklenir.
        /// O(1), 0 GC.
        /// </summary>
        public RaiderSettings ToSettings(float cruise) => new RaiderSettings
        {
            MaxShips = maxShips,
            HitPoints = hitPoints,
            ShotDamage = shotDamage,
            FireInterval = fireInterval,
            FireRange = fireRange,
            DurationSeconds = durationSeconds,
            SideDistance = sideDistance,
            ApproachSpeed = approachSpeed,
            HeavyMaxSpeed = cruise * heavySpeedFactor,
            HunterMaxSpeed = cruise * hunterSpeedFactor,
            HeavySizeScale = heavyScale,
            HunterSizeScale = hunterScale,
            HitsToDetach = hitsToDetach,
        };
    }
}
