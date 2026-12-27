using System;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Uçuş ekranının yazıları. Sayılar kurucuda bir kez yazıya çevrilir; diğerleri yalnızca gösterdikleri değer değişince
    /// yeniden kurulur. Katman: <c>Game.Runtime</c>. Tüm sorgular O(1); değer değişmedikçe 0 GC.
    /// </summary>
    public sealed class HudTexts
    {
        private const int NumberCount = 600;

        private readonly string[] _whole = new string[NumberCount];
        private readonly string[] _tenth = new string[NumberCount];
        private readonly string[] _kits;
        private int _credits = int.MinValue;
        private string _creditText;
        private int _income = int.MinValue;
        private int _loss = int.MinValue;
        private string _incomeText;
        private int _nextStop = int.MinValue;
        private int _edgeCount = int.MinValue;
        private string _nextStopText;
        private int _detached = -1;
        private string _detachedText = string.Empty;
        private string _notice;
        private string _repair;
        private string _footerText;

        /// <param name="maxRepairKits">Taşınabilecek en fazla tamir kiti.</param>
        public HudTexts(int maxRepairKits = ShipChain.MaxRepairKits)
        {
            _kits = new string[maxRepairKits + 1];
            for (int i = 0; i < NumberCount; i++)
            {
                _whole[i] = i.ToString();
                _tenth[i] = (i * 0.1f).ToString("F1");
            }

            for (int i = 0; i < _kits.Length; i++)
            {
                _kits[i] = i + "/" + maxRepairKits;
            }
        }

        /// <summary>Hazır diziden yazı verir; sınır dışı sayılar en yakın uca yuvarlanır.</summary>
        public static string Pick(string[] texts, int value) => texts[Math.Max(0, Math.Min(texts.Length - 1, value))];

        public string Whole(int value) => Pick(_whole, value);

        /// <summary>Kalan süre; yukarı yuvarlanır.</summary>
        public string Seconds(float seconds) => Pick(_whole, (int)Math.Ceiling(seconds));

        /// <summary>Virgülden sonra bir basamaklı hız.</summary>
        public string Speed(float speed) => Pick(_tenth, (int)Math.Round((double)(speed * 10f)));

        public string Kits(int count) => Pick(_kits, count);

        public string Credits(int credits)
        {
            if (credits != _credits)
            {
                _credits = credits;
                _creditText = credits + " kr";
            }

            return _creditText;
        }

        /// <summary>Beklenen gelir; hasar yüzünden kayıp varsa parantez içinde yazar.</summary>
        public string Income(int income, int loss)
        {
            if (income != _income || loss != _loss)
            {
                _income = income;
                _loss = loss;
                _incomeText = loss > 0 ? "+" + income + " kr  (-" + loss + ")" : "+" + income + " kr";
            }

            return _incomeText;
        }

        /// <summary>İstasyondayken sıradaki durak ve kalan etap sayısı.</summary>
        public string NextStop(int stationId, string stationName, int edgeCount)
        {
            if (stationId != _nextStop || edgeCount != _edgeCount)
            {
                _nextStop = stationId;
                _edgeCount = edgeCount;
                _nextStopText = $"D / W: {stationName} (kalan {edgeCount} etap)";
            }

            return _nextStopText;
        }

        public string Detached(int count)
        {
            if (count != _detached)
            {
                _detached = count;
                _detachedText = "Kopuk vagon: " + count;
            }

            return _detachedText;
        }

        /// <summary>En alttaki durum satırı; tamir mesajı varsa durumun yanına eklenir.</summary>
        public string Footer(string notice, string repair)
        {
            if (string.IsNullOrEmpty(repair))
            {
                return notice;
            }

            if (!ReferenceEquals(notice, _notice) || !ReferenceEquals(repair, _repair))
            {
                _notice = notice;
                _repair = repair;
                _footerText = $"{notice}  |  {repair}";
            }

            return _footerText;
        }
    }
}
