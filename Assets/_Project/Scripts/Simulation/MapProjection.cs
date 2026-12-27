using System;

namespace Game.Simulation
{
    /// <summary>
    /// Yıldız haritasını verilen dikdörtgene sığdırır: istasyonların ve seferdeki geminin yeri. Oranlar bozulmaz, harita
    /// ortalanır; X sağa, Z aşağı doğrudur (büyük haritada yukarıdaki istasyon burada da yukarıdadır).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Kurulum O(V) zaman ve alan; sorgular O(V), 0 GC.</para>
    /// </summary>
    public sealed class MapProjection
    {
        private readonly StarMap _map;
        private readonly FlightVector2[] _points;

        /// <param name="map">İstasyon konumları.</param>
        /// <param name="width">Alanın genişliği.</param>
        /// <param name="height">Alanın yüksekliği.</param>
        /// <exception cref="ArgumentNullException"><paramref name="map"/> null ise.</exception>
        /// <exception cref="ArgumentException">Haritada istasyon yoksa.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Alan pozitif değilse.</exception>
        public MapProjection(StarMap map, float width, float height)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            if (map.NodeCount == 0)
            {
                throw new ArgumentException("Haritada istasyon yok.", nameof(map));
            }

            if (!(width > 0f) || !(height > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Harita alanı pozitif olmalıdır.");
            }

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < map.NodeCount; i++)
            {
                StarNode node = map.GetNodeAt(i);
                minX = MathF.Min(minX, node.MapX);
                maxX = MathF.Max(maxX, node.MapX);
                minY = MathF.Min(minY, node.MapY);
                maxY = MathF.Max(maxY, node.MapY);
            }

            // Tek istasyon veya düz bir sıra sıfıra bölmesin
            float spanX = MathF.Max(maxX - minX, 0.001f);
            float spanY = MathF.Max(maxY - minY, 0.001f);
            float scale = MathF.Min(width / spanX, height / spanY);
            float centerX = (minX + maxX) * 0.5f;
            float centerY = (minY + maxY) * 0.5f;

            _points = new FlightVector2[map.NodeCount];
            for (int i = 0; i < _points.Length; i++)
            {
                StarNode node = map.GetNodeAt(i);
                _points[i] = new FlightVector2(
                    (width * 0.5f) + ((node.MapX - centerX) * scale),
                    (height * 0.5f) - ((node.MapY - centerY) * scale));
            }
        }

        /// <summary>İstasyonun alan içindeki yeri (sol üst köşeden). O(V), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">İstasyon haritada yoksa.</exception>
        public FlightVector2 StationPoint(int nodeId)
        {
            int index = _map.IndexOfNode(nodeId);
            return index >= 0
                ? _points[index]
                : throw new ArgumentOutOfRangeException(nameof(nodeId), nodeId, "İstasyon haritada yok.");
        }

        /// <summary>Seferdeki geminin, etapta aldığı yola göre iki istasyon arasındaki yeri. O(V), 0 GC.</summary>
        /// <returns>Sefer yoksa <c>false</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="voyage"/> null ise.</exception>
        public bool TryGetShipPoint(Voyage voyage, out FlightVector2 point)
        {
            if (voyage == null)
            {
                throw new ArgumentNullException(nameof(voyage));
            }

            point = default;
            if (!voyage.IsActive)
            {
                return false;
            }

            point = PointOnLeg(voyage, 0f);
            return true;
        }

        /// <summary>
        /// Trenin yanındaki bir şeyin (enkaz) yeri: etap çizgisinin üstünde, trenin ne kadar ilerisindeyse orada; ekranda
        /// trenin üstündeyse çizginin yukarısında, altındaysa aşağısında. Çizgi hangi yöne giderse gitsin yukarı hep yukarıdır.
        /// O(V), 0 GC.
        /// </summary>
        /// <param name="voyage">Süren sefer.</param>
        /// <param name="ahead">Trenin ne kadar ilerisinde (m).</param>
        /// <param name="isTop">Trenin üst tarafında mı.</param>
        /// <param name="distance">İşaretin çizgiye uzaklığı.</param>
        /// <param name="point">Alan içindeki yeri.</param>
        /// <returns>Sefer yoksa <c>false</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="voyage"/> null ise.</exception>
        public bool TryGetSidePoint(Voyage voyage, float ahead, bool isTop, float distance, out FlightVector2 point)
        {
            if (!TryGetShipPoint(voyage, out point))
            {
                return false;
            }

            FlightVector2 from = StationPoint(voyage.OriginNodeId);
            FlightVector2 to = StationPoint(voyage.DestinationNodeId);
            float dx = to.X - from.X;
            float dz = to.Z - from.Z;
            float length = MathF.Max(0.001f, MathF.Sqrt((dx * dx) + (dz * dz)));

            // Çizgiye dik iki yönden yukarı bakanı; haritada yukarı eksi Z'dir
            float upX = dz / length;
            float upZ = -dx / length;
            if (upZ > 0f)
            {
                upX = -upX;
                upZ = -upZ;
            }

            float side = isTop ? distance : -distance;
            FlightVector2 onLine = PointOnLeg(voyage, ahead);
            point = new FlightVector2(onLine.X + (upX * side), onLine.Z + (upZ * side));
            return true;
        }

        private FlightVector2 PointOnLeg(Voyage voyage, float ahead)
        {
            FlightVector2 from = StationPoint(voyage.OriginNodeId);
            FlightVector2 to = StationPoint(voyage.DestinationNodeId);
            float done = Math.Clamp((voyage.Progress + ahead) / voyage.LegLength, 0f, 1f);
            return new FlightVector2(from.X + ((to.X - from.X) * done), from.Z + ((to.Z - from.Z) * done));
        }
    }
}
