using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyunun genel fiyat ve ödeme oranları: tamir kiti, geri sarma, vagon satışı ve hurdası, yanlış istasyonda bırakılan ve
    /// bozulmuş yük, çıkış primi, satın alınan hatlar. Değerler asset'ten bir kez okunur, sonra değişmez. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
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
        /// <param name="specialtyBonusPercent">Vega yolcusu ve Helios biyo yükünün primi (yüzde).</param>
        /// <param name="deliveryPayPercent">Yük ve VIP için ödenen oran, taban değerin yüzdesi; oyun büyüyünce ulaşılır.</param>
        /// <param name="startPayPercent">Oyunun başındaki oran; verilmezse baştan sona <paramref name="deliveryPayPercent"/> ödenir.</param>
        /// <param name="fallbackValuePerUnit">Değeri yazılmamış yükün birim ücreti (kr).</param>
        /// <exception cref="ArgumentOutOfRangeException">Fiyat negatifse veya yüzde 0-100 dışındaysa.</exception>
        public EconomyRules(
            int repairKitPrice, int rewindPrice, int sellRatePercent, int scrapRatePercent, int wrongStationPercent, int spoiledCargoPercent,
            int firstTrackPrice = 400, int secondTrackPrice = 700, int thirdTrackPrice = 1000,
            int specialtyBonusPercent = StationContracts.SpecialtyBonusPercent, int fallbackValuePerUnit = 30,
            int deliveryPayPercent = 100, int startPayPercent = -1)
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
            SpecialtyBonusPercent = InRange(specialtyBonusPercent, 1000, nameof(specialtyBonusPercent));
            SpecialtyFactor = (100 + specialtyBonusPercent) / 100f;
            DeliveryPayPercent = InRange(deliveryPayPercent, 1000, nameof(deliveryPayPercent));
            StartPayPercent = startPayPercent == -1
                ? DeliveryPayPercent
                : InRange(startPayPercent, DeliveryPayPercent, nameof(startPayPercent));
            FallbackValuePerUnit = InRange(fallbackValuePerUnit, int.MaxValue, nameof(fallbackValuePerUnit));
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

        /// <summary>Teslimat ücretinin genel ayarı: oyun büyüyünce yükün taban değerinin ödenen yüzdesi.</summary>
        public int DeliveryPayPercent { get; }

        /// <summary>Oyunun başında ödenen yüzde.</summary>
        public int StartPayPercent { get; }

        /// <summary>Verilen kademede (0..1) ödenen yüzde. O(1), 0 GC.</summary>
        public int PayPercentAt(float level)
            => StartPayPercent + (int)MathF.Round((DeliveryPayPercent - StartPayPercent) * Math.Clamp(level, 0f, 1f));

        public int SpecialtyBonusPercent { get; }

        /// <summary>Primli yükün ücreti bununla çarpılır.</summary>
        public float SpecialtyFactor { get; }

        /// <summary>Teklif değeri bilinmeyen yük (ör. enkazdan gelen) için birim başı kredi.</summary>
        public float FallbackValuePerUnit { get; }

        /// <summary>Sıradaki hattın ücreti (kr). O(1), 0 GC.</summary>
        /// <param name="boughtCount">Daha önce alınan hat sayısı.</param>
        public int TrackPrice(int boughtCount)
            => boughtCount <= 0 ? _firstTrackPrice : boughtCount == 1 ? _secondTrackPrice : _thirdTrackPrice;

        private static int InRange(int value, int max, string name)
            => value >= 0 && value <= max ? value : throw new ArgumentOutOfRangeException(name, value, "Değer aralık dışında.");
    }
}
