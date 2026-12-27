using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Pazar panelinin kararları: hangi vagon yük taşır, teklif alınabilir mi, yükün her birimi ne kazandırır.
    /// Katman: <c>Game.Simulation</c> (saf C#). 0 GC.
    /// </summary>
    public static class MarketRules
    {
        /// <summary>Vagon seçilmediğinde kullanılan kimlik; pazar tüm vagonlara göre gösterilir.</summary>
        public const int AllWagons = -1;

        /// <summary>Pazardan yük alabilen vagon türü ise <c>true</c>. O(1).</summary>
        public static bool CarriesCargo(ModuleKind kind)
            => kind == ModuleKind.BioCargo || kind == ModuleKind.Passenger || kind == ModuleKind.Freight;

        /// <summary>Bağlı vagonu kimliğiyle bulur; kokpit ve <see cref="AllWagons"/> için <c>null</c>. O(n).</summary>
        public static DLNode<ShipModuleState> FindWagon(ShipChain chain, int moduleId)
        {
            if (moduleId == AllWagons || chain == null || chain.Attached.Head == null)
            {
                return null;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == moduleId)
                {
                    return n;
                }
            }

            return null;
        }

        /// <summary>
        /// Teklif şu an alınabilir mi, alınamıyorsa nedeni. Peronda sırası gelmeyen yolcu her zaman bekler. O(n).
        /// </summary>
        /// <param name="chain">Tren; yoksa uygun vagon da yoktur.</param>
        /// <param name="wagon">Seçili vagon; <c>null</c> ise trenin tümüne bakılır.</param>
        /// <param name="offer">Pazardaki teklif.</param>
        /// <param name="platform">Yolcu peronu; yoksa sıra beklenmez.</param>
        public static CargoFit CheckFit(
            ShipChain chain, DLNode<ShipModuleState> wagon, in CargoOffer offer, DockQueue platform)
        {
            if (!GreedyCargoLoader.IsAtFront(in offer, platform))
            {
                return CargoFit.Waiting;
            }

            if (wagon != null)
            {
                return GreedyCargoLoader.CheckWagonFit(in wagon.Value, in offer);
            }

            return chain != null ? GreedyCargoLoader.CheckFit(chain, in offer) : CargoFit.NoWagon;
        }

        /// <summary>
        /// Vagondaki yükün 1 kredilik değerinin, hasar ve itibardan sonra oyuncuya kaç kredi ödeyeceği. O(1).
        /// </summary>
        /// <param name="wagon">Yüklü vagon.</param>
        /// <param name="reputation">Oyuncunun itibarı.</param>
        /// <param name="fullValue">Yükün hasarsız toplam değeri.</param>
        /// <param name="economy">Ödeme oranları.</param>
        public static float GetRewardRate(in ShipModuleState wagon, ReputationModel reputation, out float fullValue, EconomyRules economy = null)
        {
            TripEconomy.EstimateWagon(in wagon, out float current, out fullValue, economy);
            return fullValue > 0f ? reputation.CalculateReward(current) / fullValue : 0f;
        }

        /// <summary>
        /// Şu an alınabilecek ama açık olmayan bir istasyona giden teklif var mı; otomatik yükleme bunları atlar.
        /// O(t × n), 0 GC.
        /// </summary>
        /// <param name="chain">Tren.</param>
        /// <param name="board">Pazardaki teklifler.</param>
        /// <param name="platform">Yolcu peronu; yoksa sıra beklenmez.</param>
        /// <param name="tracks">Kilitli istasyonlar; <c>null</c> ise hepsi açıktır.</param>
        public static bool HasLockedCargo(ShipChain chain, MarketBoard board, DockQueue platform, TrackNetwork tracks)
        {
            for (int i = 0; tracks != null && i < board.Count; i++)
            {
                CargoOffer offer = board[i];
                if (!tracks.IsOpen(offer.DestinationNodeId) && CheckFit(chain, null, in offer, platform) == CargoFit.Ok)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Haritadaki istasyonun adı; yoksa boş yazı. O(1).</summary>
        public static string GetStationName(StarMap map, int nodeId)
            => map.TryGetNode(nodeId, out StarNode node) ? node.Name : string.Empty;
    }
}
