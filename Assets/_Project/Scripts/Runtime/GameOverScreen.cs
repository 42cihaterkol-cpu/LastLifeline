using UnityEngine;
using Game.Simulation;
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

        /// <param name="cause">Oyunun neden bittiği.</param>
        public MenuAction Draw(GameOverCause cause)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("OYUN BİTTİ", StatusOf(cause), Warning, Height);

            Text(new Rect(content.x, content.y + 108f, content.width, 30f), DetailOf(cause), _window.BodyStyle, OffWhite);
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

        /// <summary>Başlığın yanındaki kısa neden.</summary>
        public static string StatusOf(GameOverCause cause) => cause == GameOverCause.HullLost ? "Kokpit parçalandı" : "Yakıt tükendi";

        /// <summary>Nedeni anlatan cümle.</summary>
        public static string DetailOf(GameOverCause cause)
            => cause == GameOverCause.HullLost ? "Mekik uzayda patladı." : "Mekik uzayda yakıtsız kaldı.";
    }
}
