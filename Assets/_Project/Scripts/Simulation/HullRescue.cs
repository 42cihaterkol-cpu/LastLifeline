using System;

namespace Game.Simulation
{
    /// <summary>
    /// Seferde kokpitin canı bitince çağrılan ücretli acil yardım gemisinin kuralı. Ücret, istasyondaki normal onarımın
    /// asset'teki katıdır; gemi işini bitirince kokpit tam onarılır. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Onarım anı O(n) (n = vagon), diğer işlemler O(1); 0 GC.</para>
    /// </summary>
    public sealed class HullRescue
    {
        private readonly RescueVisit _visit;
        private readonly int _priceFactor;
        private readonly bool _helpsWhenBroke;

        /// <param name="tuning">Asset'ten gelen ücret katı, süreler ve mesafeler.</param>
        /// <param name="helpsWhenBroke">Parası yetmeyen oyuncudan yalnızca kalan parası mı alınsın.</param>
        /// <exception cref="ArgumentOutOfRangeException">Ücret katı negatifse veya süre/mesafe pozitif değilse.</exception>
        public HullRescue(in HullRescueTuning tuning, bool helpsWhenBroke = false)
        {
            if (tuning.PriceFactor < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Ücret katı negatif olamaz.");
            }

            _priceFactor = tuning.PriceFactor;
            _helpsWhenBroke = helpsWhenBroke;
            _visit = new RescueVisit(
                tuning.ApproachSeconds, tuning.RepairSeconds, tuning.LeaveSeconds, tuning.StartDistance, tuning.ExitDistance);
        }

        /// <summary>Bu seferde geçerli ücret (kr); <see cref="SetRepairPrice"/> belirler.</summary>
        public int Price { get; private set; }

        public RescuePhase Phase => _visit.Phase;

        public bool IsActive => _visit.IsActive;

        /// <summary>Soru sorulurken, gemi yaklaşırken ve tamir sürerken tren yerinde bekler.</summary>
        public bool HoldsShip => _visit.HoldsShip;

        /// <summary>Geminin trene göre ileri (+) veya geri (-) uzaklığı (m).</summary>
        public float Offset => _visit.Offset;

        /// <summary>Geminin yakınlığı (0..1); motor sesi buna göre kısılır.</summary>
        public float Proximity => _visit.Proximity;

        /// <summary>Kalkışta, istasyonun normal onarım ücretinden bu seferin acil ücretini hesaplar.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="stationRepairPrice"/> negatifse.</exception>
        public void SetRepairPrice(int stationRepairPrice)
        {
            if (stationRepairPrice < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stationRepairPrice), stationRepairPrice, "Onarım ücreti negatif olamaz.");
            }

            Price = stationRepairPrice * _priceFactor;
        }

        /// <summary>Kokpit seferde parçalandıysa teklifi açar; yalnızca açtığı çağrıda <c>true</c> döner.</summary>
        public bool TryOffer(ShipChain chain, bool isDocked)
            => chain != null && _visit.TryOffer(GameOverRules.IsHullLost(isDocked, chain.Hull.Value.Integrity));

        /// <summary>Ücreti düşer ve gemiyi yola çıkarır. Teklif açık değilse veya kredi yetmezse hiçbir şey değişmez.</summary>
        public bool TryAccept(CreditWallet wallet) => _visit.TryAccept(wallet, PriceFor(wallet));

        /// <summary>Oyuncunun ödeyeceği ücret (kr): parası yetmiyorsa ve yardım açıksa kalan parası.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public int PriceFor(CreditWallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            return _helpsWhenBroke ? Math.Min(Price, wallet.Balance) : Price;
        }

        /// <summary>Teklifi geri çevirir; açık teklif yoksa etkisizdir.</summary>
        public void Decline() => _visit.Decline();

        /// <summary>Gemiyi ilerletir; tamir bitince kokpiti tam cana getirir.</summary>
        /// <returns>Kokpit bu adımda onarıldıysa <c>true</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        public bool Step(float deltaTime, ShipChain chain)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            bool wasHeld = _visit.HoldsShip;
            _visit.Step(deltaTime);
            return wasHeld && !_visit.HoldsShip && chain.RepairModuleFull(chain.Hull);
        }
    }
}
