using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Seferde yakıt veya kokpit canı bitince çıkan yardım sorusu. Yalnızca çizer ve cevabı bildirir. Katman:
    /// <c>Game.Runtime</c>. Yazılar kurulurken veya ücret değişince hazırlanır; çizim O(1), 0 GC.
    /// </summary>
    public sealed class FuelOfferScreen
    {
        private const float Height = 374f;

        private readonly MenuWindow _window;

        private readonly string _title;
        private readonly string _question;
        private readonly string _declineText;

        /// <param name="window">Ortak menü penceresi.</param>
        /// <param name="price">Yardımın ücreti (kr).</param>
        /// <param name="title">Pencerenin başlığı.</param>
        /// <param name="question">Oyuncuya sorulan soru.</param>
        /// <param name="declineText">Reddetme düğmesi.</param>
        public FuelOfferScreen(
            MenuWindow window, int price, string title = "YAKIT BİTTİ", string question = "Acil yakıt tankeri çağrılsın mı?",
            string declineText = "Hayır, seferi bitir")
        {
            _window = window;
            _title = title;
            _question = question;
            _declineText = declineText;
            SetPrice(price);
        }

        public string PriceText { get; private set; }

        public string AcceptText { get; private set; }

        /// <summary>Ücret yazılarını yeniler; uçuşta değil, kalkışta çağrılır.</summary>
        public void SetPrice(int price)
        {
            PriceText = price + " kr";
            AcceptText = "Evet, çağır (" + price + " kr)";
        }

        /// <param name="affordable">Kredi ücrete yetiyorsa <c>true</c>; yetmezse yalnızca reddedilebilir.</param>
        public MenuAction Draw(bool affordable)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin(_title, string.Empty, Muted, Height);

            Text(new Rect(content.x, content.y + 98f, content.width, 28f), _question, _window.HintStyle, OffWhite);
            var row = new Rect(content.x, content.y + 136f, content.width, 42f);
            Fill(row, Row);
            Text(new Rect(row.x + 14f, row.y, 160f, row.height), "Ücret", _window.HintStyle, Muted);
            Text(new Rect(row.x, row.y, row.width - 14f, row.height), PriceText, _window.StatusStyle, affordable ? Turquoise : Warning);

            if (_window.Button(content, 194f, AcceptText, affordable, Turquoise))
            {
                action = MenuAction.AcceptRescue;
            }

            if (_window.Button(content, 256f, _declineText, true, Slate))
            {
                action = MenuAction.DeclineRescue;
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
