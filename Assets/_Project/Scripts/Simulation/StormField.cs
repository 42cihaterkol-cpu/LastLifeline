using System;

namespace Game.Simulation
{
    /// <summary>
    /// Güneş fırtınasının rota haritasındaki alanı: yavaşça gezen bir daire. Yeri ve hedefi öyle seçilir ki alan nerede olursa
    /// olsun, değmediği hatlarla açık bütün istasyonlara gidilebilsin; Önerilen Rota'nın her zaman temiz bir yolu kalır.
    /// Katman: <c>Game.Simulation</c> (saf C#). Bütün uzunluklar harita birimidir.
    /// <para>Kurulum O(V²). Hareket O(V²), yeni yer seçimi O(deneme × yol × V²); 0 GC.</para>
    /// </summary>
    public sealed class StormField
    {
        // Değilen hatlar tek sayının bitlerinde tutulur
        private const int MaxLines = 64;

        // Yol bu adımlarla denetlenir; alan bir adımda hatların arasından atlayamaz
        private const float PathStep = 0.25f;
        private const int PlaceTries = 60;
        private const int TargetTries = 12;
        private const float ArriveDistance = 0.01f;

        private readonly StarMap _map;
        private readonly TrackNetwork _tracks;
        private readonly float _radius;
        private readonly float _speed;
        private readonly int[] _from;
        private readonly int[] _to;

        /// <param name="map">İstasyonların yerleri.</param>
        /// <param name="tracks">Kilitli istasyonlar; verilmezse hepsi açıktır.</param>
        /// <param name="radius">Alanın yarıçapı.</param>
        /// <param name="speed">Saniyede aldığı yol.</param>
        /// <exception cref="ArgumentNullException"><paramref name="map"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Yarıçap pozitif değilse veya hız negatifse.</exception>
        /// <exception cref="ArgumentException">Haritada <see cref="MaxLines"/> çiftten çok istasyon çifti varsa.</exception>
        public StormField(StarMap map, TrackNetwork tracks, float radius, float speed)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            if (!(radius > 0f) || !(speed >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Yarıçap pozitif, hız sıfır veya pozitif olmalıdır.");
            }

            int lines = map.NodeCount * (map.NodeCount - 1) / 2;
            if (lines > MaxLines)
            {
                throw new ArgumentException("Harita fırtına alanı için çok büyük.", nameof(map));
            }

            _tracks = tracks;
            _radius = radius;
            _speed = speed;

            // İki yön tek hattır; istasyonlar haritadaki sıralarıyla tutulur
            _from = new int[lines];
            _to = new int[lines];
            for (int i = 0; i < map.EdgeCount; i++)
            {
                RouteEdge edge = map.GetEdgeAt(i);
                int a = Math.Min(map.IndexOfNode(edge.FromNodeId), map.IndexOfNode(edge.ToNodeId));
                int b = Math.Max(map.IndexOfNode(edge.FromNodeId), map.IndexOfNode(edge.ToNodeId));
                if (a != b && !HasLine(a, b))
                {
                    _from[LineCount] = a;
                    _to[LineCount++] = b;
                }
            }
        }

        public float Radius => _radius;

        /// <summary>Alanın ortası; harita X ekseni.</summary>
        public float X { get; private set; }

        /// <summary>Alanın ortası; harita Y ekseni.</summary>
        public float Y { get; private set; }

        /// <summary>Alanın yavaşça gittiği yer.</summary>
        public float TargetX { get; private set; }
        public float TargetY { get; private set; }

        private int LineCount { get; set; }

        /// <summary>Kayıttaki yeri ve hedefi geri yükler. O(1), 0 GC.</summary>
        public void Restore(float x, float y, float targetX, float targetY)
        {
            X = x;
            Y = y;
            TargetX = targetX;
            TargetY = targetY;
        }

        /// <summary>Nokta alanın içinde mi. O(1), 0 GC.</summary>
        public bool Contains(float x, float y)
        {
            float dx = x - X;
            float dy = y - Y;
            return (dx * dx) + (dy * dy) < _radius * _radius;
        }

