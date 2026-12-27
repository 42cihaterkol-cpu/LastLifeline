using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Uçuş ekranının o karede göstereceği durum; her çizimde yeniden doldurulur, saklanmaz.</summary>
    public struct FlightHudState
    {
        /// <summary>En üstteki ekran.</summary>
        public GameScreen Screen;
        public bool IsGameOver;
        public bool IsDocked;
        public bool IsRewinding;
        public bool IsRewindReady;
        public ShipChain Chain;
        public float Speed;
        public float Fuel;
        public int Credits;

        /// <summary>Beklenen teslimat geliri ve hasar olmasaydı alınacak gelir.</summary>
        public float Income;
        public float FullIncome;
        public WorldEvents Events;
        public SystemAlerts Alerts;
        public bool IsRaining;
        public bool IsRainOnShortcut;

        /// <summary>Fırtınaya girince çıkan büyük uyarının görünürlüğü; 0 ise çizilmez.</summary>
        public float StormAlpha;

        /// <summary>Kısa süreli uyarı; yoksa boş.</summary>
        public string Warning;

        /// <summary>Seferde hedef ve kalan yol.</summary>
        public string Voyage;

        /// <summary>İstasyondayken sıradaki durak veya rota planlama ipucu.</summary>
        public string NextStop;

        /// <summary>Çağrılan tankerin durumu; yoksa <c>null</c>.</summary>
        public string Tanker;
        public string Footer;

        /// <summary>Enkazın yerini bulan kamera; gemi yoksa <c>null</c>.</summary>
        public Camera Camera;
        public float FlightPlaneY;
    }

    /// <summary>
    /// Uçuş ekranı: kredi paneli, vagon çubuğu, mini harita, uyarı ve olay şeritleri, alt paneller (tuşlar, hız ve kit, görevler), sefer bilgisi. Yalnızca çizer.
    /// Katman: <c>Game.Runtime</c>. Çizim O(n), yazılar değişmedikçe 0 GC.
    /// </summary>
    public sealed class FlightHudScreen
    {
        /// <summary>Sağ üstteki kredi panelinin genişliği; vagon çubuğu buna çarpmaz.</summary>
        public const float CreditPanelWidth = 240f;

        private const float CreditPanelEdge = 10f;
        private const float CreditPanelBottom = 112f;
        private const float DockPanelWidth = 330f;
        private const float DockPanelHeight = 190f;
        private static readonly Color CreditWhite = new Color(0.9f, 0.92f, 0.95f, 1f);
        private static readonly Color CreditCyan = new Color(0.35f, 0.85f, 0.95f, 1f);
        private static readonly Color LossOrange = new Color(0.95f, 0.55f, 0.3f, 1f);
        private static readonly Color RainOrange = new Color(1f, 0.55f, 0.1f, 1f);
        private static readonly string[] KeyNames = { "A / D", "Shift", "R", "Sol Tık", "T", "M", "ESC" };
        private static readonly string[] KeyActions =
        {
            "Fren / Gaz", "Hızlan", "Durunca tamir", "Odaklan",
            "İstasyon", "Harita", "Geri / Duraklat"
        };

        private readonly HudTexts _texts;
        private readonly WagonBar _wagonBar;
        private readonly WreckPanel _wreckPanel;
        private readonly AlertBanners _alerts;
        private readonly TelegraphBanner _telegraph;
        private readonly MissionPanel _missions;
        private readonly MiniMapPanel _miniMap;
        private readonly string _rewindText;
        private readonly GUIContent _rainOnShortcut = new GUIContent("! ASTEROİT YAĞMURU (KESTİRME) !");
        private readonly GUIContent _rainOnSafeLine = new GUIContent("! ASTEROİT YAĞMURU (GÜVENLİ) !");
        private GUIStyle _keyStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _creditTitleStyle;
        private GUIStyle _creditValueStyle;
        private GUIStyle _incomeStyle;
        private GUIStyle _footerStyle;
        private GUIStyle _stormStyle;

        public FlightHudScreen(HudTexts texts, WagonBar wagonBar, AlertBanners alerts, TelegraphBanner telegraph, MissionPanel missions,
            MiniMapPanel miniMap, int rewindPrice, int maxWagons)
        {
            _wreckPanel = new WreckPanel(maxWagons);
            _texts = texts;
            _wagonBar = wagonBar;
            _alerts = alerts;
            _telegraph = telegraph;
            _missions = missions;
            _miniMap = miniMap;
            _rewindText = "Basılı tut: 10 sn geri sar (" + rewindPrice + " kr)";
        }

        /// <summary>Mini haritanın ekrandaki yeri (piksel); görünmüyorsa boş. Tehdit yazıları buraya binmez.</summary>
        public Rect MiniMapPixels { get; private set; }

        /// <summary>Yazı stillerini ekranın temel stillerinden bir kez türetir; yalnızca <c>OnGUI</c> içinden çağrılır.</summary>
        public void EnsureStyles(GUIStyle text, GUIStyle button)
        {
            if (_keyStyle != null)
            {
                return;
            }

            _keyStyle = new GUIStyle(text) { fontSize = 13, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _titleStyle = new GUIStyle(_keyStyle) { fontSize = 17, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(_keyStyle) { fontSize = 11, fontStyle = FontStyle.Bold };
            _centerStyle = new GUIStyle(_titleStyle) { alignment = TextAnchor.MiddleCenter };
            _stormStyle = new GUIStyle(_centerStyle) { fontSize = 38 };
            _creditTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _creditValueStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            _incomeStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };

            _footerStyle = new GUIStyle(_keyStyle) { fontSize = 14, wordWrap = true, alignment = TextAnchor.LowerCenter };
            _missions.SetStyles(_titleStyle, _keyStyle);
            _miniMap.SetStyles(_keyStyle);

            var banner = new GUIStyle(_keyStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            _telegraph.SetStyles(banner, new GUIStyle(banner) { alignment = TextAnchor.MiddleRight }, _smallStyle);
            _alerts.SetStyles(_smallStyle, banner);

            // Tamir geri sayımı ile tanker yazısı aynı stili paylaşır
            _wagonBar.SetStyles(new GUIStyle(_centerStyle), _centerStyle);
            _wreckPanel.SetStyles(new GUIStyle(_centerStyle) { fontSize = 14 }, button);
        }

        /// <summary>Ekranı yüksek çözünürlükte büyüyen ölçekle çizer ve IMGUI ayarlarını geri yükler.</summary>
        /// <returns>Oyuncu enkazı çekmek istediyse <c>true</c>.</returns>
        public bool Draw(in FlightHudState state)
        {
            float scale = FlightHudLayout.ScaleFor(Screen.height);
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldBox = GUI.skin.box.fontSize;
            int oldLabel = GUI.skin.label.fontSize;
            int oldButton = GUI.skin.button.fontSize;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.skin.box.fontSize = 17;
            GUI.skin.label.fontSize = 15;
            GUI.skin.button.fontSize = 17;

            MiniMapPixels = default;
            bool salvage = DrawContent(in state, Screen.width / scale, Screen.height / scale);
            Rect map = MiniMapPixels;
            MiniMapPixels = new Rect(map.x * scale, map.y * scale, map.width * scale, map.height * scale);

            GUI.matrix = oldMatrix;
            GUI.skin.box.fontSize = oldBox;
            GUI.skin.label.fontSize = oldLabel;
            GUI.skin.button.fontSize = oldButton;
            return salvage;
        }

        private bool DrawContent(in FlightHudState state, float screenWidth, float screenHeight)
        {
            if (IsCreditShownOn(state.Screen))
            {
                DrawCreditPanel(in state, screenWidth);
            }

            var layout = new FlightHudLayout(screenWidth, screenHeight);

            // İstasyon paneli ve harita açıkken tren, tuşlar ve şeritler gizlenir
            bool showFlight = state.Screen != GameScreen.StarMapEditor && state.Screen != GameScreen.Station;
            float trainBottom = 0f;
            float alertBottom = 0f;
            if (showFlight)
            {
                trainBottom = _wagonBar.Draw(state.Chain, state.Fuel, screenWidth, screenHeight);
                if (!state.IsGameOver)
                {
                    alertBottom = _alerts.Draw(state.Alerts, screenWidth, trainBottom);
                }

                if (state.IsDocked)
                {
                    DrawDockPanel(in state, screenHeight);
                }
                else
                {
                    DrawKeyPanel(layout.Keys, state.IsRewindReady);
                    DrawSpeedPanel(layout.Center, in state);
                    _missions.Draw(layout.Missions);
                }
            }

            float bannerY = Mathf.Max(trainBottom, CreditPanelBottom) + 8f;
            float centerBannerY = Mathf.Max(bannerY, alertBottom + 6f);
            float leftBannerY = bannerY;
            if (showFlight && !state.IsDocked && !state.IsGameOver)
            {
                // Menü açılınca harita gizlenir ama yeri durur: şeritler yukarı aşağı oynamaz
                Rect map = MiniMapPanel.Place(screenWidth, _wagonBar.Left, trainBottom, alertBottom);
                leftBannerY = Mathf.Max(bannerY, map.yMax + MiniMapPanel.Gap);
                if (MiniMapPanel.IsShownOn(state.Screen, state.IsDocked, state.IsGameOver))
                {
                    _miniMap.Draw(map, state.Chain);
                    MiniMapPixels = map;
                }
            }

            if (showFlight && !string.IsNullOrEmpty(state.Warning))
            {
                GUI.color = Warning;
                GUI.Box(new Rect(10f, leftBannerY, 410f, 28f), state.Warning);
                GUI.color = Color.white;
            }

            if (showFlight && !state.IsGameOver)
            {
                _telegraph.Draw(leftBannerY + 34f, state.Events,
                    _texts.Seconds(state.Events.StormSecondsLeft), _texts.Seconds(state.Events.VipSecondsLeft));
            }

            if (state.IsRaining)
            {
                DrawRainBanner(state.IsRainOnShortcut ? _rainOnShortcut : _rainOnSafeLine, screenWidth, centerBannerY);
            }

            if (showFlight && !state.IsGameOver && state.StormAlpha > 0f)
            {
                DrawStormNotice(screenWidth, Mathf.Max(centerBannerY + 40f, screenHeight * 0.2f), state.StormAlpha);
            }

            bool salvage = false;
            if (!state.IsDocked && !state.IsGameOver)
            {
                if (state.Screen == GameScreen.FlightHud && !state.IsRewinding)
                {
                    salvage = _wreckPanel.Draw(state.Chain, state.Camera, state.FlightPlaneY, state.Speed, screenWidth, screenHeight);
                }

                GUI.Box(new Rect(screenWidth - 460f, bannerY, 450f, 26f), state.Voyage);
                if (state.Tanker != null)
                {
                    DrawTankerBanner(state.Tanker, screenWidth, centerBannerY);
                }
            }
            else if (!state.IsGameOver && state.Screen == GameScreen.FlightHud)
            {
                GUI.Box(new Rect(screenWidth - 330f, bannerY, 320f, 30f), state.NextStop);
            }

            if (state.Screen != GameScreen.StarMapEditor && !string.IsNullOrEmpty(state.Footer))
            {
                if (state.IsDocked)
                {
                    GUI.Label(new Rect(356f, screenHeight - 30f, screenWidth - 366f, 24f), state.Footer);
                }
                else
                {
                    Text(layout.Footer, state.Footer, _footerStyle, OffWhite);
                }
            }

            return salvage;
        }

        /// <summary>Fırtınaya girişte çıkan büyük kızıl uyarı.</summary>
        private void DrawStormNotice(float screenWidth, float y, float alpha)
        {
            const float Width = 540f;
            const float Height = 84f;
            const float Edge = 4f;
            var rect = new Rect((screenWidth - Width) * 0.5f, y, Width, Height);
            var back = new Color(0.11f, 0.03f, 0.055f, 0.92f * alpha);
            Color red = StormRed;
            red.a = alpha;
            Color white = OffWhite;
            white.a = alpha;
            Fill(rect, back);
            Fill(new Rect(rect.x, rect.y, Width, Edge), red);
            Fill(new Rect(rect.x, rect.yMax - Edge, Width, Edge), red);
            Text(new Rect(rect.x, rect.y + 8f, Width, 46f), "GÜNEŞ FIRTINASI", _stormStyle, red);
            Text(new Rect(rect.x, rect.y + 52f, Width, 24f), "Asteroitler sıklaşıyor", _centerStyle, white);
        }

        private static void DrawRainBanner(GUIContent content, float screenWidth, float y)
        {
            Vector2 size = GUI.skin.box.CalcSize(content);
            float width = size.x + 28f;
            GUI.color = RainOrange;
            GUI.Box(new Rect((screenWidth - width) * 0.5f, y, width, Mathf.Max(30f, size.y + 4f)), content);
            GUI.color = Color.white;
        }

        private void DrawTankerBanner(string text, float screenWidth, float y)
        {
            var rect = new Rect((screenWidth - 300f) * 0.5f, y, 300f, 30f);
            Fill(rect, Navy);
            Fill(new Rect(rect.x, rect.y, 5f, rect.height), Turquoise);
            Text(rect, text, _centerStyle, Turquoise);
        }

        /// <summary>Kredi panelinin sol kenarı, ölçeklenmemiş piksel; istasyon paneli bunun solunda kalır. O(1).</summary>
        public static float CreditLeftInPixels(float width, float height)
            => width - ((CreditPanelWidth + CreditPanelEdge) * FlightHudLayout.ScaleFor(height));

        /// <summary>Kredi paneli yalnızca rota ekranında gizlenir; orada yeri düğmelerindir. O(1).</summary>
        public static bool IsCreditShownOn(GameScreen screen) => screen != GameScreen.StarMapEditor;

        /// <summary>Sağ üstteki sabit kredi ve sefer sonu tahmini gelir paneli.</summary>
        private void DrawCreditPanel(in FlightHudState state, float screenWidth)
        {
            var panel = new Rect(screenWidth - CreditPanelWidth - CreditPanelEdge, 8f, CreditPanelWidth, CreditPanelBottom - 8f);
            Panel(panel);

            float x = panel.x + 14f;
            float w = panel.width - 20f;
            int income = Mathf.RoundToInt(state.Income);
            int loss = Mathf.RoundToInt(state.FullIncome) - income;

            GUI.color = CreditCyan;
            GUI.Label(new Rect(x, panel.y + 4f, w, 18f), "KREDİ", _creditTitleStyle);
            GUI.color = CreditWhite;
            GUI.Label(new Rect(x, panel.y + 18f, w, 36f), _texts.Credits(state.Credits), _creditValueStyle);
            GUI.color = CreditCyan;
            GUI.Label(new Rect(x, panel.y + 56f, w, 18f), "HEDEFLERDE TESLİM GELİRİ", _creditTitleStyle);
            GUI.color = loss > 0 ? LossOrange : CreditWhite;
            GUI.Label(new Rect(x, panel.y + 72f, w, 28f), _texts.Income(income, loss), _incomeStyle);
            GUI.color = Color.white;
        }

        /// <summary>İstasyondayken sol alttaki durum ve tuş paneli; T menüsündeki kart ve satır görünümü.</summary>
        private void DrawDockPanel(in FlightHudState state, float screenHeight)
        {
            var panel = new Rect(10f, screenHeight - DockPanelHeight - 8f, DockPanelWidth, DockPanelHeight);
            Panel(panel);
            float x = panel.x + 18f;
            float w = panel.width - 28f;
            Text(new Rect(x, panel.y + 7f, 140f, 22f), "İSTASYONDA", _titleStyle, Turquoise);

            // Yan şeritteki enkaz bizden kopan bir vagon değildir
            ShipChain chain = state.Chain;
            int detached = chain != null ? chain.TotalDetachedModuleCount - (chain.FreeWreck != null ? 1 : 0) : 0;
            if (detached > 0)
            {
                Text(new Rect(x + w - 110f, panel.y + 7f, 110f, 22f), _texts.Detached(detached), _keyStyle, Warning);
            }

            DrawStatCards(new Rect(x, panel.y + 33f, w, 42f), in state);
            DrawKeys(x, panel.y + 84f, w, state.IsRewindReady);
        }

        /// <summary>Seferde sol alttaki tuş listesi.</summary>
        private void DrawKeyPanel(Rect panel, bool isRewindReady)
        {
            Panel(panel);
            DrawKeys(panel.x + 18f, panel.y + 11f, panel.width - 28f, isRewindReady);
        }

        /// <summary>Seferde orta alttaki hız ve tamir kiti.</summary>
        private void DrawSpeedPanel(Rect panel, in FlightHudState state)
        {
            Panel(panel);
            DrawStatCards(new Rect(panel.x + 14f, panel.y + 8f, panel.width - 22f, 42f), in state);
        }

        private void DrawStatCards(Rect row, in FlightHudState state)
        {
            float cardW = (row.width - 6f) * 0.5f;
            int kits = state.Chain != null ? state.Chain.RepairKits : 0;
            DrawStatCard(new Rect(row.x, row.y, cardW, row.height), "HIZ", _texts.Speed(Mathf.Abs(state.Speed)), OffWhite);
            DrawStatCard(new Rect(row.x + cardW + 6f, row.y, cardW, row.height), "KİT", _texts.Kits(kits), kits > 0 ? OffWhite : Muted);
        }

        private void DrawKeys(float x, float y, float width, bool isRewindReady)
        {
            for (int i = 0; i < KeyNames.Length; i++)
            {
                float keyX = x + ((i % 2) * width * 0.5f);
                float keyY = y + ((i / 2) * 20f);
                Text(new Rect(keyX, keyY, 48f, 20f), KeyNames[i], _keyStyle, Turquoise);
                Text(new Rect(keyX + 49f, keyY, (width * 0.5f) - 49f, 20f), KeyActions[i], _keyStyle, OffWhite);
            }

            float rewindY = y + 80f;
            Text(new Rect(x, rewindY, 48f, 20f), "Z", _keyStyle, isRewindReady ? Turquoise : Muted);
            Text(new Rect(x + 49f, rewindY, width - 49f, 20f),
                isRewindReady ? _rewindText : "Geri sarma kullanıldı", _keyStyle, isRewindReady ? OffWhite : Muted);
        }

        private void DrawStatCard(Rect rect, string title, string value, Color valueColor)
        {
            Fill(rect, Row);
            Text(new Rect(rect.x + 7f, rect.y + 3f, rect.width - 8f, 15f), title, _smallStyle, Muted);
            Text(new Rect(rect.x + 7f, rect.y + 18f, rect.width - 8f, 21f), value, _titleStyle, valueColor);
        }
    }
}
