using System;

namespace Game.Simulation
{
    /// <summary>
    /// Bir etapta enkaz çıkıp çıkmayacağını, yerini ve gizli içeriğini kalkışta bir kez çeker. Katman:
    /// <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class WreckSchedule
    {
        // Bu iki sayı yalnızca varsayılandır; oyunda asset'ten gelen WreckTuning geçerlidir

        /// <summary>Enkaz trenin bu kadar önünde, ekran dışında belirir (m).</summary>
        public const float SpawnAhead = 40f;

        /// <summary>İki istasyona da en az bu kadar uzak durur (m).</summary>
        public const float StationMargin = 70f;

        private const float FrameSlack = 5f;
        private const int NoModule = -1; // 0 kokpitindir

        private readonly WreckTuning _tuning;
        private XorShift32 _rng;

        // Tarafın zarı ayrıdır: yer ve içerik çekilişi taraf eklenmeden önceki gibi kalır
        private XorShift32 _laneRng;
        private float _position;
        private bool _spawned;

        /// <summary>Varsayılan değerlerle kurar. O(1).</summary>
        public WreckSchedule(uint seed)
            : this(seed, WreckTuning.Default)
        {
        }

        /// <param name="seed">Rastgele sayı tohumu.</param>
        /// <param name="tuning">Asset'ten gelen mesafeler ve içerik olasılıkları.</param>
        /// <exception cref="ArgumentOutOfRangeException">Mesafe veya yüzde negatifse ya da yüzdeler 100'ü aşıyorsa.</exception>
        public WreckSchedule(uint seed, in WreckTuning tuning)
        {
            if (!(tuning.SpawnAhead >= 0f && tuning.StationMargin >= 0f) || tuning.IntactBioPercent < 0 || tuning.SpoiledBioPercent < 0
                || tuning.PassengersPercent < 0 || tuning.SparePartsPercent < 0
                || tuning.TopLanePercent < 0 || tuning.TopLanePercent > 100
                || tuning.IntactBioPercent + tuning.SpoiledBioPercent + tuning.PassengersPercent + tuning.SparePartsPercent > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Enkaz ayarları geçersiz.");
            }

            _tuning = tuning;
            _rng = new XorShift32(seed);
            _laneRng = new XorShift32((seed * 0x9E3779B9u) | 1u);
        }

        /// <summary>Bu etapta enkaz varsa <c>true</c>.</summary>
        public bool HasWreck { get; private set; }

        /// <summary>İstasyona kadar gizli kalan içerik; <see cref="DerelictRevealOutcome.None"/> = boş vagon.</summary>
        public DerelictRevealOutcome Outcome { get; private set; }

        /// <summary>Enkaz trenin üst tarafında mı çıkmak istiyor; o taraf istasyonla doluysa çağıran öbür tarafa koyar.</summary>
        public bool IsTopLane { get; private set; }

        /// <summary>Sahaya bırakılan enkazın vagon kimliği; çağıran yazar.</summary>
        public int ModuleId { get; set; } = NoModule;

        /// <summary>Yeni etap için zar atar. Çok kısa etapta enkaz çıkmaz.</summary>
        /// <param name="chance">Olasılık (0..1).</param>
        public void BeginLeg(float chance, float legLength)
        {
            _spawned = false;
            ModuleId = NoModule;
            HasWreck = _rng.NextFloat01() < chance && legLength >= 2f * _tuning.StationMargin;
            if (!HasWreck)
            {
                return;
            }

            _position = _rng.NextRange(_tuning.StationMargin, legLength - _tuning.StationMargin);
            IsTopLane = _laneRng.NextFloat01() < _tuning.TopLanePercent / 100f;
            float roll = _rng.NextFloat01();
            int spoiled = _tuning.IntactBioPercent + _tuning.SpoiledBioPercent;
            int passengers = spoiled + _tuning.PassengersPercent;
            Outcome = roll < _tuning.IntactBioPercent / 100f ? DerelictRevealOutcome.IntactBioCargo
                : roll < spoiled / 100f ? DerelictRevealOutcome.SpoiledBioCargo
                : roll < passengers / 100f ? DerelictRevealOutcome.SurvivingPassengers
                : roll < (passengers + _tuning.SparePartsPercent) / 100f ? DerelictRevealOutcome.SparePartsFreight
                : DerelictRevealOutcome.None;
        }

        /// <summary>Tren enkaza yaklaştıysa etap başına bir kez <c>true</c> döner.</summary>
        /// <param name="ahead">Enkazın trenin ne kadar önüne konacağı (m).</param>
        public bool TrySpawn(float progress, out float ahead)
        {
            ahead = _position - progress;
            if (!HasWreck || _spawned || ahead > _tuning.SpawnAhead)
            {
                return false;
            }

            _spawned = true;
            return true;
        }

        /// <summary>
        /// Geri sarmadan sonra: enkaz sahada değilse ve tren çıkış noktasının gerisine döndüyse yeniden, aynı yerde ve
        /// aynı içerikle çıkabilir.
        /// </summary>
        /// <param name="wreckPresent">Enkaz geri yüklenen kayıtta bağlı veya boşta duruyorsa <c>true</c>.</param>
        public void Rewind(float progress, bool wreckPresent)
        {
            _spawned = wreckPresent || progress > _position - _tuning.SpawnAhead + FrameSlack;
        }

        /// <summary>İçeriğin geldiği vagon türü; boş enkaz yük vagonudur.</summary>
        public static ModuleKind KindOf(DerelictRevealOutcome outcome) => outcome switch
        {
            DerelictRevealOutcome.IntactBioCargo => ModuleKind.BioCargo,
            DerelictRevealOutcome.SpoiledBioCargo => ModuleKind.BioCargo,
            DerelictRevealOutcome.SurvivingPassengers => ModuleKind.Passenger,
            _ => ModuleKind.Freight,
        };

        /// <summary>Vagon türünün ipucu. Yalnızca türü ele verir: içeriğin sağlam, bozuk veya boş olduğu belli olmaz.</summary>
        public static DerelictHintKind HintOf(DerelictRevealOutcome outcome) => KindOf(outcome) switch
        {
            ModuleKind.BioCargo => DerelictHintKind.CoolingLeak,
            ModuleKind.Passenger => DerelictHintKind.FaintLifeSign,
            _ => DerelictHintKind.HeavyMetal,
        };
    }
}
