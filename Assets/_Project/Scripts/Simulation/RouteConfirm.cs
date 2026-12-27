using System;

namespace Game.Simulation
{
    /// <summary>Kilidin bu adımdaki sonucu. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum RouteConfirmStep
    {
        /// <summary>Kilit yok, harita açık veya haber zaten verildi.</summary>
        None = 0,

        /// <summary>Rota harita dışında değişti; kilit kalktı.</summary>
        Cancelled = 1,

        /// <summary>Harita kapandı, kalkış ipucu gösterilmeli; her kilitlemede bir kez döner.</summary>
        Finished = 2,
    }

    /// <summary>
    /// Güzergâhın kilidi: rota seçildiği anda kilitlenir, başka rota seçilince yenisine geçer. Yalnızca bilgilendirir; kalkış
    /// kurallarını etkilemez ve para almaz. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>İşlemler rotadaki etap sayısı kadar sürer (O(n)); alan O(1), 0 GC.</para>
    /// </summary>
    public sealed class RouteConfirm
    {
        private int _hash;
        private bool _announced;

        /// <summary>Şu anki rota kilitli mi. O(1).</summary>
        public bool IsConfirmed => _hash != 0;

        /// <summary>Rotayı bugünkü haliyle kilitler. O(n), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="plan"/> null ise.</exception>
        public void Confirm(RoutePlan plan)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            _hash = RouteAdvisor.HashOf(plan);
            _announced = false;
        }

        /// <summary>Kilidi kaldırır. O(1), 0 GC.</summary>
        public void Cancel() => _hash = 0;

        /// <summary>Kilidi izler; her kare çağrılır. O(n), 0 GC.</summary>
        /// <param name="plan">Oyuncunun rotası.</param>
        /// <param name="mapOnTop">Harita ekranı en üstte mi.</param>
        public RouteConfirmStep Tick(RoutePlan plan, bool mapOnTop)
        {
            // Harita açıkken değişen rotayı aynı karede yeniden kilitleyen taraf haritadır
            if (_hash == 0 || mapOnTop)
            {
                return RouteConfirmStep.None;
            }

            if (RouteAdvisor.HashOf(plan) != _hash)
            {
                Cancel();
                return RouteConfirmStep.Cancelled;
            }

            if (_announced)
            {
                return RouteConfirmStep.None;
            }

            _announced = true;
            return RouteConfirmStep.Finished;
        }
    }
}
