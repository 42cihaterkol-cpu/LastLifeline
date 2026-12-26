using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyunun genel fiyat ve ödeme oranları: tamir kiti, geri sarma, vagon satışı ve hurdası, yanlış istasyonda bırakılan ve
    /// bozulmuş yük, satın alınan hatlar. Değerler asset'ten bir kez okunur, sonra değişmez. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public sealed class EconomyRules
    {
        /// <summary>Asset verilmeyen yerlerde (testler) geçerli değerler.</summary>
        public static readonly EconomyRules Default = new EconomyRules(
            ShipChain.RepairKitPrice, RewindCharge.Price, ShipChain.SellRatePercent, ShipChain.ScrapRatePercent,
            wrongStationPercent: 40, spoiledCargoPercent: 25);

        private readonly int _firstTrackPrice;
        private readonly int _secondTrackPrice;
        private readonly int _thirdTrackPrice;

        /// <param name="repairKitPrice">Bir tamir kitinin fiyatı (kr).</param>
        /// <param name="rewindPrice">Bir geri sarmanın ücreti (kr).</param>
        /// <param name="sellRatePercent">Sağlam vagonun satış bedeli, taban değerin yüzdesi.</param>
        /// <param name="scrapRatePercent">Vagonun hurda bedeli, taban değerin yüzdesi.</param>
        /// <param name="wrongStationPercent">Hedefi olmayan istasyonda bırakılan yükün ödenen yüzdesi.</param>
        /// <param name="spoiledCargoPercent">Bozulmuş biyo yükün ödenen yüzdesi.</param>
        /// <param name="firstTrackPrice">İlk satın alınan hattın ücreti (kr).</param>
        /// <param name="secondTrackPrice">İkinci hattın ücreti (kr).</param>
        /// <param name="thirdTrackPrice">Üçüncü ve sonraki hatların ücreti (kr).</param>
        /// <exception cref="ArgumentOutOfRangeException">Fiyat negatifse veya yüzde 0-100 dışındaysa.</exception>
        public EconomyRules(
            int repairKitPrice, int rewindPrice, int sellRatePercent, int scrapRatePercent, int wrongStationPercent, int spoiledCargoPercent,
            int firstTrackPrice = 400, int secondTrackPrice = 700, int thirdTrackPrice = 1000)
        {
            RepairKitPrice = InRange(repairKitPrice, int.MaxValue, nameof(repairKitPrice));
            RewindPrice = InRange(rewindPrice, int.MaxValue, nameof(rewindPrice));
            SellRatePercent = InRange(sellRatePercent, 100, nameof(sellRatePercent));
            ScrapRatePercent = InRange(scrapRatePercent, 100, nameof(scrapRatePercent));
            WrongStationPercent = InRange(wrongStationPercent, 100, nameof(wrongStationPercent));
            WrongStationFactor = wrongStationPercent / 100f;
            SpoiledValueFactor = InRange(spoiledCargoPercent, 100, nameof(spoiledCargoPercent)) / 100f;
            _firstTrackPrice = InRange(firstTrackPrice, int.MaxValue, nameof(firstTrackPrice));
            _secondTrackPrice = InRange(secondTrackPrice, int.MaxValue, nameof(secondTrackPrice));
            _thirdTrackPrice = InRange(thirdTrackPrice, int.MaxValue, nameof(thirdTrackPrice));
        }

        public int RepairKitPrice { get; }
        public int RewindPrice { get; }
        public int SellRatePercent { get; }
        public int ScrapRatePercent { get; }
        public int WrongStationPercent { get; }

        /// <summary>Hedefi olmayan istasyonda bırakılan yükün ödenen oranı (0..1).</summary>
        public float WrongStationFactor { get; }

        /// <summary>Bozulmuş biyo yükün ödenen oranı (0..1).</summary>
        public float SpoiledValueFactor { get; }

        /// <summary>Sıradaki hattın ücreti (kr). O(1), 0 GC.</summary>
        /// <param name="boughtCount">Daha önce alınan hat sayısı.</param>
        public int TrackPrice(int boughtCount)
            => boughtCount <= 0 ? _firstTrackPrice : boughtCount == 1 ? _secondTrackPrice : _thirdTrackPrice;

        private static int InRange(int value, int max, string name)
            => value >= 0 && value <= max ? value : throw new ArgumentOutOfRangeException(name, value, "Değer aralık dışında.");
    }
}