        /// <summary>İki istasyon arasındaki hat, yönden bağımsız, alana değiyor mu. O(V), 0 GC.</summary>
        public bool TouchesLine(int nodeA, int nodeB)
        {
            int a = _map.IndexOfNode(nodeA);
            int b = _map.IndexOfNode(nodeB);
            return a >= 0 && b >= 0 && a != b && Touches(X, Y, a, b);
        }

        /// <summary>Seferdeki trenin haritadaki yeri alanın içinde mi; istasyondaysa <c>false</c>. O(V), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="voyage"/> null ise.</exception>
        public bool ContainsTrain(Voyage voyage)
        {
            if (voyage == null)
            {
                throw new ArgumentNullException(nameof(voyage));
            }

            if (!voyage.IsActive || !_map.TryGetNode(voyage.OriginNodeId, out StarNode from)
                || !_map.TryGetNode(voyage.DestinationNodeId, out StarNode to))
            {
                return false;
            }

            float done = Math.Clamp(voyage.Progress / voyage.LegLength, 0f, 1f);
            return Contains(from.MapX + ((to.MapX - from.MapX) * done), from.MapY + ((to.MapY - from.MapY) * done));
        }

        /// <summary>Alanın değdiği hatlar, her hat için bir bit; değişince öneriler ve yazılar yenilenir. O(V²), 0 GC.</summary>
        public ulong TouchedLines()
        {
            ulong touched = 0UL;
            for (int l = 0; l < LineCount; l++)
            {
                touched |= Touches(X, Y, _from[l], _to[l]) ? 1UL << l : 0UL;
            }

            return touched;
        }

