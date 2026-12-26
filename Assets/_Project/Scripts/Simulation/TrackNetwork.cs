using System;

namespace Game.Simulation
{
    /// <summary>Bir istasyonun hat durumu. Katman: <c>Game.Simulation</c>.</summary>
    public enum TrackState
    {
        /// <summary>İstasyon keşfedildi; rota buradan geçebilir.</summary>
        Open = 0,

        /// <summary>Hattı alınmadı; rota buraya gidemez.</summary>
        Locked = 1,

        /// <summary>Hattı alındı ama tren henüz varmadı; yalnızca rotanın son durağı olabilir (keşif seferi).</summary>
        Connected = 2,
    }

    /// <summary>Hat satın alma denemesinin sonucu. Katman: <c>Game.Simulation</c>.</summary>
    public enum TrackPurchaseResult
    {
        /// <summary>Hat alınabilir veya alındı.</summary>
        Success = 0,

        /// <summary>Hat yalnızca istasyondayken alınır.</summary>
        NotDocked = 1,

        /// <summary>İstasyon zaten açık ya da hattı alınmış.</summary>
        NotLocked = 2,

        /// <summary>Güvenli hatla komşu olduğu açık istasyon yok.</summary>
        NoOpenNeighbour = 3,

        /// <summary>Kredi yetmiyor.</summary>
        NotEnoughCredits = 4,
    }

    /// <summary>
    /// Kilitli istasyonlar ve hat satın alma: hat yalnızca açık bir istasyona komşu olan istasyona alınır, ücret alınan hat
    /// sayısıyla artar, istasyon ise trenin ilk varışında açılır. Alınan hat geri verilmez. Katman: <c>Game.Simulation</c>
    /// (saf C#).
    /// <para>
    /// İstasyonlar iki <c>ulong</c> içinde bit olarak tutulur: sorgular O(1), <see cref="Check"/> ve <see cref="TryBuy"/>
    /// O(E); alan O(1), 0 GC.
    /// </para>
    /// </summary>
    public sealed class TrackNetwork
    {
        /// <summary>Verilebilecek en büyük istasyon numarası.</summary>
        public const int MaxStationId = 63;

        private readonly StarMap _map;
        private readonly EconomyRules _economy;
        private ulong _locked;
        private ulong _connected;

        /// <param name="map">Komşulukların okunduğu harita.</param>
        /// <param name="startsLocked">Oyuna kilitli başlayanlar; sırası haritadaki istasyon sırasıdır.</param>
        /// <param name="startNodeId">Oyunun başladığı istasyon; açık olmalıdır.</param>
        /// <param name="economy">Hat ücretleri; verilmezse varsayılanlar.</param>
        /// <exception cref="ArgumentNullException">Harita veya kilit listesi null ise.</exception>
        /// <exception cref="ArgumentException">
        /// Liste istasyon sayısına uymuyorsa, istasyon numarası 1..63 dışındaysa veya başlangıç istasyonu kilitliyse.
        /// </exception>
        public TrackNetwork(StarMap map, bool[] startsLocked, int startNodeId, EconomyRules economy = null)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _economy = economy ?? EconomyRules.Default;
            if (startsLocked == null)
            {
                throw new ArgumentNullException(nameof(startsLocked));
            }

            if (startsLocked.Length != map.NodeCount)
            {
                throw new ArgumentException("Kilit listesi istasyon sayısına uymuyor.", nameof(startsLocked));
            }

            for (int i = 0; i < startsLocked.Length; i++)
            {
                int nodeId = map.GetNodeAt(i).NodeId;
                if (nodeId < 1 || nodeId > MaxStationId)
                {
                    throw new ArgumentException("İstasyon numarası 1 ile 63 arasında olmalıdır.", nameof(map));
                }

                if (startsLocked[i])
                {
                    _locked |= BitOf(nodeId);
                }
            }

            if (!IsOpen(startNodeId))
            {
                throw new ArgumentException("Başlangıç istasyonu kilitli olamaz.", nameof(startsLocked));
            }
        }

