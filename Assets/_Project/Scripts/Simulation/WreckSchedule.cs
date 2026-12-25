using System;

namespace Game.Simulation
{
    /// <summary>
    /// Bir etapta enkaz çıkıp çıkmayacağını, yerini ve gizli içeriğini kalkışta bir kez çeker. Katman:
    /// <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class WreckSchedule
    {
        /// <summary>Enkaz trenin bu kadar önünde, ekran dışında belirir (m).</summary>
        public const float SpawnAhead = 40f;

        /// <summary>İki istasyona da en az bu kadar uzak durur (m).</summary>
        public const float StationMargin = 70f;

        private const float FrameSlack = 5f;
        private const int NoModule = -1; // 0 kokpitindir

        private XorShift32 _rng;
        private float _position;
        private bool _spawned;

        public WreckSchedule(uint seed)
        {
            _rng = new XorShift32(seed);
        }

        /// <summary>Bu etapta enkaz varsa <c>true</c>.</summary>
        public bool HasWreck { get; private set; }

        /// <summary>İstasyona kadar gizli kalan içerik; <see cref="DerelictRevealOutcome.None"/> = boş vagon.</summary>
        public DerelictRevealOutcome Outcome { get; private set; }

        /// <summary>Sahaya bırakılan enkazın vagon kimliği; çağıran yazar.</summary>
        public int ModuleId { get; set; } = NoModule;

        /// <summary>Yeni etap için zar atar. Çok kısa etapta enkaz çıkmaz.</summary>
        /// <param name="chance">Olasılık (0..1).</param>
        public void BeginLeg(float chance, float legLength)
        {
            _spawned = false;
            ModuleId = NoModule;
            HasWreck = _rng.NextFloat01() < chance && legLength >= 2f * StationMargin;
            if (!HasWreck)
            {
                return;
            }

            _position = _rng.NextRange(StationMargin, legLength - StationMargin);
            float roll = _rng.NextFloat01();
            Outcome = roll < 0.25f ? DerelictRevealOutcome.IntactBioCargo
                : roll < 0.45f ? DerelictRevealOutcome.SpoiledBioCargo
                : roll < 0.65f ? DerelictRevealOutcome.SurvivingPassengers
                : roll < 0.85f ? DerelictRevealOutcome.SparePartsFreight
                : DerelictRevealOutcome.None;
        }

        /// <summary>Tren enkaza yaklaştıysa etap başına bir kez <c>true</c> döner.</summary>
        /// <param name="ahead">Enkazın trenin ne kadar önüne konacağı (m).</param>
        public bool TrySpawn(float progress, out float ahead)
        {
            ahead = _position - progress;
            if (!HasWreck || _spawned || ahead > SpawnAhead)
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
            _spawned = wreckPresent || progress > _position - SpawnAhead + FrameSlack;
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
