using System;

namespace Game.Simulation
{
    /// <summary>
    /// Varsayılan taban fiyatlar ve fiyat yuvarlama kuralı. Oyundaki fiyatlar asset'lerden gelir (bkz.
    /// <see cref="StationPrices"/>); buradakiler yalnızca fiyat listesi verilmediğinde kullanılır.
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

        public const int BaseFuelPricePerUnit = 1;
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

    /// <summary>
    /// Bir istasyonun fiyatları: vagon taban değerleri, yakıt birimi ve vagon onarımı. Değerler <c>ModuleDefinition</c> ve
    /// <c>StationDefinition</c> asset'lerinden aktarılır, sonra değişmez. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Sorgular O(1), 0 GC; alan O(vagon türü).</para>
    /// </summary>
    public sealed class StationPrices
    {
        /// <summary><see cref="ModuleKind"/> değerlerinin sayısı; değer dizisinin uzunluğu.</summary>
        public const int KindCount = 7;

        /// <summary>Fiyat listesi verilmediğinde kullanılan <see cref="StationPriceList"/> fiyatları.</summary>
        public static readonly StationPrices Default = CreateDefault();

        private readonly int[] _baseValues = new int[KindCount];

        /// <param name="baseValuesByKind">Sırası <see cref="ModuleKind"/> değeri olan taban fiyatlar; <c>0</c> = alınıp satılmaz.</param>
        /// <param name="fuelPricePerUnit">Yakıt biriminin fiyatı.</param>
        /// <param name="repairPricePerModule">Arızalı vagon başına onarım fiyatı.</param>
        /// <exception cref="ArgumentException">Dizi boşsa veya uzunluğu <see cref="KindCount"/> değilse.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Fiyatlardan biri negatifse veya yakıt bedavaysa.</exception>
        public StationPrices(int[] baseValuesByKind, int fuelPricePerUnit, int repairPricePerModule)
        {
            if (baseValuesByKind == null || baseValuesByKind.Length != KindCount)
            {
                throw new ArgumentException("Her vagon türü için bir fiyat gerekir.", nameof(baseValuesByKind));
            }

            if (fuelPricePerUnit <= 0 || repairPricePerModule < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fuelPricePerUnit), "Yakıt fiyatı pozitif olmalı, onarım fiyatı negatif olamaz.");
            }

            for (int i = 0; i < KindCount; i++)
            {
                if (baseValuesByKind[i] < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(baseValuesByKind), baseValuesByKind[i], "Vagon fiyatı negatif olamaz.");
                }

                _baseValues[i] = baseValuesByKind[i];
            }

            FuelPricePerUnit = fuelPricePerUnit;
            RepairPricePerModule = repairPricePerModule;
        }

        public int FuelPricePerUnit { get; }

        public int RepairPricePerModule { get; }

        /// <summary>Vagon türünün taban değeri; alınıp satılmıyorsa (kokpit) <c>false</c>. O(1), 0 GC.</summary>
        public bool TryGetBaseValue(ModuleKind kind, out int baseValue)
        {
            baseValue = (uint)kind < KindCount && kind != ModuleKind.Hull ? _baseValues[(int)kind] : 0;
            return baseValue > 0;
        }

        private static StationPrices CreateDefault()
        {
            var values = new int[KindCount];
            for (int i = 0; i < KindCount; i++)
            {
                StationPriceList.TryGetBaseValue((ModuleKind)i, out values[i]);
            }

            return new StationPrices(values, StationPriceList.BaseFuelPricePerUnit, StationPriceList.BaseRepairPricePerModule);
        }
    }
}
