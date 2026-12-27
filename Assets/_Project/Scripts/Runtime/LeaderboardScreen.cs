using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Liderlik tablosu ekranı: ilk 10 kaptan ve altta oyuncunun kendi sırası. Katman: <c>Game.Runtime</c>.
    /// <para>Yazılar <see cref="Refresh"/> içinde kurulur; çizim O(1), 0 GC.</para>
    /// </summary>
    public sealed class LeaderboardScreen
    {
        public const int TopRows = 10;

        /// <summary>Oyuncunun kendi satırının yuvası.</summary>
        public const int PlayerSlot = TopRows;

        private const float Height = 636f;

        private readonly MenuWindow _window;
        private readonly string[] _rankTexts = new string[TopRows + 1];
        private readonly string[] _captainTexts = new string[TopRows + 1];
        private readonly string[] _earningTexts = new string[TopRows + 1];
        private Leaderboard _board;
        private GUIStyle _scoreStyle;
        private GUIStyle _scoreRightStyle;

        public LeaderboardScreen(MenuWindow window)
        {
            _window = window;
        }

        /// <summary>Üstte listelenen kaptan sayısı.</summary>
        public int RowCount { get; private set; }

        public int PlayerRank => _board != null ? _board.PlayerRank : 0;

        /// <summary>Tablodaki kaptan sayısının hazır yazısı.</summary>
        public string StatusText { get; private set; } = string.Empty;

        /// <summary>
        /// Oyuncunun kazancını işler ve satırları yeniler. İlk çağrıda 10.000 rakip üretilir; sonrakilerde yalnızca
        /// yeniden sıralanır. Ortalama O(n log n).
        /// </summary>
        public void Refresh(int playerEarnings)
        {
            _board ??= new Leaderboard();
            _board.SetPlayerEarnings(playerEarnings);

            RowCount = Mathf.Min(TopRows, _board.Count);
            for (int i = 0; i < RowCount; i++)
            {
                SetRow(i, i);
            }

            SetRow(PlayerSlot, _board.PlayerRank - 1);
            StatusText = _board.Count + " kaptan";
        }

        /// <summary>Yuvadaki satırın hazır yazıları. O(1).</summary>
        public void GetRow(int slot, out string rank, out string captain, out string earnings)
        {
            rank = _rankTexts[slot];
            captain = _captainTexts[slot];
            earnings = _earningTexts[slot];
        }

        public MenuAction Draw()
        {
            if (_scoreStyle == null)
            {
                _scoreStyle = new GUIStyle(_window.HintStyle) { fontSize = 19 };
                _scoreRightStyle = new GUIStyle(_scoreStyle) { alignment = TextAnchor.MiddleRight };
            }

            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("LİDERLİK TABLOSU", StatusText, Muted, Height);
            float x = content.x;
            float width = content.width;
            float y = content.y + 98f;

            Text(new Rect(x + 12f, y, 60f, 24f), "Sıra", _window.HintStyle, Muted);
            Text(new Rect(x + 86f, y, 200f, 24f), "Kaptan", _window.HintStyle, Muted);
            Text(new Rect(x, y, width - 12f, 24f), "Yük kazancı", _window.StatusStyle, Muted);
            y += 28f;

            // Oyuncu ilk 10'daysa oradaki satırı da turkuazdır
            for (int i = 0; i < RowCount; i++)
            {
                DrawRow(new Rect(x, y, width, 30f), i, PlayerRank == i + 1);
                y += 33f;
            }

            y += 6f;
            Text(new Rect(x, y, width, 24f), "Senin sıran", _window.HintStyle, Turquoise);
            y += 27f;
            DrawRow(new Rect(x, y, width, 36f), PlayerSlot, true);

            if (_window.Button(content, Height - 47f, "Geri (ESC)", true, Slate, 40f))
            {
                action = MenuAction.Close;
            }

            _window.End();
            return action;
        }

        private void SetRow(int slot, int index)
        {
            LeaderboardEntry entry = _board[index];
            _rankTexts[slot] = (index + 1) + ".";
            _captainTexts[slot] = Leaderboard.GetName(entry.CaptainId);
            _earningTexts[slot] = entry.Earnings + " kr";
        }

        private void DrawRow(Rect rect, int slot, bool isPlayer)
        {
            GetRow(slot, out string rank, out string captain, out string earnings);
            Color text = isPlayer ? Navy : OffWhite;
            Fill(rect, isPlayer ? Turquoise : Row);
            Text(new Rect(rect.x + 12f, rect.y, 74f, rect.height), rank, _scoreStyle, text);
            Text(new Rect(rect.x + 86f, rect.y, rect.width - 206f, rect.height), captain, _scoreStyle, text);
            Text(new Rect(rect.xMax - 132f, rect.y, 120f, rect.height), earnings, _scoreRightStyle, text);
        }
    }
}
