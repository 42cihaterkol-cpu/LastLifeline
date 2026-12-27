using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Oyunun genel kuralları: başlangıç, kazanma hedefi, harita, tamir, yakıt tankeri, enkaz, fırtına, yolcular, uyarılar ve
    /// Zaman Pusulası; hikâye metinlerinin asset'i de buradan bağlanır.
    /// Katman: <c>Game.Runtime</c>. Çalışma zamanında yalnızca okunur; oyun durumu burada tutulmaz. O(1), 0 GC.
    /// </summary>
    [CreateAssetMenu(fileName = "GameRules", menuName = "Last Lifeline/Game Rules")]
    public sealed class GameRulesDefinition : ScriptableObject
    {
        [Header("Başlangıç")]
        [SerializeField, Range(ReputationModel.MinReputation, ReputationModel.MaxReputation)] private float startingReputation = 100f;
        [SerializeField, Min(0)] private int startingCredits = 300;
        [Tooltip("Küçük trenle kolay başlama ve büyüdükçe artan ücret ile tehlike. Asteroit ve korsan asset'leri büyümüş trenin sayılarıdır.")]
        [SerializeField] private GrowthTuning growth = GrowthTuning.Default;
        [Tooltip("Yolda yakıtı biten ve parası yetmeyen oyuncuya, kalan parasına verilen yakıt. 0 = yardım yok (kokpit onarımı da yapılmaz).")]
        [SerializeField, Min(0f)] private float brokeHelpFuel = 60f;

        [Header("Görevler (hepsi bitince zafer)")]
        [Tooltip("En az bir teslimat yapılması gereken farklı istasyon sayısı.")]
        [SerializeField, Range(1, StationContracts.StationCount)] private int goalStations = StationContracts.StationCount;
        [Tooltip("Teslimatlardan kazanılması gereken toplam kredi.")]
        [SerializeField, Min(1)] private int goalEarnings = 10000;
        [Tooltip("Hattı alınıp ilk kez varılması gereken kilitli istasyon sayısı.")]
        [SerializeField, Range(0, StationContracts.StationCount)] private int goalOpenedStations = 3;
        [Tooltip("Yolda bulunup trene bağlı olarak istasyona ulaştırılması gereken enkaz sayısı.")]
        [SerializeField, Range(0, 20)] private int goalWrecks = 5;

        [Header("Harita")]
        [Tooltip("Haritadaki 1 birimin sefer mesafesi. İstasyon konumları Data/Stations asset'lerindedir.")]
        [SerializeField, Min(1f)] private float unitsPerMapUnit = 22f;
        [Tooltip("Rota önerisi kestirme hattı bu kadar kat uzun sayar.")]
        [SerializeField, Min(1f)] private float shortcutHazard = 2.3f;
        [Tooltip("İstasyon, ekranın kenarından bu kadar uzaklaşmadan gizlenmez ve yer değiştirmez.")]
        [SerializeField, Min(0f)] private float stationViewMargin = 6f;

        [Header("Acil Yakıt Tankeri")]
        [Tooltip("Acil paket yalnızca eksik yakıt Pack Fuel'den fazlaysa sunulur. Depoyu doldurmanın ücreti: eksik yakıt x Fill Price Per Unit.")]
        [SerializeField] private TankerPricing tankerPricing = TankerPricing.Default;
        [SerializeField] private TankerTuning tanker = TankerTuning.Default;

        [Tooltip("Yakıt borusunun kokpite uzanma ve geri toplanma süresi (sn). Dolum Refuel Seconds kadar sürer ve yalnız boru bağlıyken olur.")]
        [SerializeField, Min(0f)] private float hoseSeconds = 0.8f;

        [Header("Acil Yardım Gemisi (kokpit canı bitince)")]
        [Tooltip("Ücret, kalkılan istasyondaki onarım ücretinin Price Factor katıdır.")]
        [SerializeField] private HullRescueTuning hullRescue = HullRescueTuning.Default;
        [Tooltip("Tamirin görüntüsü: R tamirine gelen geminin hareketi, robot kolların hızı, kaynak ışığı ve halka. Tamir süresini değiştirmez.")]
        [SerializeField] private RepairShowTuning repairShow = RepairShowTuning.Default;

        [Header("Vagonlar ve Tamir")]
        [Tooltip("En fazla vagon (kokpit dahil) 12'yi aşamaz: ekranlar 12 vagona göre kuruludur.")]
        [SerializeField] private WagonTuning wagons = WagonTuning.Default;
        [Tooltip("Durarak yapılan bir tamirin süresi (sn).")]
        [SerializeField, Min(0.1f)] private float repairSeconds = ShipChain.RepairDurationSeconds;

        [Header("Tren görüntüsü (oyunu etkilemez)")]
        [Tooltip("İtici alevinin boyu, genişliği ve parlaklığı: dururken, giderken ve Shift ile.")]
        [SerializeField] private ThrusterTuning thrusters = ThrusterTuning.Default;
        [Tooltip("Yok olan vagonun patlaması: halkanın yarıçapı, süre (sn) ve kıvılcım sayısı (en çok 24).")]
        [SerializeField] private BlastSettings wagonBlast = BlastSettings.Wagon;

        [Header("Ses")]
        [Tooltip("Olay sesinin mesafeyle kısılması (m) ve ESC menüsündeki ses adımı. Step Percent 100'ü tam bölmelidir.")]
        [SerializeField] private SoundTuning sound = SoundTuning.Default;

        [Header("Enkaz Avcılığı")]
        [Tooltip("Güvenli etapta yan şeritte enkaz çıkma olasılığı; 0 = hiç, 1 = her etap.")]
        [SerializeField, Range(0f, 1f)] private float safeWreckChance = 0.2f;
        [Tooltip("Kestirme etapta yan şeritte enkaz çıkma olasılığı; 0 = hiç, 1 = her etap.")]
        [SerializeField, Range(0f, 1f)] private float shortcutWreckChance = 0.6f;
        [Tooltip("Yeri ve içeriği; yüzdelerin 100'e kalanı boş vagondur.")]
        [SerializeField] private WreckTuning wreck = WreckTuning.Default;
        [SerializeField] private SalvageTuning salvage = SalvageTuning.Default;

        [Header("Güneş Fırtınası (sn)")]
        [Tooltip("Oyun başından ilk fırtına uyarısına kadar.")]
        [SerializeField, Min(0f)] private float firstStormDelay = 60f;
        [Tooltip("Alan haritada belirirken zararsız olduğu süre.")]
        [SerializeField, Min(0f)] private float stormWarningSeconds = 8f;
        [Tooltip("Alanın açık kaldığı en az süre.")]
        [SerializeField, Min(1f)] private float stormDurationMin = 45f;
        [Tooltip("Alanın açık kaldığı en çok süre.")]
        [SerializeField, Min(1f)] private float stormDurationSeconds = 75f;
        [SerializeField, Min(1f)] private float stormGapMin = 20f;
        [SerializeField, Min(1f)] private float stormGapMax = 30f;
        [Tooltip("Haritada gezen alanın yarıçapı (harita birimi; Alpha - Ceres arası 6).")]
        [SerializeField, Min(0.1f)] private float stormRadius = 3f;
        [Tooltip("Alanın saniyede aldığı yol (harita birimi).")]
        [SerializeField, Min(0f)] private float stormSpeed = 0.1f;
        [Tooltip("Kızıllık, uyarı, titreşim ve ses. Tehlikeyi değiştirmez.")]
        [SerializeField] private StormShowTuning stormShow = StormShowTuning.Default;
        [Tooltip("Önerilen rota, alanın değdiği hattı bu kadar kat uzun sayar.")]
        [SerializeField, Min(1f)] private float stormRouteCostFactor = 8f;
        [Tooltip("Rota seçilince ekranın ortasında çıkan ROTA SEÇİLDİ yazısının süresi (sn).")]
        [SerializeField, Min(0f)] private float routeNoticeSeconds = 1.4f;

        [Header("VIP Yolcu (sn)")]
        [SerializeField, Min(0f)] private float firstVipDelay = 30f;
        [Tooltip("VIP pazarda bu kadar bekler.")]
        [SerializeField, Min(1f)] private float vipStaySeconds = 90f;
        [SerializeField, Min(1f)] private float vipGapMin = 60f;
        [SerializeField, Min(1f)] private float vipGapMax = 120f;
        [Tooltip("VIP yolcu, Diplomatik Heyet ücretinin bu kadar katını öder.")]
        [SerializeField, Min(1f)] private float vipRewardFactor = 1.5f;

        [Header("Yolcu Grupları")]
        [Tooltip("Peronda bekleme: temel süre (sn) çarpı grubun katsayısı.")]
        [SerializeField] private PassengerPatience passengerPatience = PassengerPatience.Default;

        [Header("Kırmızı Uyarılar")]
        [SerializeField] private AlertTuning alerts = AlertTuning.Default;

        [Header("Zaman Pusulası")]
        [Tooltip("Geri sarma, Z bu kadar basılı tutulunca başlar (sn).")]
        [SerializeField, Min(0f)] private float rewindHoldSeconds = 0.25f;
        [Tooltip("Sarma hızı: 1 saniyede kaç saniyelik kayıt geri alınır.")]
        [SerializeField, Min(1)] private int rewindSpeed = 3;

        [Header("Hikâye")]
        [Tooltip("Giriş yazısı, enkaz kayıtları ve zafer cümlesi (Data/Story).")]
        [SerializeField] private StoryDefinition story;

        public float StartingReputation => startingReputation;
        public int StartingCredits => startingCredits;
        public GrowthTuning Growth => growth;
        public float BrokeHelpFuel => brokeHelpFuel;
        public SoundTuning Sound => sound;
        public int GoalStations => goalStations;
        public int GoalEarnings => goalEarnings;
        public int GoalOpenedStations => goalOpenedStations;
        public int GoalWrecks => goalWrecks;
        public float UnitsPerMapUnit => unitsPerMapUnit;
        public float ShortcutHazard => shortcutHazard;
        public float StationViewMargin => stationViewMargin;
        public TankerPricing TankerPricing => tankerPricing;
        public float RouteNoticeSeconds => routeNoticeSeconds;
        public StormShowTuning StormShow => stormShow;
        public float StormRouteCostFactor => stormRouteCostFactor;
        public float VipRewardFactor => vipRewardFactor;
        public TankerTuning Tanker => tanker;
        public float HoseSeconds => hoseSeconds;
        public RepairShowTuning RepairShow => repairShow;
        public HullRescueTuning HullRescue => hullRescue;
        public WagonTuning Wagons => wagons;
        public float RepairSeconds => repairSeconds;
        public ThrusterTuning Thrusters => thrusters;
        public BlastSettings WagonBlast => wagonBlast;
        public WreckTuning Wreck => wreck;
        public SalvageTuning Salvage => salvage;
        public PassengerPatience PassengerPatience => passengerPatience;
        public AlertTuning Alerts => alerts;
        public float RewindHoldSeconds => rewindHoldSeconds;
        public int RewindSpeed => rewindSpeed;
        public StoryDefinition Story => story;

        /// <summary>Etapta enkaz çıkma olasılığı. O(1), 0 GC.</summary>
        public float WreckChance(bool shortcut) => shortcut ? shortcutWreckChance : safeWreckChance;

        /// <summary>Fırtına ve VIP sürelerini simülasyon ayarına çevirir. O(1), 0 GC.</summary>
        public WorldEventSettings ToWorldEvents() => new WorldEventSettings
        {
            FirstStormDelay = firstStormDelay,
            StormWarning = stormWarningSeconds,
            StormDurationMin = stormDurationMin,
            StormDuration = stormDurationSeconds,
            StormRadius = stormRadius,
            StormSpeed = stormSpeed,
            StormGapMin = stormGapMin,
            StormGapMax = stormGapMax,
            FirstVipDelay = firstVipDelay,
            VipStay = vipStaySeconds,
            VipGapMin = vipGapMin,
            VipGapMax = vipGapMax,
        };
    }
}
