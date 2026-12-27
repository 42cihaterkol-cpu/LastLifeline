using System;

namespace Game.Simulation
{
    /// <summary>
    /// Taretin gücü; <c>TurretModuleDef</c> asset'inden gelir. Asset verilmeyen yerlerde <see cref="Default"/> geçerlidir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct TurretSpec
    {
        public float Range;
        public float Damage;

        /// <summary>İki atış arasındaki süre (sn).</summary>
        public float FireInterval;

        /// <summary>Dolu şarjördeki mermi.</summary>
        public int Ammo;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static TurretSpec Default => new TurretSpec
        {
            Range = 7f,
            Damage = 30f,
            FireInterval = 0.45f,
            Ammo = ShipModuleState.TurretAmmoCapacity,
        };
    }

    /// <summary>
    /// Asteroitlerin hızı, boyu, dayanıklılığı, ve birbirinin yanından geçmesi; <c>WaveDefinition</c> asset'inden gelir.
    /// "Growth" alanları en küçük taştan (0) en büyüğe (1) doğru eklenen paydır. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct AsteroidTuning
    {
        // Üst tarafta yol uzun görünür, altta kısa: hız ve uyarı süresi buna göre dengelenir
        public float TopSpeedScale;
        public float BottomSpeedScale;
        public float TopWarningSeconds;
        public float BottomWarningSeconds;

        /// <summary>Yağmur bölgesinin genişliği bu kadar katına çıkar.</summary>
        public float ShowerSpread;
        public float ShowerSpeedScale;

        /// <summary>Bir dalgadaki taşlar en fazla bu kadar arayla çıkar (sn).</summary>
        public float SpawnDelayMax;

        /// <summary>Taş arası gecikme, iki dalga arasındaki sürenin bu oranını da aşamaz.</summary>
        public float SpawnDelayGapShare;

        public float SizeBase;
        public float SizeGrowth;
        public float HitPointsBase;
        public float HitPointsGrowth;
        public float DamageBase;
        public float DamageGrowth;

        /// <summary>Taşın çarpma yarıçapı; tekil asteroit de bunu kullanır.</summary>
        public float HitRadius;
        public float RadiusBase;
        public float RadiusGrowth;

        /// <summary>Taşın görünen yarıçapı (boyu 1 iken); istasyona değip değmediği buna göre bulunur.</summary>
        public float BodyRadius;

        /// <summary>Küçük taşın büyükten ne kadar hızlı olduğu.</summary>
        public float SizeSpeedBias;
        public float SpeedJitter;
        public float SpeedMin;
        public float SpeedMax;
        public float AngleJitterDegrees;

        /// <summary>Değen iki taş yana doğru bu kadar güçlü seker; birbirine hasar vermezler.</summary>
        public float CollisionBounce;

        /// <summary>Değen taşların birbirinin yanından geçmek için yana kayma hızı.</summary>
        public float SlideSpeed;

        /// <summary>Vagonun ortasından (0) ucuna (1) doğru, bu noktadan sonrası bağlantı sayılır ve vagon kopar.</summary>
        public float CouplingZone;

        /// <summary>Kopan vagonun geriye kayma hızı.</summary>
        public float CouplingDrift;

        /// <summary>Boş yer bulamayan taş bu kadar geç çıkar (sn).</summary>
        public float CrowdedDelay;

        /// <summary>Yağmur, trenin gideceği yolun bu payı kadar önüne düşer.</summary>
        public float LeadShare;
        public float LeadMax;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static AsteroidTuning Default => new AsteroidTuning
        {
            TopSpeedScale = CorridorCombatSimulation.AsymmetricTopSpeedScale,
            BottomSpeedScale = CorridorCombatSimulation.AsymmetricBottomSpeedScale,
            TopWarningSeconds = CorridorCombatSimulation.AsymmetricTopWarningSeconds,
            BottomWarningSeconds = CorridorCombatSimulation.AsymmetricBottomWarningSeconds,
            ShowerSpread = CorridorCombatSimulation.ShowerSpreadMultiplier,
            ShowerSpeedScale = CorridorCombatSimulation.ShowerSpeedScale,
            SpawnDelayMax = 0.6f,
            SpawnDelayGapShare = 0.35f,
            SizeBase = 0.65f,
            SizeGrowth = 0.8f,
            HitPointsBase = 0.55f,
            HitPointsGrowth = 1.15f,
            DamageBase = 0.75f,
            DamageGrowth = 0.5f,
            HitRadius = 1.2f,
            RadiusBase = 0.7f,
            RadiusGrowth = 0.55f,
            BodyRadius = 0.7f,
            SizeSpeedBias = 0.14f,
            SpeedJitter = 0.15f,
            SpeedMin = 0.78f,
            SpeedMax = 1.22f,
            AngleJitterDegrees = 10f,
            CollisionBounce = 0.85f,
            SlideSpeed = 8f,
            CouplingZone = 0.6f,
            CouplingDrift = 1.5f,
            CrowdedDelay = 0.4f,
            LeadShare = 0.9f,
            LeadMax = 120f,
        };
    }

    /// <summary>
    /// Korsan gemisinin uçuşu; <c>RaiderWaveDefinition</c> asset'inden gelir. Gücü ve hız sınırları
    /// <see cref="RaiderSettings"/> içindedir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct RaiderFlight
    {
        public float Acceleration;

        /// <summary>Trenin bir ucundan öbürüne gidip dönme süresi (sn).</summary>
        public float PatrolSeconds;

        /// <summary>Trenin ucundan bu kadar uzakta kalan korsan, yetişmek için kendi hız sınırını aşar.</summary>
        public float ChaseDistance;

        /// <summary>Yerini aldıktan sonra ilk atışa kadar geçen süre (sn).</summary>
        public float FirstShotDelay;

        /// <summary>Çekilen korsan en geç bu kadar sonra kaybolur (sn).</summary>
        public float WithdrawSeconds;

        /// <summary>Çekilirken trenin hızının bu katıyla ilerler.</summary>
        public float WithdrawForwardScale;

        /// <summary>Çekilirken yaklaşma hızının bu katıyla uzaklaşır.</summary>
        public float WithdrawSideScale;

        /// <summary>Korsanın kopardığı vagonun geriye kayma hızı.</summary>
        public float CutDrift;

        /// <summary>Tren boyunca hedefine ne kadar sert yöneldiği.</summary>
        public float AlongGain;

        /// <summary>Yandaki sırasına ne kadar sert yöneldiği.</summary>
        public float SideGain;

        /// <summary>Sırasına bu kadar yaklaşınca yerini almış sayılır ve ateşe hazırlanır.</summary>
        public float ArriveDistance;

        /// <summary>Geride kalan korsan trenden bu kadar hızlı uçar.</summary>
        public float CatchUpSpeed;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static RaiderFlight Default => new RaiderFlight
        {
            Acceleration = 14f,
            PatrolSeconds = 16f,
            ChaseDistance = 2f,
            FirstShotDelay = 0.5f,
            WithdrawSeconds = 6f,
            WithdrawForwardScale = 0.6f,
            WithdrawSideScale = 1.3f,
            CutDrift = 1.5f,
            AlongGain = 1.5f,
            SideGain = 2.5f,
            ArriveDistance = 0.5f,
            CatchUpSpeed = 3f,
        };
    }
}