        /// <summary>Şimdiye kadar alınan hat sayısı. O(1).</summary>
        public int BoughtCount { get; private set; }

        /// <summary>Sıradaki hattın ücreti (kr). O(1), 0 GC.</summary>
        public int NextPrice => _economy.TrackPrice(BoughtCount);

        /// <summary>İstasyonun hat durumu; haritada olmayan numara açık sayılır. O(1), 0 GC.</summary>
        public TrackState StateOf(int nodeId)
        {
            ulong bit = BitOf(nodeId);
            return (_locked & bit) != 0 ? TrackState.Locked
                : (_connected & bit) != 0 ? TrackState.Connected
                : TrackState.Open;
        }

        /// <summary>Rota bu istasyondan geçebilir mi. O(1), 0 GC.</summary>
        public bool IsOpen(int nodeId) => ((_locked | _connected) & BitOf(nodeId)) == 0;

        /// <summary>Rota bu istasyonda bitebilir mi: açık ya da hattı alınmış olmalıdır. O(1), 0 GC.</summary>
        public bool CanVisit(int nodeId) => (_locked & BitOf(nodeId)) == 0;

        /// <summary>
        /// İki istasyon arasındaki hat döşeli mi: kilitli uca hat yoktur ve en az bir uç keşfedilmiş olmalıdır. O(1), 0 GC.
        /// </summary>
        public bool HasLine(int a, int b) => CanVisit(a) && CanVisit(b) && (IsOpen(a) || IsOpen(b));

        /// <summary>İstasyonun hattı şu an alınabilir mi; hiçbir şey değiştirmez. O(E), 0 GC.</summary>
        /// <param name="nodeId">Hattı istenen istasyon.</param>
        /// <param name="isDocked">Tren istasyonda mı.</param>
        /// <param name="credits">Oyuncunun kredisi.</param>
        public TrackPurchaseResult Check(int nodeId, bool isDocked, int credits)
        {
            if (!isDocked)
            {
                return TrackPurchaseResult.NotDocked;
            }

            if (CanVisit(nodeId))
            {
                return TrackPurchaseResult.NotLocked;
            }

            if (!HasOpenNeighbour(nodeId))
            {
                return TrackPurchaseResult.NoOpenNeighbour;
            }

            return credits < NextPrice ? TrackPurchaseResult.NotEnoughCredits : TrackPurchaseResult.Success;
        }

        /// <summary>
        /// Hattı alır ve ücretini öder; istasyon ilk varışa kadar <see cref="TrackState.Connected"/> kalır. Alınamıyorsa
        /// kredi ve kilit değişmez. O(E), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public TrackPurchaseResult TryBuy(int nodeId, bool isDocked, CreditWallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            TrackPurchaseResult result = Check(nodeId, isDocked, wallet.Balance);
            if (result != TrackPurchaseResult.Success)
            {
                return result;
            }

            wallet.TrySpend(NextPrice);
            BoughtCount++;
            _locked &= ~BitOf(nodeId);
            _connected |= BitOf(nodeId);
            return TrackPurchaseResult.Success;
        }

        /// <summary>Tren istasyona vardı; hattı alınmış istasyon ilk varışta açılır. O(1), 0 GC.</summary>
        /// <returns>İstasyon bu varışla açıldıysa <c>true</c>.</returns>
        public bool Arrive(int nodeId)
        {
            if (StateOf(nodeId) != TrackState.Connected)
            {
                return false;
            }

            _connected &= ~BitOf(nodeId);
            return true;
        }

        private bool HasOpenNeighbour(int nodeId)
        {
            for (int e = 0; e < _map.EdgeCount; e++)
            {
                RouteEdge edge = _map.GetEdgeAt(e);
                if (edge.ToNodeId == nodeId && edge.Kind == RouteEdgeKind.Safe && IsOpen(edge.FromNodeId))
                {
                    return true;
                }
            }

            return false;
        }

        private static ulong BitOf(int nodeId) => nodeId < 1 || nodeId > MaxStationId ? 0UL : 1UL << nodeId;
    }
}
