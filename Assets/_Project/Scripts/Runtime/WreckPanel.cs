using UnityEngine;
using Game.Collections;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Yan şeritteki enkazın üstünde ipucunu, hizasında durunca çekme düğmesini veya engelin nedenini çizer.
    /// Katman: <c>Game.Runtime</c>. O(S), 0 GC (S = kopuk parça yuvası).
    /// </summary>
    public sealed class WreckPanel
    {
        private const float Width = 210f;

        private readonly string _trainFullText;
        private GUIStyle _textStyle;
        private GUIStyle _buttonStyle;

        /// <param name="maxWagons">Trende izin verilen en fazla vagon.</param>
        public WreckPanel(int maxWagons)
        {
            _trainFullText = "Tren dolu: en fazla " + maxWagons + " vagon";
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle text, GUIStyle button)
        {
            _textStyle = text;
            _buttonStyle = button;
        }

        /// <param name="chain">Tren; yan şeritte enkaz yoksa bir şey çizilmez.</param>
        /// <param name="camera">Enkazın ekrandaki yerini bulan kamera.</param>
        /// <param name="planeY">Trenin uçtuğu düzlemin yüksekliği.</param>
        /// <param name="speed">Trenin hızı.</param>
        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="screenHeight">Ölçeklenmiş ekran yüksekliği.</param>
        /// <returns>Oyuncu enkazı çekmek istediyse <c>true</c>.</returns>
        public bool Draw(ShipChain chain, Camera camera, float planeY, float speed, float screenWidth, float screenHeight)
        {
            DLNode<ShipModuleState> wreck = chain != null ? chain.FreeWreck : null;
            if (wreck == null || camera == null)
            {
                return false;
            }

            FlightVector2 position = wreck.Value.Position;
            Vector3 screen = camera.WorldToScreenPoint(new Vector3(position.X, planeY, position.Z));
            float x = screen.x * screenWidth / Screen.width;
            float y = screenHeight - (screen.y * screenHeight / Screen.height);
            if (screen.z <= 0f || x < 0f || x > screenWidth || y < 0f || y > screenHeight)
            {
                return false;
            }

            x = Mathf.Clamp(x - (Width * 0.5f), 8f, screenWidth - Width - 8f);
            var hint = new Rect(x, y - 74f, Width, 26f);
            Label(hint, HintText(wreck.Value.DerelictHint), OffWhite);

            var action = new Rect(x, hint.y - 40f, Width, 36f);
            switch (chain.CheckSalvage(speed))
            {
                case SalvageBlock.InProgress:
                    float done = 1f - (wreck.Value.SalvageRemaining / chain.Salvage.PullSeconds);
                    Fill(action, Navy);
                    Fill(new Rect(action.x, action.yMax - 6f, action.width * Mathf.Clamp01(done), 6f), Turquoise);
                    Text(action, "Enkaz çekiliyor", _textStyle, Turquoise);
                    return false;
                case SalvageBlock.ShipMoving:
                    Label(action, "Çekmek için dur", Muted);
                    return false;
                case SalvageBlock.TrainFull:
                    Button(action, "Enkazı Çek", false, Turquoise, _buttonStyle);
                    Label(new Rect(x, action.y - 30f, Width, 26f), _trainFullText, Warning);
                    return false;
                case SalvageBlock.None:
                    return Button(action, "Enkazı Çek", true, Turquoise, _buttonStyle);
                default:
                    return false;
            }
        }

        public static string HintText(DerelictHintKind hint) => hint switch
        {
            DerelictHintKind.CoolingLeak => "Soğutma Sızıntısı",
            DerelictHintKind.FaintLifeSign => "Zayıf Yaşam Sinyali",
            _ => "Ağır Metal",
        };

        private void Label(Rect rect, string text, Color color)
        {
            Fill(rect, Navy);
            Text(rect, text, _textStyle, color);
        }
    }
}
