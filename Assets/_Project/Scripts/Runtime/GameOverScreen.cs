using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Oyun sonu ekranı. Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public sealed class GameOverScreen
    {
        private const float Height = 354f;

        private readonly MenuWindow _window;

        public GameOverScreen(MenuWindow window)
        {
            _window = window;
        }

        public MenuAction Draw()
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("OYUN BİTTİ", "Yakıt tükendi", Warning, Height);

            Text(new Rect(content.x, content.y + 108f, content.width, 30f), "Mekik uzayda yakıtsız kaldı.", _window.BodyStyle, OffWhite);
            if (_window.Button(content, 168f, "Tekrar Oyna", true, Turquoise))
            {
                action = MenuAction.Restart;
            }

            if (_window.Button(content, 232f, "Liderlik Tablosu", true, Slate))
            {
                action = MenuAction.OpenLeaderboard;
            }

            _window.Footer(content, "Enter: tekrar oyna", Muted);
            _window.End();
            return action;
        }
    }
}
