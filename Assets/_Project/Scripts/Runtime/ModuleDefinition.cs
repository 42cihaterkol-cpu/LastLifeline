using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Last Lifeline vagonunun statik tanım varlığı (<c>ScriptableObject</c> — 7 vagon tipi dahil).
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// durumları burada tutulmaz; <see cref="ToSpec"/> ile saf C# <see cref="ModuleSpec"/> değer tipine aktarılır.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "ModuleDefinition", menuName = "Last Lifeline/Module Definition")]
    public sealed class ModuleDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Bio-Cargo Wagon";
        [SerializeField] private ModuleKind kind = ModuleKind.BioCargo;
        [SerializeField, Min(0.1f)] private float mass = 12f;
        [SerializeField, Min(0)] private int cargoCapacity = 20;
        [SerializeField, Min(1f)] private float maxIntegrity = 100f;
        [SerializeField, Min(0f)] private float fuelCapacity;
        [SerializeField, Min(0f)] private float baseDecaySeconds = 60f;
        [SerializeField, Range(0f, 1f)] private float cryoCoolingFactor;
        [SerializeField, Min(0f)] private float extraThrust;
        [SerializeField, Min(0f)] private float maxSpeedBonus;
        [SerializeField, Min(0f)] private float fuelBurnMultiplier;
        [SerializeField, Min(0)] private int spareParts;
        [SerializeField, Min(0f)] private float cryoExplosionSplashDamage = 35f;
        [SerializeField, Min(0f)] private float criticalCountdownSeconds = 15f;
        [Tooltip("Alış fiyatı; satış ve hurda bedeli de bundan hesaplanır (kr). 0 = alınıp satılmaz.")]
        [SerializeField, Min(0)] private int basePrice;
        [SerializeField, Min(0.5f)] private float spacing = 2.5f;
        [Tooltip("Yalnız taret vagonunda kullanılır.")]
        [SerializeField] private TurretSpec turret = TurretSpec.Default;
        [SerializeField] private GameObject prefab;

        public string DisplayName => displayName;
        public ModuleKind Kind => kind;
        public float Mass => mass;
        public int CargoCapacity => cargoCapacity;
        public float MaxIntegrity => maxIntegrity;
        public float FuelCapacity => fuelCapacity;
        public float BaseDecaySeconds => baseDecaySeconds;
        public float CryoCoolingFactor => cryoCoolingFactor;
        public float ExtraThrust => extraThrust;
        public float MaxSpeedBonus => maxSpeedBonus;
        public float FuelBurnMultiplier => fuelBurnMultiplier;
        public int SpareParts => spareParts;
        public float CryoExplosionSplashDamage => cryoExplosionSplashDamage;
        public float CriticalCountdownSeconds => criticalCountdownSeconds;
        public int BasePrice => basePrice;
        public float Spacing => spacing;
        public GameObject Prefab => prefab;

        /// <summary>Taretin menzili, hasarı, atış aralığı ve şarjörü; yalnız taret vagonunda kullanılır.</summary>
        public TurretSpec Turret => turret;

        /// <summary>Statik varlık verisini saf C# <see cref="ModuleSpec"/> değer tipine dönüştürür. O(1), 0 GC.</summary>
        public ModuleSpec ToSpec(int definitionId) => new ModuleSpec(
            definitionId,
            kind,
            mass,
            cargoCapacity,
            maxIntegrity,
            fuelCapacity,
            baseDecaySeconds,
            cryoCoolingFactor,
            spacing,
            extraThrust,
            maxSpeedBonus,
            fuelBurnMultiplier,
            spareParts,
            cryoExplosionSplashDamage,
            criticalCountdownSeconds,
            turret.Ammo);
    }
}
