using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="UIScreenStack{TScreen}"/> için ekran kimlikleri. Katman: <c>Game.Runtime</c>.
    /// </summary>
    public enum GameScreen
    {
        FlightHud = 0,
        StarMapEditor = 1,
        PauseMenu = 2,
    }

    /// <summary>
    /// Yıldız Haritası rota planlayıcısını (<see cref="StarMap"/>, <see cref="RoutePlan"/>,
    /// <see cref="RouteEditHistory"/>) ve <see cref="UIScreenStack{TScreen}"/> ekran yığınını
    /// sahneye bağlayan ince HUD/UI köprüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Kısayollar: <c>M</c> (Yıldız Haritası aç/kapat), <c>ESC</c> (Önceki ekrana dön / Duraklat),
    /// <c>Ctrl+Z</c> (Undo), <c>Ctrl+Y</c> (Redo).
    /// </para>
    /// </summary>
    public sealed class StarMapAndHudController : MonoBehaviour
    {
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private CorridorDefenseController defenseController;
        [SerializeField] private bool showOverlay = true;

        private StarMap _starMap;
        private RoutePlan _routePlan;
        private RouteEditHistory _history;
        private UIScreenStack<GameScreen> _screenStack;

        private readonly RouteEdge[] _outgoingBuffer = new RouteEdge[8];
        private readonly StringBuilder _hudBuilder = new StringBuilder(256);

        /// <summary>Aktif yıldız haritası grafı. O(1).</summary>
        public StarMap Map => _starMap;

        /// <summary>Aktif rota planı. O(1).</summary>
        public RoutePlan Plan => _routePlan;

        /// <summary>Undo/Redo komut geçmişi. O(1).</summary>
        public RouteEditHistory History => _history;

        /// <summary>Menü/ekran yığını. O(1).</summary>
        public UIScreenStack<GameScreen> ScreenStack => _screenStack;

        private void Awake()
        {
            _starMap = BuildDefaultStarMap();
            _routePlan = new RoutePlan(_starMap, startNodeId: 1, initialCapacity: 32);
            _history = new RouteEditHistory(initialCapacity: 64);
            _screenStack = new UIScreenStack<GameScreen>(8);
            _screenStack.Push(GameScreen.FlightHud);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.mKey.wasPressedThisFrame)
            {
                ToggleStarMapScreen();
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                HandleBackOrPause();
            }

            bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            if (ctrlHeld && kb.zKey.wasPressedThisFrame)
            {
                _history.Undo();
            }
            else if (ctrlHeld && kb.yKey.wasPressedThisFrame)
            {
                _history.Redo();
            }
        }

        private void OnGUI()
        {
            if (!showOverlay || _screenStack == null)
            {
                return;
            }

            GameScreen current = _screenStack.TryPeek(out GameScreen top) ? top : GameScreen.FlightHud;

            DrawTopFlightHud(current);

            if (current == GameScreen.StarMapEditor)
            {
                DrawStarMapEditorWindow();
            }
            else if (current == GameScreen.PauseMenu)
            {
                DrawPauseMenuWindow();
            }
        }

        /// <summary>Yıldız Haritası ekranını <see cref="UIScreenStack{TScreen}"/> üzerinden açar veya kapatır.</summary>
        public void ToggleStarMapScreen()
        {
            if (_screenStack.TryPeek(out GameScreen top) && top == GameScreen.StarMapEditor)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.StarMapEditor);
            }
        }

        /// <summary>Geri (<c>ESC</c>) tuşu: üst ekran varsa kapatıp öncekine döner; ana HUD'daysa duraklatma menüsünü açar.</summary>
        public void HandleBackOrPause()
        {
            if (_screenStack.CanGoBack)
            {
                _screenStack.TryPop(out _);
            }
            else
            {
                _screenStack.Push(GameScreen.PauseMenu);
            }
        }

        private void DrawTopFlightHud(GameScreen current)
        {
            _hudBuilder.Clear();
            _hudBuilder.Append("LAST LIFELINE | Ekran: ").Append(current);

            if (shipController != null)
            {
                ShipFlightState flight = shipController.CurrentState;
                _hudBuilder.Append(" | Hiz: ").Append(flight.Speed.ToString("F1"))
                    .Append(" m/s | Yakit: ").Append(flight.Fuel.ToString("F0"))
                    .Append('/').Append(flight.MaxFuel.ToString("F0"));
            }

            if (chainController != null && chainController.Chain != null)
            {
                ShipChain chain = chainController.Chain;
                _hudBuilder.Append(" | Kutle: ").Append(chain.CalculateTotalMass().ToString("F0"))
                    .Append(" | Vagon: ").Append(chain.AttachedCount);
                if (chain.HasDetachedSegment)
                {
                    _hudBuilder.Append(" (KOPUK: ").Append(chain.DetachedCount).Append(')');
                }

                float minDecay = FindMinBioCargoDecay(chain);
                if (minDecay >= 0f)
                {
                    _hudBuilder.Append(" | BioDecay: ").Append(minDecay.ToString("F1")).Append('s');
                }
            }

            if (defenseController != null && defenseController.Combat != null)
            {
                _hudBuilder.Append(" | Tehdit: ").Append(defenseController.Combat.ActiveThreatCount);
                if (defenseController.Combat.FocusedThreatId > 0)
                {
                    _hudBuilder.Append(" [Odak #").Append(defenseController.Combat.FocusedThreatId).Append(']');
                }
            }

            GUI.Box(new Rect(10f, 10f, Screen.width - 20f, 28f), _hudBuilder.ToString());
            GUI.Label(new Rect(16f, 40f, Screen.width - 32f, 22f),
                "A/D: Fren/Gaz | Shift: Boost | Sol Tik: Odaklan | H: Yan Tehdit | B/I/R: Kopar/Ekle/Ters | M: Yildiz Haritasi | Ctrl+Z/Y: Undo/Redo | ESC: Geri");
        }

        private void DrawStarMapEditorWindow()
        {
            float w = 520f;
            float h = 390f;
            var rect = new Rect((Screen.width - w) * 0.5f, 75f, w, h);
            GUI.Box(rect, "YILDIZ HARITASI & ROTA EDITORU (Undo/Redo Stack)");

            float x = rect.x + 15f;
            float y = rect.y + 32f;

            // Mevcut rota özeti
            _hudBuilder.Clear();
            _hudBuilder.Append("Rota: ");
            for (int i = 0; i < _routePlan.StopCount; i++)
            {
                int stopId = _routePlan.GetStopAt(i);
                if (_starMap.TryGetNode(stopId, out StarNode node))
                {
                    _hudBuilder.Append(node.Name);
                }

                if (i < _routePlan.EdgeCount)
                {
                    int edgeId = _routePlan.GetEdgeIdAt(i);
                    bool isShortcut = _starMap.TryGetEdge(edgeId, out RouteEdge e) && e.Kind == RouteEdgeKind.Shortcut;
                    _hudBuilder.Append(isShortcut ? " =[KESTIRME]=> " : " -[GUVENLI]-> ");
                }
            }

            GUI.Label(new Rect(x, y, w - 30f, 42f), _hudBuilder.ToString());
            y += 46f;

            GUI.Label(new Rect(x, y, w - 30f, 22f),
                $"Toplam Mesafe: {_routePlan.CalculateTotalDistance():F0} | Risk Maliyeti: {_routePlan.CalculateTotalHazardCost():F0} | Undo: {_history.UndoCount} | Redo: {_history.RedoCount}");
            y += 28f;

            // Mevcut son duraktan gidilebilecek hatlar
            int outCount = _starMap.GetOutgoingEdges(_routePlan.CurrentEndNodeId, _outgoingBuffer);
            GUI.Label(new Rect(x, y, w - 30f, 22f), "Sonraki Durak Ekle (Guvenli / Kestirme):");
            y += 24f;

            for (int i = 0; i < outCount; i++)
            {
                RouteEdge edge = _outgoingBuffer[i];
                string targetName = _starMap.TryGetNode(edge.ToNodeId, out StarNode target) ? target.Name : edge.ToNodeId.ToString();
                string kindLabel = edge.Kind == RouteEdgeKind.Shortcut ? "KESTIRME" : "GUVENLI";
                string btnLabel = $"+ {targetName} [{kindLabel}] (Mesafe: {edge.Distance:F0}, Risk: x{edge.HazardFactor:F1})";

                if (GUI.Button(new Rect(x, y, w - 30f, 28f), btnLabel))
                {
                    _history.Do(new AddStopCommand(_routePlan, edge.EdgeId));
                }

                y += 32f;
            }

            y += 6f;

            // Son etapta Güvenli <-> Kestirme değişimi ve son durağı çıkar
            if (_routePlan.EdgeCount > 0)
            {
                int lastLeg = _routePlan.EdgeCount - 1;
                int from = _routePlan.GetStopAt(lastLeg);
                int to = _routePlan.GetStopAt(lastLeg + 1);
                int currentEdge = _routePlan.GetEdgeIdAt(lastLeg);

                if (_starMap.TryFindAlternateEdge(from, to, currentEdge, out RouteEdge alt))
                {
                    string altLabel = alt.Kind == RouteEdgeKind.Shortcut
                        ? "Son Etapi KESTIRME Yap"
                        : "Son Etapi GUVENLI Yap";
                    if (GUI.Button(new Rect(x, y, 240f, 28f), altLabel))
                    {
                        _history.Do(new SwitchRouteEdgeCommand(_routePlan, lastLeg, alt.EdgeId));
                    }
                }

                if (GUI.Button(new Rect(x + 250f, y, 240f, 28f), "Son Duragi Cikar"))
                {
                    _history.Do(new RemoveLastStopCommand(_routePlan));
                }

                y += 34f;
            }

            // Undo / Redo / Geri
            GUI.enabled = _history.CanUndo;
            if (GUI.Button(new Rect(x, rect.yMax - 42f, 150f, 30f), $"Geri Al (Ctrl+Z)"))
            {
                _history.Undo();
            }

            GUI.enabled = _history.CanRedo;
            if (GUI.Button(new Rect(x + 160f, rect.yMax - 42f, 150f, 30f), $"Ileri Al (Ctrl+Y)"))
            {
                _history.Redo();
            }

            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 340f, rect.yMax - 42f, 150f, 30f), "Geri (ESC)"))
            {
                _screenStack.TryPop(out _);
            }
        }

        private void DrawPauseMenuWindow()
        {
            float w = 300f;
            float h = 160f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(rect, "DURAKLATILDI (UIScreenStack)");

            if (GUI.Button(new Rect(rect.x + 25f, rect.y + 42f, w - 50f, 34f), "Yildiz Haritasini Ac (Push)"))
            {
                _screenStack.Push(GameScreen.StarMapEditor);
            }

            if (GUI.Button(new Rect(rect.x + 25f, rect.y + 92f, w - 50f, 34f), "Devam Et / Geri (ESC)"))
            {
                _screenStack.TryPop(out _);
            }
        }

        private static float FindMinBioCargoDecay(ShipChain chain)
        {
            float min = float.MaxValue;
            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.HasDecayTimer && n.Value.RemainingDecaySeconds < min)
                {
                    min = n.Value.RemainingDecaySeconds;
                }
            }

            return min == float.MaxValue ? -1f : min;
        }

        private static StarMap BuildDefaultStarMap()
        {
            var map = new StarMap(8, 16);
            map.AddNode(new StarNode(1, "Alpha Dock", 0f, 0f));
            map.AddNode(new StarNode(2, "Ceres Outpost", 12f, 4f));
            map.AddNode(new StarNode(3, "Helios BioLab", 24f, -3f));
            map.AddNode(new StarNode(4, "Kepler Refinery", 36f, 5f));
            map.AddNode(new StarNode(5, "Vega Colony", 48f, 0f));

            // 1 -> 2
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 120f, 1.0f));
            map.AddEdge(new RouteEdge(102, 1, 2, RouteEdgeKind.Shortcut, 70f, 2.2f));
            // 2 -> 3
            map.AddEdge(new RouteEdge(201, 2, 3, RouteEdgeKind.Safe, 140f, 1.1f));
            map.AddEdge(new RouteEdge(202, 2, 3, RouteEdgeKind.Shortcut, 80f, 2.4f));
            // 3 -> 4
            map.AddEdge(new RouteEdge(301, 3, 4, RouteEdgeKind.Safe, 130f, 1.0f));
            map.AddEdge(new RouteEdge(302, 3, 4, RouteEdgeKind.Shortcut, 75f, 2.3f));
            // 4 -> 5
            map.AddEdge(new RouteEdge(401, 4, 5, RouteEdgeKind.Safe, 110f, 1.0f));
            map.AddEdge(new RouteEdge(402, 4, 5, RouteEdgeKind.Shortcut, 60f, 2.5f));
            // 5 -> 1 (döngüsel rota planı testi)
            map.AddEdge(new RouteEdge(501, 5, 1, RouteEdgeKind.Safe, 160f, 1.0f));
            map.AddEdge(new RouteEdge(502, 5, 1, RouteEdgeKind.Shortcut, 95f, 2.1f));

            return map;
        }
    }
}
