using System;

namespace Game.Simulation
{
    /// <summary>Haritada seçilen rotanın türü. Katman: <c>Game.Simulation</c>.</summary>
    public enum RouteChoice
    {
        Safe = 0,
        Shortcut = 1,
        Suggested = 2,
    }

    /// <summary>
    /// "ROTA SEÇİLDİ" yazısının süresi: seçimde belirir, kısa süre durur, son bölümde solar. Yalnızca zamanı bilir.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class RouteNotice
    {
        /// <summary>Sürenin solarak geçen son payı.</summary>
        public const float FadeShare = 0.3f;

        private readonly float _seconds;
        private float _until = float.MinValue;

        /// <param name="seconds">Yazının ekranda kaldığı süre (sn); 0 ise hiç görünmez.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="seconds"/> negatifse veya sayı değilse.</exception>
        public RouteNotice(float seconds)
        {
            if (!(seconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Süre negatif olamaz.");
            }

            _seconds = seconds;
        }

        public RouteChoice Choice { get; private set; }

        /// <summary>Yazıyı baştan gösterir; önceki seçimin yazısının yerine geçer.</summary>
        public void Show(RouteChoice choice, float now)
        {
            Choice = choice;
            _until = now + _seconds;
        }

        /// <summary>Yazıyı kaldırır (harita kapandı veya rota temizlendi).</summary>
        public void Hide() => _until = float.MinValue;

        /// <summary>Yazının görünürlüğü: 1 tam, 0 yok.</summary>
        public float AlphaAt(float now)
            => now >= _until ? 0f : Math.Min(1f, (_until - now) / (_seconds * FadeShare));
    }
}
