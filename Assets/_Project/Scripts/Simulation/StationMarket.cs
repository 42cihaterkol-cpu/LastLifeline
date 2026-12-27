using System;

namespace Game.Simulation
{
    /// <summary>
    /// Bulunulan istasyonun pazarı: iş listesinden teklifleri kurar, yolcuları perona sırayla dizer, VIP'yi ekler ve
    /// çıkarır, sütun sıralamasını hatırlar. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Biletleri havuzlayan taraf kurucuda verilir; böylece pazar Unity'yi ve bilet havuzunu bilmez.
    /// </para>
    /// <para>
    /// Karmaşıklık (<c>n</c> teklif): <see cref="AddContract"/> O(1), <see cref="Sort"/> O(n log n),
    /// <see cref="SyncVip"/> ve <see cref="GetRow"/> O(n). Diziler kurucuda ayrılır; alan O(<see cref="MaxOffers"/>), sonrası 0 GC.
    /// </para>
    /// </summary>
    public sealed class StationMarket
    {
        public const int MaxOffers = 16;

        /// <summary>Son teklif yuvası VIP yolcuya ayrılmıştır.</summary>
        public const int VipOfferId = MaxOffers;

        private readonly EconomyRules _economy;
        private readonly DockQueue _platform;
        private readonly Func<int, PassengerRole, PassengerTicket> _enqueueGroup;
        private readonly Func<int, PassengerTicket> _enqueueVip;

        // Peronda bekleyen yolcu grupları; dizin OfferId - 1
        private readonly PassengerTicket[] _tickets = new PassengerTicket[MaxOffers];

        /// <summary>Peron yoksa ilk üç parametre <c>null</c> verilir; o zaman yolcular sıra beklemeden alınır.</summary>
        /// <param name="platform">İstasyonun peron kuyruğu.</param>
        /// <param name="enqueueGroup">Teklif kimliği ve rolle yolcu grubunu sıranın sonuna ekler, biletini döndürür.</param>
        /// <param name="enqueueVip">Teklif kimliğiyle VIP'yi sıranın başına ekler, biletini döndürür.</param>
        /// <param name="economy">Çıkış primi; verilmezse varsayılan geçerlidir.</param>
        public StationMarket(
            DockQueue platform = null,
            Func<int, PassengerRole, PassengerTicket> enqueueGroup = null,
            Func<int, PassengerTicket> enqueueVip = null,
            EconomyRules economy = null)
        {
            _economy = economy ?? EconomyRules.Default;
            PayPercent = _economy.DeliveryPayPercent;
            _platform = platform;
            _enqueueGroup = enqueueGroup;
            _enqueueVip = enqueueVip;
        }

        /// <summary>Şu an satılan teklifler. O(1).</summary>
        public MarketBoard Board { get; } = new MarketBoard(MaxOffers);

        /// <summary>Bundan sonra eklenen yüklerin ücreti (değerin yüzdesi); tezgâhtaki yüklerin ücreti değişmez. O(1).</summary>
        public int PayPercent { get; set; }

        /// <summary>Pazarı açık olan istasyon; henüz açılmadıysa 0. O(1).</summary>
        public int StationNodeId { get; private set; }

        public MarketSortColumn SortColumn { get; private set; } = MarketSortColumn.ValuePerMass;

        public bool SortDescending { get; private set; } = true;

        /// <summary>
        /// Eski istasyonun tekliflerini siler. Ardından peron boşaltılır, işler <see cref="AddContract"/> ile eklenir ve
        /// <see cref="Sort"/> çağrılır. O(n), 0 GC.
        /// </summary>
        public void Open(int stationNodeId)
        {
            StationNodeId = stationNodeId;
            Board.Clear();
            ClearTickets();
        }

        /// <summary>
        /// İstasyonun işini, çıkış primi dahil ücretle teklif olarak ekler; yolcuysa grubu perona dizer. O(1), 0 GC.
        /// </summary>
        /// <param name="contract">Yükün adı ve hedefi.</param>
        /// <param name="cargo">Yükün primsiz bilgisi; kimliği teklifin kimliği olur (1 .. <see cref="VipOfferId"/> - 1).</param>
        /// <exception cref="ArgumentOutOfRangeException">Teklif kimliği aralık dışındaysa.</exception>
        public void AddContract(in StationContract contract, in CargoOffer cargo)
        {
            if (cargo.OfferId < 1 || cargo.OfferId >= VipOfferId)
            {
                throw new ArgumentOutOfRangeException(nameof(cargo), cargo.OfferId, "Teklif kimliği aralık dışında.");
            }

            float reward = StationContracts.GetReward(StationNodeId, cargo.RequiredModuleKind, cargo.Value, _economy, PayPercent);
            Board.TryAddOfferUnsorted(CreateOffer(cargo.OfferId, in cargo, cargo.Name, reward, contract.DestinationNodeId));
            if (_enqueueGroup != null && cargo.RequiredModuleKind == ModuleKind.Passenger)
            {
                _tickets[cargo.OfferId - 1] = _enqueueGroup(
                    cargo.OfferId, StationContracts.GetPassengerRole(contract.CargoKey));
            }
        }

