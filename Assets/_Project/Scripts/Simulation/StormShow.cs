using System;

namespace Game.Simulation
{
    /// <summary>Fırtınanın görüntü ve ses ayarları; <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    [Serializable]
    public struct StormShowTuning
    {
        /// <summary>Kızıllığın ve sesin açılıp kapanma süresi (sn).</summary>
        public float FadeSeconds;

        /// <summary>GÜNEŞ FIRTINASI uyarısının süresi (sn).</summary>
        public float NoticeSeconds;

        /// <summary>Kameranın titreme payı (m) ve hızı.</summary>
        public float ShakeMetres;
        public float ShakeSpeed;

        /// <summary>Cızırtı sesinin düzeyi (0..1).</summary>
        public float Volume;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static StormShowTuning Default => new StormShowTuning
        {
            FadeSeconds = 0.8f,
            NoticeSeconds = 2.5f,
            ShakeMetres = 0.05f,
            ShakeSpeed = 7f,
            Volume = 0.45f,
        };
    }

    /// <summary>
    /// Fırtınanın hissi: ne kadar kızıl, uyarı görünüyor mu, kamera ne kadar titriyor. Kuralları etkilemez.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public sealed class StormShow
    {
        // Uyarının son bölümünde soluklaştığı pay
        private const float FadeShare = 0.25f;

        private readonly StormShowTuning _tuning;
        private float _noticeLeft;
        private float _time;

        /// <exception cref="ArgumentOutOfRangeException">Değerlerden biri negatifse veya sayı değilse.</exception>
        public StormShow(in StormShowTuning tuning)
        {
            if (!(tuning.FadeSeconds >= 0f && tuning.NoticeSeconds >= 0f && tuning.ShakeMetres >= 0f && tuning.ShakeSpeed >= 0f
                && tuning.Volume >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Fırtına görüntüsünün ayarları negatif olamaz.");
            }

            _tuning = tuning;
        }

        /// <summary>Tren fırtınanın içinde mi.</summary>
        public bool IsInside { get; private set; }

        /// <summary>Kızıllığın gücü: 0 yok, 1 tam.</summary>
        public float Strength { get; private set; }

        /// <summary>Cızırtı sesinin düzeyi.</summary>
        public float Volume => _tuning.Volume * Strength;

        /// <summary>Büyük uyarının görünürlüğü: 1 tam, 0 yok.</summary>
        public float NoticeAlpha
            => _noticeLeft > 0f ? Math.Min(1f, _noticeLeft / (_tuning.NoticeSeconds * FadeShare)) : 0f;

        /// <summary>Görüntüyü ilerletir; her kare çağrılır.</summary>
        /// <param name="deltaTime">Geçen oyun süresi.</param>
        /// <param name="inside">Tren fırtınanın içinde mi.</param>
        /// <param name="announce">Giriş duyurulsun mu; geri sararken duyurulmaz.</param>
        /// <returns>Fırtınaya bu adımda girildiyse ve duyurulacaksa <c>true</c>.</returns>
        public bool Tick(float deltaTime, bool inside, bool announce)
        {
            _time += deltaTime;
            _noticeLeft = inside ? Math.Max(0f, _noticeLeft - deltaTime) : 0f;
            float step = _tuning.FadeSeconds > 0f ? deltaTime / _tuning.FadeSeconds : 1f;
            Strength = inside ? Math.Min(1f, Strength + step) : Math.Max(0f, Strength - step);

            bool entered = inside && !IsInside && announce;
            IsInside = inside;
            if (entered)
            {
                _noticeLeft = _tuning.NoticeSeconds;
            }

            return entered;
        }

        /// <summary>Kameranın o anki kayması (m); fırtına yokken sıfırdır ve <see cref="StormShowTuning.ShakeMetres"/>'i aşmaz.</summary>
        public void Shake(out float right, out float up)
        {
            float reach = _tuning.ShakeMetres * Strength;
            float t = _time * _tuning.ShakeSpeed;
            right = reach * ((0.6f * MathF.Sin(t)) + (0.4f * MathF.Sin((t * 1.83f) + 1.1f)));
            up = reach * ((0.6f * MathF.Sin((t * 1.27f) + 2.3f)) + (0.4f * MathF.Sin((t * 2.11f) + 0.4f)));
        }
    }
}
