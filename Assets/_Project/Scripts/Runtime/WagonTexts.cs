using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Vagon çubuğunun yazıları; seferde değişen sayılar kurucuda bir kez yazıya çevrilir. Katman: <c>Game.Runtime</c>.
    /// Sorgular O(1), 0 GC; yük yazısı yalnızca yük veya vagon sırası değişince yenilenir.
    /// </summary>
    public sealed class WagonTexts
    {
        private const int NumberCount = 600;

        private readonly string[] _fuel = new string[NumberCount];
        private readonly string[] _seconds = new string[NumberCount];
        private readonly string[] _ammo;
        private readonly string[,] _names = new string[StationPrices.KindCount, 101]; // [tür, can yüzdesi]
        private readonly string[] _unknown = new string[StationPrices.KindCount];
        private readonly int[] _loadKeys;
        private readonly string[] _loads;

        /// <param name="maxWagons">Çubukta en fazla kaç vagon görünür.</param>
        /// <param name="turretAmmo">Dolu şarjördeki mermi.</param>
        public WagonTexts(int maxWagons, int turretAmmo = ShipModuleState.TurretAmmoCapacity)
        {
            _ammo = new string[turretAmmo + 1];
            _loadKeys = new int[maxWagons];
            _loads = new string[maxWagons];
            for (int i = 0; i < NumberCount; i++)
            {
                _fuel[i] = "Yakıt " + i;
                _seconds[i] = i + " sn";
            }

            for (int i = 0; i < _ammo.Length; i++)
            {
                _ammo[i] = "Mermi " + i;
            }

            for (int k = 0; k < _unknown.Length; k++)
            {
                string label = KindLabel((ModuleKind)k);
                _unknown[k] = label + " ?";
                for (int percent = 0; percent <= 100; percent++)
                {
                    _names[k, percent] = label + " %" + percent;
                }
            }
        }

        /// <summary>Vagon türünün çubukta ve uyarılarda yazan kısa adı.</summary>
        public static string KindLabel(ModuleKind kind) => kind switch
        {
            ModuleKind.Hull => "Kokpit",
            ModuleKind.BioCargo => "Biyo",
            ModuleKind.Passenger => "Yolcu",
            ModuleKind.Freight => "Yük",
            ModuleKind.Turret => "Taret",
            ModuleKind.FuelCryo => "Kriyo",
            ModuleKind.Thruster => "İtici",
            _ => "Vagon",
        };

        /// <summary>Sırası <see cref="ModuleKind"/> değeri olan kısa adlar.</summary>
        public static string[] BuildKindLabels()
        {
            var labels = new string[StationPrices.KindCount];
            for (int k = 0; k < labels.Length; k++)
            {
                labels[k] = KindLabel((ModuleKind)k);
            }

            return labels;
        }

        /// <summary>Vagon adı ve canı; kopuk vagonda can yerine soru işareti.</summary>
        public string Name(ModuleKind kind, bool unknown, int percent)
            => unknown ? _unknown[(int)kind] : _names[(int)kind, percent];

        /// <summary>Vagonun altındaki bilgi yazısı.</summary>
        /// <param name="index">Vagonun çubuktaki sırası.</param>
        /// <param name="readout">Gösterilecek bilgi.</param>
        /// <param name="capacity">Vagonun yük kapasitesi.</param>
        public string Info(int index, in WagonReadout readout, int capacity) => readout.Info switch
        {
            WagonInfo.None => string.Empty,
            WagonInfo.Fuel => HudTexts.Pick(_fuel, readout.Amount),
            WagonInfo.Ammo => HudTexts.Pick(_ammo, readout.Amount),
            WagonInfo.Seconds => HudTexts.Pick(_seconds, readout.Amount),
            WagonInfo.Load => Load(index, readout.Amount, capacity),
            WagonInfo.Spoiled => "BOZUK",
            WagonInfo.Lost => "KAYIP",
            WagonInfo.Sealed => "Yük ?",
            _ => "TAMİR",
        };

        private string Load(int index, int amount, int capacity)
        {
            int key = 1 + (amount * 1000) + capacity;
            if (_loadKeys[index] != key)
            {
                _loadKeys[index] = key;
                _loads[index] = "Yük " + amount + "/" + capacity;
            }

            return _loads[index];
        }
    }
}
