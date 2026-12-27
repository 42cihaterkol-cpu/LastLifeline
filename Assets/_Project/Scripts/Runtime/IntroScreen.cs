using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Yeni oyunun başında bir kez çıkan giriş yazısı. Yalnızca çizer ve basılan düğmeyi bildirir. Katman:
    /// <c>Game.Runtime</c>. Çizim O(1), 0 GC.
    /// </summary>
    public sealed class IntroScreen
    {
        private const float Height = 382f;
        private const float TextHeight = 150f;

        private readonly MenuWindow _window;

        public IntroScreen(MenuWindow window, string text)
        {
            _window = window;
            Text = text;
        }

        public string Text { get; }

        public MenuAction Draw()
        {
            Rect content = _window.Begin("LAST LIFELINE", string.Empty, Muted, Height);
            UiPainter.Text(new Rect(content.x, content.y + 100f, content.width, TextHeight), Text, _window.ParagraphStyle, OffWhite);
            MenuAction action = _window.Button(content, 262f, "Başla", true, Turquoise) ? MenuAction.Close : MenuAction.None;
            _window.End();
            return action;
        }
    }
}
