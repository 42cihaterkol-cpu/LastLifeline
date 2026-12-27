using System;

namespace Game.Simulation
{
    /// <summary>
    /// Trenin sınırları ve arızalı vagonun kuralları; <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct WagonTuning
    {
        /// <summary>En fazla vagon, kokpit dahil. Ekranlar <see cref="ShipChain.MaxChainLength"/> vagona göre kuruludur; onu aşamaz.</summary>
        public int MaxWagons;

        public int MaxRepairKits;

        /// <summary>Canı bu yüzdeye inen vagon arızalanır.</summary>
        public int MalfunctionPercent;

        /// <summary>Arızalı vagonda biyo yük bu kadar kat hızlı bozulur.</summary>
        public float FaultyDecayRate;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static WagonTuning Default => new WagonTuning
        {
            MaxWagons = ShipChain.MaxChainLength,
            MaxRepairKits = ShipChain.MaxRepairKits,
            MalfunctionPercent = 30,
            FaultyDecayRate = 2f,
        };
    }

    /// <summary>
    /// Enkazın çekilmesi ve içeriği; <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct SalvageTuning
    {
        /// <summary>Çekmenin toplam süresi (sn).</summary>
        public float PullSeconds;

        /// <summary>Enkazın trenin arkasına, eksene girdiği son bölüm (sn).</summary>
        public float DockSeconds;

        /// <summary>Enkaz şeridinin tren eksenine uzaklığı (m).</summary>
        public float LaneOffset;

        /// <summary>Trenin iki ucundan bu kadar taşan enkaz da hizada sayılır (m).</summary>
        public float AlignMargin;

        /// <summary>Trenin bu kadar gerisinde kalan enkaz kaldırılır (m).</summary>
        public float LeaveDistance;

        /// <summary>Çekme yarıda kalınca enkazın şeridine dönme hızı.</summary>
        public float LaneReturnSpeed;

        /// <summary>Enkazın bulunduğu andaki canı (yüzde).</summary>
        public int HealthPercent;

        /// <summary>Yedek parça taşıyan enkazın verdiği tamir kiti.</summary>
        public int RepairKits;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static SalvageTuning Default => new SalvageTuning
        {
            PullSeconds = ShipChain.SalvageSeconds,
            DockSeconds = 1f,
            LaneOffset = ShipChain.SalvageLaneOffset,
            AlignMargin = ShipChain.SalvageAlignMargin,
            LeaveDistance = ShipChain.WreckLeaveDistance,
            LaneReturnSpeed = 4f,
            HealthPercent = 80,
            RepairKits = ShipChain.WreckRepairKits,
        };
    }

    /// <summary>
    /// Enkazın nerede çıktığı ve içeriğinin olasılıkları (yüzde); yüzdelerin 100'e kalanı boş vagondur.
    /// <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct WreckTuning
    {
        /// <summary>Enkaz trenin bu kadar önünde belirir (m).</summary>
        public float SpawnAhead;

        /// <summary>Enkaz iki istasyona da en az bu kadar uzaktır (m).</summary>
        public float StationMargin;

        public int IntactBioPercent;
        public int SpoiledBioPercent;
        public int PassengersPercent;
        public int SparePartsPercent;

        /// <summary>Enkazın trenin üst tarafında çıkma olasılığı (yüzde); kalanı altta çıkar.</summary>
        public int TopLanePercent;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static WreckTuning Default => new WreckTuning
        {
            SpawnAhead = WreckSchedule.SpawnAhead,
            StationMargin = WreckSchedule.StationMargin,
            IntactBioPercent = 25,
            SpoiledBioPercent = 20,
            PassengersPercent = 20,
            SparePartsPercent = 20,
            TopLanePercent = 50,
        };
    }

    /// <summary>Yakıt tankerinin süreleri ve mesafeleri; <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    [Serializable]
    public struct TankerTuning
    {
        public float ApproachSeconds;
        public float RefuelSeconds;
        public float LeaveSeconds;

        /// <summary>Tankerin geride belirdiği uzaklık (m).</summary>
        public float StartDistance;

