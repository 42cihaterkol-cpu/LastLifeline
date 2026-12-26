using System;

namespace Game.Simulation
{
    /// <summary>
    /// Baskının olasılığı, zamanı ve gemi dağılımı; <c>RaiderWaveDefinition</c> asset'inden aktarılır. Olasılıklar etap
    /// başınadır (0..1). Gemilerin gücü ve hızı <see cref="RaiderSettings"/> içindedir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct RaidSettings
    {
        public float SafeChance;
        public float ShortcutChance;
        public int MaxShips;

        /// <summary>Bir geminin ağır akıncı olma olasılığı (0..1); değilse hızlı avcıdır.</summary>
        public float HeavyShare;

        /// <summary>Kalkıştan sonra baskının başlayamayacağı süre (sn).</summary>
        public float GraceSeconds;

        /// <summary>Korsanlar istasyon bölgesine bu kadar yol kala çekilir.</summary>
        public float StationMargin;

        public float WarningSeconds;

        /// <summary>İkinci ve sonraki gemiler öncekinden bu kadar sonra çıkar (sn).</summary>
        public float ShipStaggerSeconds;

        /// <summary>Kestirme veya fırtınalı hatta başlayan baskının TOPLU BASKIN olma olasılığı (0..1).</summary>
        public float MassChance;

        /// <summary>TOPLU BASKIN'daki gemi sayısı.</summary>
        public int MassShips;
    }

    /// <summary>
    /// Korsan baskınının kararları: etapta baskın olacak mı, yolun neresinde başlayacak, kaç gemi hangi yandan ve hangi
    /// türde gelecek. Gemileri kendisi üretmez. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Rastgele sayılar kalkışta (olasılık, başlangıç noktası) ve baskın başlarken (gemi sayısı, ilk yan, sonra gemi
    /// başına bir tür) bu sırayla çekilir. TOPLU BASKIN kararı ayrı bir üreteçten gelir; bu sırayı değiştirmez.
    /// </para>
    /// <para>Tüm işlemler O(1), alan O(1), 0 GC.</para>
    /// </summary>
    public sealed class RaidSchedule
    {
        private const uint MassSeedMask = 0xA5C31E97u;

        private readonly float _earliestStart;
        private readonly float _latestStart;
        private XorShift32 _rng;
        private XorShift32 _massRng;
        private float _startsAt;
        private int _shipCount;
        private int _nextShip;
        private bool _firstFromTop;

        /// <param name="seed">Rastgele sayı tohumu.</param>
        /// <param name="earliestStart">Baskın yolun en erken bu oranında başlar (0..1).</param>
        /// <param name="latestStart">Baskın yolun en geç bu oranında başlar (0..1).</param>
        public RaidSchedule(uint seed, float earliestStart = 0.1f, float latestStart = 0.45f)
        {
            _earliestStart = earliestStart;
            _latestStart = Math.Max(earliestStart, latestStart);
            _rng = new XorShift32(seed);
            _massRng = new XorShift32(seed ^ MassSeedMask);
        }

        /// <summary>Bu etapta başlamayı bekleyen baskın var mı. O(1).</summary>
        public bool IsPending { get; private set; }

        /// <summary>Bu etapta başlayan baskın TOPLU BASKIN mı. O(1).</summary>
        public bool IsMassRaid { get; private set; }

        /// <summary>Kalkış: bu etapta baskın olup olmayacağını ve yolun neresinde başlayacağını çeker. O(1), 0 GC.</summary>
        public void BeginLeg(bool shortcut, in RaidSettings settings)
        {
            IsPending = _rng.NextFloat01() < (shortcut ? settings.ShortcutChance : settings.SafeChance);
            _startsAt = _rng.NextRange(_earliestStart, _latestStart);
            IsMassRaid = false;
        }

        /// <summary>Bekleyen baskın bu etapta artık başlamaz. O(1), 0 GC.</summary>
        public void Cancel() => IsPending = false;

        /// <summary>
        /// Tren korsanların çekildiği noktaya geldiyse bekleyen baskını iptal eder ve <c>true</c> döner; sahadaki gemileri
        /// geri çekmek çağıranın işidir. O(1), 0 GC.
        /// </summary>
        /// <param name="progress">Etapta gidilen yol.</param>
        /// <param name="legLength">Etabın uzunluğu.</param>
        /// <param name="stationDistance">İstasyon bölgesinin varıştan önceki uzunluğu.</param>
        /// <param name="settings">Asset değerleri.</param>
        public bool TryEndNearStation(float progress, float legLength, float stationDistance, in RaidSettings settings)
        {
            if (progress >= RaidLength(legLength, stationDistance, in settings))
            {
                IsPending = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Bekleyen baskının zamanı geldiyse onu başlatır, gemi sayısını ve ilk yanı çeker: yolun çekilen noktası
        /// geçilmiş, kalkış bekleme süresi dolmuş ve yağmur dinmiş olmalıdır. Etap başına en çok bir kez <c>true</c>
        /// döner; gemiler ardından <see cref="TryNextShip"/> ile alınır. O(1), 0 GC.
        /// </summary>
        /// <param name="progress">Etapta gidilen yol.</param>
        /// <param name="legLength">Etabın uzunluğu.</param>
        /// <param name="stationDistance">İstasyon bölgesinin varıştan önceki uzunluğu.</param>
        /// <param name="legSeconds">Kalkıştan beri geçen süre.</param>
        /// <param name="isRaining">Asteroit yağmuru sürüyor mu.</param>
        /// <param name="settings">Asset değerleri.</param>
        /// <param name="isDangerousLine">Hat kestirme mi ya da şu an fırtınalı mı; TOPLU BASKIN yalnız böyle hatta çıkar.</param>
        public bool TryStart(
            float progress, float legLength, float stationDistance, float legSeconds, bool isRaining, in RaidSettings settings,
            bool isDangerousLine = false)
        {
            if (!IsPending || legSeconds < settings.GraceSeconds
                || progress < RaidLength(legLength, stationDistance, in settings) * _startsAt || isRaining)
            {
                return false;
            }

            IsPending = false;
            _shipCount = 1 + Math.Min(settings.MaxShips - 1, (int)(_rng.NextFloat01() * settings.MaxShips));
            _firstFromTop = _rng.NextBool();
            _nextShip = 0;
            IsMassRaid = isDangerousLine && _massRng.NextFloat01() < settings.MassChance;
            if (IsMassRaid)
            {
                _shipCount = settings.MassShips;
            }

            return true;
        }

        /// <summary>
        /// Başlayan baskının sıradaki gemisini verir ve türünü çeker; gemi kalmadıysa <c>false</c>. Yanlar gemiden gemiye
        /// değişir, ilk gemi beklemeden çıkar. O(1), 0 GC.
        /// </summary>
        public bool TryNextShip(in RaidSettings settings, out RaidOrder order)
        {
            if (_nextShip >= _shipCount)
            {
                order = default;
                return false;
            }

            ThreatSide side = _firstFromTop == (_nextShip % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom;
            RaiderType type = _rng.NextFloat01() < settings.HeavyShare ? RaiderType.Heavy : RaiderType.Hunter;
            order = new RaidOrder(type, side, settings.WarningSeconds, _nextShip == 0 ? 0f : settings.ShipStaggerSeconds);
            _nextShip++;
            return true;
        }

        /// <summary>Etabın korsanların bulunabildiği kısmı.</summary>
        private static float RaidLength(float legLength, float stationDistance, in RaidSettings settings)
            => legLength - stationDistance - settings.StationMargin;
    }
}
