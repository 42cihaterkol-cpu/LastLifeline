using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Seferde yakıt veya kokpit canı bitince çıkan yardım sorusu. Yalnızca çizer ve cevabı bildirir. Katman:
    /// <c>Game.Runtime</c>. Yazılar kurulurken veya ücret değişince hazırlanır; çizim O(1), 0 GC.
    /// Tankerde ikinci bir seçenek (acil paket) çıkabilir; o zaman ücret satırının yerini paketin düğmesi alır.
    /// </summary>
    public sealed class FuelOfferScreen
    {
        private const float Height = 374f;

        private readonly MenuWindow _window;

        private readonly string _title;
        private readonly string _question;
        private readonly string _declineText;
        private int _fullTankUnits = -1;
        private int _fullTankPrice = -1;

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

        /// <summary>Acil paket düğmesinin yazısı.</summary>
        public string PackText { get; private set; }

        /// <summary>Acil paketin yazısını kurar; paket sabit olduğu için bir kez çağrılır.</summary>
        public void SetPack(float fuel, int price) => PackText = "Acil paket: " + Mathf.CeilToInt(fuel) + " yakıt (" + price + " kr)";

        /// <summary>
        /// Depoyu doldurma yazılarını yeniler. Kalkışta çağrılır; yolda depo küçüldüyse soru açılırken bir kez daha kurulur.
        /// Değer aynıysa 0 GC.
        /// </summary>
        public void SetFullTank(float fuel, int price)
        {
            int units = Mathf.CeilToInt(fuel);
            if (units == _fullTankUnits && price == _fullTankPrice)
            {
                return;
            }

            _fullTankUnits = units;
            _fullTankPrice = price;
            PriceText = price + " kr";
            AcceptText = "Depoyu doldur: " + units + " yakıt (" + price + " kr)";
        }

        /// <summary>Parası yetmeyen oyuncuya sunulan yakıt yardımının yazıları; soru açılırken kurulur.</summary>
        /// <param name="fuel">Verilecek yakıt.</param>
        /// <param name="credits">Oyuncunun kalan parası; hepsi alınır.</param>
        public void SetBrokeHelp(float fuel, int credits)
        {
            _fullTankUnits = -1; // sonraki teklif yazıları yeniden kursun
            PriceText = credits > 0 ? "Kalan paran: " + credits + " kr" : "Bedava";
            AcceptText = "Yardım iste: " + Mathf.CeilToInt(fuel) + " yakıt";
        }

        /// <param name="affordable">Kredi ücrete yetiyorsa <c>true</c>; yetmezse bu düğme kapalıdır.</param>
        /// <param name="showPack">Acil paket sunuluyor mu.</param>
        /// <param name="packAffordable">Kredi acil pakete yetiyor mu.</param>
        public MenuAction Draw(bool affordable, bool showPack = false, bool packAffordable = false)
        {
            MenuAction action = MenuAction.None;
            Rect content = _window.Begin(_title, string.Empty, Muted, Height);

            Text(new Rect(content.x, content.y + 98f, content.width, 28f), _question, _window.HintStyle, OffWhite);
            if (showPack)
            {
                if (_window.Button(content, 132f, PackText, packAffordable, Turquoise))
                {
                    action = MenuAction.AcceptFuelPack;
                }
            }
            else
            {
                var row = new Rect(content.x, content.y + 136f, content.width, 42f);
                Fill(row, Row);
                Text(new Rect(row.x + 14f, row.y, 160f, row.height), "Ücret", _window.HintStyle, Muted);
                Text(new Rect(row.x, row.y, row.width - 14f, row.height), PriceText, _window.StatusStyle, affordable ? Turquoise : Warning);
            }

            if (_window.Button(content, 194f, AcceptText, affordable, Turquoise))
            {
                action = MenuAction.AcceptRescue;
            }

            if (_window.Button(content, 256f, _declineText, true, Slate))
            {
                action = MenuAction.DeclineRescue;
            }

            if (!affordable && !(showPack && packAffordable))
            {
                _window.Footer(content, "Yetersiz kredi", Warning);
            }

            _window.End();
            return action;
        }
    }
}
