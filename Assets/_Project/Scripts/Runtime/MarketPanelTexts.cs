using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Pazardaki bir teklifin satırı.</summary>
    public struct MarketRow
    {
        public int OfferId;
        public Texture2D Icon;
        public string Name;
        public string Reward;
        public string Target;

        /// <summary>Hedef henüz açılmadı; panel adın altına not düşer.</summary>
        public bool IsTargetLocked;
        public string Mass;
        public string Ratio;
        public string Crisis;
        public string Rarity;
        public string Wagon;
        public string BuyLabel;
        public bool CanBuy;

        /// <summary>Sütundaki yazı; sıra <see cref="MarketPanel"/> başlıklarıyla aynıdır.</summary>
        public readonly string Cell(int column) => column switch
        {
            0 => Name,
            1 => Reward,
            2 => Target,
            3 => Mass,
            4 => Ratio,
            5 => Crisis,
            6 => Rarity,
            _ => Wagon,
        };
    }

    /// <summary>Seçili vagondaki bir yük kalemi.</summary>
    public struct CargoItem
    {
        public Texture2D Icon;
        public string Name;
        public string Reward;
        public string Units;
    }

    /// <summary>
    /// Pazar panelindeki hazır yazılar: vagon şeridi, seçili vagonun yükü, teklifler ve tamir kiti. Hangi vagonun seçili
    /// olduğunu da tutar. Katman: <c>Game.Runtime</c>.
    /// <para>Yenileme O(t × n + k), yalnızca pazar, tren veya seçim değişince çağrılır; okuma O(1), 0 GC.</para>
    /// </summary>
    public sealed class MarketPanelTexts
    {
        private const string LabelKitBuy = "Satın al";
        private const string LabelKitFull = "Dolu";
        private const string LabelKitNoCredit = "Kredi yok";

        private readonly StationMarket _market;
        private readonly OfferLabels _labels;
        private readonly CargoManifest<CargoLabel> _cargo;
        private readonly WagonPanelTexts _wagons;
        private readonly DockQueue _platform;
        private readonly Texture2D[] _silhouettes;
        private readonly MarketRow[] _rows = new MarketRow[StationMarket.MaxOffers];
        private readonly CargoItem[] _items;
        private readonly string[] _stripNumbers = new string[ShipChain.MaxChainLength];
        private readonly string[] _stripLoads = new string[ShipChain.MaxChainLength];
        private readonly EconomyRules _economy;
        private readonly TrackNetwork _tracks;
        private readonly string _vegaHint;
        private readonly string _heliosHint;
        private readonly string _hint;
        private readonly string[] _kitStockTexts;

        /// <param name="market">Bulunulan istasyonun pazarı.</param>
        /// <param name="labels">Tekliflerin adı ve ikonu.</param>
        /// <param name="cargo">Vagonlardaki yük kalemlerinin kaydı.</param>
        /// <param name="maxCargo">Kaydın kapasitesi.</param>
        /// <param name="wagons">Vagon satırları; bu sınıftan önce yenilenir.</param>
        /// <param name="platform">Yolcu peronu; yoksa <c>null</c>.</param>
        /// <param name="silhouettes">Adı bilinmeyen yükün ikonu için vagon siluetleri.</param>
        /// <param name="economy">Tamir kiti fiyatı ve ödeme oranları.</param>
        /// <param name="tracks">Kilitli istasyonlar; <c>null</c> ise hepsi açıktır.</param>
        /// <param name="maxRepairKits">Taşınabilecek en fazla tamir kiti.</param>
        public MarketPanelTexts(
            StationMarket market, OfferLabels labels, CargoManifest<CargoLabel> cargo, int maxCargo, WagonPanelTexts wagons,
            DockQueue platform, Texture2D[] silhouettes, EconomyRules economy = null, TrackNetwork tracks = null,
            int maxRepairKits = ShipChain.MaxRepairKits)
        {
            _kitStockTexts = new string[maxRepairKits + 1];
            _market = market;
            _labels = labels;
            _cargo = cargo;
            _wagons = wagons;
            _platform = platform;
            _silhouettes = silhouettes;
            _economy = economy ?? EconomyRules.Default;
            _tracks = tracks;
            string wrongStation = "%" + _economy.WrongStationPercent + ".";
            string bonus = "+%" + _economy.SpecialtyBonusPercent;
            _vegaHint = "Yük almak bedava. Vega yolcuları " + bonus + " öder; hedef dışı istasyon " + wrongStation;
            _heliosHint = "Yük almak bedava. Helios biyo yükü " + bonus + " öder; hedef dışı istasyon " + wrongStation;
            _hint = "Yük almak bedava. Hedefte tam ücret, başka istasyonda " + wrongStation;
            KitPriceText = _economy.RepairKitPrice + " kr";
            _items = new CargoItem[maxCargo + 1];
            for (int i = 0; i < _kitStockTexts.Length; i++)
            {
                _kitStockTexts[i] = "Stok " + i + "/" + maxRepairKits;
            }

            KitStockText = _kitStockTexts[0];
        }

        public int RowCount { get; private set; }
        public int ItemCount { get; private set; }

        /// <summary>Seçili vagonun kimliği veya <see cref="MarketRules.AllWagons"/>.</summary>
        public int SelectedModuleId { get; private set; } = MarketRules.AllWagons;

        /// <summary>Seçili vagonun <see cref="WagonPanelTexts"/> satırı; seçim yoksa -1.</summary>
        public int SelectedRow { get; private set; } = -1;

        /// <summary>İstasyonun ödeme kuralını anlatan ipucu.</summary>
        public string HintText { get; private set; } = string.Empty;
        public string AllWagonsText { get; private set; } = string.Empty;

        /// <summary>Seçili vagondaki yükün hedefi.</summary>
        public string ItemTarget { get; private set; } = string.Empty;
        public string KitStockText { get; private set; }
        public string KitPriceText { get; }
        public string KitBuyLabel { get; private set; } = LabelKitBuy;
        public bool CanBuyKit { get; private set; }

        public ref readonly MarketRow GetRow(int index) => ref _rows[index];

        public ref readonly CargoItem GetItem(int index) => ref _items[index];

        public string StripNumber(int wagon) => _stripNumbers[wagon];

        public string StripLoad(int wagon) => _stripLoads[wagon];

        /// <summary>Pazarı tek vagona göre süzer; yazılar sonraki <see cref="Refresh"/> ile değişir.</summary>
        public void Select(int moduleId) => SelectedModuleId = moduleId;

        /// <summary>İpucunu istasyona göre değiştirir.</summary>
        public void SetStation(int stationId) => HintText =
            stationId == StationContracts.VegaColony ? _vegaHint
            : stationId == StationContracts.HeliosBioLab ? _heliosHint
            : _hint;

        /// <summary>Tamir kiti satırı.</summary>
        public void RefreshRepairKit(ShipChain chain, int credits)
        {
            int kits = chain != null ? chain.RepairKits : 0;
            StationServiceStatus status = StationServices.CheckBuyRepairKit(
                kits, credits, _economy, _kitStockTexts.Length - 1);
            CanBuyKit = chain != null && status == StationServiceStatus.Success;
            KitStockText = _kitStockTexts[Mathf.Clamp(kits, 0, _kitStockTexts.Length - 1)];
            KitBuyLabel = status == StationServiceStatus.NothingToDo ? LabelKitFull
                : status == StationServiceStatus.InsufficientCredits ? LabelKitNoCredit
                : LabelKitBuy;
        }

        /// <param name="chain">Tren; yoksa yük alınamaz.</param>
        /// <param name="reputation">Teslim ücretini etkileyen itibar.</param>
        /// <param name="map">Hedef istasyonların adı buradan okunur.</param>
        public void Refresh(ShipChain chain, ReputationModel reputation, StarMap map)
        {
            RefreshStrip();
            RefreshItems(chain, reputation, map);
            RefreshRows(chain, map);
        }

        /// <summary>Şerit yazıları ve seçili satır; vagon artık trende değilse TÜMÜ'ye döner. O(n).</summary>
        private void RefreshStrip()
        {
            SelectedRow = -1;
            for (int i = 0; i < _wagons.RowCount; i++)
            {
                ref readonly ShipModuleState state = ref _wagons.GetRow(i).Node.Value;
                _stripNumbers[i] = (i + 1).ToString();
                _stripLoads[i] = MarketRules.CarriesCargo(state.Kind) ? state.CurrentLoad + "/" + state.CargoCapacity
                    : state.Kind == ModuleKind.Turret ? "Taret"
                    : state.Kind == ModuleKind.FuelCryo ? "Kriyo"
                    : "İtici";
                if (state.ModuleId == SelectedModuleId)
                {
                    SelectedRow = i;
                }
            }

            if (SelectedRow < 0)
            {
                SelectedModuleId = MarketRules.AllWagons;
            }

            AllWagonsText = _market.Board.Count + " yük";
        }

        /// <summary>
        /// Seçili vagondaki yük kalemleri; her biri vagonun hasar ve itibar dahil toplam ücretinden kendi payını gösterir.
        /// Adı bilinmeyen kısım tek satırda toplanır. O(k).
        /// </summary>
        private void RefreshItems(ShipChain chain, ReputationModel reputation, StarMap map)
        {
            ItemCount = 0;
            _cargo.Prune(chain);
            if (SelectedRow < 0)
            {
                return;
            }

            ref readonly ShipModuleState state = ref _wagons.GetRow(SelectedRow).Node.Value;
            if (!state.HasPayload || reputation == null)
            {
                return;
            }

            float rate = MarketRules.GetRewardRate(in state, reputation, out float restValue, _economy);
            ItemTarget = state.CargoDestinationId == 0 ? "her istasyon"
                : TargetName(map, state.CargoDestinationId, _tracks);

            int restUnits = state.CurrentLoad;
            for (int i = 0; i < _cargo.Count; i++)
            {
                ref readonly CargoManifestEntry<CargoLabel> entry = ref _cargo[i];
                if (entry.ModuleId != state.ModuleId)
                {
                    continue;
                }

                AddItem(entry.Label.Name, entry.Label.Icon, entry.Value * rate, entry.Volume);
                restValue -= entry.Value;
                restUnits -= entry.Volume;
            }

            if (restUnits > 0)
            {
                int kind = (int)state.Kind;
                AddItem(
                    state.Kind == ModuleKind.Passenger ? "Yolcular" : state.Kind == ModuleKind.BioCargo ? "Biyo yük" : "Karışık yük",
                    kind < _silhouettes.Length ? _silhouettes[kind] : null,
                    Mathf.Max(0f, restValue) * rate,
                    restUnits);
            }
        }

        private void AddItem(string itemName, Texture2D icon, float reward, int units)
        {
            _items[ItemCount++] = new CargoItem
            {
                Name = itemName,
                Icon = icon,
                Reward = Mathf.RoundToInt(reward) + " kr",
                Units = units + " birim",
            };
        }

        /// <summary>Teklif satırları; vagon seçiliyse yalnızca o türün yükleri. O(t × n).</summary>
        private void RefreshRows(ShipChain chain, StarMap map)
        {
            DLNode<ShipModuleState> wagon = SelectedRow >= 0 ? _wagons.GetRow(SelectedRow).Node : null;
            RowCount = 0;
            for (int i = 0; i < _market.Board.Count; i++)
            {
                CargoOffer offer = _market.GetRow(i);
                if (wagon != null && offer.RequiredModuleKind != wagon.Value.Kind)
                {
                    continue;
                }

                CargoFit fit = MarketRules.CheckFit(chain, wagon, in offer, _platform);
                _rows[RowCount++] = new MarketRow
                {
                    OfferId = offer.OfferId,
                    Icon = _labels.IconOf(offer.OfferId),
                    Name = _labels.NameOf(in offer),
                    Reward = Mathf.RoundToInt(offer.Value) + " kr",
                    Target = MarketRules.GetStationName(map, offer.DestinationNodeId),
                    IsTargetLocked = _tracks != null && !_tracks.IsOpen(offer.DestinationNodeId),
                    Mass = offer.Mass.ToString("F1"),
                    Ratio = offer.ValuePerMass.ToString("F0"),
                    Crisis = offer.OfferId == StationMarket.VipOfferId ? string.Empty : CrisisLabel(offer.CrisisTag),
                    Rarity = RarityLabel(offer.Rarity),
                    Wagon = WagonPanelTexts.KindLabel(offer.RequiredModuleKind) + " x" + offer.Volume,
                    CanBuy = fit == CargoFit.Ok,
                    BuyLabel = wagon != null && fit == CargoFit.NoWagon ? "Arızalı" : FitLabel(fit),
                };
            }
        }

        /// <summary>Hedef istasyonun adı; istasyon henüz açılmadıysa yanında "kilitli" yazar.</summary>
        public static string TargetName(StarMap map, int nodeId, TrackNetwork tracks)
        {
            string station = MarketRules.GetStationName(map, nodeId);
            return tracks == null || tracks.IsOpen(nodeId) ? station : station + " (kilitli)";
        }

        /// <summary>Al düğmesinin yazısı; alınamıyorsa nedeni.</summary>
        public static string FitLabel(CargoFit fit) => fit switch
        {
            CargoFit.Ok => "Al",
            CargoFit.NoRoom => "Yer yok",
            CargoFit.OtherDestination => "Hedef farklı",
            CargoFit.Waiting => "Sırada",
            _ => "Vagon yok",
        };

        public static string RarityLabel(CargoRarity rarity) => rarity switch
        {
            CargoRarity.Rare => "Nadir",
            CargoRarity.Uncommon => "Az bulunur",
            _ => "Yaygın",
        };

        public static string CrisisLabel(ColonyCrisisTag tag) => tag switch
        {
            ColonyCrisisTag.OutbreakAlert => "Salgın Uyarısı",
            ColonyCrisisTag.ConstructionDrive => "İnşaat Seferberliği",
            ColonyCrisisTag.FuelShortage => "Yakıt Kıtlığı",
            ColonyCrisisTag.EvacuationOrder => "Tahliye Emri",
            _ => "-",
        };
    }
}
