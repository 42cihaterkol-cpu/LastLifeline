using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyuncunun ulaştığı kademe. Ücret, varılan en uzun trene ve görevlere göre artar ve hiç düşmez: vagon kaybeden
    /// oyuncu daha az kazanmaz. Tehlike ise trenin o anki boyuna bakar: küçülen trene kolaylık döner.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class JourneyGrowth
    {
        private readonly GrowthTuning _tuning;
        private readonly EconomyRules _economy;
        private int _bestWagons;
        private float _missions;

        /// <exception cref="ArgumentNullException"><paramref name="economy"/> null ise.</exception>
        public JourneyGrowth(in GrowthTuning tuning, EconomyRules economy)
        {
            _tuning = tuning;
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
            _bestWagons = tuning.StartWagons;
            PayPercent = economy.PayPercentAt(0f);
        }

        /// <summary>Pazardaki yeni yüklerin ücreti; yükün kendi değerinin yüzdesi.</summary>
        public int PayPercent { get; private set; }

        /// <summary>İstasyona varınca çağrılır; ücret bu varışla arttıysa <c>true</c>.</summary>
        /// <param name="wagons">Kokpit hariç, istasyona ulaşan vagon sayısı.</param>
        /// <param name="missionProgress">Görevlerin ortalama ilerlemesi (0..1).</param>
        public bool RecordArrival(int wagons, float missionProgress)
        {
            _bestWagons = Math.Max(_bestWagons, wagons);
            _missions = Math.Max(_missions, missionProgress);
            int before = PayPercent;
            PayPercent = _economy.PayPercentAt(_tuning.Level(_bestWagons, _missions));
            return PayPercent > before;
        }

        /// <summary>Yolun tehlike kademesi (0..1).</summary>
        /// <param name="wagons">Kokpit hariç, şu an bağlı vagon sayısı.</param>
        public float DangerLevel(int wagons) => _tuning.Level(wagons, _missions);
    }
}
