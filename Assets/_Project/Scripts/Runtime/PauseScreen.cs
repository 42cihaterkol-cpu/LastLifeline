using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Duraklatma menüsü. Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public sealed class PauseScreen
    {
        private const float Height = 482f;

        private readonly MenuWindow _window;

        public PauseScreen(MenuWindow window)
        {
            _window = window;
        }

        /// <param name="docked">Tren istasyondaysa <c>true</c>; harita düğmesi yalnızca o zaman açıktır.</param>
        /// <param name="muted">Sesler kapalıysa <c>true</c>.</param>
        public MenuAction Draw(bool docked, bool muted)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("DURAKLATILDI", docked ? "İstasyonda" : "Seferde", Muted, Height);

            if (_window.Button(content, 104f, "Devam Et", true, Turquoise))
            {
                action = MenuAction.Close;
            }

            if (_window.Button(content, 168f, MapLabel(docked), docked, Slate))
            {
                action = MenuAction.OpenMap;
            }

            if (_window.Button(content, 232f, "Liderlik Tablosu", true, Slate))
            {
                action = MenuAction.OpenLeaderboard;
            }

            if (_window.Button(content, 296f, AudioLabel(muted), true, Slate))
            {
                action = MenuAction.ToggleAudio;
            }

            if (_window.Button(content, 360f, "Çıkış", true, Slate))
            {
                action = MenuAction.Quit;
            }

            _window.Footer(content, "ESC: oyuna dön", Muted);
            _window.End();
            return action;
        }

        public static string MapLabel(bool docked) => docked ? "Yıldız Haritası" : "Yıldız Haritası (seferde kilitli)";

        public static string AudioLabel(bool muted) => muted ? "Ses: Kapalı" : "Ses: Açık";
    }
}
