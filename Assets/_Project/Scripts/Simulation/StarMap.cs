using System;

namespace Game.Simulation
{
    /// <summary>
    /// Yıldız haritasındaki rota hattı türü (Güvenli: uzun/düşük riskli, Kestirme: kısa/yüksek tehlikeli).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum RouteEdgeKind
    {
        Safe = 0,
        Shortcut = 1,
    }

    /// <summary>
    /// Yıldız haritasındaki bir istasyon/sektör düğümü. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct StarNode : IEquatable<StarNode>
    {
        public readonly int NodeId;
        public readonly string Name;
        public readonly float MapX;
        public readonly float MapY;
        public readonly bool HasDerelictSignal;

        public StarNode(int nodeId, string name, float mapX, float mapY, bool hasDerelictSignal = false)
        {
            NodeId = nodeId;
            Name = name ?? string.Empty;
            MapX = mapX;
            MapY = mapY;
            HasDerelictSignal = hasDerelictSignal;
        }

        public bool Equals(StarNode other) => NodeId == other.NodeId;
        public override bool Equals(object obj) => obj is StarNode other && Equals(other);
        public override int GetHashCode() => NodeId;
    }

    /// <summary>
    /// İki istasyon arasındaki yönlü rota hattı. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// <para>Etkin maliyet (<see cref="EffectiveCost"/>) = <c>Distance × HazardFactor</c>.</para>
    /// </summary>
    public readonly struct RouteEdge : IEquatable<RouteEdge>
    {
        public readonly int EdgeId;
        public readonly int FromNodeId;
        public readonly int ToNodeId;
        public readonly RouteEdgeKind Kind;
        public readonly float Distance;
        public readonly float HazardFactor;
        public readonly bool HasDerelictSignal;

        public RouteEdge(
            int edgeId,
            int fromNodeId,
            int toNodeId,
            RouteEdgeKind kind,
            float distance,
            float hazardFactor = 1f,
            bool hasDerelictSignal = false)
        {
            if (distance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(distance), distance, "Hat mesafesi pozitif olmalıdır.");
            }

            if (hazardFactor < 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(hazardFactor), hazardFactor, "Tehlike katsayısı en az 1 olmalıdır.");
            }