        /// <summary>Teklifleri seçili sütuna göre sıralar. O(n log n), 0 GC.</summary>
        public void Sort() => Board.SortBy(SortColumn, SortDescending);

        /// <summary>
        /// Sütun başlığına tıklama: aynı sütun yönü çevirir; yeni sütunda para ve nadirlik büyükten, diğerleri küçükten
        /// başlar. O(n log n), 0 GC.
        /// </summary>
        public void SelectSortColumn(MarketSortColumn column)
        {
            if (SortColumn == column)
            {
                SortDescending = !SortDescending;
            }
            else
            {
                SortColumn = column;
                SortDescending = column == MarketSortColumn.Value || column == MarketSortColumn.ValuePerMass
                    || column == MarketSortColumn.Rarity;
            }

            Sort();
        }

        /// <summary>
        /// VIP bu istasyonda bekliyorsa pazara ve sıranın başına ekler, artık beklemiyorsa çıkarır; her kare çağrılabilir.
        /// O(n), 0 GC.
        /// </summary>
        /// <param name="isWaiting">VIP herhangi bir istasyonda bekliyor mu.</param>
        /// <param name="vipStationId">VIP'nin beklediği istasyon.</param>
        /// <param name="destinationNodeId">VIP'nin gitmek istediği istasyon.</param>
        /// <param name="vipName">Pazarda görünen ad.</param>
        /// <param name="rewardFactor">Ücret çarpanı.</param>
        /// <param name="cargo">VIP'nin çarpansız yük bilgisi.</param>
        /// <returns>Pazar değiştiyse <c>true</c>.</returns>
        public bool SyncVip(
            bool isWaiting, int vipStationId, int destinationNodeId, string vipName, float rewardFactor, in CargoOffer cargo)
        {
            bool shouldShow = isWaiting && vipStationId == StationNodeId;
            if (shouldShow == Board.TryGetOffer(VipOfferId, out _))
            {
                return false;
            }

            if (shouldShow)
            {
                Board.TryAddOffer(CreateOffer(VipOfferId, in cargo, vipName, cargo.Value * PayPercent / 100f * rewardFactor, destinationNodeId));
                if (_enqueueVip != null)
                {
                    _tickets[VipOfferId - 1] = _enqueueVip(VipOfferId);
                }
            }
            else
            {
                _platform?.CancelPassenger(_tickets[VipOfferId - 1]);
                Board.TryRemoveOffer(VipOfferId);
            }

            return true;
        }

        /// <summary>Ekrandaki <paramref name="row"/> numaralı teklif: sıralama ne olursa olsun VIP en üstte durur. O(n), 0 GC.</summary>
        public CargoOffer GetRow(int row)
        {
            int vipIndex = 0;
            while (vipIndex < Board.Count && Board[vipIndex].OfferId != VipOfferId)
            {
                vipIndex++;
            }

            return Board[vipIndex == Board.Count || row > vipIndex ? row : row == 0 ? vipIndex : row - 1];
        }

        /// <summary>Teklifin perondaki bileti; yolcu değilse veya artık beklemiyorsa <c>null</c>. O(1), 0 GC.</summary>
        public PassengerTicket GetTicket(int offerId) => _tickets[offerId - 1];

        /// <summary>Trene binen grubun biletini bırakır. O(1), 0 GC.</summary>
        public void HandleBoarded(int offerId) => _tickets[offerId - 1] = null;

        /// <summary>Beklemekten vazgeçen grubu pazardan çıkarır. O(n), 0 GC.</summary>
        /// <returns>Teklif hâlâ satıştaydıysa <c>true</c>.</returns>
        public bool HandleCanceled(int offerId, out CargoOffer offer)
        {
            _tickets[offerId - 1] = null;
            return Board.TryGetOffer(offerId, out offer) && Board.TryRemoveOffer(offerId);
        }

        /// <summary>Kalkışta peronla birlikte biletleri bırakır; havuza dönen bilet sonra okunmaz. O(n), 0 GC.</summary>
        public void ClearTickets() => Array.Clear(_tickets, 0, _tickets.Length);

        private CargoOffer CreateOffer(int offerId, in CargoOffer cargo, string name, float value, int destinationNodeId)
            => new CargoOffer(
                offerId, name, value, cargo.Mass, cargo.Volume,
                cargo.RequiredModuleKind, cargo.CrisisTag, destinationNodeId, StationNodeId, cargo.Rarity);
    }
}
