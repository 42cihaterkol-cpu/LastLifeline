using System;

namespace Game.Simulation
{
    /// <summary>
    /// Last Lifeline kesinleşen 7 vagon (modül) tipi. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum ModuleKind
    {
        /// <summary>Kokpit / Head: Komuta, temel itki ve ChronoDrive; yüksek zırhlı, asla kopmaz, ayrı yükseltme ağacı yoktur.</summary>
        Hull = 0,

        /// <summary>Biyo-Kargo: Organik dokular; yüksek ödül, kırılgan, Bozulma Sayacı (Decay Timer) işler.</summary>
        BioCargo = 1,

        /// <summary>Yolcu Vagonu: Kolonistler; sabit kredi/itibar, hasarda yolcu kaybı cezası, koparsa kurtarılmalıdır.</summary>
        Passenger = 2,

        /// <summary>Yük Vagonu: Sanayi tüpleri ve yedek parçalar; bozulma yok, yüksek hacim, yüksek kütle.</summary>
        Freight = 3,

        /// <summary>Taret Vagonu: Kendi konumu etrafındaki sınırlı yarıçaptaki (~3–4 vagonluk alan) yan tehditlere ateş eder.</summary>
        Turret = 4,

        /// <summary>Yakıt / Kriyo Vagonu: Ek yakıt kapasitesi + bitişik (Prev/Next) BioCargo bozulma hızını O(1) düşürür.</summary>
        FuelCryo = 5,

        /// <summary>İtki / Motor Vagonu: Ek itki ve azami hız bonusu sağlar, karşılığında yakıt tüketim çarpanını artırır.</summary>
        Thruster = 6,
    }

    /// <summary>
    /// Vagonun statik tanım verisi (<c>ScriptableObject</c> üzerinden aktarılan salt-okunur değer tipi).
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm erişimler O(1), 0 GC.
    /// </summary>
    public readonly struct ModuleSpec
    {
        public readonly int DefinitionId;
        public readonly ModuleKind Kind;
        public readonly float Mass;
        public readonly int CargoCapacity;
        public readonly float MaxIntegrity;
        public readonly float FuelCapacity;
        public readonly float BaseDecaySeconds;
        public readonly float CryoCoolingFactor;
        public readonly float Spacing;
        public readonly float ExtraThrust;
        public readonly float MaxSpeedBonus;
        public readonly float FuelBurnMultiplier;

        public ModuleSpec(
            int definitionId,
            ModuleKind kind,
            float mass,
            int cargoCapacity,
            float maxIntegrity,
            float fuelCapacity = 0f,
            float baseDecaySeconds = 0f,
            float cryoCoolingFactor = 0f,
            float spacing = 2.5f,
            float extraThrust = 0f,
            float maxSpeedBonus = 0f,
            float fuelBurnMultiplier = 0f)
        {
            if (mass <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mass), mass, "Vagon kütlesi pozitif olmalıdır.");
            }

