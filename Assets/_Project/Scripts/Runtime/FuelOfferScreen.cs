using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Seferde yakıt bitince çıkan tanker sorusu. Yalnızca çizer ve cevabı bildirir. Katman: <c>Game.Runtime</c>.
    /// Yazılar kurulurken bir kez hazırlanır; çizim O(1), 0 GC.
    /// </summary>
    public sealed class FuelOfferScreen
    {
        private const float Height = 374f;

        private readonly MenuWindow _window;

        public FuelOfferScreen(MenuWindow window, int price)
        {
            _window = window;
            PriceText = price + " kr";
            AcceptText = "Evet, çağır (" + price + " kr)";
        }

        public string PriceText { get; }

        public string AcceptText { get; }

        /// <param name="affordable">Kredi ücrete yetiyorsa <c>true</c>; yetmezse yalnızca reddedilebilir.</param>
        public MenuAction Draw(bool affordable)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin("YAKIT BİTTİ", string.Empty, Muted, Height);

            Text(new Rect(content.x, content.y + 98f, content.width, 28f), "Acil yakıt tankeri çağrılsın mı?", _window.HintStyle, OffWhite);
            var row = new Rect(content.x, content.y + 136f, content.width, 42f);
            Fill(row, Row);
            Text(new Rect(row.x + 14f, row.y, 160f, row.height), "Ücret", _window.HintStyle, Muted);
            Text(new Rect(row.x, row.y, row.width - 14f, row.height), PriceText, _window.StatusStyle, affordable ? Turquoise : Warning);

            if (_window.Button(content, 194f, AcceptText, affordable, Turquoise))
            {
                action = MenuAction.AcceptFuel;
            }

            if (_window.Button(content, 256f, "Hayır, seferi bitir", true, Slate))
            {
                action = MenuAction.DeclineFuel;
            }

            if (!affordable)
            {
                _window.Footer(content, "Yetersiz kredi", Warning);
            }

            _window.End();
            return action;
        }
    }
}