        /// <summary>Tankerin önde kaybolduğu uzaklık (m).</summary>
        public float ExitDistance;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static TankerTuning Default => new TankerTuning
        {
            ApproachSeconds = FuelRescue.ApproachSeconds,
            RefuelSeconds = FuelRescue.RefuelSeconds,
            LeaveSeconds = FuelRescue.LeaveSeconds,
            StartDistance = FuelRescue.StartDistance,
            ExitDistance = FuelRescue.ExitDistance,
        };
    }

    /// <summary>
    /// Yakıt tankerinin iki seçeneğinin ücretleri; <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct TankerPricing
    {
        /// <summary>Acil paketin ücreti (kr).</summary>
        public int PackPrice;

        /// <summary>Acil paketin yakıtı. Paket yalnızca eksik yakıt bundan fazlaysa sunulur.</summary>
        public float PackFuel;

        /// <summary>Depoyu doldururken eksik yakıtın birim ücreti (kr).</summary>
        public float FillPricePerUnit;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static TankerPricing Default => new TankerPricing
        {
            PackPrice = 300,
            PackFuel = 150f,
            FillPricePerUnit = 2f,
        };
    }

    /// <summary>
    /// Kokpiti onaran acil yardım gemisinin ücreti, süreleri ve mesafeleri; <c>GameRules</c> asset'inden gelir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct HullRescueTuning
    {
        /// <summary>Ücret, istasyondaki normal onarım ücretinin bu katıdır.</summary>
        public int PriceFactor;

        public float ApproachSeconds;
        public float RepairSeconds;
        public float LeaveSeconds;

        /// <summary>Geminin geride belirdiği uzaklık (m).</summary>
        public float StartDistance;

        /// <summary>Geminin önde kaybolduğu uzaklık (m).</summary>
        public float ExitDistance;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static HullRescueTuning Default => new HullRescueTuning
        {
            PriceFactor = 2,
            ApproachSeconds = 4f,
            RepairSeconds = 4f,
            LeaveSeconds = 3f,
            StartDistance = 42f,
            ExitDistance = 55f,
        };
    }

    /// <summary>
    /// Kırmızı sistem uyarılarının eşikleri ve süreleri; uyarı yazıları da bu sayılardan kurulur. <c>GameRules</c>
    /// asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct AlertTuning
    {
        public int LowFuelPercent;
        public int LowHealthPercent;
        public int LowAmmoPercent;
        public int LowBioSeconds;

        /// <summary>"Vagon patladı" uyarısının süresi (sn).</summary>
        public float DestroyedSeconds;

        /// <summary>TOPLU BASKIN uyarısının süresi (sn).</summary>
        public float MassRaidSeconds;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static AlertTuning Default => new AlertTuning
        {
            LowFuelPercent = 25,
            LowHealthPercent = 30,
            LowAmmoPercent = 20,
            LowBioSeconds = 20,
            DestroyedSeconds = SystemAlerts.DestroyedAlertDurationSeconds,
            MassRaidSeconds = 6f,
        };
    }

    /// <summary>
    /// Yolcu gruplarının peronda bekleme süresi: temel süre çarpı rolün katsayısı. <c>GameRules</c> asset'inden gelir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct PassengerPatience
    {
        /// <summary>Temel bekleme süresi (sn).</summary>
        public float Seconds;

        public float MedicFactor;
        public float EngineerFactor;
        public float ScientistFactor;
        public float ColonistFactor;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static PassengerPatience Default => new PassengerPatience
        {
            Seconds = 120f,
            MedicFactor = 0.75f,
            EngineerFactor = 1f,
            ScientistFactor = 1.25f,
            ColonistFactor = 1.5f,
        };

        /// <summary>Rolün katsayısı. O(1), 0 GC.</summary>
        public float FactorOf(PassengerRole role) => role switch
        {
            PassengerRole.Medic => MedicFactor,
            PassengerRole.Scientist => ScientistFactor,
            PassengerRole.Colonist => ColonistFactor,
            _ => EngineerFactor,
        };

        /// <summary>Grubun bekleyeceği süre (sn). O(1), 0 GC.</summary>
        public float SecondsFor(PassengerRole role) => Seconds * FactorOf(role);
    }
}
