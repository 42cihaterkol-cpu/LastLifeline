using System;

namespace Game.Simulation
{
    /// <summary>
    /// İstasyon alış, satış, hurda, yakıt ikmali ve onarım için tek kaynak taban fiyat listesi.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: Tüm sorgular O(1) zaman, O(1) alan, 0 GC.
    /// </para>
    /// </summary>
    public static class StationPriceList
    {
        public const int BioCargoBaseValue = 300;
        public const int PassengerBaseValue = 250;
        public const int FreightBaseValue = 200;
        public const int TurretBaseValue = 350;
        public const int FuelCryoBaseValue = 300;
        public const int ThrusterBaseValue = 400;

        public const int BaseFuelPricePerUnit = 2;
        public const int BaseRepairPricePerModule = 40;

        /// <summary>Yukarı yuvarlamada <c>float</c> çarpan hatasını (ör. 1.2f) yutan pay.</summary>
        internal const double RoundingTolerance = 1e-3;

        /// <summary>
        /// Verilen <see cref="ModuleKind"/> için taban kredi değerini döndürür.
        /// Kokpit (<see cref="ModuleKind.Hull"/>) alınıp satılamadığı için <c>false</c> döner. O(1), 0 GC.
        /// </summary>
        public static bool TryGetBaseValue(ModuleKind kind, out int baseValue)
        {
            switch (kind)
            {
                case ModuleKind.BioCargo:
                    baseValue = BioCargoBaseValue;
                    return true;
                case ModuleKind.Passenger:
                    baseValue = PassengerBaseValue;
                    return true;
                case ModuleKind.Freight:
                    baseValue = FreightBaseValue;
                    return true;
                case ModuleKind.Turret:
                    baseValue = TurretBaseValue;
                    return true;
                case ModuleKind.FuelCryo:
                    baseValue = FuelCryoBaseValue;
                    return true;
                case ModuleKind.Thruster:
                    baseValue = ThrusterBaseValue;
                    return true;
                default:
                    baseValue = 0;
                    return false;
            }
        }

        /// <summary>Taban fiyatı itibar çarpanıyla çarpıp yukarı yuvarlar (<c>ceil(basePrice * priceMultiplier)</c>). O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="basePrice"/> veya <paramref name="priceMultiplier"/> negatifse.</exception>
        public static int ScalePrice(int basePrice, float priceMultiplier)
        {
            if (basePrice < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(basePrice), basePrice, "Taban fiyat negatif olamaz.");
            }

            if (priceMultiplier < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(priceMultiplier), priceMultiplier, "Fiyat çarpanı negatif olamaz.");
            }

            if (basePrice == 0 || priceMultiplier == 0f)
            {
                return 0;
            }

            return (int)Math.Ceiling(((double)basePrice * priceMultiplier) - RoundingTolerance);
        }
    }
}
