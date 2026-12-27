using System;

namespace Game.Simulation
{
    /// <summary>Çağrılan yardım gemisinin aşaması. Katman: <c>Game.Simulation</c>.</summary>
    public enum RescuePhase
    {
        None = 0,

        /// <summary>Oyun durdu, oyuncuya soruluyor.</summary>
        Offer = 1,

        /// <summary>Ücret ödendi, gemi yan şeritten yaklaşıyor.</summary>
        Approaching = 2,

        /// <summary>Gemi yanımızda işini yapıyor (dolum veya tamir).</summary>
        Working = 3,

        /// <summary>İş bitti; sefer sürerken gemi uzaklaşıyor.</summary>
        Leaving = 4,
    }

    /// <summary>
    /// Ücretli yardım gemisinin ortak kuralı: teklif, ödeme, yaklaşma, iş ve ayrılma. Yakıt tankeri
    /// (<see cref="FuelRescue"/>) ve acil yardım gemisi (<see cref="HullRescue"/>) bunu kullanır; işin ne olduğunu bilmez.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class RescueVisit
    {
        private readonly float _approachSeconds;
        private readonly float _workSeconds;
        private readonly float _leaveSeconds;
        private readonly float _startDistance;
        private readonly float _exitDistance;
        private float _elapsed;

        /// <param name="approachSeconds">Yaklaşma süresi (sn).</param>
        /// <param name="workSeconds">İşin süresi (sn).</param>
        /// <param name="leaveSeconds">Ayrılma süresi (sn).</param>
        /// <param name="startDistance">Geminin geride belirdiği uzaklık (m).</param>
        /// <param name="exitDistance">Geminin önde kaybolduğu uzaklık (m).</param>
        /// <exception cref="ArgumentOutOfRangeException">Değerlerden biri pozitif değilse.</exception>
        public RescueVisit(float approachSeconds, float workSeconds, float leaveSeconds, float startDistance, float exitDistance)
        {
            if (!(approachSeconds > 0f && workSeconds > 0f && leaveSeconds > 0f && startDistance > 0f && exitDistance > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(workSeconds), "Yardım gemisinin süreleri ve mesafeleri pozitif olmalıdır.");
            }

            _approachSeconds = approachSeconds;
            _workSeconds = workSeconds;
            _leaveSeconds = leaveSeconds;
            _startDistance = startDistance;
            _exitDistance = exitDistance;
        }

        public RescuePhase Phase { get; private set; }

        public bool IsActive => Phase != RescuePhase.None;

        /// <summary>Soru sorulurken, gemi yaklaşırken ve çalışırken tren yerinde bekler.</summary>
        public bool HoldsShip => Phase != RescuePhase.None && Phase != RescuePhase.Leaving;

        /// <summary>Geminin trene göre ileri (+) veya geri (-) uzaklığı (m); yavaşlayarak gelir, hızlanarak gider.</summary>
        public float Offset
        {
            get
            {
                switch (Phase)
                {
                    case RescuePhase.Approaching:
                        float left = 1f - (_elapsed / _approachSeconds);
                        return -_startDistance * left * left;
                    case RescuePhase.Leaving:
                        float gone = _elapsed / _leaveSeconds;
                        return _exitDistance * gone * gone;
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Geminin yakınlığı (0..1): yanımızdayken 1, kaybolduğu uzaklıkta 0. Motor sesi buna göre kısılır.</summary>
        public float Proximity => 1f - Math.Clamp(Math.Abs(Offset) / _exitDistance, 0f, 1f);

        /// <summary>Yardım gerekiyorsa ve süren bir ziyaret yoksa teklifi açar; yalnızca açtığı çağrıda <c>true</c> döner.</summary>
        public bool TryOffer(bool isNeeded)
        {
            if (!isNeeded || IsActive)
            {
                return false;
            }

            Phase = RescuePhase.Offer;
            return true;
        }

        /// <summary>Ücreti düşer ve gemiyi yola çıkarır. Teklif açık değilse veya kredi yetmezse hiçbir şey değişmez.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public bool TryAccept(CreditWallet wallet, int price)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (Phase != RescuePhase.Offer || !wallet.TrySpend(price))
            {
                return false;
            }

            Phase = RescuePhase.Approaching;
            _elapsed = 0f;
            return true;
        }

        /// <summary>Teklifi geri çevirir; açık teklif yoksa etkisizdir.</summary>
        public void Decline()
        {
            if (Phase == RescuePhase.Offer)
            {
                Phase = RescuePhase.None;
            }
        }

        /// <summary>Gemiyi ilerletir ve bu adımda yapılan işin payını (0..1) döndürür. Büyük adımda bile iş eksik kalmaz.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public float Step(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Süre negatif olamaz.");
            }

            if (Phase == RescuePhase.None || Phase == RescuePhase.Offer)
            {
                return 0f;
            }

            _elapsed += deltaTime;
            if (Phase == RescuePhase.Approaching)
            {
                if (_elapsed < _approachSeconds)
                {
                    return 0f;
                }

                deltaTime = _elapsed -= _approachSeconds;
                Phase = RescuePhase.Working;
            }

            float share = 0f;
            if (Phase == RescuePhase.Working)
            {
                float before = _elapsed - deltaTime;
                share = (Math.Min(_elapsed, _workSeconds) - before) / _workSeconds;
                if (_elapsed < _workSeconds)
                {
                    return share;
                }

                _elapsed -= _workSeconds;
                Phase = RescuePhase.Leaving;
            }

            if (_elapsed >= _leaveSeconds)
            {
                Phase = RescuePhase.None;
                _elapsed = 0f;
            }

            return share;
        }
    }
}
