using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Yalnızca güvenli hatlar üzerinden en kısa yolu bulur (dizi tabanlı Dijkstra). Katman: <c>Game.Simulation</c>.
    /// <para>Zaman O(V² + V·E), alan O(V); diziler kurucuda ayrılır, arama 0 GC.</para>
    /// </summary>
    public sealed class SafePathFinder
    {
        private readonly StarMap _map;
        private readonly TrackNetwork _tracks;
        private readonly float[] _cost;
        private readonly int[] _viaEdgeId;
        private readonly int[] _previous;
        private readonly bool[] _done;

        /// <param name="map">Yolun aranacağı harita.</param>
        /// <param name="tracks">Kilitli istasyonlar; verilmezse bütün istasyonlar açıktır.</param>
        public SafePathFinder(StarMap map, TrackNetwork tracks = null)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _tracks = tracks;
            _cost = new float[map.NodeCount];
            _viaEdgeId = new int[map.NodeCount];
            _previous = new int[map.NodeCount];
            _done = new bool[map.NodeCount];
        }

        /// <summary>
        /// Yolu oluşturan hat kimliklerini sırayla <paramref name="edgeBuffer"/> içine yazar.
        /// Ara duraklar açık istasyonlardır; hedefin hattı alınmış olması yeter. Yol yoksa, başlangıç hedefe eşitse veya
        /// tampon yetmezse 0 döner.
        /// </summary>
        public int Find(int fromNodeId, int toNodeId, int[] edgeBuffer)
        {
            if (edgeBuffer == null)
            {
                throw new ArgumentNullException(nameof(edgeBuffer));
            }

            int count = _cost.Length;
            int from = IndexOf(fromNodeId);
            int to = IndexOf(toNodeId);
            if (from < 0 || to < 0 || from == to)
            {
                return 0;
            }

            for (int i = 0; i < count; i++)
            {
                _cost[i] = float.MaxValue;
                _done[i] = false;
                _previous[i] = -1;
            }

            _cost[from] = 0f;

            for (int step = 0; step < count; step++)
            {
                int current = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!_done[i] && _cost[i] < float.MaxValue && (current < 0 || _cost[i] < _cost[current]))
                    {
                        current = i;
                    }
                }

                if (current < 0 || current == to)
                {
                    break;
                }

                _done[current] = true;
                int currentId = _map.GetNodeAt(current).NodeId;

                for (int e = 0; e < _map.EdgeCount; e++)
                {
                    RouteEdge edge = _map.GetEdgeAt(e);
                    if (edge.FromNodeId != currentId || edge.Kind != RouteEdgeKind.Safe)
                    {
                        continue;
                    }

                    if (_tracks != null && !_tracks.IsOpen(edge.ToNodeId)
                        && (edge.ToNodeId != toNodeId || !_tracks.CanVisit(toNodeId)))
                    {
                        continue;
                    }

                    int next = IndexOf(edge.ToNodeId);
                    float candidate = _cost[current] + edge.Distance;
                    if (candidate < _cost[next])
                    {
                        _cost[next] = candidate;
                        _previous[next] = current;
                        _viaEdgeId[next] = edge.EdgeId;
                    }
                }
            }

            if (_previous[to] < 0)
            {
                return 0;
            }

            int length = 0;
            for (int i = to; i != from; i = _previous[i])
            {
                length++;
            }

            if (length > edgeBuffer.Length)
            {
                return 0;
            }

            int write = length;
            for (int i = to; i != from; i = _previous[i])
            {
                edgeBuffer[--write] = _viaEdgeId[i];
            }

            return length;
        }

        private int IndexOf(int nodeId)
        {
            for (int i = 0; i < _cost.Length; i++)
            {
                if (_map.GetNodeAt(i).NodeId == nodeId)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// Birden çok etabı tek Undo adımında ekler; istenirse önce son durağı çıkarır (hedef değiştirme).
    /// Katman: <c>Game.Simulation</c>. <c>Execute</c> / <c>Undo</c> O(L·E).
    /// </summary>
    public sealed class AddPathCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int[] _edgeIds;
        private readonly bool _replaceLast;
        private int _replacedEdgeId;

        public AddPathCommand(RoutePlan plan, int[] edgeBuffer, int count, bool replaceLast = false)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            if (edgeBuffer == null || count <= 0 || count > edgeBuffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            _edgeIds = new int[count];
            Array.Copy(edgeBuffer, _edgeIds, count);
            _replaceLast = replaceLast;
        }

        public void Execute()
        {
            if (_replaceLast && !_plan.RemoveLastStop(out _replacedEdgeId, out _))
            {
                throw new InvalidOperationException("Değiştirilecek durak yok.");
            }

            for (int i = 0; i < _edgeIds.Length; i++)
            {
                _plan.AddStop(_edgeIds[i]);
            }
        }

        public void Undo()
        {
            for (int i = 0; i < _edgeIds.Length; i++)
            {
                _plan.RemoveLastStop(out _, out _);
            }

            if (_replaceLast)
            {
                _plan.AddStop(_replacedEdgeId);
            }
        }
    }

    /// <summary>Normal gazla (boost'suz) bir mesafenin süre ve yakıt tahmini. Katman: <c>Game.Simulation</c>. O(1), 0 GC.</summary>
    public static class TravelEstimator
    {
        /// <summary>Normal gazla ulaşılan sabit hız (boost'suz). O(1), 0 GC.</summary>
        public static float CruiseSpeed(in ShipFlightSpec spec, float totalMass, float thrustMultiplier, float maxSpeedMultiplier)
        {
            float massScale = totalMass > 0f ? MathF.Min(spec.MaxMassScale, spec.ReferenceMass / totalMass) : 1f;
            float cruise = spec.MaxSpeed * maxSpeedMultiplier;
            return spec.LinearDrag > 0f
                ? MathF.Min(cruise, spec.MainThrust * thrustMultiplier * massScale / spec.LinearDrag)
                : cruise;
        }

        public static float Estimate(
            in ShipFlightSpec spec,
            float distance,
            float totalMass,
            float thrustMultiplier,
            float maxSpeedMultiplier,
            float fuelBurnMultiplier,
            out float seconds)
        {
            float cruise = CruiseSpeed(in spec, totalMass, thrustMultiplier, maxSpeedMultiplier);
            float startupSeconds = spec.LinearDrag > 0f ? 1f / spec.LinearDrag : 0f;

            seconds = distance <= 0f ? 0f : (distance / MathF.Max(0.1f, cruise)) + startupSeconds;
            return seconds * spec.FuelBurnPerSecond * fuelBurnMultiplier;
        }
    }
    /// <summary>
    /// Tüm rotayı tek Undo adımında başka bir rotayla değiştirir. Katman: <c>Game.Simulation</c>. O(L × E).
    /// </summary>
    public sealed class ReplaceRouteCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int[] _newEdgeIds;
        private readonly int[] _oldEdgeIds;

        public ReplaceRouteCommand(RoutePlan plan, int[] edgeBuffer, int count)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            if (edgeBuffer == null || count <= 0 || count > edgeBuffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            _newEdgeIds = new int[count];
            Array.Copy(edgeBuffer, _newEdgeIds, count);
            _oldEdgeIds = new int[plan.EdgeCount];
            plan.CopyEdgesTo(_oldEdgeIds);
        }

        public void Execute() => Apply(_newEdgeIds);

        public void Undo() => Apply(_oldEdgeIds);

        private void Apply(int[] edgeIds)
        {
            while (_plan.RemoveLastStop(out _, out _))
            {
            }

            for (int i = 0; i < edgeIds.Length; i++)
            {
                _plan.AddStop(edgeIds[i]);
            }
        }
    }

    /// <summary>Rota kârı hesabı için trenin o anki süre ve yakıt değerleri. Katman: <c>Game.Simulation</c>. O(1), 0 GC.</summary>
    public readonly struct RouteCostModel
    {
        public readonly float SecondsPerUnit;

        /// <summary>Her kalkışta eklenen hızlanma süresi.</summary>
        public readonly float SecondsPerLeg;

        public readonly float FuelPerSecond;

        /// <summary>Tek etapta harcanabilecek en fazla yakıt.</summary>
        public readonly float TankCapacity;

        /// <summary>Yakıt biriminin kalkış istasyonundaki fiyatı.</summary>
        public readonly float FuelPrice;

        public RouteCostModel(
            float secondsPerUnit, float secondsPerLeg, float fuelPerSecond, float tankCapacity,
            float fuelPrice = StationPriceList.BaseFuelPricePerUnit)
        {
            SecondsPerUnit = secondsPerUnit;
            SecondsPerLeg = secondsPerLeg;
            FuelPerSecond = fuelPerSecond;
            TankCapacity = tankCapacity;
            FuelPrice = fuelPrice;
        }

        public float LegSeconds(float distance) => (distance * SecondsPerUnit) + SecondsPerLeg;

        public float LegFuel(float distance) => LegSeconds(distance) * FuelPerSecond;
    }

    /// <summary>Önerilen bir rotanın özeti. Katman: <c>Game.Simulation</c>. O(1), 0 GC.</summary>
    public readonly struct RouteSuggestion
    {
        public readonly float Income;
        public readonly float FuelCost;
        public readonly float Seconds;
        public readonly int EdgeCount;

        /// <summary>Teslim geliri eksi yakıt bedeli.</summary>
        public float NetProfit => Income - FuelCost;

        public RouteSuggestion(float income, float fuelCost, float seconds, int edgeCount)
        {
            Income = income;
            FuelCost = fuelCost;
            Seconds = seconds;
            EdgeCount = edgeCount;
        }
    }

    /// <summary>
    /// Harita rota hesaplayıcısı. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// <list type="bullet">
    /// <item><see cref="ComputeHops"/>: <see cref="RingQueue{T}"/> ile BFS, O(V + E).</item>
    /// <item><see cref="FindFastestPath"/>: <see cref="MinHeap{TItem, TPriority}"/> ile Dijkstra, O((V + E) log V).
    /// Hat maliyeti <c>Mesafe × Tehlike Katsayısı</c>, fırtınalı hatta bir de fırtına çarpanı; tehlikeli hat daha pahalıdır.</item>
    /// <item><see cref="FindTopRoutes"/>: n aday içinden en kârlı k rota, k boyutlu heap ile O(n log k).</item>
    /// </list>
    /// Alan O(V + E). Diziler kurucuda ayrılır; harita sonradan büyümezse sorgular 0 GC çalışır.
    /// </para>
    /// </summary>
    public sealed class RoutePlanner
    {
        /// <summary>Saklanan en kârlı rota sayısı (k).</summary>
        public const int MaxSuggestions = 5;

        /// <summary>Bir öneride en fazla teslimat durağı; aday sayısını sınırlar.</summary>
        public const int MaxDeliveryStops = 5;

        private const int MaxDestinations = ShipChain.MaxChainLength - 1;

        /// <summary>Kötü rota öndedir: önce düşük kâr, eşitse sonradan bulunan. Böylece heap kökü ilk elenecek rotadır.</summary>
        private readonly struct RouteRank : IComparable<RouteRank>
        {
            public readonly float NetProfit;
            private readonly int _order;

            public RouteRank(float netProfit, int order)
            {
                NetProfit = netProfit;
                _order = order;
            }

            public int CompareTo(RouteRank other)
            {
                int byProfit = NetProfit.CompareTo(other.NetProfit);
                return byProfit != 0 ? byProfit : other._order.CompareTo(_order);
            }
        }

        private readonly StarMap _map;

        // Komşuluk listesi: i düğümünün hatları _outEdges[_outStart[i] .. _outStart[i + 1])
        private int _nodeCount = -1;
        private int _edgeCount = -1;
        private int[] _outStart;
        private int[] _outEdges;
        private int[] _outTarget;
        private int[] _edgeSource;

        private RingQueue<int> _bfsQueue;
        private int[] _hops;
        private MinHeap<int, float> _open;
        private float[] _cost;
        private int[] _viaEdge;

        // Önceden ayrılmış kâr hesabı alanı; 0. satır kalkış istasyonu, diğerleri yük hedefleri
        private int[] _treeEdges;
        private readonly int[] _destinations = new int[MaxDestinations];
        private int _destinationCount;
        private readonly MinHeap<int, RouteRank> _best = new MinHeap<int, RouteRank>(MaxSuggestions);
        private readonly RouteSuggestion[] _slots = new RouteSuggestion[MaxSuggestions];
        private readonly int[] _ranking = new int[MaxSuggestions];
        private int _suggestionCount;
        private int _candidateCount;
        private int[] _slotEdges;
        private int[] _tourEdges;
        private int _maxTourEdges;

        private int _stormFrom;
        private int _stormTo;
        private float _stormFactor = 1f;
        private readonly EconomyRules _economy;
        private readonly TrackNetwork _tracks;

        /// <param name="map">Rotaların aranacağı harita.</param>
        /// <param name="economy">Teslim geliri tahmininde kullanılan oranlar.</param>
        /// <param name="tracks">Kilitli istasyonlar; verilmezse bütün istasyonlar açıktır.</param>
        public RoutePlanner(StarMap map, EconomyRules economy = null, TrackNetwork tracks = null)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _economy = economy ?? EconomyRules.Default;
            _tracks = tracks;
            EnsureIndex();
        }

        /// <summary>
        /// İki istasyon arasındaki hattı (iki yönde) fırtınalı sayar; Dijkstra maliyeti <paramref name="costFactor"/>
        /// ile çarpılır. Aynı anda tek fırtına tutulur. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="costFactor"/> 1'den küçükse.</exception>
        public void SetStorm(int nodeA, int nodeB, float costFactor)
        {
            if (!(costFactor >= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(costFactor), costFactor, "Fırtına çarpanı en az 1 olmalıdır.");
            }

            _stormFrom = nodeA;
            _stormTo = nodeB;
            _stormFactor = costFactor;
        }

        /// <summary>Fırtınayı kaldırır. O(1), 0 GC.</summary>
        public void ClearStorm() => _stormFactor = 1f;

        /// <summary>Son <see cref="FindTopRoutes"/> çağrısında bulunan rota sayısı. O(1).</summary>
        public int SuggestionCount => _suggestionCount;

        /// <summary>Son <see cref="FindTopRoutes"/> çağrısında karşılaştırılan aday rota sayısı. O(1).</summary>
        public int CandidateCount => _candidateCount;

        /// <summary>
        /// Her istasyonun kaç durak uzakta olduğunu BFS ile bulur; sonuç haritadaki istasyon sırasıyla yazılır,
        /// ulaşılamayan <c>-1</c> olur. Kilitli istasyona ulaşılamaz; hattı yeni alınmış istasyonun ötesine geçilmez.
        /// O(V + E), 0 GC.
        /// </summary>
        /// <param name="fromNodeId">Başlangıç istasyonu.</param>
        /// <param name="hopsByIndex">En az istasyon sayısı uzunluğunda dizi.</param>
        /// <param name="safeOnly"><c>true</c> ise yalnızca güvenli hatlar sayılır.</param>
        /// <returns>Başlangıç dahil ulaşılabilen istasyon sayısı.</returns>
        public int ComputeHops(int fromNodeId, int[] hopsByIndex, bool safeOnly = true)
        {
            if (hopsByIndex == null)
            {
                throw new ArgumentNullException(nameof(hopsByIndex));
            }

            EnsureIndex();
            if (hopsByIndex.Length < _nodeCount)
            {
                throw new ArgumentException("Dizi istasyon sayısından kısa.", nameof(hopsByIndex));
            }

            for (int i = 0; i < _nodeCount; i++)
            {
                _hops[i] = -1;
            }

            int reached = 0;
            int from = _map.IndexOfNode(fromNodeId);
            if (from >= 0)
            {
                _bfsQueue.Clear();
                _hops[from] = 0;
                _bfsQueue.Enqueue(from);
                while (_bfsQueue.TryDequeue(out int current))
                {
                    reached++;
                    if (current != from && !IsOpen(current))
                    {
                        continue;
                    }

                    for (int e = _outStart[current]; e < _outStart[current + 1]; e++)
                    {
                        int next = _outTarget[e];
                        if (_hops[next] >= 0 || (safeOnly && _map.GetEdgeAt(_outEdges[e]).Kind != RouteEdgeKind.Safe)
                            || (_tracks != null && !_tracks.CanVisit(_map.GetNodeAt(next).NodeId)))
                        {
                            continue;
                        }

                        _hops[next] = _hops[current] + 1;
                        _bfsQueue.Enqueue(next);
                    }
                }
            }

            Array.Copy(_hops, hopsByIndex, _nodeCount);
            return reached;
        }

        /// <summary>
        /// En düşük maliyetli (<c>Mesafe × Tehlike</c>) yolun hat kimliklerini sırayla yazar. Yol yoksa, başlangıç hedefe
        /// eşitse veya tampon yetmezse <c>0</c> döner. Yalnızca açık istasyonlardan geçer. O((V + E) log V), 0 GC.
        /// </summary>
        /// <param name="fromNodeId">Başlangıç istasyonu.</param>
        /// <param name="toNodeId">Hedef istasyon.</param>
        /// <param name="edgeBuffer">Hat kimliklerinin yazılacağı dizi.</param>
        /// <param name="cost">Yolun toplam maliyeti; yol yoksa <c>0</c>.</param>
        public int FindFastestPath(int fromNodeId, int toNodeId, int[] edgeBuffer, out float cost)
        {
            if (edgeBuffer == null)
            {
                throw new ArgumentNullException(nameof(edgeBuffer));
            }

            cost = 0f;
            EnsureIndex();
            int from = _map.IndexOfNode(fromNodeId);
            int to = _map.IndexOfNode(toNodeId);
            if (from < 0 || to < 0 || from == to)
            {
                return 0;
            }

            RunDijkstra(from, to, default, limitByTank: false);
            if (_viaEdge[to] < 0)
            {
                return 0;
            }

            int length = 0;
            for (int node = to; node != from; node = SourceOf(_viaEdge[node]))
            {
                length++;
            }

            if (length > edgeBuffer.Length)
            {
                return 0;
            }

            int write = length;
            for (int node = to; node != from; node = SourceOf(_viaEdge[node]))
            {
                edgeBuffer[--write] = _map.GetEdgeAt(_viaEdge[node]).EdgeId;
            }

            cost = _cost[to];
            return length;
        }

        /// <summary>
        /// Trendeki yüklerin hedeflerini farklı sıralarla gezen rotaları dener, net kârı (teslim geliri − yakıt bedeli)
        /// en yüksek <see cref="MaxSuggestions"/> tanesini saklar. Duraklar arasında Dijkstra yolu kullanılır; depoya
        /// sığmayan etaplar elenir, yolda bozulacak biyo yük düşük ücretle sayılır. Kâr getirmeyen rota önerilmez.
        /// Açık olmayan istasyona giden yük hesaba katılmaz. Seçim O(n log k); aday sayısı n, D hedef için en fazla D'nin 5'li dizilimleri kadardır. 0 GC.
        /// </summary>
        /// <returns>Bulunan rota sayısı; ayrıntılar <see cref="GetSuggestion"/> ile okunur.</returns>
        public int FindTopRoutes(int fromNodeId, ShipChain chain, ReputationModel reputation, in RouteCostModel costs)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            EnsureIndex();
            _best.Clear();
            _suggestionCount = 0;
            _candidateCount = 0;
            int from = _map.IndexOfNode(fromNodeId);
            if (from < 0)
            {
                return 0;
            }

            CollectDestinations(chain, from);
            for (int row = 0; row <= _destinationCount; row++)
            {
                RunDijkstra(row == 0 ? from : _destinations[row - 1], -1, in costs, limitByTank: true);
                Array.Copy(_viaEdge, 0, _treeEdges, row * _nodeCount, _nodeCount);
            }

            ExtendTour(0, 0, 0, 0, 0f, 0f, 0f, chain, reputation, in costs);

            // Kök en düşük kârlı olduğu için sıralama sondan başa dolar
            _suggestionCount = _best.Count;
            for (int rank = _suggestionCount - 1; rank >= 0; rank--)
            {
                _ranking[rank] = _best.Pop();
            }

            return _suggestionCount;
        }

        /// <summary>
        /// Vagonlar boşken (yük olmadan) yakıt deposuna sığan, en az yakıt harcayan en fazla
        /// <see cref="MaxSuggestions"/> rotayı bulur. Sonuçlar <see cref="GetSuggestion"/> ve
        /// <see cref="CopySuggestionEdges"/> ile okunur. O((V + E) log V + V · L), 0 GC.
        /// </summary>
        public int FindEmptyTrainRoutes(int fromNodeId, ReputationModel reputation, in RouteCostModel costs)
        {
            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            EnsureIndex();
            _best.Clear();
            _suggestionCount = 0;
            _candidateCount = 0;
            int from = _map.IndexOfNode(fromNodeId);
            if (from < 0)
            {
                return 0;
            }

            RunDijkstra(from, -1, in costs, limitByTank: true);

            for (int target = 0; target < _nodeCount; target++)
            {
                if (target == from || _viaEdge[target] < 0)
                {
                    continue;
                }

                int length = 0;
                for (int node = target; _viaEdge[node] >= 0; node = SourceOf(_viaEdge[node]))
                {
                    length++;
                }

                if (length == 0 || length > _maxTourEdges)
                {
                    continue;
                }

                float seconds = 0f;
                float fuel = 0f;
                int write = length;
                for (int node = target; _viaEdge[node] >= 0; node = SourceOf(_viaEdge[node]))
                {
                    int edgeIndex = _viaEdge[node];
                    _tourEdges[--write] = edgeIndex;
                    float distance = _map.GetEdgeAt(edgeIndex).Distance;
                    seconds += costs.LegSeconds(distance);
                    fuel += costs.LegFuel(distance);
                }

                float fuelCost = reputation.CalculatePrice(fuel * costs.FuelPrice);
                OfferCheapest(new RouteSuggestion(0f, fuelCost, seconds, length));
            }

            _suggestionCount = _best.Count;
            for (int rank = _suggestionCount - 1; rank >= 0; rank--)
            {
                _ranking[rank] = _best.Pop();
            }

            return _suggestionCount;
        }

        /// <summary>Kâr sırasındaki (0 = en kârlı) öneriyi döndürür. O(1), 0 GC.</summary>
        public RouteSuggestion GetSuggestion(int rank) => _slots[SlotAt(rank)];

        /// <summary>Önerinin hat kimliklerini sırayla kopyalar; tampon yetmezse <c>0</c> döner. O(L), 0 GC.</summary>
        public int CopySuggestionEdges(int rank, int[] edgeBuffer)
        {
            if (edgeBuffer == null)
            {
                throw new ArgumentNullException(nameof(edgeBuffer));
            }

            int slot = SlotAt(rank);
            int count = _slots[slot].EdgeCount;
            if (count > edgeBuffer.Length)
            {
                return 0;
            }

            for (int i = 0; i < count; i++)
            {
                edgeBuffer[i] = _map.GetEdgeAt(_slotEdges[(slot * _maxTourEdges) + i]).EdgeId;
            }

            return count;
        }

        private int SlotAt(int rank)
        {
            if ((uint)rank >= (uint)_suggestionCount)
            {
                throw new ArgumentOutOfRangeException(nameof(rank));
            }

            return _ranking[rank];
        }

        /// <summary>Yüklerin farklı hedeflerini toplar. O(W × D), 0 GC.</summary>
        private void CollectDestinations(ShipChain chain, int from)
        {
            _destinationCount = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (!n.Value.HasPayload || n.Value.CargoDestinationId == 0)
                {
                    continue;
                }

                int node = _map.IndexOfNode(n.Value.CargoDestinationId);
                if (node >= 0 && node != from && IsOpen(node) && DestinationAt(node) < 0 && _destinationCount < MaxDestinations)
                {
                    _destinations[_destinationCount++] = node;
                }
            }
        }

        private int DestinationAt(int node)
        {
            for (int i = 0; i < _destinationCount; i++)
            {
                if (_destinations[i] == node)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Tura gezilmemiş her hedefi ekleyip aday üretir. <paramref name="row"/>: bulunulan yerin yol tablosu satırı.</summary>
        private void ExtendTour(
            int row, int visitedMask, int stops, int edgeCount, float income, float fuel, float seconds,
            ShipChain chain, ReputationModel reputation, in RouteCostModel costs)
        {
            for (int d = 0; d < _destinationCount; d++)
            {
                int bit = 1 << d;
                if ((visitedMask & bit) != 0
                    || !TryAppendPath(row, d, visitedMask, edgeCount, in costs,
                        out int newEdgeCount, out float legSeconds, out float legFuel))
                {
                    continue;
                }

                float newSeconds = seconds + legSeconds;
                float newFuel = fuel + legFuel;
                float newIncome = income + reputation.CalculateReward(IncomeAt(chain, _destinations[d], newSeconds));
                Offer(new RouteSuggestion(
                    newIncome, reputation.CalculatePrice(newFuel * costs.FuelPrice), newSeconds, newEdgeCount));

                if (stops + 1 < MaxDeliveryStops)
                {
                    ExtendTour(d + 1, visitedMask | bit, stops + 1, newEdgeCount, newIncome, newFuel, newSeconds,
                        chain, reputation, in costs);
                }
            }
        }

        /// <summary>
        /// Hedefe giden yolu tura ekler. Yol başka bir teslimat durağından geçiyorsa eklemez: o rota, ara durak
        /// ayrı sayılarak zaten denenir. O(L × D), 0 GC.
        /// </summary>
        private bool TryAppendPath(
            int row, int destination, int visitedMask, int edgeCount, in RouteCostModel costs,
            out int newEdgeCount, out float seconds, out float fuel)
        {
            newEdgeCount = edgeCount;
            seconds = 0f;
            fuel = 0f;
            int target = _destinations[destination];
            int offset = row * _nodeCount;
            if (_treeEdges[offset + target] < 0)
            {
                return false;
            }

            int length = 0;
            for (int node = target; _treeEdges[offset + node] >= 0; node = SourceOf(_treeEdges[offset + node]))
            {
                int middle = node == target ? -1 : DestinationAt(node);
                if (middle >= 0 && (visitedMask & (1 << middle)) == 0)
                {
                    return false;
                }

                length++;
            }

            newEdgeCount = edgeCount + length;
            int write = newEdgeCount;
            for (int node = target; _treeEdges[offset + node] >= 0; node = SourceOf(_treeEdges[offset + node]))
            {
                int edgeIndex = _treeEdges[offset + node];
                _tourEdges[--write] = edgeIndex;
                float distance = _map.GetEdgeAt(edgeIndex).Distance;
                seconds += costs.LegSeconds(distance);
                fuel += costs.LegFuel(distance);
            }

            return true;
        }

        /// <summary>İstasyona <paramref name="seconds"/> sonra varınca ödenecek, itibarsız teslim geliri. O(W), 0 GC.</summary>
        private float IncomeAt(ShipChain chain, int node, float seconds)
        {
            int nodeId = _map.GetNodeAt(node).NodeId;
            float total = 0f;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (!n.Value.HasPayload || n.Value.CargoDestinationId != nodeId)
                {
                    continue;
                }

                TripEconomy.EstimateWagon(in n.Value, out float current, out _, _economy);
                if (n.Value.HasDecayTimer && !n.Value.IsSpoiled)
                {
                    float rate = n.Value.HealthStage == ModuleHealthStage.Malfunctioning
                        ? chain.FaultyDecayRate
                        : chain.GetBioCargoDecayRateMultiplier(n);
                    if (n.Value.RemainingDecaySeconds <= seconds * rate)
                    {
                        current *= _economy.SpoiledValueFactor;
                    }
                }

                total += current;
            }

            return total;
        }

        /// <summary>Adayı en iyi k arasına almayı dener. O(log k + L), 0 GC.</summary>
        private void Offer(in RouteSuggestion candidate)
        {
            var rank = new RouteRank(candidate.NetProfit, _candidateCount++);
            if (candidate.NetProfit <= 0f)
            {
                return;
            }

            PushCandidate(in candidate, in rank);
        }

        /// <summary>Yüksüz seferde en az yakıt bedelli en iyi k adayı tutar. O(log k + L), 0 GC.</summary>
        private void OfferCheapest(in RouteSuggestion candidate)
        {
            var rank = new RouteRank(candidate.NetProfit, _candidateCount++);
            PushCandidate(in candidate, in rank);
        }

        private void PushCandidate(in RouteSuggestion candidate, in RouteRank rank)
        {
            int slot = _best.Count;
            if (slot == MaxSuggestions)
            {
                _best.TryPeek(out slot, out RouteRank worst);
                if (rank.CompareTo(worst) <= 0)
                {
                    return;
                }

                _best.Pop();
            }

            _slots[slot] = candidate;
            Array.Copy(_tourEdges, 0, _slotEdges, slot * _maxTourEdges, candidate.EdgeCount);
            _best.Push(slot, rank);
        }

        /// <summary>
        /// Dijkstra. Sonuç <c>_cost</c> ve <c>_viaEdge</c> içindedir; <paramref name="to"/> negatifse tüm harita taranır.
        /// O((V + E) log V), 0 GC.
        /// </summary>
        private void RunDijkstra(int from, int to, in RouteCostModel costs, bool limitByTank)
        {
            for (int i = 0; i < _nodeCount; i++)
            {
                _cost[i] = float.MaxValue;
                _viaEdge[i] = -1;
            }

            _open.Clear();
            _cost[from] = 0f;
            _open.Push(from, 0f);

            while (_open.TryPop(out int current, out _))
            {
                if (current == to)
                {
                    return;
                }

                for (int e = _outStart[current]; e < _outStart[current + 1]; e++)
                {
                    RouteEdge edge = _map.GetEdgeAt(_outEdges[e]);
                    int next = _outTarget[e];
                    float candidate = _cost[current] + CostOf(in edge);
                    if (candidate >= _cost[next]
                        || !IsOpen(next)
                        || (limitByTank && costs.LegFuel(edge.Distance) > costs.TankCapacity))
                    {
                        continue;
                    }

                    _cost[next] = candidate;
                    _viaEdge[next] = _outEdges[e];
                    if (!_open.TryUpdatePriority(next, candidate))
                    {
                        _open.Push(next, candidate);
                    }
                }
            }
        }

        private float CostOf(in RouteEdge edge)
        {
            bool stormy = (edge.FromNodeId == _stormFrom && edge.ToNodeId == _stormTo)
                || (edge.FromNodeId == _stormTo && edge.ToNodeId == _stormFrom);
            return stormy ? edge.EffectiveCost * _stormFactor : edge.EffectiveCost;
        }

        /// <summary>Haritada <paramref name="node"/> sırasındaki istasyon açık mı. O(1), 0 GC.</summary>
        private bool IsOpen(int node) => _tracks == null || _tracks.IsOpen(_map.GetNodeAt(node).NodeId);

        /// <summary>Trende açık bir istasyona giden yük var mı; kilit kuralı yoksa hep <c>true</c>. O(W), 0 GC.</summary>
        internal bool HasOpenDestination(ShipChain chain)
        {
            if (_tracks == null)
            {
                return true;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.HasPayload && n.Value.CargoDestinationId != 0 && _tracks.IsOpen(n.Value.CargoDestinationId))
                {
                    return true;
                }
            }

            return false;
        }

        private int SourceOf(int edgeIndex) => _edgeSource[edgeIndex];

        /// <summary>Komşuluk listesini ve çalışma dizilerini kurar; yalnızca harita büyüdüyse yeniden ayırır. O(V × E).</summary>
        private void EnsureIndex()
        {
            if (_nodeCount == _map.NodeCount && _edgeCount == _map.EdgeCount)
            {
                return;
            }

            _nodeCount = _map.NodeCount;
            _edgeCount = _map.EdgeCount;
            _outStart = new int[_nodeCount + 1];
            _outEdges = new int[_edgeCount];
            _outTarget = new int[_edgeCount];
            _edgeSource = new int[_edgeCount];

            for (int e = 0; e < _edgeCount; e++)
            {
                _edgeSource[e] = _map.IndexOfNode(_map.GetEdgeAt(e).FromNodeId);
                _outStart[_edgeSource[e] + 1]++;
            }

            for (int i = 0; i < _nodeCount; i++)
            {
                _outStart[i + 1] += _outStart[i];
            }

            var next = new int[_nodeCount];
            Array.Copy(_outStart, next, _nodeCount);
            for (int e = 0; e < _edgeCount; e++)
            {
                int write = next[_edgeSource[e]]++;
                _outEdges[write] = e;
                _outTarget[write] = _map.IndexOfNode(_map.GetEdgeAt(e).ToNodeId);
            }

            _bfsQueue = new RingQueue<int>(_nodeCount);
            _hops = new int[_nodeCount];
            _open = new MinHeap<int, float>(_nodeCount);
            _cost = new float[_nodeCount];
            _viaEdge = new int[_nodeCount];
            _treeEdges = new int[(MaxDestinations + 1) * _nodeCount];
            _maxTourEdges = MaxDeliveryStops * _nodeCount;
            _tourEdges = new int[_maxTourEdges];
            _slotEdges = new int[MaxSuggestions * _maxTourEdges];
        }
    }
}
