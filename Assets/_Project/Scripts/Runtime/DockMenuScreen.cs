using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>İstasyondaki giriş ve yan düğmelerin isteği; işi ekran değil, onu açan sınıf yapar.</summary>
    public enum DockAction
    {
        None = 0,
        OpenMarket,
        OpenWagons,

        /// <summary>Açık istasyon ekranının yerine rota haritasını koyar.</summary>
        OpenRoute,

        /// <summary>Rota haritasını açar veya kapatır.</summary>
        ToggleRoute,
        OpenLeaderboard,
    }

    /// <summary>
    /// İstasyonda hiçbir menü açık değilken alt ortada duran PAZAR, ROTA, VAGON ve LİDERLİK düğmeleri ile hedef yazısı.
    /// Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>.
    /// <para>Çizim O(1), 0 GC; daire dokusu ilk çizimde bir kez üretilir ve <see cref="Release"/> ile silinir.</para>
    /// </summary>
    public sealed class DockMenuScreen
    {
        private const string LabelMarket = "PAZAR";
        private const string LabelRoute = "ROTA";
        private const string LabelWagons = "VAGON ve\nGELİŞTİRME";
        private const string LabelScores = "LİDERLİK\nTABLOSU";
        private const float RouteSize = 150f;
        private const float SideWidth = 210f;
        private const float SideHeight = 84f;
        private const float ScoreWidth = 150f;
        private const float Gap = 18f;
        private const float BottomMargin = 56f;
        private const float ReferenceHeight = 1080f;
        private const float ReferenceWidth = 1280f;
        private const int CircleTextureSize = 128;

        private Texture2D _circleTexture;
        private GUIStyle _routeStyle;
        private GUIStyle _goalStyle;
        private GUIStyle _buttonStyle;

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle route, GUIStyle goal, GUIStyle button)
        {
            _routeStyle = route;
            _goalStyle = goal;
            _buttonStyle = button;
        }

        /// <param name="goalText">Kazanma hedefinin hazır yazısı.</param>
        public DockAction Draw(string goalText)
        {
            EnsureCircleTexture();

            DockAction action = DockAction.None;
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = ScaleFor(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float centerX = Screen.width / scale * 0.5f;
            float centerY = (Screen.height / scale) - BottomMargin - (RouteSize * 0.5f);
            float sideY = centerY - (SideHeight * 0.5f);
            float sideOffset = (RouteSize * 0.5f) + Gap;

            if (BorderButton(new Rect(centerX - sideOffset - SideWidth, sideY, SideWidth, SideHeight), LabelMarket, Navy, _buttonStyle))
            {
                action = DockAction.OpenMarket;
            }

            if (BorderButton(new Rect(centerX + sideOffset, sideY, SideWidth, SideHeight), LabelWagons, Navy, _buttonStyle))
            {
                action = DockAction.OpenWagons;
            }

            if (BorderButton(new Rect(centerX + sideOffset + SideWidth + Gap, sideY, ScoreWidth, SideHeight), LabelScores, Navy, _buttonStyle))
            {
                action = DockAction.OpenLeaderboard;
            }

            var goalRect = new Rect(centerX - 170f, centerY - (RouteSize * 0.5f) - 46f, 340f, 32f);
            Fill(goalRect, Navy);
            Text(goalRect, goalText, _goalStyle, Turquoise);

            if (RoundButton(new Vector2(centerX, centerY), RouteSize, LabelRoute))
            {
                action = DockAction.ToggleRoute;
            }

            GUI.matrix = oldMatrix;
            return action;
        }

        /// <summary>Daire dokusunu siler; sahne kapanırken çağrılır.</summary>
        public void Release()
        {
            if (_circleTexture != null)
            {
                Object.Destroy(_circleTexture);
            }
        }

        /// <summary>Düğmeler dar ekranda da sığacak ölçek.</summary>
        public static float ScaleFor(float width, float height) => Mathf.Min(height / ReferenceHeight, width / ReferenceWidth);

        /// <summary>Yuvarlak düğmenin köşeleri daireye sayılmaz.</summary>
        public static bool IsInsideCircle(Vector2 point, Vector2 center, float size)
            => (point - center).sqrMagnitude <= size * size * 0.25f;

        private bool RoundButton(Vector2 center, float size, string label)
        {
            var rect = new Rect(center.x - (size * 0.5f), center.y - (size * 0.5f), size, size);
            bool hover = IsInsideCircle(Event.current.mousePosition, center, size);

            Color old = GUI.color;
            GUI.color = OffWhite;
            GUI.DrawTexture(rect, _circleTexture);
            GUI.color = hover ? Color.Lerp(Turquoise, Color.white, 0.3f) : Turquoise;
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f, size - 8f, size - 8f), _circleTexture);
            GUI.color = old;

            Text(rect, label, _routeStyle, Navy);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && hover)
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>Kenarı yumuşatılmış beyaz daire dokusunu yalnızca bir kez üretir. O(n²), sonraki çağrılarda O(1).</summary>
        private void EnsureCircleTexture()
        {
            if (_circleTexture != null)
            {
                return;
            }

            _circleTexture = new Texture2D(CircleTextureSize, CircleTextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[CircleTextureSize * CircleTextureSize];
            float radius = CircleTextureSize * 0.5f;
            for (int py = 0; py < CircleTextureSize; py++)
            {
                for (int px = 0; px < CircleTextureSize; px++)
                {
                    float dx = px + 0.5f - radius;
                    float dy = py + 0.5f - radius;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt((dx * dx) + (dy * dy)));
                    pixels[(py * CircleTextureSize) + px] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            _circleTexture.SetPixels32(pixels);
            _circleTexture.Apply(false, true);
        }
    }
}
