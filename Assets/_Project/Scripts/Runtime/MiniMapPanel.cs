using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Yoldayken sol üstte duran mini harita: istasyonlar, döşeli hatlar, seçili rota ve geminin anlık yeri. Yerleri
    /// <see cref="MapProjection"/>, kilitleri <see cref="TrackNetwork"/> bilir; burası yalnızca çizer, tıklanmaz.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>Yazılar ve çizgi yerleri kurucuda hazırlanır; çizim O(V² + rota), 0 GC.</para>
    /// </summary>
    public sealed class MiniMapPanel
    {
        public const float Width = 220f;
        public const float Height = 168f;

        /// <summary>Haritayla altındaki şeritler ve yanındaki çubuk arasındaki boşluk.</summary>
        public const float Gap = 8f;

        private const float Left = 10f;
        private const float Top = 8f;
        private const float Border = 2f;
        private const float SideMargin = 26f;
        private const float TopMargin = 28f;
        private const float BottomMargin = 28f;
        private const float NameWidth = 70f;
        private const float NameHeight = 14f;
        private const int StarCount = 26;
        private const int Dashes = 9;
        private const float WreckDistance = 13f;
        private const string UnknownLabel = "?";

        public static readonly Color Background = new Color(0.03f, 0.05f, 0.11f, 0.94f);
        public static readonly Color SafeLine = new Color(0.25f, 0.82f, 0.88f, 0.45f);
        public static readonly Color ShortcutLine = new Color(0.25f, 0.82f, 0.88f, 0.28f);
        public static readonly Color RouteLine = new Color(0.45f, 0.95f, 1f, 1f);
        public static readonly Color WreckMark = new Color(0.93f, 0.96f, 1f, 1f);
        private static readonly Color Star = new Color(0.80f, 0.93f, 1f, 0.35f);

        private readonly RoutePlan _plan;
        private readonly TrackNetwork _tracks;
        private readonly Voyage _voyage;
        private readonly MapProjection _projection;

        // Dizinler istasyonun harita sırasıdır
        private readonly int[] _nodeIds;
        private readonly Vector2[] _points;
        private readonly string[] _names;
        private readonly Rect[] _stars = new Rect[StarCount];
        private GUIStyle _nameStyle;
        private GUIStyle _unknownStyle;

        public MiniMapPanel(StarMap map, RoutePlan plan, TrackNetwork tracks, Voyage voyage)
        {
            _plan = plan;
            _tracks = tracks;
            _voyage = voyage;
            _projection = new MapProjection(map, Width - (2f * SideMargin), Height - TopMargin - BottomMargin);
            _nodeIds = new int[map.NodeCount];
            _points = new Vector2[map.NodeCount];
            _names = new string[map.NodeCount];
            for (int i = 0; i < _nodeIds.Length; i++)
            {
                StarNode node = map.GetNodeAt(i);
                _nodeIds[i] = node.NodeId;
                _points[i] = ToPanel(_projection.StationPoint(node.NodeId));
                _names[i] = ShortName(node.Name);
            }

            var rng = new XorShift32(19u);
            for (int i = 0; i < _stars.Length; i++)
            {
                float size = rng.NextFloat01() < 0.25f ? 2f : 1f;
                _stars[i] = new Rect(rng.NextRange(6f, Width - 8f), rng.NextRange(6f, Height - 8f), size, size);
            }
        }

        /// <summary>Yalnızca yolda ve üstte başka ekran yokken görünür.</summary>
        public static bool IsShownOn(GameScreen screen, bool docked, bool gameOver)
            => screen == GameScreen.FlightHud && !docked && !gameOver;

        /// <summary>
        /// Haritanın yeri: sol üst köşe. Vagon çubuğu buraya kadar uzarsa çubuğun, dar ekranda kırmızı uyarıların altına iner.
        /// O(1), 0 GC.
        /// </summary>
        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="barLeft">Vagon çubuğunun sol kenarı.</param>
        /// <param name="barBottom">Vagon çubuğunun alt kenarı.</param>
        /// <param name="alertBottom">Son kırmızı uyarının alt kenarı.</param>
        public static Rect Place(float screenWidth, float barLeft, float barBottom, float alertBottom)
        {
            const float Right = Left + Width + Gap;
            float y = barLeft < Right ? barBottom + Gap : Top;
            if ((screenWidth - AlertBanners.Width) * 0.5f < Right)
            {
                y = Mathf.Max(y, alertBottom + Gap);
            }

            return new Rect(Left, y, Width, Height);
        }

        /// <summary>Haritaya binen bir yazının yeni üst kenarı: altına kayar; binmiyorsa yeri değişmez. O(1), 0 GC.</summary>
        public static float KeepClear(Rect label, Rect map)
        {
            bool overlaps = label.x < map.xMax && label.xMax > map.x && label.y < map.yMax && label.yMax > map.y;
            return overlaps ? map.yMax + 2f : label.y;
        }

        /// <summary>İstasyonun kısa adı; kilitliyse büyük haritadaki gibi <c>?</c>. O(V), 0 GC.</summary>
        public string LabelOf(int nodeId) => _tracks.CanVisit(nodeId) ? _names[System.Array.IndexOf(_nodeIds, nodeId)] : UnknownLabel;

        /// <summary>Geminin panel içindeki yeri; sefer yoksa <c>false</c>. O(V), 0 GC.</summary>
        public bool TryGetShip(out Vector2 point)
        {
            bool found = _projection.TryGetShipPoint(_voyage, out FlightVector2 ship);
            point = found ? ToPanel(ship) : default;
            return found;
        }

        /// <summary>Yan şeritteki enkazın panel içindeki yeri; sefer veya enkaz yoksa <c>false</c>. O(V + S), 0 GC.</summary>
        public bool TryGetWreck(ShipChain chain, out Vector2 point)
        {
            point = default;
            if (chain == null || !chain.TryGetWreckPlace(out float ahead, out bool isTop)
                || !_projection.TryGetSidePoint(_voyage, ahead, isTop, WreckDistance, out FlightVector2 wreck))
            {
                return false;
            }

            point = ToPanel(wreck);
            return true;
        }

        /// <summary>Yazı stilini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle text)
        {
            _nameStyle = new GUIStyle(text) { fontSize = 10, alignment = TextAnchor.MiddleCenter };
            _unknownStyle = new GUIStyle(_nameStyle) { fontSize = 20, fontStyle = FontStyle.Bold };
        }

        /// <param name="panel">Haritanın yeri.</param>
        /// <param name="chain">Yan şeritteki enkaz buradan okunur.</param>
        public void Draw(Rect panel, ShipChain chain)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Fill(panel, Turquoise);
            Fill(new Rect(panel.x + Border, panel.y + Border, panel.width - (2f * Border), panel.height - (2f * Border)), Background);
            for (int i = 0; i < _stars.Length; i++)
            {
                Fill(new Rect(panel.x + _stars[i].x, panel.y + _stars[i].y, _stars[i].width, _stars[i].height), Star);
            }

            var origin = new Vector2(panel.x, panel.y);
            DrawLines(origin);
            DrawRoute(origin);
            DrawStations(origin);
            DrawWreck(origin, chain);
            DrawShip(origin);
        }

        private void DrawLines(Vector2 origin)
        {
            for (int a = 0; a < _nodeIds.Length; a++)
            {
                for (int b = a + 1; b < _nodeIds.Length; b++)
                {
                    if (!_tracks.HasLine(_nodeIds[a], _nodeIds[b]))
                    {
                        continue;
                    }

                    if (StarMap.AreRingNeighbours(a, b, _nodeIds.Length))
                    {
                        DrawLine(origin + _points[a], origin + _points[b], 1.5f, SafeLine);
                    }
                    else
                    {
                        DrawDashes(origin + _points[a], origin + _points[b]);
                    }
                }
            }
        }

        private void DrawRoute(Vector2 origin)
        {
            for (int i = 1; i < _plan.StopCount; i++)
            {
                DrawLine(origin + PointOf(_plan.GetStopAt(i - 1)), origin + PointOf(_plan.GetStopAt(i)), 3f, RouteLine);
            }
        }

        private void DrawStations(Vector2 origin)
        {
            int destination = _voyage.IsActive ? _voyage.DestinationNodeId : 0;
            for (int i = 0; i < _points.Length; i++)
            {
                Vector2 point = origin + _points[i];
                if (!_tracks.CanVisit(_nodeIds[i]))
                {
                    Text(Square(point, 26f), UnknownLabel, _unknownStyle, Muted);
                    continue;
                }

                bool isTarget = _nodeIds[i] == destination;
                Fill(Square(point, isTarget ? 12f : 9f), isTarget ? RouteLine : Turquoise);
                Fill(Square(point, isTarget ? 8f : 5f), Background);
                Fill(Square(point, 3f), OffWhite);

                // Üst yarıdaki adlar yukarıda, alttakiler aşağıda durur: çizgiler adların üstünden daha az geçer
                float nameY = _points[i].y < Height * 0.5f ? point.y - NameHeight - 7f : point.y + 7f;
                Text(new Rect(point.x - (NameWidth * 0.5f), nameY, NameWidth, NameHeight), _names[i], _nameStyle,
                    isTarget ? OffWhite : Muted);
            }
        }

        /// <summary>Enkaz: içi boş küçük beyaz kare, trenin hangi yanındaysa o yanda.</summary>
        private void DrawWreck(Vector2 origin, ShipChain chain)
        {
            if (TryGetWreck(chain, out Vector2 wreck))
            {
                Fill(Square(origin + wreck, 11f), Background);
                Fill(Square(origin + wreck, 8f), WreckMark);
                Fill(Square(origin + wreck, 4f), Background);
            }
        }

        /// <summary>Gemi: köşesi üstünde duran beyaz kare, çevresinde lacivert boşluk.</summary>
        private void DrawShip(Vector2 origin)
        {
            if (!TryGetShip(out Vector2 ship))
            {
                return;
            }

            Matrix4x4 old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(origin.x + ship.x, origin.y + ship.y, 0f), Quaternion.Euler(0f, 0f, 45f), Vector3.one);
            Fill(Square(default, 13f), Background);
            Fill(Square(default, 11f), Turquoise);
            Fill(Square(default, 8f), OffWhite);
            GUI.matrix = old;
        }

        private Vector2 PointOf(int nodeId) => ToPanel(_projection.StationPoint(nodeId));

        private static void DrawLine(Vector2 from, Vector2 to, float thickness, Color color)
        {
            Matrix4x4 old = Turn(from, to, out float length);
            Fill(new Rect(0f, -thickness * 0.5f, length, thickness), color);
            GUI.matrix = old;
        }

        private static void DrawDashes(Vector2 from, Vector2 to)
        {
            Matrix4x4 old = Turn(from, to, out float length);
            float step = length / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                Fill(new Rect((i + 0.25f) * step, -0.75f, step * 0.5f, 1.5f), ShortcutLine);
            }

            GUI.matrix = old;
        }

        /// <summary>Çizimi, <paramref name="from"/> sıfır noktası ve <paramref name="to"/> sağ yönü olacak biçimde döndürür.</summary>
        /// <returns>Çizimden sonra geri yüklenecek eski ayar.</returns>
        private static Matrix4x4 Turn(Vector2 from, Vector2 to, out float length)
        {
            float dx = to.x - from.x;
            float dy = to.y - from.y;
            length = Mathf.Sqrt((dx * dx) + (dy * dy));
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(
                new Vector3(from.x, from.y, 0f), Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg), Vector3.one);
            return old;
        }

        private static Vector2 ToPanel(FlightVector2 point) => new Vector2(SideMargin + point.X, TopMargin + point.Z);

        private static Rect Square(Vector2 center, float size)
            => new Rect(center.x - (size * 0.5f), center.y - (size * 0.5f), size, size);

        /// <summary>Adın ilk sözcüğü (ör. "Alpha Dock" yerine "Alpha").</summary>
        private static string ShortName(string name)
        {
            int space = name.IndexOf(' ');
            return space > 0 ? name.Substring(0, space) : name;
        }
    }
}
