using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Bağlı bir vagonun istasyon ekranında görünen yazıları.</summary>
    public struct WagonRow
    {
        public DLNode<ShipModuleState> Node;
        public string Name;
        public string Health;
        public string Load;

        /// <summary>Arızalı, bozuk yüklü veya yolcusu kaybedilmiş; satılamaz, yalnızca hurdaya ayrılır.</summary>
        public bool IsDamaged;

        /// <summary>Yalnızca bu vagonu onaran düğmenin yazısı ve basılıp basılamadığı.</summary>
        public string RepairLabel;
        public bool CanRepair;
        public string SellLabel;
        public string SellConfirmLabel;
        public string ScrapLabel;
        public string ScrapConfirmLabel;

        /// <summary>Yükün hedefi ve ücreti; vagon boşsa <c>null</c>.</summary>
        public string Target;
        public string DropLabel;
        public string DropConfirmLabel;
    }

    /// <summary>Satın alınabilen bir vagon türünün kartı.</summary>
    public struct WagonCard
    {
        public ModuleDefinition Definition;
        public string Name;
        public string Price;
        public string Capacity;
        public string Description;
        public bool CanBuy;
    }

    /// <summary>
    /// İstasyonun Vagon panelindeki hazır yazılar: vagon satırları, yakıt / cephane / onarım düğmeleri ve satın alma kartları.
    /// Pazar paneli de vagon satırlarını buradan okur. Katman: <c>Game.Runtime</c>.
    /// <para>Yenileme O(n), yalnızca tren, kredi veya fiyat değişince çağrılır; okuma O(1), 0 GC.</para>
    /// </summary>
    public sealed class WagonPanelTexts
    {
        private const int MaxCards = 8;

        private readonly WagonRow[] _rows = new WagonRow[ShipChain.MaxChainLength];
        private readonly WagonCard[] _cards = new WagonCard[MaxCards];
        private readonly EconomyRules _economy;

        /// <param name="economy">Satış, hurda ve yük bırakma oranları.</param>
        public WagonPanelTexts(EconomyRules economy = null) => _economy = economy ?? EconomyRules.Default;

        /// <summary>Kokpit dışındaki bağlı vagon sayısı.</summary>
        public int RowCount { get; private set; }
        public int CardCount { get; private set; }
        public string RefuelLabel { get; private set; } = string.Empty;
        public string AmmoLabel { get; private set; } = string.Empty;
        public string RepairLabel { get; private set; } = string.Empty;
        public bool CanRefuel { get; private set; }
        public bool CanRefillAmmo { get; private set; }
        public bool CanRepair { get; private set; }

        /// <summary>Kokpitten sonra <paramref name="index"/> numaralı vagon.</summary>
        public ref readonly WagonRow GetRow(int index) => ref _rows[index];

        public ref readonly WagonCard GetCard(int index) => ref _cards[index];

        /// <summary>Vagon türünün istasyon ekranındaki adı.</summary>
        public static string KindLabel(ModuleKind kind) => kind switch
        {
            ModuleKind.BioCargo => "Biyo Kargo",
            ModuleKind.Passenger => "Yolcu",
            ModuleKind.Freight => "Yük",
            ModuleKind.Turret => "Taret",
            ModuleKind.FuelCryo => "Yakıt / Kriyo",
            ModuleKind.Thruster => "İtici",
            _ => "Kokpit",
        };

        /// <summary>
        /// Yakıt, cephane ve onarım düğmeleri. Kredi yalnızca bir kısmına yetiyorsa düğme ödenecek tutarı yazar.
        /// </summary>
        /// <param name="chain">Tren; yoksa düğmeler kapanır.</param>
        /// <param name="flight">Yakıt deposunu tutan uçuş benzetimi; yoksa depo dolu sayılır.</param>
        /// <param name="credits">Oyuncunun kredisi.</param>
        /// <param name="reputation">Fiyatları etkileyen itibar.</param>
        /// <param name="prices">İstasyonun fiyatları.</param>
        public void RefreshServices(
            ShipChain chain, ShipFlightSimulation flight, int credits, ReputationModel reputation, StationPrices prices)
        {
            CanRefuel = false;
            CanRefillAmmo = false;
            CanRepair = false;
            if (chain == null || reputation == null)
            {
                return;
            }

            ServiceQuote fuel = StationServices.QuoteRefuel(flight, credits, reputation, prices);
            CanRefuel = fuel.CanBuy;
            RefuelLabel = !fuel.IsNeeded ? "Yakıt Dolu"
                : (fuel.IsPartial ? "Kısmi Yakıt  " : "Yakıt Doldur  ") + fuel.Cost + " kr";

            ServiceQuote ammo = StationServices.QuoteAmmo(chain, credits, reputation);
            CanRefillAmmo = ammo.CanBuy;
            AmmoLabel = !ammo.IsNeeded ? "Cephane Dolu"
                : (ammo.IsPartial ? "Kısmi Cephane  " : "Cephane Doldur  ") + ammo.Cost + " kr";

            ServiceQuote repair = StationServices.QuoteRepair(
                chain, credits, reputation, out int broken, out int affordable, prices);
            CanRepair = repair.CanBuy;
            RepairLabel = !repair.IsNeeded ? "Onarım Gerekmiyor"
                : repair.IsPartial ? "Onar " + affordable + "/" + broken + "  " + repair.Cost + " kr"
                : (broken == 1 && chain.NeedsStationRepair(chain.Hull) ? "Kokpiti Onar  " : "Tümünü Onar  ") + repair.Cost + " kr";
        }

        /// <param name="chain">Tren; yoksa liste boşalır.</param>
        /// <param name="reputation">Teslim ücretini etkileyen itibar.</param>
        /// <param name="prices">İstasyonun fiyatları.</param>
        /// <param name="map">Hedef istasyonun adı buradan okunur.</param>
        /// <param name="stationId">Bulunulan istasyon.</param>
        public void RefreshRows(ShipChain chain, ReputationModel reputation, StationPrices prices, StarMap map, int stationId)
        {
            RowCount = 0;
            if (chain == null || chain.Attached.Head == null)
            {
                return;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null && RowCount < _rows.Length; n = n.Next)
            {
                ref readonly ShipModuleState state = ref n.Value;
                int sellValue = StationServices.GetSellValue(state.Kind, prices, _economy);
                int scrapValue = StationServices.GetScrapValue(state.Kind, prices, _economy);

                ref WagonRow row = ref _rows[RowCount];
                row.Node = n;
                row.Name = (RowCount + 1) + ". " + KindLabel(state.Kind);
                row.Health = "%" + Mathf.RoundToInt(state.IntegrityRatio * 100f)
                    + (state.HealthStage == ModuleHealthStage.Malfunctioning ? "  (arızalı)" : string.Empty);
                row.Load = LoadText(in state);
                row.IsDamaged = !StationServices.IsIntact(in state);
                row.SellLabel = "Sat  +" + sellValue + " kr";
                row.ScrapLabel = "Hurda  +" + scrapValue + " kr";
                row.SellConfirmLabel = "Onayla  +" + sellValue + " kr";
                row.ScrapConfirmLabel = "Onayla  +" + scrapValue + " kr";
                RefreshTarget(ref row, in state, reputation, map, stationId);
                RowCount++;
            }
        }

        /// <summary>
        /// Satırlardaki onarım düğmeleri; <see cref="RefreshRows"/> ardından çağrılır. Kredi yetmiyorsa ücret görünür ama
        /// düğme kapalıdır. O(n).
        /// </summary>
        public void RefreshRowRepairs(ShipChain chain, int credits, ReputationModel reputation, StationPrices prices)
        {
            for (int i = 0; i < RowCount; i++)
            {
                ref WagonRow row = ref _rows[i];
                ServiceQuote quote = StationServices.QuoteRepairModule(chain, row.Node, credits, reputation, prices);
                row.CanRepair = quote.CanBuy;
                row.RepairLabel = quote.IsNeeded ? "Onar  " + quote.Cost + " kr" : "Onarım Yok";
            }
        }

        private static string LoadText(in ShipModuleState state)
        {
            string load = state.CargoCapacity > 0 ? state.CurrentLoad + " / " + state.CargoCapacity : "-";
            if (state.Kind == ModuleKind.Passenger && state.HasPayload && !state.IsCriticalLost)
            {
                return load + "  (yolcu var)";
            }

            if (state.IsSpoiled)
            {
                return load + "  (bozuk)";
            }

            return state.HealthStage == ModuleHealthStage.Malfunctioning ? load + "  (arızalı)" : load;
        }

        /// <summary>Yükün hedefi ile "burada bırak" düğmesi; boş vagonda hedef yazılmaz.</summary>
        private void RefreshTarget(
            ref WagonRow row, in ShipModuleState state, ReputationModel reputation, StarMap map, int stationId)
        {
            row.Target = null;
            if (!state.HasPayload || state.IsUninspectedDerelict || reputation == null)
            {
                return;
            }

            int pay = TripEconomy.GetDropPay(in state, stationId, reputation, _economy);
            TripEconomy.EstimateWagon(in state, out float reward, out _, _economy);
            string target = state.CargoDestinationId == 0 ? "her istasyon"
                : map.TryGetNode(state.CargoDestinationId, out StarNode node) ? node.Name
                : string.Empty;
            row.Target = "Hedef: " + target + "   Ücret: " + Mathf.RoundToInt(reputation.CalculateReward(reward)) + " kr";
            row.DropLabel = pay > 0
                ? "Burada bırak (%" + _economy.WrongStationPercent + ")  +" + pay + " kr"
                : "Burada bırak  0 kr";
            row.DropConfirmLabel = "Onayla  +" + pay + " kr";
        }

        /// <param name="modules">Satılan vagon türleri; fiyatı olmayanlar atlanır.</param>
        /// <param name="chain">Tren; doluysa kartlar kapanır.</param>
        /// <param name="credits">Oyuncunun kredisi.</param>
        /// <param name="reputation">Fiyatları etkileyen itibar.</param>
        /// <param name="prices">İstasyonun fiyatları.</param>
        public void RefreshCards(
            ModuleDefinition[] modules, ShipChain chain, int credits, ReputationModel reputation, StationPrices prices)
        {
            CardCount = 0;
            for (int i = 0; modules != null && i < modules.Length && i < MaxCards; i++)
            {
                ModuleDefinition definition = modules[i];
                if (definition == null)
                {
                    continue;
                }

                StationServiceStatus status = StationServices.CheckBuyModule(
                    chain, credits, reputation, definition.Kind, out int price, prices);
                if (status == StationServiceStatus.InvalidModule)
                {
                    continue;
                }

                ref WagonCard card = ref _cards[CardCount++];
                card.Definition = definition;
                card.Name = KindLabel(definition.Kind);
                card.Price = status == StationServiceStatus.ChainFull ? price + " kr  (tren dolu)" : price + " kr";
                card.Capacity = CapacityText(
                    definition.Kind, definition.CargoCapacity, definition.FuelCapacity, definition.MaxSpeedBonus,
                    definition.Turret.Ammo);
                card.Description = DescriptionText(definition.Kind);
                card.CanBuy = status == StationServiceStatus.Success;
            }
        }

        /// <summary>Vagonun ne kadar taşıdığı veya ne kazandırdığı.</summary>
        public static string CapacityText(
            ModuleKind kind, int cargoCapacity, float fuelCapacity, float speedBonus,
            int turretAmmo = ShipModuleState.TurretAmmoCapacity) => kind switch
        {
            ModuleKind.BioCargo => "Kapasite: " + cargoCapacity + " birim",
            ModuleKind.Passenger => "Kapasite: " + cargoCapacity + " yolcu",
            ModuleKind.Freight => "Kapasite: " + cargoCapacity + " birim",
            ModuleKind.Turret => "Kapasite: " + turretAmmo + " mermi",
            ModuleKind.FuelCryo => "Kapasite: " + Mathf.RoundToInt(fuelCapacity) + " yakıt",
            ModuleKind.Thruster => "Hız bonusu: +" + Mathf.RoundToInt(speedBonus),
            _ => string.Empty,
        };

        private static string DescriptionText(ModuleKind kind) => kind switch
        {
            ModuleKind.BioCargo => "Biyo yük taşır; yük zamanla bozulur.",
            ModuleKind.Passenger => "İstasyonlar arasında yolcu taşır.",
            ModuleKind.Freight => "Ağır yük ve malzeme taşır.",
            ModuleKind.Turret => "Tehditlere kendiliğinden ateş eder.",
            ModuleKind.FuelCryo => "Depoyu büyütür, komşu biyoyu korur.",
            ModuleKind.Thruster => "Hızı artırır, daha çok yakıt harcar.",
            _ => string.Empty,
        };
    }
}
