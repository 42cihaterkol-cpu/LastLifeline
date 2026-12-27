using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyuncunun ses ayarı: adım adım kısılır, yükseltilir ve kapatılıp aynı düzeyde yeniden açılır.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class VolumeSetting
    {
        public const int MaxPercent = 100;

        private readonly int _step;

        /// <param name="percent">İlk düzey; en yakın adıma yuvarlanır. Kayıt bozuksa sınırlara çekilir.</param>
        /// <param name="muted">Sesler kapalı mı başlasın.</param>
        /// <param name="step">Bir basışın değiştirdiği yüzde; 100'ü tam bölmelidir.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="step"/> 100'ü tam bölmüyorsa.</exception>
        public VolumeSetting(int percent, bool muted, int step)
        {
            if (step <= 0 || MaxPercent % step != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(step), step, "Ses adımı 100'ü tam bölmelidir.");
            }

            _step = step;
            Percent = (Math.Clamp(percent, step, MaxPercent) + (step / 2)) / step * step;
            Percent = Math.Min(Percent, MaxPercent);
            IsMuted = muted;
        }

        /// <summary>Ayarlanan düzey; kapalıyken de saklanır, en az bir adımdır.</summary>
        public int Percent { get; private set; }

        public bool IsMuted { get; private set; }

        /// <summary>Hoparlöre giden ses (0..1).</summary>
        public float Output => IsMuted ? 0f : Percent / (float)MaxPercent;

        public bool CanLower => !IsMuted;

        public bool CanRaise => IsMuted || Percent < MaxPercent;

        /// <summary>Sesi bir adım kısar; en kısık düzeyde kapatır.</summary>
        public void Lower()
        {
            if (IsMuted)
            {
                return;
            }

            if (Percent > _step)
            {
                Percent -= _step;
            }
            else
            {
                IsMuted = true;
            }
        }

        /// <summary>Sesi bir adım yükseltir; kapalıysa önce eski düzeyinde açar.</summary>
        public void Raise()
        {
            if (IsMuted)
            {
                IsMuted = false;
                return;
            }

            Percent = Math.Min(MaxPercent, Percent + _step);
        }

        public void ToggleMuted() => IsMuted = !IsMuted;
    }
}
