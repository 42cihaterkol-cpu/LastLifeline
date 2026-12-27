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
        PlanShortcut,
        PlanSafe,
        Undo,
        ChangeLast,
        Clear,
        Suggest,
    }

    /// <summary>Rota haritasının çizim anındaki durumu.</summary>
    public struct RouteMapState
    {
        public int Credits;

        /// <summary>Güzergâh kilitli mi (rota seçildi ve depoya sığıyor).</summary>
        public bool IsConfirmed;

        /// <summary><see cref="Notice"/> kısa süreli bir uyarı mı.</summary>
        public bool IsWarning;
        public string Notice;
        public string RepairMessage;
        public string StormText;
        public string StormSeconds;

        /// <summary>Az önce seçilen rota; <see cref="ChoiceAlpha"/> 0 ise yazı çizilmez.</summary>
        public RouteChoice Choice;
        public float ChoiceAlpha;
    }

    /// <summary>
    /// Rota ekranının yerleşimi: solda harita düğmeleri, sağ ortada istasyon düğmeleri, alt ortada Rota Bilgisi. Bütün ölçüler
    /// <see cref="Scale"/> ile büyütülmüş çizim birimidir. Düğmeler, dar ekranda Alpha Dock'a binmeyecek kadar daralır.
    /// Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public readonly struct RouteMapLayout
    {
        /// <summary>Soldaki büyük düğme sayısı; sonuncusu ana düğme ÖNERİLEN ROTA'dır.</summary>
        public const int LeftCount = 5;
        public const int RightCount = 3;
        public const int SmallCount = 1;
        public const float InfoHeight = 170f;

        private const float Margin = 12f;
        private const float PlateHeight = 88f;
        private const float RowStep = 94f;
        private const float MaxPlateWidth = 300f;
        private const float MaxStagger = 20f;
        private const float SmallHeight = 42f;
        private const float SmallStep = 48f;
        private const float MaxInfoWidth = 1060f;
        private const float NoticeWidth = 460f;
        private const float NoticeHeight = 116f;

        // Haritadaki en soldaki istasyonun ekran ortasına uzaklığı ve yazısına bırakılan yer (1080 satırlık 16:9 ekranda)
        private const float FirstStationOffset = 452f;
        private const float FirstStationRoom = 116f;
        private const float MapLeftOffset = 948f;

        private readonly float _left;
        private readonly float _plateWidth;
        private readonly float _stagger;

        public RouteMapLayout(float pixelWidth, float pixelHeight)
        {
            Scale = Mathf.Min(pixelHeight / 1080f, pixelWidth / 1280f);
            Width = pixelWidth / Scale;
            Height = pixelHeight / Scale;

            // Harita dar ekranda küçülür; düğmeler onunla birlikte ortaya yaklaşır
            float map = (Height / 1080f) * RouteMapView.MinHalfHeight / RouteMapView.HalfHeight(pixelWidth / pixelHeight);
            _left = Mathf.Max(Margin, (Width * 0.5f) - (MapLeftOffset * map));
            float room = (Width * 0.5f) - (FirstStationOffset * map) - FirstStationRoom - _left;
            _stagger = Mathf.Clamp((room - 230f) / (LeftCount - 1), 0f, MaxStagger);
            _plateWidth = Mathf.Min(MaxPlateWidth, room - (_stagger * (LeftCount - 1)));
        }

        public float Scale { get; }
        public float Width { get; }
        public float Height { get; }

        /// <summary>Büyük düğmelerin yazı boyu.</summary>
        public int PlateFontSize => Mathf.Clamp((int)(_plateWidth / 13.6f), 16, 22);

        /// <summary>İstasyon yazıları bu iki sınırın arasında kalır.</summary>
        public float LabelLeft => Left(LeftCount - 1).xMax + 4f;
        public float LabelRight => Right(RightCount - 1).x - 4f;

        /// <summary>Alt ortadaki Rota Bilgisi kutusu.</summary>
        public Rect Info
        {
            get
            {
                float width = Mathf.Min(MaxInfoWidth, Width - (Margin * 2f));
                return new Rect((Width - width) * 0.5f, Height - Margin - InfoHeight, width, InfoHeight);
            }
        }

        /// <summary>Ekranın ortasındaki "ROTA SEÇİLDİ" yazısı.</summary>
        public Rect Notice => new Rect((Width - NoticeWidth) * 0.5f, (Height - NoticeHeight) * 0.5f, NoticeWidth, NoticeHeight);

        /// <summary>Soldaki büyük düğme; aşağı indikçe sağa kayar.</summary>
        public Rect Left(int row)
            => new Rect(_left + (row * _stagger), (Height * 0.5f) - 256f + (row * RowStep), _plateWidth, PlateHeight);

        /// <summary>Sağ ortadaki düğme; soldakilerle aynı boyda, dizilimi aynalıdır.</summary>
        public Rect Right(int row)
        {
            float top = (Height - ((RightCount - 1) * RowStep) - PlateHeight) * 0.5f;
            return new Rect(Width - _left - (row * _stagger) - _plateWidth, top + (row * RowStep), _plateWidth, PlateHeight);
        }

        /// <summary>ÖNERİLEN ROTA'nın altındaki küçük düğme.</summary>
        public Rect Small(int row)
        {
            Rect last = Left(LeftCount - 1);
            return new Rect(last.x, last.yMax + 8f + (row * SmallStep), last.width, SmallHeight);
        }
    }

    /// <summary>
    /// Rota haritası ekranı: fırtınalı hat, istasyon yazıları, soldaki düğmeler ve alt ortadaki Rota Bilgisi; ayrıca 3B
    /// haritanın halkaları ve hatları. Yazıları <see cref="RouteMapTexts"/> verir. Yalnızca çizer ve basılan düğmeyi bildirir.
    /// Katman: <c>Game.Runtime</c>. Çizim O(istasyon), 0 GC.
    /// </summary>
    public sealed class RouteMapPanel
    {
        private static readonly string[] InfoTitles = { "İstasyon", "Mesafe", "Risk", "Süre" };
        private const float StripWidth = 9f;
        private const int LeftSuggest = RouteMapLayout.LeftCount - 1;

        // Harita modelindeki düğmelerin ekrandaki renkleri
        public static readonly Color Plate = new Color(0.145f, 0.277f, 0.349f, 1f);
        public static readonly Color PlateEdge = new Color(0.47f, 0.76f, 0.8f, 1f);
        private static readonly Color PlateBorder = new Color(0.31f, 0.44f, 0.5f, 1f);
        private static readonly Color ShortcutStrip = new Color(0.8f, 0.106f, 0.122f, 1f);
        private static readonly Color SafeStrip = new Color(0.15f, 0.77f, 0.66f, 1f);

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
        private GUIStyle _plateStyle;
        private GUIStyle _infoStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _noticeStyle;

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
                _plateStyle = CreatePlateStyle();
                _infoStyle = new GUIStyle(TextStyle) { fontSize = 17, wordWrap = false };
                _smallStyle = new GUIStyle(TextStyle) { fontSize = 14 };
                _noticeStyle = CreatePlateStyle();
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
            var layout = new RouteMapLayout(Screen.width, Screen.height);
            float scale = layout.Scale;
            DrawStormLine();
            stationToBuy = DrawStationLabels(state.Credits, layout.LabelLeft * scale, layout.LabelRight * scale);
            RouteMapAction action = stationToBuy != 0 ? RouteMapAction.BuyTrack : RouteMapAction.None;

            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (_worldEvents.Storm != StormPhase.None)
            {
                const float Width = TelegraphBanner.EventWidth;
                _telegraph.DrawEvent(new Rect((layout.Width - Width) * 0.5f, 14f, Width, 32f),
                    state.StormText, state.StormSeconds, StormOrange);
            }

            DrawInfoPanel(layout.Info, in state);
            RouteMapAction pressed = DrawButtons(in layout);
            if (state.ChoiceAlpha > 0f)
            {
                DrawChoice(layout.Notice, state.Choice, state.ChoiceAlpha);
            }

            GUI.matrix = oldMatrix;
            return pressed != RouteMapAction.None ? pressed : action;
        }

        /// <summary>Seçilen rotanın türü, düğmesindeki yazıyla. O(1), 0 GC.</summary>
        public static string ChoiceName(RouteChoice choice) => choice switch
        {
            RouteChoice.Shortcut => "KESTİRME ROTA",
            RouteChoice.Safe => "GÜVENLİ ROTA",
            _ => "ÖNERİLEN ROTA",
        };

        /// <summary>Seçim yazısı. Yalnızca çizilir, düğme değildir: altındaki istasyona tıklanabilir. O(1), 0 GC.</summary>
        private void DrawChoice(Rect box, RouteChoice choice, float alpha)
        {
            Color tone = choice == RouteChoice.Shortcut ? ShortcutStrip : choice == RouteChoice.Safe ? SafeStrip : Turquoise;
            Fill(box, WithAlpha(Navy, alpha * 0.92f));
            Fill(new Rect(box.x, box.y, box.width, 4f), WithAlpha(tone, alpha));
            Fill(new Rect(box.x, box.yMax - 4f, box.width, 4f), WithAlpha(tone, alpha));
            _noticeStyle.fontSize = 36;
            Text(new Rect(box.x, box.y + 12f, box.width, 48f), "ROTA SEÇİLDİ", _noticeStyle, WithAlpha(OffWhite, alpha));
            _noticeStyle.fontSize = 24;
            Text(new Rect(box.x, box.y + 62f, box.width, 38f), ChoiceName(choice), _noticeStyle, WithAlpha(OffWhite, alpha));
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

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
            Vector2 start = _view.ScreenPoint(worldStart);
            Vector2 end = _view.ScreenPoint(worldEnd);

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
        private int DrawStationLabels(int credits, float left, float right)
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
                // Yazı yan düğmelere uzanacaksa içeri kayar
                float half = Mathf.Max(labelWidth * 0.5f, lineHeight * 4f);
                point.x = Mathf.Clamp(point.x, left + half, right - half);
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

        /// <summary>Soldaki harita düğmeleri ve altlarındaki küçük düğme. O(1).</summary>
        private RouteMapAction DrawButtons(in RouteMapLayout layout)
        {
            _plateStyle.fontSize = layout.PlateFontSize;
            RouteMapAction action = RouteMapAction.None;
            if (PlateButton(layout.Left(0), "KESTİRME ROTA", ShortcutStrip, false, Plate, true, false, _plateStyle))
            {
                action = RouteMapAction.PlanShortcut;
            }

            if (PlateButton(layout.Left(1), "GÜVENLİ ROTA", SafeStrip, false, Plate, true, false, _plateStyle))
            {
                action = RouteMapAction.PlanSafe;
            }

            if (PlateButton(layout.Left(2), "GERİ AL", PlateEdge, false, Plate, true, false, _plateStyle))
            {
                action = RouteMapAction.Undo;
            }

            if (PlateButton(layout.Left(3), "SON İSTASYONU\nDEĞİŞTİR", PlateEdge, false, Plate, true, false, _plateStyle))
            {
                action = RouteMapAction.ChangeLast;
            }

            if (PlateButton(layout.Left(LeftSuggest), _texts.SuggestButtonText, OffWhite, false, Turquoise, true, false, _plateStyle))
            {
                action = RouteMapAction.Suggest;
            }

            if (Button(layout.Small(0), "Rotayı Temizle", _draft.CanClear, Slate, ButtonStyle))
            {
                action = RouteMapAction.Clear;
            }

            return action;
        }

        /// <summary>Büyük harita düğmelerinin yazı stili; <c>OnGUI</c> içinde bir kez kurulur.</summary>
        public static GUIStyle CreatePlateStyle()
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            return style;
        }

        /// <summary>
        /// Kenarında renk şeridi olan büyük düğme; soldaki harita düğmeleri ve sağdaki istasyon düğmeleri bununla çizilir.
        /// Tıklanınca ses çalar ve <c>true</c> döner. O(1), 0 GC.
        /// </summary>
        /// <param name="rect">Yeri.</param>
        /// <param name="label">Yazısı.</param>
        /// <param name="strip">Kenar şeridinin rengi.</param>
        /// <param name="stripOnRight">Şerit sağda mı (ekranın sağındaki düğmeler).</param>
        /// <param name="fill">Zemin rengi.</param>
        /// <param name="clickable">Basılabilir mi.</param>
        /// <param name="dimmed">Soluk mu çizilir.</param>
        /// <param name="style"><see cref="CreatePlateStyle"/> ile kurulan stil.</param>
        public static bool PlateButton(
            Rect rect, string label, Color strip, bool stripOnRight, Color fill, bool clickable, bool dimmed, GUIStyle style)
        {
            bool hover = clickable && GUI.enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect, ButtonFill(!dimmed, false, PlateBorder));
            Fill(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), ButtonFill(!dimmed, hover, fill));
            Fill(new Rect(stripOnRight ? rect.xMax - StripWidth : rect.x, rect.y, StripWidth, rect.height), ButtonFill(!dimmed, false, strip));
            var text = new Rect(stripOnRight ? rect.x : rect.x + StripWidth, rect.y, rect.width - StripWidth, rect.height);
            Text(text, label, style, ButtonText(!dimmed, fill));
            if (clickable && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Alt ortadaki Rota Bilgisi: solda seçimin değerleri, sağda çizgi açıklamaları, altta yakıt satırı ve mesaj. O(1).
        /// </summary>
        private void DrawInfoPanel(Rect panel, in RouteMapState state)
        {
            const float LegendWidth = 440f;

            Panel(panel);
            float x = panel.x + 24f;
            float w = panel.width - 40f;
            Text(new Rect(x, panel.y + 6f, 190f, 32f), "ROTA BİLGİSİ", TitleStyle, Turquoise);
            Text(new Rect(x + 200f, panel.y + 13f, w - 200f, 24f), _draft.Count > 0
                ? "Yeşil değer: güvenli rota. Kırmızı değer: kestirme rota."
                : _plan.EdgeCount > 0
                    ? state.IsConfirmed
                        ? "Güzergâh kilitli. M ile haritayı kapat, D / W ile yola çık."
                        : "Planlı rotanın toplamı."
                    : "İstasyonlara sırayla tıkla, sonra Güvenli ya da Kestirme Rota'ya bas.", _infoStyle, Muted);

            float y = panel.y + 42f;
            DrawValue(0, x, y, 82f);
            DrawValue(1, x + 340f, y, 74f);
            DrawValue(2, x, y + 25f, 82f);
            DrawValue(3, x + 340f, y + 25f, 74f);

            float legend = panel.xMax - LegendWidth - 10f;
            DrawLegend(legend, y, 175f, "Seçili / planlı rota", _view.SafeLaneColor, dashed: false);
            DrawLegend(legend + 205f, y, 200f, "Kullanılmayan güvenli hat", _view.DimLaneColor, dashed: false);
            DrawLegend(legend, y + 25f, 175f, "Kestirme", _view.ShortLaneColor, dashed: true);
            DrawLegend(legend + 205f, y + 25f, 200f, "Güneş fırtınası", StormOrange, dashed: false);

            Fill(new Rect(x, panel.y + 96f, w, 2f), Slate);
            Text(new Rect(x, panel.y + 102f, w, 24f), _texts.FuelText, _infoStyle, OffWhite);
            Text(new Rect(x, panel.y + 128f, w, 38f), PickMessage(in state, _texts.ConfirmText, _texts.SelectionText, out Color tone),
                _smallStyle, tone);
        }

        /// <summary>
        /// Bilgi kutusundaki tek mesaj: önce uyarı, sonra kilitli güzergâh (öneriyse kârıyla), seçim, istasyon haberi ve tamir sonucu. O(1), 0 GC.
        /// </summary>
        public static string PickMessage(in RouteMapState state, string confirmText, string selectionText, out Color tone)
        {
            if (state.IsWarning && !string.IsNullOrEmpty(state.Notice))
            {
                tone = Warning;
                return state.Notice;
            }

            if (state.IsConfirmed)
            {
                tone = Turquoise;
                return confirmText;
            }

            if (!string.IsNullOrEmpty(selectionText))
            {
                tone = OffWhite;
                return selectionText;
            }

            tone = Muted;
            return !string.IsNullOrEmpty(state.Notice) ? state.Notice : state.RepairMessage ?? string.Empty;
        }

        private void DrawValue(int row, float x, float y, float titleWidth)
        {
            Text(new Rect(x, y, titleWidth, 24f), InfoTitles[row], _infoStyle, Muted);
            Text(new Rect(x + titleWidth, y, 250f, 24f), _texts.Info(row), _infoStyle, OffWhite);
        }

        private void DrawLegend(float x, float y, float width, string label, Color color, bool dashed)
        {
            for (int dash = 0; dash < 3; dash++)
            {
                Fill(new Rect(x + (dash * 10f), y + 8f, dashed ? 6f : 10f, 6f), color);
            }

            Text(new Rect(x + 38f, y + 1f, width, 22f), label, _smallStyle, OffWhite);
        }
    }
}