        /// <summary>Alana en yakın, adı bilinen istasyon. O(V), 0 GC.</summary>
        public int NearestStation()
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < _map.NodeCount; i++)
            {
                StarNode node = _map.GetNodeAt(i);
                float dx = node.MapX - X;
                float dy = node.MapY - Y;
                float distance = (dx * dx) + (dy * dy);
                if (CanVisit(i) && distance < best)
                {
                    best = distance;
                    nearest = node.NodeId;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Alanı bir hattın üstünde yeni bir yere koyar. Yarı yarıya oyuncunun istasyonundan çıkan hatlardan biri seçilir.
        /// </summary>
        /// <param name="rng">Rastgele üreteç; ilerler.</param>
        /// <param name="playerNodeId">Oyuncunun bulunduğu veya gittiği istasyon.</param>
        /// <returns>Temiz yol bırakan yer bulunamadıysa <c>false</c>; o zaman fırtına çıkmaz.</returns>
        public bool TryPlace(ref XorShift32 rng, int playerNodeId)
        {
            int near = rng.NextFloat01() < 0.5f ? _map.IndexOfNode(playerNodeId) : -1;
            for (int i = 0; i < PlaceTries; i++)
            {
                // Oyuncunun hatlarında yer yoksa öbür hatlar da denenir
                if (TryPickPoint(ref rng, i < PlaceTries / 2 ? near : -1, out float x, out float y) && LeavesWayAround(x, y))
                {
                    Restore(x, y, x, y);
                    PickTarget(ref rng);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Alanı hedefine doğru taşır; varınca yeni hedef seçer. O(V²), 0 GC.</summary>
        public void Move(float deltaSeconds, ref XorShift32 rng)
        {
            float dx = TargetX - X;
            float dy = TargetY - Y;
            float distance = MathF.Sqrt((dx * dx) + (dy * dy));
            if (distance <= ArriveDistance)
            {
                PickTarget(ref rng);
                return;
            }

            float share = Math.Min(1f, _speed * deltaSeconds / distance);
            float x = X + (dx * share);
            float y = Y + (dy * share);

            // Yol aralıklı denetlendi; arada kalan dar bir yer temiz yolu kesecekse alan oraya girmez, başka yere döner
            if (LeavesWayAround(x, y))
            {
                X = x;
                Y = y;
            }
            else
            {
                PickTarget(ref rng);
            }
        }

        /// <summary>
        /// Alan bu noktadayken, değmediği hatlarla ziyaret edilebilen bütün istasyonlar birbirine bağlı kalıyor mu. O(V²), 0 GC.
        /// </summary>
        public bool LeavesWayAround(float x, float y)
        {
            uint wanted = 0u;
            uint reached = 0u;
            for (int i = 0; i < _map.NodeCount; i++)
            {
                if (CanVisit(i))
                {
                    reached = reached == 0u ? 1u << i : reached;
                    wanted |= 1u << i;
                }
            }

            uint before;
            do
            {
                before = reached;
                for (int l = 0; l < LineCount; l++)
                {
                    uint ends = (1u << _from[l]) | (1u << _to[l]);
                    if ((reached & ends) != 0u && (reached & ends) != ends && IsOpenLine(_from[l], _to[l])
                        && !Touches(x, y, _from[l], _to[l]))
                    {
                        reached |= ends;
                    }
                }
            }
            while (reached != before);

            return reached == wanted;
        }

        private void PickTarget(ref XorShift32 rng)
        {
            for (int i = 0; i < TargetTries; i++)
            {
                if (TryPickPoint(ref rng, -1, out float x, out float y) && IsPathFree(x, y))
                {
                    TargetX = x;
                    TargetY = y;
                    return;
                }
            }
        }

        private bool IsPathFree(float x, float y)
        {
            float dx = x - X;
            float dy = y - Y;
            int steps = (int)MathF.Ceiling(MathF.Sqrt((dx * dx) + (dy * dy)) / PathStep);
            for (int i = 1; i <= steps; i++)
            {
                float share = (float)i / steps;
                if (!LeavesWayAround(X + (dx * share), Y + (dy * share)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Açık bir hattın orta kısmında, hattın iki yanına biraz kaymış rastgele bir nokta.</summary>
        private bool TryPickPoint(ref XorShift32 rng, int near, out float x, out float y)
        {
            int picked = -1;
            int choices = 0;
            for (int l = 0; l < LineCount; l++)
            {
                if (IsOpenLine(_from[l], _to[l]) && (near < 0 || _from[l] == near || _to[l] == near)
                    && rng.NextFloat01() * ++choices < 1f)
                {
                    picked = l;
                }
            }

            x = 0f;
            y = 0f;
            if (picked < 0)
            {
                return false;
            }

            StarNode a = _map.GetNodeAt(_from[picked]);
            StarNode b = _map.GetNodeAt(_to[picked]);
            float along = rng.NextRange(0.2f, 0.8f);
            float aside = rng.NextRange(-0.9f, 0.9f) * _radius;
            float dx = b.MapX - a.MapX;
            float dy = b.MapY - a.MapY;
            float length = MathF.Max(0.001f, MathF.Sqrt((dx * dx) + (dy * dy)));
            x = a.MapX + (dx * along) - (dy / length * aside);
            y = a.MapY + (dy * along) + (dx / length * aside);
            return true;
        }

        private bool Touches(float x, float y, int a, int b)
        {
            StarNode from = _map.GetNodeAt(a);
            StarNode to = _map.GetNodeAt(b);
            float dx = to.MapX - from.MapX;
            float dy = to.MapY - from.MapY;
            float lengthSq = MathF.Max(1e-6f, (dx * dx) + (dy * dy));
            float along = Math.Clamp((((x - from.MapX) * dx) + ((y - from.MapY) * dy)) / lengthSq, 0f, 1f);
            float gapX = x - (from.MapX + (dx * along));
            float gapY = y - (from.MapY + (dy * along));
            return (gapX * gapX) + (gapY * gapY) < _radius * _radius;
        }

        private bool CanVisit(int index) => _tracks == null || _tracks.CanVisit(_map.GetNodeAt(index).NodeId);

        private bool IsOpenLine(int a, int b)
            => _tracks == null || _tracks.HasLine(_map.GetNodeAt(a).NodeId, _map.GetNodeAt(b).NodeId);

        private bool HasLine(int a, int b)
        {
            for (int i = 0; i < LineCount; i++)
            {
                if (_from[i] == a && _to[i] == b)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
