using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Menü penceresinde basılan düğmenin isteği; işi ekran değil, onu açan sınıf yapar.</summary>
    public enum MenuAction
    {
        None = 0,
        Close,

        /// <summary>Okunan enkaz kaydı kapansın; varsa sıradaki kayıt gelsin.</summary>
        CloseNote,
        OpenLeaderboard,
        ToggleAudio,
        LowerVolume,
        RaiseVolume,
        Restart,
        Quit,

        /// <summary>Sorulan yardım gemisi (yakıt veya kokpit) çağrılsın.</summary>
        AcceptRescue,

        /// <summary>Yakıt tankeri depoyu doldurmak yerine acil paketi getirsin.</summary>
        AcceptFuelPack,
        DeclineRescue,
    }

    /// <summary>
    /// Menü pencerelerinin ortak görünümü (Docs/gorsel-stil.md): karartılmış arka plan, ortalanmış panel, pencere sırası,
    /// başlık ve düğmeler. Her çizim <see cref="Begin"/> ile başlar, <see cref="End"/> ile biter. Katman: <c>Game.Runtime</c>.
    /// <para>Tüm işlemler O(1); stiller bir kez kurulur, sonra 0 GC.</para>
    /// </summary>
    public sealed class MenuWindow
    {
        /// <summary>Yanan pencerenin buz beyazı rengi.</summary>
        public static readonly Color LitWindow = new Color(0.80f, 0.93f, 1f, 1f);

        public const float ButtonHeight = 52f;

        private const float Width = 480f;
        private const float SideMargin = 28f;
        private const float WindowSize = 11f;

        // Bit 1 olan pencere yanar
        private const int WindowPattern = 0x1B66D;
        private const int WindowCount = 20;

        private static readonly Color Dim = new Color(0.02f, 0.03f, 0.06f, 0.62f);
        private static readonly Color Seam = new Color(0.045f, 0.055f, 0.09f, 1f);

        private GUIStyle _titleStyle;
        private GUIStyle _buttonStyle;
        private Matrix4x4 _oldMatrix;

        /// <summary>Paragraf yazısı.</summary>
        public GUIStyle BodyStyle { get; private set; }

        /// <summary>Sola yaslı, satır kaydıran uzun yazı.</summary>
        public GUIStyle ParagraphStyle { get; private set; }

        /// <summary>Sola yaslı satır yazısı.</summary>
        public GUIStyle HintStyle { get; private set; }

        /// <summary>Sağa yaslı satır yazısı.</summary>
        public GUIStyle StatusStyle { get; private set; }

        /// <summary>Menü yazılarını ekranın temel stillerinden bir kez türetir; yalnızca <c>OnGUI</c> içinden çağrılır.</summary>
        public void EnsureStyles(GUIStyle title, GUIStyle body, GUIStyle button)
        {
            if (_titleStyle != null)
            {
                return;
            }

            BodyStyle = body;
            _buttonStyle = button;
            ParagraphStyle = new GUIStyle(body) { fontSize = 17, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _titleStyle = new GUIStyle(title) { fontSize = 30, alignment = TextAnchor.MiddleLeft };
            HintStyle = new GUIStyle(_titleStyle) { fontSize = 18 };
            StatusStyle = new GUIStyle(HintStyle) { alignment = TextAnchor.MiddleRight };
        }

        /// <summary>Arkayı karartır, ölçeği kurar ve başlıklı paneli çizer.</summary>
        /// <returns>Panelin yazı ve düğmelere ayrılan sütunu; yüksekliği panelle aynıdır.</returns>
        public Rect Begin(string title, string status, Color statusColor, float height)
        {
            _oldMatrix = GUI.matrix;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Dim);

            float scale = Mathf.Max(0.6f, Mathf.Min(Screen.height / 900f, Screen.width / 1000f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var panel = new Rect(
                ((Screen.width / scale) - Width) * 0.5f, ((Screen.height / scale) - height) * 0.5f, Width, height);
            Panel(panel);

            // Üst şeritte istasyondaki gibi bir pencere sırası, altında panel derzleri
            var content = new Rect(panel.x + SideMargin, panel.y, panel.width - 48f, panel.height);
            float step = content.width / WindowCount;
            for (int i = 0; i < WindowCount; i++)
            {
                bool lit = ((WindowPattern >> i) & 1) != 0;
                Fill(new Rect(content.x + (i * step) + ((step - WindowSize) * 0.5f), panel.y + 15f, WindowSize, 6f), lit ? LitWindow : Slate);
            }

            Fill(new Rect(panel.x + 6f, panel.y + 34f, panel.width - 6f, 2f), Seam);
            Fill(new Rect(panel.x + 6f, panel.yMax - 54f, panel.width - 6f, 2f), Seam);

            var header = new Rect(content.x, panel.y + 48f, content.width, 40f);
            Text(header, title, _titleStyle, Turquoise);
            Text(header, status, StatusStyle, statusColor);
            return content;
        }

        /// <summary><see cref="Begin"/> öncesindeki ölçeği geri yükler.</summary>
        public void End() => GUI.matrix = _oldMatrix;

        /// <summary>Sütunu kaplayan düğme; <paramref name="top"/> panelin üstünden uzaklıktır.</summary>
        public bool Button(Rect content, float top, string label, bool enabled, Color background, float height = ButtonHeight)
            => UiPainter.Button(new Rect(content.x, content.y + top, content.width, height), label, enabled, background, _buttonStyle);

        /// <summary>Panelin en altındaki ipucu satırı.</summary>
        public void Footer(Rect content, string text, Color color)
            => Text(new Rect(content.x, content.yMax - 42f, content.width, 28f), text, HintStyle, color);
    }
}