            EdgeId = edgeId;
            FromNodeId = fromNodeId;
            ToNodeId = toNodeId;
            Kind = kind;
            Distance = distance;
            HazardFactor = hazardFactor;
            HasDerelictSignal = hasDerelictSignal;
        }

        /// <summary>Mesafe × Tehlike Katsayısı (Sprint 6 Dijkstra kenar maliyeti). O(1).</summary>
        public float EffectiveCost => Distance * HazardFactor;

        public bool Equals(RouteEdge other) => EdgeId == other.EdgeId;
        public override bool Equals(object obj) => obj is RouteEdge other && Equals(other);
        public override int GetHashCode() => EdgeId;
    }

    /// <summary>
    /// İstasyon düğümleri ve güvenli/kestirme hat bağlantılarını tutan saf C# yıldız haritası grafı.
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Hazır koleksiyon kullanmaz; düz diziler üzerinde çalışır. Sorgular 0 GC ile çalışır:
    /// <c>TryGetNode</c> O(V), <c>TryGetEdge</c> / <c>TryFindEdge</c> / <c>GetOutgoingEdges</c> O(E).
    /// </para>
    /// </summary>
    public sealed class StarMap
    {
        private StarNode[] _nodes;
        private int _nodeCount;

        private RouteEdge[] _edges;
        private int _edgeCount;

        public StarMap(int initialNodeCapacity = 16, int initialEdgeCapacity = 32)
        {
            if (initialNodeCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialNodeCapacity));
            }

            if (initialEdgeCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialEdgeCapacity));
            }

            _nodes = initialNodeCapacity == 0 ? Array.Empty<StarNode>() : new StarNode[initialNodeCapacity];
            _edges = initialEdgeCapacity == 0 ? Array.Empty<RouteEdge>() : new RouteEdge[initialEdgeCapacity];
        }

        /// <summary>
        /// Halka haritayı kurar: sırada yan yana olan istasyonlar güvenli hatla, diğerleri kestirmeyle iki yönlü bağlanır.
        /// Mesafe, harita konumları arasındaki uzaklığın <paramref name="unitsPerMapUnit"/> katıdır (yuvarlanır). O(V²·E).
        /// </summary>
        /// <param name="ring">İstasyonlar, halka sırasıyla.</param>
        /// <param name="unitsPerMapUnit">Bir harita biriminin sefer mesafesi.</param>
        /// <param name="shortcutHazard">Kestirme hatların tehlike katsayısı (güvenli hatta 1).</param>
        /// <exception cref="ArgumentNullException"><paramref name="ring"/> null ise.</exception>
        public static StarMap CreateRing(StarNode[] ring, float unitsPerMapUnit, float shortcutHazard)
        {
            if (ring == null)
            {
                throw new ArgumentNullException(nameof(ring));
            }

            int count = ring.Length;
            var map = new StarMap(count, count * Math.Max(0, count - 1));
            for (int i = 0; i < count; i++)
            {
                map.AddNode(in ring[i]);
            }

            for (int from = 0; from < count; from++)
            {
                for (int to = 0; to < count; to++)
                {
                    if (from == to)
                    {
                        continue;
                    }

                    StarNode a = ring[from];
                    StarNode b = ring[to];
                    float dx = a.MapX - b.MapX;
                    float dy = a.MapY - b.MapY;
                    float distance = MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)) * unitsPerMapUnit);
                    int id = (a.NodeId * 100) + (b.NodeId * 10);

                    map.AddEdge(AreRingNeighbours(from, to, count)
                        ? new RouteEdge(id + 1, a.NodeId, b.NodeId, RouteEdgeKind.Safe, distance, 1f)
                        : new RouteEdge(id + 2, a.NodeId, b.NodeId, RouteEdgeKind.Shortcut, distance, shortcutHazard, hasDerelictSignal: true));
                }
            }

            return map;
        }

        /// <summary>Halka sırasındaki iki istasyon (0 tabanlı) yan yana mı. O(1), 0 GC.</summary>
        public static bool AreRingNeighbours(int a, int b, int count)
        {
            int gap = Math.Abs(a - b);
            return gap == 1 || gap == count - 1;
        }

        /// <summary>Haritadaki istasyon sayısı. O(1).</summary>
        public int NodeCount => _nodeCount;

        /// <summary>Haritadaki toplam hat sayısı. O(1).</summary>
        public int EdgeCount => _edgeCount;

        /// <summary>Yeni bir istasyon düğümü ekler. O(V) (tekrar kimlik kontrolü).</summary>
        /// <exception cref="InvalidOperationException">Aynı <c>NodeId</c> zaten mevcutsa.</exception>
        public void AddNode(in StarNode node)
        {
            for (int i = 0; i < _nodeCount; i++)
            {
                if (_nodes[i].NodeId == node.NodeId)
                {
                    throw new InvalidOperationException($"İstasyon kimliği zaten mevcut: {node.NodeId}.");
                }
            }

            if (_nodeCount == _nodes.Length)
            {
                Array.Resize(ref _nodes, _nodes.Length == 0 ? 8 : _nodes.Length * 2);
            }

            _nodes[_nodeCount++] = node;
        }

        /// <summary>İki istasyon arasına yönlü rota hattı ekler. O(V + E).</summary>
        /// <exception cref="InvalidOperationException">Düğümlerden biri haritada yoksa veya <c>EdgeId</c> tekrarlıysa.</exception>
        public void AddEdge(in RouteEdge edge)
        {
            if (!TryGetNode(edge.FromNodeId, out _) || !TryGetNode(edge.ToNodeId, out _))
            {
                throw new InvalidOperationException("Hat eklemek için kaynak ve hedef istasyonlar haritada bulunmalıdır.");
            }

            for (int i = 0; i < _edgeCount; i++)
            {
                if (_edges[i].EdgeId == edge.EdgeId)
                {
                    throw new InvalidOperationException($"Hat kimliği zaten mevcut: {edge.EdgeId}.");
                }
            }

            if (_edgeCount == _edges.Length)
            {
                Array.Resize(ref _edges, _edges.Length == 0 ? 16 : _edges.Length * 2);
            }

            _edges[_edgeCount++] = edge;
        }

        /// <summary>İndekse göre istasyon düğümünü döndürür. O(1).</summary>
        public StarNode GetNodeAt(int index) => _nodes[index];

        /// <summary>İndekse göre rota hattını döndürür. O(1).</summary>
        public RouteEdge GetEdgeAt(int index) => _edges[index];

        /// <summary>İstasyonun harita sırasını döndürür; yoksa <c>-1</c>. O(V), 0 GC.</summary>
        public int IndexOfNode(int nodeId)
        {
            for (int i = 0; i < _nodeCount; i++)
            {
                if (_nodes[i].NodeId == nodeId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Kimliğe göre istasyon arar. O(V), 0 GC.</summary>
        public bool TryGetNode(int nodeId, out StarNode node)
        {
            for (int i = 0; i < _nodeCount; i++)
            {
                if (_nodes[i].NodeId == nodeId)
                {
                    node = _nodes[i];
                    return true;
                }
            }

            node = default;
            return false;
        }

        /// <summary>Kimliğe göre rota hattı arar. O(E), 0 GC.</summary>
        public bool TryGetEdge(int edgeId, out RouteEdge edge)
        {
            for (int i = 0; i < _edgeCount; i++)
            {
                if (_edges[i].EdgeId == edgeId)
                {
                    edge = _edges[i];
                    return true;
                }
            }

            edge = default;
            return false;
        }

        /// <summary>İki istasyon arasındaki belirli türdeki (<c>Safe</c>/<c>Shortcut</c>) hattı bulur. O(E), 0 GC.</summary>
        public bool TryFindEdge(int fromNodeId, int toNodeId, RouteEdgeKind kind, out RouteEdge edge)
        {
            for (int i = 0; i < _edgeCount; i++)
            {
                RouteEdge e = _edges[i];
                if (e.FromNodeId == fromNodeId && e.ToNodeId == toNodeId && e.Kind == kind)
                {
                    edge = e;
                    return true;
                }
            }

            edge = default;
            return false;
        }

        /// <summary>
        /// Aynı istasyon çifti arasındaki alternatif hattı (ör. Güvenli ↔ Kestirme) bulur. O(E), 0 GC.
        /// </summary>
        public bool TryFindAlternateEdge(int fromNodeId, int toNodeId, int currentEdgeId, out RouteEdge alternate)
        {
            for (int i = 0; i < _edgeCount; i++)
            {
                RouteEdge e = _edges[i];
                if (e.FromNodeId == fromNodeId && e.ToNodeId == toNodeId && e.EdgeId != currentEdgeId)
                {
                    alternate = e;
                    return true;
                }
            }

            alternate = default;
            return false;
        }

        /// <summary>Bir istasyondan çıkan tüm hatları önceden ayrılmış <paramref name="buffer"/> dizisine yazar. O(E), 0 GC.</summary>
        public int GetOutgoingEdges(int fromNodeId, RouteEdge[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            int count = 0;
            for (int i = 0; i < _edgeCount && count < buffer.Length; i++)
            {
                if (_edges[i].FromNodeId == fromNodeId)
                {
                    buffer[count++] = _edges[i];
                }
            }

            return count;
        }
    }

    /// <summary>
    /// Oyuncunun yıldız haritasında seçtiği durakları ve güvenli/kestirme hat tercihlerini tutan aktif rota planı.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: <c>AddStop</c> / <c>SetLegEdge</c> O(E) hat doğrulama + O(1) dizi güncelleme;
    /// <c>RemoveLastStop</c> O(1); <c>CalculateTotalDistance</c> / <c>CalculateTotalHazardCost</c> O(L × E).
    /// Kapasite dahilinde 0 GC.
    /// </para>
    /// </summary>
    public sealed class RoutePlan
    {
        private readonly StarMap _map;
        private int[] _stopNodeIds;
        private int _stopCount;

        private int[] _selectedEdgeIds;
        private int _edgeCount;
        private bool _isDocked = true;

        public RoutePlan(StarMap map, int startNodeId, int initialCapacity = 16, bool isDocked = true)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (!map.TryGetNode(startNodeId, out _))
            {
                throw new ArgumentException($"Başlangıç istasyonu haritada bulunamadı: {startNodeId}.", nameof(startNodeId));
            }

            if (initialCapacity < 2)
            {
                initialCapacity = 2;
            }

            _map = map;
            _stopNodeIds = new int[initialCapacity];
            _selectedEdgeIds = new int[initialCapacity - 1];
            _stopNodeIds[0] = startNodeId;
            _stopCount = 1;
            _edgeCount = 0;
            _isDocked = isDocked;
        }

        public StarMap Map => _map;
        public int StartNodeId => _stopNodeIds[0];
        public int CurrentEndNodeId => _stopNodeIds[_stopCount - 1];
        public int StopCount => _stopCount;
        public int EdgeCount => _edgeCount;

        /// <summary>
        /// Mekik güvenli bir istasyonda kenetlenmişse <c>true</c>. Rota düzenleme, ticaret ve vagon dizilimi
        /// yalnızca <c>IsDocked == true</c> iken yapılabilir; sefer sırasında (<c>false</c>) kilitlidir. O(1).
        /// </summary>
        public bool IsDocked => _isDocked;

        /// <summary>İstasyon kenetlenme durumunu günceller. O(1), 0 GC.</summary>
        public void SetDocked(bool docked) => _isDocked = docked;

        /// <summary>Verilen indeksteki durak kimliğini döndürür. O(1).</summary>
        public int GetStopAt(int index)
        {
            if ((uint)index >= (uint)_stopCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _stopNodeIds[index];
        }

        /// <summary>Verilen etap indeksindeki seçili hat kimliğini döndürür. O(1).</summary>
        public int GetEdgeIdAt(int legIndex)
        {
            if ((uint)legIndex >= (uint)_edgeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(legIndex));
            }

            return _selectedEdgeIds[legIndex];
        }

        /// <summary>Mevcut son duraktan çıkan geçerli bir hat üzerinden yeni durak ekler. Yalnızca istasyonda (<see cref="IsDocked"/>) çalışır. O(E), kapasite içinde 0 GC.</summary>
        public void AddStop(int edgeId)
        {
            EnsureDockedForEditing();

            if (!_map.TryGetEdge(edgeId, out RouteEdge edge))
            {
                throw new ArgumentException($"Hat haritada bulunamadı: {edgeId}.", nameof(edgeId));
            }

            if (edge.FromNodeId != CurrentEndNodeId)
            {
                throw new InvalidOperationException(
                    $"Hat ({edge.FromNodeId}->{edge.ToNodeId}) mevcut son durak ({CurrentEndNodeId}) ile uyuşmuyor.");
            }

            if (_stopCount == _stopNodeIds.Length)
            {
                Array.Resize(ref _stopNodeIds, _stopNodeIds.Length * 2);
            }

            if (_edgeCount == _selectedEdgeIds.Length)
            {
                Array.Resize(ref _selectedEdgeIds, _selectedEdgeIds.Length == 0 ? 4 : _selectedEdgeIds.Length * 2);
            }

            _selectedEdgeIds[_edgeCount++] = edgeId;
            _stopNodeIds[_stopCount++] = edge.ToNodeId;
        }

        /// <summary>Rotadaki son durağı ve bağlı hattı çıkarır. Yalnızca istasyonda (<see cref="IsDocked"/>) çalışır. O(1), 0 GC.</summary>
        public bool RemoveLastStop(out int removedEdgeId, out int removedNodeId)
        {
            EnsureDockedForEditing();

            if (_edgeCount == 0)
            {
                removedEdgeId = 0;
                removedNodeId = 0;
                return false;
            }

            _edgeCount--;
            _stopCount--;
            removedEdgeId = _selectedEdgeIds[_edgeCount];
            removedNodeId = _stopNodeIds[_stopCount];
            return true;
        }

        /// <summary>
        /// Belirtilen etaptaki hattı aynı istasyon çiftini bağlayan başka bir hatla (Güvenli ↔ Kestirme) değiştirir.
        /// Yalnızca istasyonda (<see cref="IsDocked"/>) çalışır. O(E), 0 GC.
        /// </summary>
        public void SetLegEdge(int legIndex, int newEdgeId, out int previousEdgeId)
        {
            EnsureDockedForEditing();

            if ((uint)legIndex >= (uint)_edgeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(legIndex));
            }

            if (!_map.TryGetEdge(newEdgeId, out RouteEdge edge))
            {
                throw new ArgumentException($"Hat haritada bulunamadı: {newEdgeId}.", nameof(newEdgeId));
            }

            int expectedFrom = _stopNodeIds[legIndex];
            int expectedTo = _stopNodeIds[legIndex + 1];
            if (edge.FromNodeId != expectedFrom || edge.ToNodeId != expectedTo)
            {
                throw new InvalidOperationException(
                    $"Yeni hat ({edge.FromNodeId}->{edge.ToNodeId}), etap ({expectedFrom}->{expectedTo}) ile uyuşmuyor.");
            }

            previousEdgeId = _selectedEdgeIds[legIndex];
            _selectedEdgeIds[legIndex] = newEdgeId;
        }

        /// <summary>Seçili rotanın toplam fiziksel mesafesini hesaplar. O(L × E), 0 GC.</summary>
        public float CalculateTotalDistance()
        {
            float total = 0f;
            for (int i = 0; i < _edgeCount; i++)
            {
                if (_map.TryGetEdge(_selectedEdgeIds[i], out RouteEdge edge))
                {
                    total += edge.Distance;
                }
            }

            return total;
        }

        /// <summary>Seçili rotanın toplam tehlike ağırlıklı maliyetini (<c>Distance × HazardFactor</c>) hesaplar. O(L × E), 0 GC.</summary>
        public float CalculateTotalHazardCost()
        {
            float total = 0f;
            for (int i = 0; i < _edgeCount; i++)
            {
                if (_map.TryGetEdge(_selectedEdgeIds[i], out RouteEdge edge))
                {
                    total += edge.EffectiveCost;
                }
            }

            return total;
        }

        /// <summary>Mevcut durak kimliklerini önceden ayrılmış diziye kopyalar. O(L), 0 GC.</summary>
        public int CopyStopsTo(int[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            int count = _stopCount < buffer.Length ? _stopCount : buffer.Length;
            Array.Copy(_stopNodeIds, buffer, count);
            return count;
        }

        /// <summary>Mevcut seçili hat kimliklerini önceden ayrılmış diziye kopyalar. O(L), 0 GC.</summary>
        public int CopyEdgesTo(int[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            int count = _edgeCount < buffer.Length ? _edgeCount : buffer.Length;
            Array.Copy(_selectedEdgeIds, buffer, count);
            return count;
        }

        /// <summary>
        /// Seferin ilk etabı tamamlandığında varılan durağı yeni başlangıç yapar, kalan rotayı korur ve kenetlenir.
        /// O(L), 0 GC.
        /// </summary>
        internal void ArriveAtNextStop()
        {
            if (_edgeCount > 0)
            {
                Array.Copy(_stopNodeIds, 1, _stopNodeIds, 0, _stopCount - 1);
                Array.Copy(_selectedEdgeIds, 1, _selectedEdgeIds, 0, _edgeCount - 1);
                _stopCount--;
                _edgeCount--;
            }

            _isDocked = true;
        }

        private void EnsureDockedForEditing()
        {
            if (!_isDocked)
            {
                throw new InvalidOperationException("Sefer sırasında rota düzenlenemez; yalnızca istasyonda (IsDocked) değiştirilebilir.");
            }
        }
    }
}
