using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Haritadaki kilitli istasyon: yerinde "?" ve altında iki tıklamalı <b>HAT AL</b> düğmesi. Hattın alınıp alınamayacağına
    /// <see cref="TrackNetwork"/> karar verir, satın almayı çağıran yapar; burası çizer ve onayı bekler.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>Düğme yazıları kurucuda hazırlanır; çizim istasyon başına O(E), 0 GC.</para>
    /// </summary>
    public sealed class TrackMapPanel
    {
        private const int PriceCount = 3;
        private const string UnknownLabel = "?";

        private readonly ConfirmTimer _confirm = new ConfirmTimer();
        private readonly string[] _buyTexts = new string[PriceCount];
        private readonly string[] _confirmTexts = new string[PriceCount];
        private GUIStyle _unknownStyle;
        private GUIStyle _buttonStyle;

        /// <param name="economy">Hat ücretleri.</param>
        public TrackMapPanel(EconomyRules economy)
        {
            for (int i = 0; i < PriceCount; i++)
            {
                string price = economy.TrackPrice(i) + " kr";
                _buyTexts[i] = "HAT AL: " + price;
                _confirmTexts[i] = "ONAYLA: " + price;
            }
        }

        /// <summary>Yazı stillerini kurar ve ekran yüksekliğine göre büyütür. İlk çağrıdan sonra 0 GC.</summary>
        public void SetStyle(GUIStyle label)
        {
            if (_unknownStyle == null)
            {
                _unknownStyle = new GUIStyle(label) { fontStyle = FontStyle.Bold };
                _buttonStyle = new GUIStyle(label) { fontStyle = FontStyle.Bold };
            }

            _unknownStyle.fontSize = label.fontSize * 4;
            _buttonStyle.fontSize = label.fontSize;
        }

        /// <summary>Düğmenin yazısı: sıradaki ücret, ilk tıklamadan sonra onay. O(1), 0 GC.</summary>
        public string LabelOf(int nodeId, TrackNetwork tracks)
        {
            int price = Mathf.Min(tracks.BoughtCount, PriceCount - 1);
            return _confirm.IsArmed(nodeId, ConfirmKind.BuyTrack) ? _confirmTexts[price] : _buyTexts[price];
        }

        /// <summary>Düğmeye basıldı; süresi içindeki ikinci basışta <c>true</c>. O(1), 0 GC.</summary>
        public bool Press(int nodeId, float now)
        {
            Tick(now);
            return _confirm.Press(nodeId, ConfirmKind.BuyTrack, now) == ConfirmStep.Execute;
        }

        /// <summary>Süresi dolan onayı kaldırır; harita açıkken her çizimde çağrılır. O(1), 0 GC.</summary>
        public void Tick(float now)
        {
            if (_confirm.HasExpired(now))
            {
                _confirm.Clear();
            }
        }

        /// <summary>Bekleyen onayı iptal eder (harita kapandı). O(1), 0 GC.</summary>
        public void Reset() => _confirm.Clear();

        /// <summary>İstasyonun yerine "?" ve altına düğmeyi çizer.</summary>
        /// <param name="nodeId">Kilitli istasyon.</param>
        /// <param name="tracks">Kilitler ve sıradaki ücret.</param>
        /// <param name="credits">Oyuncunun kredisi.</param>
        /// <param name="center">İstasyonun ekrandaki yeri.</param>
        /// <param name="button">Düğmenin yeri.</param>
        /// <returns>Oyuncu satın almayı onayladıysa <c>true</c>.</returns>
        public bool Draw(int nodeId, TrackNetwork tracks, int credits, Vector2 center, Rect button)
        {
            float size = _unknownStyle.fontSize * 1.5f;
            Text(new Rect(center.x - (size * 0.5f), center.y - (size * 0.5f), size, size), UnknownLabel, _unknownStyle, Muted);

            bool canBuy = tracks.Check(nodeId, true, credits) == TrackPurchaseResult.Success;
            bool armed = _confirm.IsArmed(nodeId, ConfirmKind.BuyTrack);
            return Button(button, LabelOf(nodeId, tracks), canBuy, armed ? Turquoise : Slate, _buttonStyle)
                && Press(nodeId, Time.unscaledTime);
        }

        /// <summary>Kilitli istasyona tıklanınca ne yapılacağını anlatan uyarı. O(1), 0 GC.</summary>
        public static string HintOf(TrackPurchaseResult result) => result switch
        {
            TrackPurchaseResult.Success => "Bu istasyon kilitli: önce altındaki HAT AL düğmesine iki kez bas.",
            TrackPurchaseResult.NoOpenNeighbour => "Bu istasyon kilitli: önce komşusunu keşfet, sonra hattını al.",
            TrackPurchaseResult.NotEnoughCredits => "Bu istasyon kilitli: hattını almak için kredin yetmiyor.",
            TrackPurchaseResult.NotLocked => "Bu istasyonun hattı zaten var.",
            _ => "Hat yalnızca istasyondayken alınır.",
        };
    }
}