            if (cargoCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cargoCapacity), cargoCapacity, "Kargo/yolcu kapasitesi negatif olamaz.");
            }

            if (maxIntegrity <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxIntegrity), maxIntegrity, "Azami bütünlük pozitif olmalıdır.");
            }

            if (fuelCapacity < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fuelCapacity), fuelCapacity, "Yakıt kapasitesi negatif olamaz.");
            }

            if (baseDecaySeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDecaySeconds), baseDecaySeconds, "Bozulma süresi negatif olamaz.");
            }

            if (cryoCoolingFactor < 0f || cryoCoolingFactor > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(cryoCoolingFactor), cryoCoolingFactor, "Kriyo soğutma oranı [0, 1] aralığında olmalıdır.");
            }

            if (spacing <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "Vagon aralığı pozitif olmalıdır.");
            }

            if (extraThrust < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(extraThrust), extraThrust, "Ek itki negatif olamaz.");
            }

            if (maxSpeedBonus < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSpeedBonus), maxSpeedBonus, "Azami hız bonusu negatif olamaz.");
            }

            if (fuelBurnMultiplier < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fuelBurnMultiplier), fuelBurnMultiplier, "Yakıt tüketim çarpanı katkısı negatif olamaz.");
            }

            DefinitionId = definitionId;
            Kind = kind;
            Mass = mass;
            CargoCapacity = cargoCapacity;
            MaxIntegrity = maxIntegrity;
            FuelCapacity = fuelCapacity;
            BaseDecaySeconds = baseDecaySeconds;
            CryoCoolingFactor = cryoCoolingFactor;
            Spacing = spacing;
            ExtraThrust = extraThrust;
            MaxSpeedBonus = maxSpeedBonus;
            FuelBurnMultiplier = fuelBurnMultiplier;
        }

        /// <summary>Varsayılan Kokpit (<see cref="ModuleKind.Hull"/>) tanımı üretir. O(1).</summary>
        public static ModuleSpec CreateHull(
            float mass = 25f,
            float maxIntegrity = 200f,
            float fuelCapacity = 100f,
            float spacing = 2.5f)
            => new ModuleSpec(0, ModuleKind.Hull, mass, 0, maxIntegrity, fuelCapacity, 0f, 0f, spacing);
    }

    /// <summary>
    /// Bir vagonun çalışma zamanı durumu (<c>DLNode&lt;ShipModuleState&gt;.Value</c> içinde yerinde güncellenir, 0 GC).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct ShipModuleState
    {
        public int ModuleId;
        public int DefinitionId;
        public ModuleKind Kind;
        public float Mass;
        public int CargoCapacity;
        public int CurrentLoad;
        public float Integrity;
        public float MaxIntegrity;
        public float FuelCapacity;
        public float BaseDecaySeconds;
        public float RemainingDecaySeconds;
        public float CryoCoolingFactor;
        public float ExtraThrust;
        public float MaxSpeedBonus;
        public float FuelBurnMultiplier;
        public float Spacing;
        public float CorridorDistance;
        public FlightVector2 Position;
        public FlightVector2 Velocity;
        public float HeadingRadians;

        /// <summary>Vagonun mevcut bakış yönü birim vektörü (+Z ileri ekseni). O(1).</summary>
        public FlightVector2 Forward => new FlightVector2(MathF.Sin(HeadingRadians), MathF.Cos(HeadingRadians));

        /// <summary>Bozulma sayacı işleyen bir Biyo-Kargo vagonu ise <c>true</c>. O(1).</summary>
        public bool HasDecayTimer => Kind == ModuleKind.BioCargo && BaseDecaySeconds > 0f;

        /// <summary>Biyo-Kargo bozulma süresi tükendiyse <c>true</c>. O(1).</summary>
        public bool IsSpoiled => HasDecayTimer && RemainingDecaySeconds <= 0f;

        /// <summary>Sağlam ve aktif soğutma sağlayan bir Yakıt/Kriyo vagonu ise <c>true</c>. O(1).</summary>
        public bool IsCryoActive => Kind == ModuleKind.FuelCryo && Integrity > 0f && CryoCoolingFactor > 0f;

        /// <summary>Sağlam ve aktif itki sağlayan bir Motor (<c>Thruster</c>) vagonu ise <c>true</c>. O(1).</summary>
        public bool IsThrusterActive => Kind == ModuleKind.Thruster && Integrity > 0f;
    }

    /// <summary>
    /// Bağlı zincirdeki toplam kütle, yakıt ve <see cref="ModuleKind.Thruster"/> itki/hız/yakıt çarpanları özeti.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1) erişim, 0 GC.
    /// </summary>
    public readonly struct ShipPropulsionBonuses
    {
        public readonly float TotalMass;
        public readonly float TotalFuelCapacity;
        public readonly float TotalExtraThrust;
        public readonly float TotalMaxSpeedBonus;
        public readonly float TotalFuelBurnMultiplier;

        public ShipPropulsionBonuses(
            float totalMass,
            float totalFuelCapacity,
            float totalExtraThrust,
            float totalMaxSpeedBonus,
            float totalFuelBurnMultiplier)
        {
            TotalMass = totalMass;
            TotalFuelCapacity = totalFuelCapacity;
            TotalExtraThrust = totalExtraThrust;
            TotalMaxSpeedBonus = totalMaxSpeedBonus;
            TotalFuelBurnMultiplier = totalFuelBurnMultiplier;
        }
    }

    /// <summary>
    /// Hasar uygulaması sonucu. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct ModuleDamageResult
    {
        public readonly bool Detached;
        public readonly float RemainingIntegrity;

        public ModuleDamageResult(bool detached, float remainingIntegrity)
        {
            Detached = detached;
            RemainingIntegrity = remainingIntegrity;
        }
    }
}
