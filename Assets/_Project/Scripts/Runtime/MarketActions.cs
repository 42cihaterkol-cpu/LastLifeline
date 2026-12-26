using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Pazardaki işlemler: yük alma, otomatik yükleme, yük bırakma ve tamir kiti. Kuralları saf C# sınıfları uygular; burası
    /// çağırır, yüklenenin adını <see cref="Cargo"/> kaydına ekler ve ekranın altında yazacak cümleyi döndürür.
    /// Katman: <c>Game.Runtime</c>. Yalnızca tıklamada çağrılır.
    /// </summary>
    public sealed class MarketActions
    {
        private readonly StationMarket _market;
        private readonly OfferLabels _labels;
        private readonly DockQueue _platform;
        private readonly TrackNetwork _tracks;
        private readonly GreedyCargoLoader _loader = new GreedyCargoLoader(StationMarket.MaxOffers);
        private readonly CargoOffer[] _loadedOffers = new CargoOffer[StationMarket.MaxOffers];
        private readonly CargoLabel[] _loadedLabels = new CargoLabel[StationMarket.MaxOffers];

        /// <param name="market">Bulunulan istasyonun pazarı.</param>
        /// <param name="labels">Tekliflerin adı ve ikonu.</param>
        /// <param name="cargo">Vagonlardaki yük kalemlerinin kaydı.</param>
        /// <param name="platform">Yolcu peronu; yoksa <c>null</c>.</param>
        /// <param name="tracks">Kilitli istasyonlar; <c>null</c> ise hepsi açıktır.</param>
        public MarketActions(
            StationMarket market, OfferLabels labels, CargoManifest<CargoLabel> cargo, DockQueue platform, TrackNetwork tracks = null)
        {
            _market = market;
            _labels = labels;
            Cargo = cargo;
            _platform = platform;
            _tracks = tracks;
        }

        /// <summary>Vagonlardaki yük kalemleri; ad ve ikon yalnızca ekranda göstermek için iliştirilir.</summary>
        public CargoManifest<CargoLabel> Cargo { get; }

        /// <summary>Boş yerlere en kârlı teklifleri yükler; kilitli istasyona gidenleri oyuncuya bırakır. O(t log t + t × n), t = teklif, n = vagon.</summary>
        /// <param name="chain">Tren.</param>
        /// <param name="events">VIP alındıysa haber verilir.</param>
        public string AutoLoad(ShipChain chain, WorldEvents events)
        {
            Cargo.BeginLoading(chain);
            GreedyLoadResult result = _loader.AutoLoad(chain, _market.Board, _loadedOffers, _platform, _tracks);
            Record(chain, Mathf.Min(result.LoadedOfferCount, _loadedOffers.Length), events);
            if (result.LoadedOfferCount == 0 && MarketRules.HasLockedCargo(chain, _market.Board, _platform, _tracks))
            {
                return "Yalnız kilitli istasyonlara giden yük var. İstersen Al düğmesiyle kendin yükle.";
            }

            return result.LoadedOfferCount > 0
                ? "Otomatik yükleme: " + result.LoadedOfferCount + " teklif yüklendi (" + result.TotalLoadedUnits + " birim, "
                    + Mathf.RoundToInt(result.TotalLoadedValue) + " kr teslim ücreti)."
                : "Alınabilecek yük yok: uygun vagon yok, dolu veya başka hedefe yük taşıyor.";
        }

        /// <summary>Tek teklifi seçili vagona, vagon seçilmediyse uygun ilk vagona yükler. O(t + n).</summary>
        /// <param name="chain">Tren.</param>
        /// <param name="offerId">Alınmak istenen teklif.</param>
        /// <param name="wagonId">Seçili vagon veya <see cref="MarketRules.AllWagons"/>.</param>
        /// <param name="map">Hedef istasyonun adı buradan okunur.</param>
        /// <param name="events">VIP alındıysa haber verilir.</param>
        /// <returns>Sonuç cümlesi; teklif artık satışta değilse <c>null</c>.</returns>
        public string LoadOffer(ShipChain chain, int offerId, int wagonId, StarMap map, WorldEvents events)
        {
            if (!_market.Board.TryGetOffer(offerId, out CargoOffer offer))
            {
                return null;
            }

            Cargo.BeginLoading(chain);
            DLNode<ShipModuleState> wagon = MarketRules.FindWagon(chain, wagonId);
            CargoFit fit = wagon != null
                ? GreedyCargoLoader.LoadOfferInto(chain, wagon, _market.Board, offerId, _platform)
                : GreedyCargoLoader.LoadOffer(chain, _market.Board, offerId, _platform);
            if (fit != CargoFit.Ok)
            {
                return MarketPanelTexts.FitLabel(fit) + ": yük alınamadı.";
            }

            _loadedOffers[0] = offer;
            Record(chain, 1, events);
            return _labels.NameOf(in offer) + " yüklendi. Hedef: "
                + MarketPanelTexts.TargetName(map, offer.DestinationNodeId, _tracks) + ".";
        }

        /// <summary>Yükü bulunulan istasyonda bırakır. O(n).</summary>
        /// <param name="chain">Tren.</param>
        /// <param name="wagon">Yükü bırakılacak vagon.</param>
        /// <param name="wallet">Ücretin ekleneceği cüzdan.</param>
        /// <param name="reputation">Ücreti etkileyen itibar.</param>
        /// <param name="stationId">Bulunulan istasyon.</param>
        /// <param name="pay">Ödenen ücret; ödenmediyse 0.</param>
        /// <param name="economy">Ödeme oranları.</param>
        public static string Drop(
            ShipChain chain, DLNode<ShipModuleState> wagon, CreditWallet wallet, ReputationModel reputation, int stationId, out int pay,
            EconomyRules economy = null)
        {
            pay = TripEconomy.DropCargo(chain, wagon, wallet, reputation, stationId, economy);
            return pay > 0 ? "Yük burada bırakıldı: +" + pay + " kr." : "Yük burada bırakıldı, ücret ödenmedi.";
        }

        /// <summary>Bir tamir kiti satın alır. O(1).</summary>
        public static string BuyRepairKit(ShipChain chain, bool isDocked, CreditWallet wallet, EconomyRules economy = null)
        {
            int price = (economy ?? EconomyRules.Default).RepairKitPrice;
            return chain.TryBuyRepairKit(isDocked, wallet, price) switch
            {
                StationServiceStatus.Success => "Tamir Kiti satın alındı (-" + price + " kr). Envanter: "
                    + chain.RepairKits + "/" + chain.KitLimit + ".",
                StationServiceStatus.NothingToDo => "Tamir kiti stoğu dolu (en fazla " + chain.KitLimit + " adet).",
                StationServiceStatus.InsufficientCredits => "Tamir Kiti için yetersiz kredi (" + price + " kr).",
                _ => "Tamir Kiti yalnızca istasyonda satın alınabilir.",
            };
        }

        /// <summary>Yüklenen tekliflerin adını ve ikonunu kayda geçirir. O(k × n).</summary>
        private void Record(ShipChain chain, int count, WorldEvents events)
        {
            bool tookVip = false;
            for (int i = 0; i < count; i++)
            {
                _loadedLabels[i] = new CargoLabel
                {
                    Name = _labels.NameOf(in _loadedOffers[i]),
                    Icon = _labels.IconOf(_loadedOffers[i].OfferId),
                };
                tookVip |= _loadedOffers[i].OfferId == StationMarket.VipOfferId;
            }

            Cargo.EndLoading(chain, _loadedOffers, _loadedLabels, count);
            if (tookVip)
            {
                events.TakeVip();
            }
        }
    }
}
