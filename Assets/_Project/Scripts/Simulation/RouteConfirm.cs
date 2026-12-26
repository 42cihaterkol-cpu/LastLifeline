using System;

namespace Game.Simulation
{
    /// <summary>Onayın bu adımdaki sonucu. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum RouteConfirmStep
    {
        /// <summary>Onay yok, sürüyor veya harita daha önce kapandı.</summary>
        None = 0,

        /// <summary>Rota onaydan sonra değişti; onay kalktı.</summary>
        Cancelled = 1,

        /// <summary>Harita artık kapanmalı ve kalkış ipucu gösterilmeli; onay başına bir kez döner.</summary>
        Finished = 2,
    }

    /// <summary>
    /// Haritadaki <b>GÜZERGÂHI ONAYLA</b> kuralı: onay, rota değişince kalkar; değişmezse harita kısa süre sonra kapanır.
    /// Yalnızca bilgilendirir, kalkış kurallarını etkilemez. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>İşlemler rotadaki etap sayısı kadar sürer (O(n)); alan O(1), 0 GC.</para>
    /// </summary>
    public sealed class RouteConfirm
    {
        /// <summary>Onaydan sonra haritanın açık kaldığı süre (sn).</summary>
        public const float CloseDelay = 1.5f;

        private int _hash;
        private float _closeAt;

        /// <summary>Şu anki rota onaylı mı. O(1).</summary>
        public bool IsConfirmed => _hash != 0;

        /// <summary>Rotayı bugünkü haliyle onaylar. O(n), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="plan"/> null ise.</exception>
        public void Confirm(RoutePlan plan, float now)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            _hash = RouteAdvisor.HashOf(plan);
            _closeAt = now + CloseDelay;
        }

        /// <summary>Onayı kaldırır. O(1), 0 GC.</summary>
        public void Cancel()
        {
            _hash = 0;
            _closeAt = 0f;
        }

        /// <summary>Onayı ilerletir; her kare çağrılır. O(n), 0 GC.</summary>
        /// <param name="plan">Oyuncunun rotası.</param>
        /// <param name="mapOnTop">Harita ekranı en üstte mi; değilse süre beklenmez.</param>
        /// <param name="now">Şu anki zaman (sn).</param>
        public RouteConfirmStep Tick(RoutePlan plan, bool mapOnTop, float now)
        {
            if (_hash == 0)
            {
                return RouteConfirmStep.None;
            }

            if (RouteAdvisor.HashOf(plan) != _hash)
            {
                Cancel();
                return RouteConfirmStep.Cancelled;
            }

            if (_closeAt <= 0f || (mapOnTop && now < _closeAt))
            {
                return RouteConfirmStep.None;
            }

            _closeAt = 0f;
            return RouteConfirmStep.Finished;
        }
    }
}
