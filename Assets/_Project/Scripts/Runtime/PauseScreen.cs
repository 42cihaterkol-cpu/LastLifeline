using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Duraklatma menüsü. Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. Ses yazıları kurulurken
    /// hazırlanır; çizim O(1), 0 GC.
    /// </summary>
    public sealed class PauseScreen
    {
        private const float Height = 418f;
        private const float AudioTop = 232f;
        private const float StepWidth = 64f;
        private const float Gap = 8f;

        private readonly MenuWindow _window;
        private readonly int _volumeStep;
        private readonly string[] _volumeLabels;

        /// <param name="window">Ortak menü penceresi.</param>
        /// <param name="volumeStep">Ses düğmelerinin değiştirdiği yüzde.</param>
        public PauseScreen(MenuWindow window, int volumeStep)
        {
            _window = window;
            _volumeStep = volumeStep;
            _volumeLabels = new string[(VolumeSetting.MaxPercent / volumeStep) + 1];
            for (int i = 0; i < _volumeLabels.Length; i++)
            {
                _volumeLabels[i] = "Ses: %" + (i * volumeStep);
            }
        }

        /// <param name="docked">Tren istasyondaysa <c>true</c>.</param>
        /// <param name="volume">Oyuncunun ses ayarı.</param>
        public MenuAction Draw(bool docked, VolumeSetting volume)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("DURAKLATILDI", docked ? "İstasyonda" : "Seferde", Muted, Height);

            if (_window.Button(content, 104f, "Devam Et", true, Turquoise))
            {
                action = MenuAction.Close;
            }

            if (_window.Button(content, 168f, "Liderlik Tablosu", true, Slate))
            {
                action = MenuAction.OpenLeaderboard;
            }

            MenuAction audio = DrawVolume(content, volume);
            if (audio != MenuAction.None)
            {
                action = audio;
            }

            if (_window.Button(content, 296f, "Çıkış", true, Slate))
            {
                action = MenuAction.Quit;
            }

            _window.Footer(content, "ESC: oyuna dön", Muted);
            _window.End();
            return action;
        }

        /// <summary>Kapalıyken "Kapalı", açıkken düzeyi yazan hazır yazı. O(1), 0 GC.</summary>
        public string AudioLabel(VolumeSetting volume)
            => volume.IsMuted ? "Ses: Kapalı" : _volumeLabels[volume.Percent / _volumeStep];

        /// <summary>Kıs, aç/kapat ve yükselt düğmeleri; ortadakinin altındaki çubuk düzeyi gösterir.</summary>
        private MenuAction DrawVolume(Rect content, VolumeSetting volume)
        {
            var lower = new Rect(content.x, content.y, StepWidth, content.height);
            var middle = new Rect(lower.xMax + Gap, content.y, content.width - (2f * (StepWidth + Gap)), content.height);
            var raise = new Rect(middle.xMax + Gap, content.y, StepWidth, content.height);

            MenuAction action = MenuAction.None;
            if (_window.Button(lower, AudioTop, "-", volume.CanLower, Slate))
            {
                action = MenuAction.LowerVolume;
            }

            if (_window.Button(middle, AudioTop, AudioLabel(volume), true, Slate))
            {
                action = MenuAction.ToggleAudio;
            }

            if (_window.Button(raise, AudioTop, "+", volume.CanRaise, Slate))
            {
                action = MenuAction.RaiseVolume;
            }

            Fill(new Rect(middle.x, middle.y + AudioTop + MenuWindow.ButtonHeight - 4f, middle.width * volume.Output, 4f), Turquoise);
            return action;
        }
    }
}
