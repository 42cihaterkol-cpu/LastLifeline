using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Rota haritasında basılan düğme; işi panel değil, onu açan sınıf yapar.</summary>
    public enum RouteMapAction
    {
        None = 0,

        /// <summary>Kilitli istasyonun hattı alınacak; onay verilmiştir.</summary>
        BuyTrack,
        Confirm,
        Back,
        Redo,
        RemoveLastStop,
        Clear,
        Suggest,
    }

    /// <summary>Rota haritasının çizim anındaki durumu.</summary>
    public struct RouteMapState
    {
        public int Credits;
        public bool CanRedo;

        /// <summary>Şu anki güzergâh onaylı mı.</summary>
        public bool IsConfirmed;

        /// <summary><see cref="Notice"/> kısa süreli bir uyarı mı.</summary>
        public bool IsWarning;
        public string Notice;
        public string RepairMessage;
        public string StormText;
        public string StormSeconds;
    }

    /// <summary>
    /// Rota haritası ekranı: fırtınalı hat, istasyon yazıları, Rota Bilgisi, onay düğmesi ve alt panel; ayrıca 3B haritanın
    /// halkaları ve hatları. Yazıları <see cref="RouteMapTexts"/> verir. Yalnızca çizer ve basılan düğmeyi bildirir.
    /// Katman: <c>Game.Runtime</c>. Çizim O(istasyon), 0 GC.
    /// </summary>
    public sealed class RouteMapPanel
    {
        private static readonly string[] InfoTitles = { "İstasyon", "Mesafe", "Risk", "Süre" };
        private static readonly Color Plate = new Color(0.12f, 0.365f, 0.45f, 1f);
        private static readonly Color PlateEdge = new Color(0.47f, 0.67f, 0.71f, 1f);

        private readonly RouteMapView _view;
        private readonly RouteMapTexts _texts;
        private readonly TrackMapPanel _trackPanel;
        private readonly TelegraphBanner _telegraph;
        private readonly StarMap _map;
        private readonly RoutePlan _plan;
        private readonly RouteDraft _draft;
        private readonly TrackNetwork _tracks;
        private readonly WorldEvents _worldEvents;
        private readonly GUIContent _content = new GUIContent();
        private readonly int[] _tour = new int[RouteDraft.MaxTourEdges];
        private GUIStyle _labelStyle;

        /// <param name="view">3B harita.</param>
        /// <param name="texts">Haritanın yazıları.</param>
        /// <param name="trackPanel">Kilitli istasyonların HAT AL düğmesi.</param>
        /// <param name="telegraph">Fırtına şeridini çizer.</param>
        /// <param name="map">Yıldız haritası.</param>
        /// <param name="plan">Oyuncunun rotası.</param>
        /// <param name="draft">Haritada seçilen istasyonlar.</param>
        /// <param name="tracks">Kilitli istasyonlar ve alınan hatlar.</param>
        /// <param name="worldEvents">Fırtınalı hat.</param>
        public RouteMapPanel(
            RouteMapView view, RouteMapTexts texts, TrackMapPanel trackPanel, TelegraphBanner telegraph, StarMap map, RoutePlan plan,
            RouteDraft draft, TrackNetwork tracks, WorldEvents worldEvents)
        {
            _view = view;
            _texts = texts;
            _trackPanel = trackPanel;
            _telegraph = telegraph;
            _map = map;
            _plan = plan;
            _draft = draft;
            _tracks = tracks;
            _worldEvents = worldEvents;
        }

        // Oyunun diğer ekranları da bu üç temel stili kullanır
        public GUIStyle TitleStyle { get; private set; }
        public GUIStyle TextStyle { get; private set; }
        public GUIStyle ButtonStyle { get; private set; }

        /// <summary>
        /// Yazı stillerini kurar ve istasyon yazılarını ekran yüksekliğine göre büyütür; <c>OnGUI</c> içinde çağrılır.
        /// İlk çağrıdan sonra 0 GC.
        /// </summary>
        public void EnsureStyles()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true, wordWrap = false, alignment = TextAnchor.MiddleCenter
                };
                TextStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true, wordWrap = true, fontSize = 20, alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                TextStyle.normal.textColor = Color.white;
                TextStyle.hover.textColor = Color.white;
                TitleStyle = new GUIStyle(TextStyle) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
                ButtonStyle = new GUIStyle(TextStyle)
                {
                    fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
                };
            }

            _labelStyle.fontSize = Mathf.Max(11, Screen.height / 52);
        }

        /// <summary>
        /// 3B haritanın halkalarını ve hatlarını rotaya ve seçime uydurur; yalnızca bir şey değişince çağrılır. O(V² + L), 0 GC.
        /// </summary>
        public void RefreshModel()
        {
            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                _view.SetStationRing(i, false);
                _view.SetStationVisible(i, _tracks.CanVisit(i + 1));
                for (int j = i + 1; j < RouteMapView.StationCount; j++)
                {
                    _view.SetLane(i, j, false, _tracks.HasLine(i + 1, j + 1));
                }
            }

            _view.SetCurrentStation(_plan.StartNodeId - 1);
            for (int i = 0; i < _plan.EdgeCount; i++)
            {
                HighlightLane(_plan.GetEdgeIdAt(i));
            }

            for (int i = 0; i < _draft.Count; i++)
            {
                _view.SetStationRing(_draft[i] - 1, true);
            }

            HighlightTour(RouteEdgeKind.Safe);
            HighlightTour(RouteEdgeKind.Shortcut);
        }

        /// <summary>
        /// Haritanın üstüne fırtınalı hattı, istasyon yazılarını, bilgi panelini ve düğmeleri çizer. O(istasyon), 0 GC.
        /// </summary>
        /// <param name="state">Çizim anındaki durum.</param>
        /// <param name="stationToBuy"><see cref="RouteMapAction.BuyTrack"/> ise hattı alınacak istasyon, değilse 0.</param>
        public RouteMapAction Draw(in RouteMapState state, out int stationToBuy)
        {
            DrawStormLine();
            stationToBuy = DrawStationLabels(state.Credits);
            RouteMapAction action = stationToBuy != 0 ? RouteMapAction.BuyTrack : RouteMapAction.None;

            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1280f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (_worldEvents.Storm != StormPhase.None)
            {
                const float Width = TelegraphBanner.EventWidth;
                _telegraph.DrawEvent(new Rect(((Screen.width / scale) - Width) * 0.5f, 14f, Width, 32f),
                    state.StormText, state.StormSeconds, StormOrange);
            }

            DrawInfoPanel(scale);
            if (DrawConfirmButton(scale, state.IsConfirmed))
            {
                action = RouteMapAction.Confirm;
            }

            RouteMapAction pressed = DrawBottomPanel(Screen.width / scale, Screen.height / scale, in state);

            GUI.matrix = oldMatrix;
            return pressed != RouteMapAction.None ? pressed : action;
        }

        private void HighlightTour(RouteEdgeKind kind)
        {
            int count = _draft.BuildTour(kind, _tour);
            for (int i = 0; i < count; i++)
            {
                HighlightLane(_tour[i]);
            }
        }

        private void HighlightLane(int edgeId)
        {
            if (_map.TryGetEdge(edgeId, out RouteEdge edge))
            {
                _view.SetLane(edge.FromNodeId - 1, edge.ToNodeId - 1, true);
            }
        }

        /// <summary>
        /// Fırtınalı hattı haritada turuncu çizer: uyarıda kesikli, fırtına sürerken düz. Hat 3B modele dokunmadan
        /// ekranda çizilir. O(1), 0 GC.
        /// </summary>
        private void DrawStormLine()
        {
            const float Margin = 1.2f;
            const float LaneHeight = 0.55f;
            const int Dashes = 9;

            if (_worldEvents.Storm == StormPhase.None || !_view.IsReady)
            {
                return;
            }

            Vector2 from = _view.StationPosition(_worldEvents.StormFromNodeId - 1);
            Vector2 to = _view.StationPosition(_worldEvents.StormToNodeId - 1);
            Vector2 inset = (to - from).normalized * Margin;
            var worldStart = new Vector3(from.x + inset.x, LaneHeight, from.y + inset.y);
            var worldEnd = new Vector3(to.x - inset.x, LaneHeight, to.y - inset.y);
            Vector2 start = _view.ScreenRect(worldStart, worldStart).position;
            Vector2 end = _view.ScreenRect(worldEnd, worldEnd).position;

            float length = Vector2.Distance(start, end);
            float thickness = Mathf.Max(5f, Screen.height / 130f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg, start);
            if (_worldEvents.Storm == StormPhase.Active)
            {
                Fill(new Rect(start.x, start.y - (thickness * 0.5f), length, thickness), StormOrange);
            }
            else
            {
                float step = length / Dashes;
                for (int i = 0; i < Dashes; i++)
                {
                    Fill(new Rect(start.x + (i * step), start.y - (thickness * 0.5f), step * 0.6f, thickness), StormOrange);
                }
            }

            GUI.matrix = oldMatrix;
        }

        /// <returns>Hattının alınması onaylanan istasyon; yoksa 0.</returns>
        private int DrawStationLabels(int credits)
        {
            int stationToBuy = 0;
            _trackPanel.SetStyle(_labelStyle);
            _trackPanel.Tick(Time.unscaledTime);
            float lineHeight = _labelStyle.fontSize + 8f;
            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                Vector2 point = _view.StationLabelPoint(i);
                if (!_tracks.CanVisit(i + 1))
                {
                    if (DrawLockedStation(i, point, lineHeight, credits))
                    {
                        stationToBuy = i + 1;
                    }

                    continue;
                }

                _content.text = _texts.StationLabel(i);
                float labelWidth = _labelStyle.CalcSize(_content).x + 12f;
                GUI.Label(new Rect(point.x - (labelWidth * 0.5f), point.y - (lineHeight * 0.5f), labelWidth, lineHeight), _content, _labelStyle);
                if (i + 1 == _plan.StartNodeId)
                {
                    GUI.Label(new Rect(point.x - 110f, point.y + (lineHeight * 0.4f), 220f, lineHeight), "(BURADASIN)", _labelStyle);
                }
                else if (_texts.CargoLabel(i) != null)
                {
                    Text(new Rect(point.x - 160f, point.y + (lineHeight * 0.4f), 320f, lineHeight), _texts.CargoLabel(i), _labelStyle, Turquoise);
                }
            }

            return stationToBuy;
        }

        /// <summary>Kilitli istasyonun "?" işareti, HAT AL düğmesi ve varsa oraya giden yükün özeti. O(E), 0 GC.</summary>
        private bool DrawLockedStation(int index, Vector2 point, float lineHeight, int credits)
        {
            float width = lineHeight * 7f;
            float height = lineHeight + 4f;
            var button = new Rect(point.x - (width * 0.5f), point.y - (lineHeight * 0.1f), width, height);
            if (_texts.CargoLabel(index) != null)
            {
                Text(new Rect(point.x - 160f, button.yMax, 320f, lineHeight), _texts.CargoLabel(index), _labelStyle, Turquoise);
            }

            return _trackPanel.Draw(index + 1, _tracks, credits, _view.StationCenterPoint(index), button);
        }

        /// <summary>Haritadaki Rota Bilgisi levhasının üstünü kaplayan okunaklı panel ve çizgi açıklaması. O(1).</summary>
        private void DrawInfoPanel(float scale)
        {
            Rect model = _view.ScreenRect(new Vector3(-15.85f, -0.25f, -0.8f), new Vector3(-10.55f, 4.3f, 2.4f));
            var panel = new Rect(
                Mathf.Max(12f, (model.x / scale) - 24f),
                (model.y / scale) - 16f,
                Mathf.Max((model.width / scale) + 40f, 472f),
                Mathf.Max((model.height / scale) + 32f, 444f));
            Fill(panel, Navy);
            Fill(new Rect(panel.x, panel.y, 6f, panel.height), Turquoise);

            float x = panel.x + 34f;
            float w = panel.width - 62f;
            float y = panel.y + 24f;
            Text(new Rect(x, y, w, 34f), "ROTA BİLGİSİ", TitleStyle, Turquoise);
            y += 40f;
            Text(new Rect(x, y, w, 56f), _draft.Count > 0
                ? "Yeşil değer: güvenli rota. Kırmızı değer: kestirme rota."
                : _plan.EdgeCount > 0
                    ? "Planlı rotanın toplamı."
                    : "İstasyonlara sırayla tıkla, sonra Güvenli ya da Kestirme Rota'ya bas.", TextStyle, Muted);
            y += 60f;
            for (int row = 0; row < InfoTitles.Length; row++)
            {
                Text(new Rect(x, y, 110f, 28f), InfoTitles[row], TextStyle, Muted);
                Text(new Rect(x + 110f, y, w - 110f, 28f), _texts.Info(row), TextStyle, OffWhite);
                y += 32f;
            }

            y += 10f;
            Fill(new Rect(x, y, w, 2f), Slate);
            y += 12f;
            Fill(new Rect(x, y + 10f, 46f, 6f), _view.SafeLaneColor);
            Text(new Rect(x + 60f, y, w - 60f, 28f), "Açık yeşil: seçili / planlı rota", TextStyle, OffWhite);
            y += 30f;
            Fill(new Rect(x, y + 10f, 46f, 6f), _view.DimLaneColor);
            Text(new Rect(x + 60f, y, w - 60f, 28f), "Koyu yeşil: kullanılmayan güvenli hat", TextStyle, OffWhite);
            y += 30f;
            Color shortColor = _view.ShortLaneColor;
            for (int dash = 0; dash < 3; dash++)
            {
                Fill(new Rect(x + (dash * 17f), y + 10f, 12f, 6f), shortColor);
            }

            Text(new Rect(x + 60f, y, w - 60f, 28f), "Kesikli kırmızı: kestirme", TextStyle, OffWhite);
            y += 30f;
            Fill(new Rect(x, y + 10f, 46f, 6f), StormOrange);
            Text(new Rect(x + 60f, y, w - 60f, 28f), "Turuncu: güneş fırtınası", TextStyle, OffWhite);
        }

        /// <summary>Büyük harita düğmelerinin altına, aynı görünümde onay düğmesi çizer. O(1).</summary>
        private bool DrawConfirmButton(float scale, bool confirmed)
        {
            Rect model = _view.ScreenRect(new Vector3(10.6f, -3.3f, -0.15f), new Vector3(15.8f, -2.2f, 0.75f));
            var rect = new Rect(model.x / scale, model.y / scale, model.width / scale, Mathf.Max(model.height / scale, 58f));
            bool enabled = !confirmed && !_texts.IsRouteTooLong && _plan.EdgeCount > 0;
            bool hover = enabled && rect.Contains(Event.current.mousePosition);

            Color plate = hover ? Color.Lerp(Plate, Color.white, 0.18f) : Plate;
            Color edge = PlateEdge;
            if (!enabled && !confirmed)
            {
                plate = Color.Lerp(plate, Navy, 0.65f);
                edge = Color.Lerp(edge, Navy, 0.65f);
            }

            Fill(rect, edge);
            Fill(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), plate);
            Fill(new Rect(rect.x, rect.y, 8f, rect.height), edge);
            Text(rect, confirmed ? "ONAYLANDI" : "GÜZERGÂHI ONAYLA", ButtonStyle,
                enabled || confirmed ? OffWhite : Color.Lerp(Muted, Navy, 0.35f));
            bool pressed = enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);

            if (_texts.IsRouteTooLong)
            {
                var reason = new Rect(rect.x, rect.yMax + 4f, rect.width, 30f);
                Fill(reason, Navy);
                Text(reason, "Bir etap depoya sığmıyor", ButtonStyle, Warning);
            }

            return pressed;
        }

        /// <summary>Rota, depo, seçim ve istasyon mesajını alt alta, satır kaydırarak gösteren alt panel. O(1).</summary>
        private RouteMapAction DrawBottomPanel(float width, float height, in RouteMapState state)
        {
            RouteMapAction action = RouteMapAction.None;
            string selection = state.IsConfirmed ? _texts.ConfirmText : _texts.SelectionText;
            string notice = state.Notice;
            string repair = state.RepairMessage;

            float panelWidth = width - 32f;
            float textWidth = panelWidth - 44f;
            float routeHeight = TextHeight(_texts.RouteText, textWidth);
            float fuelHeight = TextHeight(_texts.FuelText, textWidth);
            float selectionHeight = TextHeight(selection, textWidth);
            float noticeHeight = TextHeight(notice, textWidth);
            float repairHeight = TextHeight(repair, textWidth);
            float panelHeight = 56f + routeHeight + fuelHeight + selectionHeight + noticeHeight + repairHeight + 28f;

            var panel = new Rect(16f, height - panelHeight - 12f, panelWidth, panelHeight);
            Fill(panel, Navy);
            Fill(new Rect(panel.x, panel.y, 6f, panel.height), Turquoise);

            float x = panel.x + 24f;
            Text(new Rect(x, panel.y + 10f, 300f, 34f), "GÜZERGÂH", TitleStyle, Turquoise);

            float right = panel.xMax - 12f;
            if (PanelButton(new Rect(right - 140f, panel.y + 9f, 140f, 36f), "Geri (ESC)", true, Slate))
            {
                action = RouteMapAction.Back;
            }

            if (PanelButton(new Rect(right - 332f, panel.y + 9f, 184f, 36f), "İleri Al (Ctrl+Y)", state.CanRedo, Slate))
            {
                action = RouteMapAction.Redo;
            }

            if (PanelButton(new Rect(right - 524f, panel.y + 9f, 184f, 36f), "Son Durağı Çıkar", _plan.EdgeCount > 0, Slate))
            {
                action = RouteMapAction.RemoveLastStop;
            }

            if (PanelButton(new Rect(right - 708f, panel.y + 9f, 176f, 36f), "Rotayı Temizle", _draft.CanClear, Slate))
            {
                action = RouteMapAction.Clear;
            }

            if (PanelButton(new Rect(right - 900f, panel.y + 9f, 184f, 36f), _texts.SuggestButtonText, true, Turquoise))
            {
                action = RouteMapAction.Suggest;
            }

            float y = panel.y + 56f;
            Text(new Rect(x, y, textWidth, routeHeight), _texts.RouteText, TextStyle, OffWhite);
            y += routeHeight + 4f;
            Text(new Rect(x, y, textWidth, fuelHeight), _texts.FuelText, TextStyle, OffWhite);
            y += fuelHeight + 4f;
            if (selectionHeight > 0f)
            {
                Text(new Rect(x, y, textWidth, selectionHeight), selection, TextStyle,
                    state.IsConfirmed ? Turquoise : OffWhite);
                y += selectionHeight + 4f;
            }

            if (noticeHeight > 0f)
            {
                Text(new Rect(x, y, textWidth, noticeHeight), notice, TextStyle,
                    state.IsWarning ? Warning : Muted);
                y += noticeHeight + 4f;
            }

            if (repairHeight > 0f)
            {
                Text(new Rect(x, y, textWidth, repairHeight), repair, TextStyle, Muted);
            }

            return action;
        }

        private float TextHeight(string text, float width)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            _content.text = text;
            return TextStyle.CalcHeight(_content, width);
        }

        private bool PanelButton(Rect rect, string label, bool enabled, Color background)
            => Button(rect, label, enabled, background, ButtonStyle);
    }
}
