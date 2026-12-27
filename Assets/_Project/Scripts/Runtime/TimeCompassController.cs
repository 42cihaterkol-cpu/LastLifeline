using UnityEngine;
using UnityEngine.InputSystem;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Zaman Pusulası: seferde <c>FixedUpdate</c> içinde <see cref="BlackBoxRecorder"/> kaydı tutar, <c>Z</c> basılı
    /// tutulunca treni en fazla 10 saniye geri sarar, mavi ekran tonu ve geri sayım çizer. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <see cref="DefaultExecutionOrder"/> (<c>100</c>): kayıt, o adımın uçuş, zincir ve savaş hesapları bittikten sonra alınır.
    /// Kayıt O(n), geri sarma adımı O(n² + V) (V = vagon görseli); ikisi de 0 GC.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class TimeCompassController : MonoBehaviour
    {
        private static readonly Color ScreenTint = new Color(0.10f, 0.38f, 0.95f, 0.26f);
        private static readonly Color PanelNavy = new Color(0.05f, 0.08f, 0.16f, 0.88f);
        private static readonly Color Slate = new Color(0.17f, 0.23f, 0.36f, 1f);
        private static readonly Color Turquoise = new Color(0.25f, 0.82f, 0.88f, 1f);
        private static readonly Color OffWhite = new Color(0.92f, 0.94f, 0.97f, 1f);

        private readonly BlackBoxRecorder _recorder = new BlackBoxRecorder();
        private RewindCharge _charge = new RewindCharge();
        // Yanlışlıkla dokunuş kredi harcatmasın
        private float _holdSeconds;

        // 3 iken 10 saniyelik kayıt yaklaşık 3,3 saniyede sarılır
        private int _recordsPerStep = 1;
        private string _noCreditsText = string.Empty;
        private readonly string[] _countdownTexts = new string[(BlackBoxRecorder.Seconds * 10) + 1];

        private StarMapAndHudController _hud;
        private ShipController _ship;
        private ShipChainController _chain;
        private CorridorDefenseController _defense;
        private bool _rewinding;
        private bool _startRequested;
        private bool _holding;
        private float _heldFor;
        private int _recordsAtStart;
        private GUIStyle _titleStyle;
        private GUIStyle _numberStyle;

        /// <summary>Tren şu an geri sarılıyorsa <c>true</c>. O(1).</summary>
        public bool IsRewinding => _rewinding;

        /// <summary>Bu seferin geri sarma hakkı duruyorsa <c>true</c>. O(1).</summary>
        public bool IsReady => _charge.IsReady;

        /// <summary>Sahne bileşenlerini bağlar; HUD, <c>Awake</c> içinde bir kez çağırır. O(1).</summary>
        public void Initialize(
            StarMapAndHudController hud, ShipController ship, ShipChainController chain, CorridorDefenseController defense,
            int rewindPrice, float holdSeconds, int recordsPerStep)
        {
            _holdSeconds = holdSeconds;
            _recordsPerStep = Mathf.Max(1, recordsPerStep);
            _hud = hud;
            _ship = ship;
            _chain = chain;
            _defense = defense;
            _charge = new RewindCharge(rewindPrice);
            _noCreditsText = "Zaman Pusulası için " + rewindPrice + " kr gerekir.";
        }

        /// <summary>İstasyona kenetlenince hakkı yeniler ve eski seferin kayıtlarını siler. O(1), 0 GC.</summary>
        public void RenewAtStation()
        {
            EndRewind();
            _charge.Renew();
            _recorder.Clear();
        }

        /// <summary>
        /// Yakıt tankeri çağrılınca eski kayıtları siler: geri sarma, parası ödenmiş dolumun öncesine dönemez.
        /// Hak değişmez. O(1), 0 GC.
        /// </summary>
        public void ForgetRecords() => _recorder.Clear();

        private void Awake()
        {
            useGUILayout = false;
            for (int i = 0; i < _countdownTexts.Length; i++)
            {
                _countdownTexts[i] = (i / 10) + "," + (i % 10) + " sn";
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            // Ctrl+Z istasyondaki rota geri almasıdır; burada sayılmaz
            bool held = kb != null && kb.zKey.isPressed && !kb.leftCtrlKey.isPressed && !kb.rightCtrlKey.isPressed;

            if (_rewinding)
            {
                if (!held)
                {
                    EndRewind();
                }

                return;
            }

            if (!held || !_hud.CanUseTimeCompass)
            {
                _holding = false;
                _startRequested = false;
                return;
            }

            if (kb.zKey.wasPressedThisFrame)
            {
                RewindBlock block = _charge.Check(_hud.IsGameOver, _hud.Plan.IsDocked, _recorder.Count, _hud.Wallet);
                _holding = block == RewindBlock.None;
                _heldFor = 0f;
                if (!_holding)
                {
                    _hud.ShowWarning(BlockText(block));
                }
            }

            if (_holding)
            {
                _heldFor += Time.deltaTime;
                if (_heldFor >= _holdSeconds)
                {
                    _holding = false;
                    _startRequested = true;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_hud == null || _ship == null || _ship.Simulation == null || _chain == null || _chain.Chain == null)
            {
                return;
            }

            if (_startRequested)
            {
                _startRequested = false;
                _rewinding = _charge.TryUse(_hud.IsGameOver, _hud.Plan.IsDocked, _recorder.Count, _hud.Wallet) == RewindBlock.None;
                if (_rewinding)
                {
                    _recordsAtStart = _recorder.Count;
                    SetWorldRewinding(true);
                    _hud.BeginTelegraphRewind();
                }
            }

            if (_rewinding)
            {
                StepRewind();
            }
            else if (!_hud.IsGameOver && _hud.IsVoyageActive && !_hud.IsWaitingForTanker)
            {
                ShipFlightState flight = _ship.CurrentState;
                _recorder.Record(_chain.Chain, in flight, _hud.VoyageProgress, _hud.WorldEvents);
            }
        }

        private void OnDisable()
        {
            EndRewind();
        }

        private void OnGUI()
        {
            GUI.depth = -10; // HUD'un üstünde
            if (!_rewinding || Event.current.type != EventType.Repaint)
            {
                return;
            }

            EnsureStyles();
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), ScreenTint);

            float scale = Mathf.Max(1f, Screen.height / 900f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var panel = new Rect(((Screen.width / scale) - 280f) * 0.5f, 250f, 280f, 112f);
            Fill(panel, PanelNavy);
            Fill(new Rect(panel.x, panel.y, 6f, panel.height), Turquoise);
            DrawText(new Rect(panel.x, panel.y + 8f, panel.width, 24f), "GERİ SARILIYOR", _titleStyle, Turquoise);

            float left = _recorder.SecondsRecorded;
            DrawText(new Rect(panel.x, panel.y + 32f, panel.width, 54f),
                _countdownTexts[Mathf.Clamp(Mathf.CeilToInt(left * 10f), 0, _countdownTexts.Length - 1)], _numberStyle, OffWhite);

            var track = new Rect(panel.x + 24f, panel.yMax - 18f, panel.width - 42f, 6f);
            Fill(track, Slate);
            Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(left / BlackBoxRecorder.Seconds), track.height), Turquoise);
            GUI.matrix = oldMatrix;
        }

        private void StepRewind()
        {
            if (!_recorder.TryRewind(
                _chain.Chain, _recordsPerStep, out ShipFlightState flight, out float progress, _hud.WorldEvents))
            {
                EndRewind();
                return;
            }

            _ship.Simulation.Reset(flight);
            _chain.SyncViewsAfterRewind();
            _hud.RestoreVoyage(progress, flight.CorridorDistance);
        }

        private void EndRewind()
        {
            if (_rewinding)
            {
                _rewinding = false;
                SetWorldRewinding(false);
                _hud.EndTelegraphRewind((_recordsAtStart - _recorder.Count) / (float)BlackBoxRecorder.RecordsPerSecond);
            }
        }

        /// <summary>Geri sarılırken uçuş, zincir ve savunma kendi adımını atmaz; tehditler başlangıçta temizlenir.</summary>
        private void SetWorldRewinding(bool rewinding)
        {
            _ship.SetRewinding(rewinding);
            _chain.SetRewinding(rewinding);
            if (_defense != null)
            {
                _defense.SetRewinding(rewinding);
            }
        }

        private string BlockText(RewindBlock block) => block switch
        {
            RewindBlock.AlreadyUsed => "Zaman Pusulası bu sefer kullanıldı; istasyonda yenilenir.",
            RewindBlock.NotEnoughCredits => _noCreditsText,
            RewindBlock.TooShort => "Geri sarmak için henüz erken.",
            _ => string.Empty,
        };

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _titleStyle.normal.textColor = Color.white;
            _numberStyle = new GUIStyle(_titleStyle) { fontSize = 42 };
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void DrawText(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = old;
        }
    }
}
