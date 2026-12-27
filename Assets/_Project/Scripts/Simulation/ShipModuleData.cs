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

        /// <summary>Yük Vagonu: Sanayi tüpleri ve yedek parçalar; bozulma yok, yüksek hacim, yüksek kütle ve tamir yedek parçası taşır.</summary>
        Freight = 3,

        /// <summary>Taret Vagonu: Kendi konumu etrafındaki sınırlı yarıçaptaki (~3–4 vagonluk alan) yan tehditlere ateş eder.</summary>
        Turret = 4,

        /// <summary>Yakıt / Kriyo Vagonu: Ek yakıt kapasitesi + bitişik (Prev/Next) BioCargo bozulma hızını O(1) düşürür.</summary>
        FuelCryo = 5,

        /// <summary>İtki / Motor Vagonu: Ek itki ve azami hız bonusu sağlar, karşılığında yakıt tüketim çarpanını artırır.</summary>
        Thruster = 6,
    }

    /// <summary>3 aşamalı vagon hasar durumu (%100–%31 Aktif, &lt;= %30 Sarı Arıza, %0 Patlama). Katman: <c>Game.Simulation</c>.</summary>
    public enum ModuleHealthStage
    {
        Active = 0,
        Malfunctioning = 1,
        Destroyed = 2,
    }

    /// <summary>İstasyonda vagon satma/hurdaya ayırma denemesinin sonucu. Katman: <c>Game.Simulation</c>.</summary>
    public enum ModuleTradeResult
    {
        Success = 0,
        NotDocked = 1,
        HullNotTradable = 2,
        NotAttached = 3,
        NotIntact = 4,
        PassengersAboard = 5,
    }

    /// <summary>Enkaz avcılığı (<c>Salvage</c>) ile çekilen sahipsiz vagonun istasyonda açığa çıkan içeriği. Katman: <c>Game.Simulation</c>.</summary>
    public enum DerelictRevealOutcome
    {
        None = 0,
        IntactBioCargo = 1,
        SpoiledBioCargo = 2,
        SurvivingPassengers = 3,
        SparePartsFreight = 4,
    }

    /// <summary>
    /// Enkaz vagonlarının üzerine gelindiğinde gösterilen tek kelimelik zayıf telemetri ipucu.
    /// Tam kör RNG yerine oyuncuya yönlendirici sinyal verir. Katman: <c>Game.Simulation</c>.
    /// </summary>
    public enum DerelictHintKind
    {
        None = 0,

        /// <summary>"Soğutma Sızıntısı" — Biyo-Kargo (<see cref="ModuleKind.BioCargo"/>) sinyali.</summary>
        CoolingLeak = 1,

        /// <summary>"Zayıf Yaşam Sinyali" — Yolcu (<see cref="ModuleKind.Passenger"/>) sinyali.</summary>
        FaintLifeSign = 2,

        /// <summary>"Ağır Metal" — Yük / Yedek Parça (<see cref="ModuleKind.Freight"/>) sinyali.</summary>
        HeavyMetal = 3,
    }

    /// <summary>Sabit durarak tamir işleminin başarısızlık nedeni. Katman: <c>Game.Simulation</c>.</summary>
    public enum RepairFailReason
    {
        None = 0,
        ShipMoving = 1,
        NoMalfunctioningModule = 2,
        NoSpareParts = 3,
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
        public readonly int SpareParts;
        public readonly float CryoExplosionSplashDamage;
        public readonly float CriticalCountdownSeconds;

        /// <summary>Dolu şarjördeki mermi; yalnız taret vagonunda kullanılır.</summary>
        public readonly int TurretAmmo;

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
            float fuelBurnMultiplier = 0f,
            int spareParts = 0,
            float cryoExplosionSplashDamage = 35f,
            float criticalCountdownSeconds = 15f,
            int turretAmmo = ShipModuleState.TurretAmmoCapacity)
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

            if (spareParts < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(spareParts), spareParts, "Yedek parça sayısı negatif olamaz.");
            }

            if (cryoExplosionSplashDamage < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(cryoExplosionSplashDamage), cryoExplosionSplashDamage, "Kriyo patlama hasarı negatif olamaz.");
            }

            if (criticalCountdownSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(criticalCountdownSeconds), criticalCountdownSeconds, "Kritik geri sayım negatif olamaz.");
            }

            if (turretAmmo <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(turretAmmo), turretAmmo, "Şarjör kapasitesi pozitif olmalıdır.");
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
            SpareParts = spareParts;
            CryoExplosionSplashDamage = cryoExplosionSplashDamage;
            CriticalCountdownSeconds = criticalCountdownSeconds;
            TurretAmmo = turretAmmo;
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

        /// <summary>Taktiksel Diz sıralama anahtarı; <c>ShipChain.ApplyTacticalOrder</c> atar.</summary>
        public int TacticalOrderKey;

        /// <summary>Vagonda aktif yük/yolcu varsa <c>true</c>. Bozulma ve kritik sayaçlar yalnızca bu durumda işler. O(1).</summary>
        public bool HasPayload => CurrentLoad > 0;

        public float Integrity;
        public float MaxIntegrity;
        public float FuelCapacity;

        /// <summary>Vagondaki yükün teslimat değeri (kredi); vagon boşalınca sıfırlanır.</summary>
        public float CargoValue;

        /// <summary>Yükün hedef istasyonu; 0 = hedefsiz. Bir vagon aynı anda tek hedefe yük taşır.</summary>
        public int CargoDestinationId;

        /// <summary>Son yüklemenin yapıldığı istasyon; 0 = yok.</summary>
        public int CargoOriginId;

        /// <summary><see cref="CargoValue"/> içinde <see cref="CargoOriginId"/> istasyonundan alınan pay (orada bırakılırsa ödenmez).</summary>
        public float CargoOriginValue;

        /// <summary>Taretin ikmalden beri attığı mermi; 0 = dolu şarjör.</summary>
        public int ShotsFired;

        /// <summary>Süren baskında vagona gelen korsan isabeti; <c>ShipChain.RegisterRaiderHit</c> sayar, baskın bitince sıfırlanır.</summary>
        public int RaiderHits;

        /// <summary>Kapasitesi yazılmamış taretin şarjörü; oyunda <c>TurretModuleDef</c> asset'indeki sayı geçerlidir.</summary>
        public const int TurretAmmoCapacity = 60;

        /// <summary>Tanımdan gelen şarjör kapasitesi; 0 = yazılmamış.</summary>
        public int TurretAmmo;

        /// <summary>Dolu şarjördeki mermi. O(1).</summary>
        public int AmmoCapacity => TurretAmmo > 0 ? TurretAmmo : TurretAmmoCapacity;

        /// <summary>Tarette kalan mermi. O(1).</summary>
        public int AmmoLeft => ShotsFired >= AmmoCapacity ? 0 : AmmoCapacity - ShotsFired;

        public float BaseDecaySeconds;
        public float RemainingDecaySeconds;
        public float CryoCoolingFactor;
        public float ExtraThrust;
        public float MaxSpeedBonus;
        public float FuelBurnMultiplier;
        public int SpareParts;
        public float CryoExplosionSplashDamage;
        public float BaseCriticalSeconds;
        public float RemainingCriticalSeconds;
        public bool IsCriticalLost;
        public bool IsUninspectedDerelict;
        public DerelictHintKind DerelictHint;
        public DerelictRevealOutcome HiddenDerelictOutcome;
        public DerelictRevealOutcome RevealedDerelictOutcome;

        /// <summary>Enkazın trene çekilmesine kalan süre (sn); 0 = çekilmiyor.</summary>
        public float SalvageRemaining;

        /// <summary>Enkaz trenin üst şeridinde mi duruyor; değilse alttadır.</summary>
        public bool IsInTopLane;
        public float Spacing;
        public float CorridorDistance;
        public FlightVector2 Position;
        public FlightVector2 Velocity;
        public float HeadingRadians;

        /// <summary>Vagonun mevcut bakış yönü birim vektörü (+Z ileri ekseni). O(1).</summary>
        public FlightVector2 Forward => new FlightVector2(MathF.Sin(HeadingRadians), MathF.Cos(HeadingRadians));

        /// <summary>Kalan bütünlük oranı ([0, 1]). O(1).</summary>
        public float IntegrityRatio => MaxIntegrity > 0f ? Integrity / MaxIntegrity : 0f;

        /// <summary>Oranı yazılmamış vagonun arıza sınırı; oyunda <c>GameRules</c> asset'indeki sayı geçerlidir.</summary>
        public const float DefaultMalfunctionRatio = 0.30f;

        /// <summary>Canı bu orana inen vagon arızalanır; <c>ShipChain</c> yazar. 0 = yazılmamış.</summary>
        public float MalfunctionRatio;

        /// <summary>3 aşamalı can durumu (aktif, arıza sınırında ve altında Sarı Arıza, %0 Patlama). O(1).</summary>
        public ModuleHealthStage HealthStage
        {
            get
            {
                if (Integrity <= 0f)
                {
                    return ModuleHealthStage.Destroyed;
                }

                return IntegrityRatio <= (MalfunctionRatio > 0f ? MalfunctionRatio : DefaultMalfunctionRatio)
                    ? ModuleHealthStage.Malfunctioning
                    : ModuleHealthStage.Active;
            }
        }

        /// <summary>Vagon aktif çalışma aşamasındaysa (&gt; %30 bütünlük) <c>true</c>. O(1).</summary>
        public bool IsOperational => HealthStage == ModuleHealthStage.Active;

        /// <summary>Bozulma sayacı işleyen bir Biyo-Kargo vagonu ise <c>true</c>. O(1).</summary>
        public bool HasDecayTimer => Kind == ModuleKind.BioCargo && BaseDecaySeconds > 0f;

        /// <summary>Biyo-Kargo bozulma süresi tükendiyse <c>true</c>. O(1).</summary>
        public bool IsSpoiled => HasDecayTimer && RemainingDecaySeconds <= 0f;

        /// <summary>Arıza (&lt;= %30) durumunda kritik geri sayıma giren vagon ise <c>true</c>. O(1).</summary>
        public bool HasCriticalCountdown => (Kind == ModuleKind.BioCargo || Kind == ModuleKind.Passenger) && BaseCriticalSeconds > 0f;

        /// <summary>Sağlam ve aktif soğutma sağlayan bir Yakıt/Kriyo vagonu ise <c>true</c>. O(1).</summary>
        public bool IsCryoActive => Kind == ModuleKind.FuelCryo && IsOperational && CryoCoolingFactor > 0f;

        /// <summary>Sağlam ve aktif itki sağlayan bir Motor (<c>Thruster</c>) vagonu ise <c>true</c>. O(1).</summary>
        public bool IsThrusterActive => Kind == ModuleKind.Thruster && IsOperational;

        /// <summary>Sağlam ve ateş edebilir bir Taret vagonu ise <c>true</c>. O(1).</summary>
        public bool IsTurretOperational => Kind == ModuleKind.Turret && IsOperational;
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

    /// <summary>Hasar uygulaması sonucu. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct ModuleDamageResult
    {
        public readonly bool Detached;
        public readonly bool Destroyed;
        public readonly bool EnteredMalfunction;
        public readonly float RemainingIntegrity;
        public readonly ModuleHealthStage NewStage;

        public ModuleDamageResult(
            bool detached,
            bool destroyed,
            bool enteredMalfunction,
            float remainingIntegrity,
            ModuleHealthStage newStage)
        {
            Detached = detached;
            Destroyed = destroyed;
            EnteredMalfunction = enteredMalfunction;
            RemainingIntegrity = remainingIntegrity;
            NewStage = newStage;
        }
    }

    /// <summary>Sabit durarak tamir işleminin sonucu. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct RepairResult
    {
        public readonly bool Succeeded;
        public readonly int RepairedModuleId;
        public readonly float NewIntegrity;
        public readonly int RemainingSpareParts;
        public readonly RepairFailReason FailReason;

        public RepairResult(
            bool succeeded,
            int repairedModuleId,
            float newIntegrity,
            int remainingSpareParts,
            RepairFailReason failReason)
        {
            Succeeded = succeeded;
            RepairedModuleId = repairedModuleId;
            NewIntegrity = newIntegrity;
            RemainingSpareParts = remainingSpareParts;
            FailReason = failReason;
        }
    }

    /// <summary>
    /// Üst HUD parçalı vagon telemetri çubuğu için tek bir vagon yuvası verisi (<c>struct</c>, 0 GC).
    /// <para>
    /// Sıralama sözleşmesi: Önce bağlı vagonlar <c>Head → Tail</c>, ardından kopuk/sürüklenen vagonlar
    /// koridor ekseninde önden arkaya fiziksel sırayla doldurulur. Katman: <c>Game.Simulation</c>. O(1).
    /// </para>
    /// </summary>
    public readonly struct WagonTelemetryEntry
    {
        public readonly int ModuleId;
        public readonly ModuleKind Kind;
        public readonly ModuleHealthStage HealthStage;
        public readonly float IntegrityRatio;
        public readonly bool IsDetached;
        public readonly bool IsUninspectedDerelict;
        public readonly int DetachedSlotIndex;
        public readonly DerelictHintKind DerelictHint;

        public WagonTelemetryEntry(
            int moduleId,
            ModuleKind kind,
            ModuleHealthStage healthStage,
            float integrityRatio,
            bool isDetached,
            bool isUninspectedDerelict,
            int detachedSlotIndex = -1,
            DerelictHintKind derelictHint = DerelictHintKind.None)
        {
            ModuleId = moduleId;
            Kind = kind;
            HealthStage = healthStage;
            IntegrityRatio = integrityRatio;
            IsDetached = isDetached;
            IsUninspectedDerelict = isUninspectedDerelict;
            DetachedSlotIndex = detachedSlotIndex;
            DerelictHint = derelictHint;
        }
    }
}
