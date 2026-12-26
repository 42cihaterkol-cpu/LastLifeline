using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Enkaz istasyona ulaşınca ekranın ortasında çıkan kayıt: üstte nereden çıktığı, altında kaydın kendisi. Sırayı
    /// <see cref="StoryLog"/>, yazıları <see cref="StoryDefinition"/> tutar. Yalnızca çizer ve basılan düğmeyi bildirir.
    /// Katman: <c>Game.Runtime</c>. Çizim O(1), 0 GC.
    /// </summary>
    public sealed class StoryNoteScreen
    {
        private const float Height = 354f;

        private readonly MenuWindow _window;
        private readonly StoryDefinition _story;
        private readonly StoryLog _log;

        public StoryNoteScreen(MenuWindow window, StoryDefinition story, StoryLog log)
        {
            _window = window;
            _story = story;
            _log = log;
        }

        /// <summary>Kaydın nereden çıktığı; bekleyen kayıt yoksa boş.</summary>
        public string NoteText => _log.HasNote ? _story.NoteFor(_log.Source) : string.Empty;

        /// <summary>Kaydın kendisi; bekleyen kayıt yoksa boş.</summary>
        public string LogText => _log.HasNote ? _story.WreckLog(_log.Current) : string.Empty;

        public MenuAction Draw()
        {
            Rect content = _window.Begin("ENKAZ KAYDI", string.Empty, Muted, Height);
            Text(new Rect(content.x, content.y + 100f, content.width, 44f), NoteText, _window.ParagraphStyle, Muted);
            Text(new Rect(content.x, content.y + 154f, content.width, 66f), LogText, _window.ParagraphStyle, OffWhite);
            MenuAction action = _window.Button(content, 234f, "Kapat", true, Turquoise) ? MenuAction.CloseNote : MenuAction.None;
            _window.End();
            return action;
        }
    }
}
