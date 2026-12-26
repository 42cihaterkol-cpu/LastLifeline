using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Kazanma hedefi dolunca çıkan ekran. Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>.
    /// Çizim O(1), 0 GC.
    /// </summary>
    public sealed class VictoryScreen
    {
        private const float BaseHeight = 414f;
        private const float StoryHeight = 58f;

        private readonly MenuWindow _window;

        /// <param name="window">Ortak menü penceresi.</param>
        /// <param name="story">Hikâyenin zafer cümlesi; boşsa yeri de açılmaz.</param>
        public VictoryScreen(MenuWindow window, string story = "")
        {
            _window = window;
            StoryText = story;
        }

        /// <summary>Hikâyenin zafer cümlesi.</summary>
        public string StoryText { get; }

        /// <summary>Teslimat kazancının hazır yazısı.</summary>
        public string EarningsText { get; private set; } = string.Empty;

        /// <summary>Kazancı yazıya çevirir; ekran açılırken bir kez çağrılır.</summary>
        public void SetEarnings(int earnings) => EarningsText = earnings + " kr";

        public MenuAction Draw()
        {
            MenuAction action = MenuAction.None;
            float storyHeight = string.IsNullOrEmpty(StoryText) ? 0f : StoryHeight;
            Rect content = _window.Begin("HAT YENİDEN KURULDU", string.Empty, Muted, BaseHeight + storyHeight);
            if (storyHeight > 0f)
            {
                Text(new Rect(content.x, content.y + 98f, content.width, StoryHeight - 8f), StoryText, _window.ParagraphStyle, OffWhite);
            }


            var row = new Rect(content.x, content.y + 102f + storyHeight, content.width, 46f);
            Fill(row, Row);
            Text(new Rect(row.x + 14f, row.y, 220f, row.height), "Teslimat kazancı", _window.HintStyle, OffWhite);
            Text(new Rect(row.x, row.y, row.width - 14f, row.height), EarningsText, _window.StatusStyle, Turquoise);

            if (_window.Button(content, 164f + storyHeight, "Liderlik Tablosu", true, Slate))
            {
                action = MenuAction.OpenLeaderboard;
            }

            if (_window.Button(content, 228f + storyHeight, "Devam Et", true, Turquoise))
            {
                action = MenuAction.Close;
            }

            if (_window.Button(content, 292f + storyHeight, "Yeniden Başla", true, Slate))
            {
                action = MenuAction.Restart;
            }

            _window.Footer(content, "ESC: oyuna dön", Muted);
            _window.End();
            return action;
        }
    }
}
