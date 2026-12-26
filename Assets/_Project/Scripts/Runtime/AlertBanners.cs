using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Vagon çubuğunun altında yanıp sönen kırmızı sistem uyarıları. Hangi uyarının görüneceğine <see cref="SystemAlerts"/>
    /// karar verir; burası yazıyı seçer ve çizer. Katman: <c>Game.Runtime</c>.
    /// <para>Yazılar kurucuda hazırlanır; çizim O(1), 0 GC.</para>
    /// </summary>
    public sealed class AlertBanners
    {
        /// <summary>Ekranın ortasındaki şeridin genişliği.</summary>
        public const float Width = 440f;

        private const float Height = 26f;
        private const float Gap = 3f;
        private const string MassRaidText = "TOPLU BASKIN: Korsan filosu yaklaşıyor!";

        // Kırmızı uyarı paleti (sarı yok)
        private static readonly Color BackDim = new Color(0.28f, 0.04f, 0.06f, 0.90f);
        private static readonly Color BackBright = new Color(0.55f, 0.08f, 0.11f, 0.96f);
        private static readonly Color RedDim = new Color(0.82f, 0.14f, 0.18f, 1f);
        private static readonly Color RedBright = new Color(1.00f, 0.24f, 0.26f, 1f);

        // [vagon türü] veya [trendeki sıra, vagon türü]
        private readonly string[] _detachedTexts;
        private readonly string[] _destroyedTexts;
        private readonly string[,] _couplingTexts;
        private readonly string _fuelLowText;
        private readonly string[,] _healthTexts;
        private readonly string[,] _bioTexts;
        private readonly string[,] _ammoTexts;
        private GUIStyle _labelStyle;
        private GUIStyle _textStyle;

        /// <param name="kindLabels">Sırası <see cref="ModuleKind"/> değeri olan kısa vagon adları.</param>
        public AlertBanners(string[] kindLabels)
            : this(kindLabels, AlertTuning.Default)
        {
        }

        /// <param name="kindLabels">Sırası <see cref="ModuleKind"/> değeri olan kısa vagon adları.</param>
        /// <param name="tuning">Yazılarda geçen eşikler; <see cref="SystemAlerts"/> ile aynı olmalıdır.</param>
        public AlertBanners(string[] kindLabels, in AlertTuning tuning)
        {
            _fuelLowText = "YAKIT KRİTİK: %" + tuning.LowFuelPercent + " altı!";
            int kinds = kindLabels.Length;
            _detachedTexts = new string[kinds];
            _destroyedTexts = new string[kinds];
            _couplingTexts = new string[ShipChain.MaxChainLength, kinds];
            _healthTexts = new string[ShipChain.MaxChainLength, kinds];
            _bioTexts = new string[ShipChain.MaxChainLength, kinds];
            _ammoTexts = new string[ShipChain.MaxChainLength, kinds];
            for (int k = 0; k < kinds; k++)
            {
                string label = kindLabels[k];
                _detachedTexts[k] = "VAGON KOPTU: " + label + " — Geri dönüp kenetle";
                _destroyedTexts[k] = "VAGON PATLADI: " + label;
                for (int w = 0; w < ShipChain.MaxChainLength; w++)
                {
                    string prefix = w == 0 ? label : "#" + w + " " + label;
                    _couplingTexts[w, k] = "Bağlantı tehlikede: " + prefix;
                    _healthTexts[w, k] = prefix + ": Can %" + tuning.LowHealthPercent + " altı!";
                    _bioTexts[w, k] = prefix + ": Süre " + tuning.LowBioSeconds + " sn altı!";
                    _ammoTexts[w, k] = prefix + ": Mermi %" + tuning.LowAmmoPercent + " altı!";
                }
            }
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle label, GUIStyle text)
        {
            _labelStyle = label;
            _textStyle = text;
        }

        /// <summary>Uyarının hazır yazısı. O(1), 0 GC.</summary>
        public string TextOf(in SystemAlertEntry alert)
        {
            int kind = Mathf.Clamp((int)alert.ModuleKind, 0, _detachedTexts.Length - 1);
            int wagon = Mathf.Clamp(alert.WagonIndex, 0, ShipChain.MaxChainLength - 1);
            return alert.Kind switch
            {
                SystemAlertKind.MassRaid => MassRaidText,
                SystemAlertKind.FuelLow => _fuelLowText,
                SystemAlertKind.WagonDetached => _detachedTexts[kind],
                SystemAlertKind.WagonDestroyed => _destroyedTexts[kind],
                SystemAlertKind.CouplingAtRisk => _couplingTexts[wagon, kind],
                SystemAlertKind.WagonHealthCritical => _healthTexts[wagon, kind],
                SystemAlertKind.BioCargoExpiring => _bioTexts[wagon, kind],
                SystemAlertKind.TurretAmmoLow => _ammoTexts[wagon, kind],
                _ => string.Empty,
            };
        }

        /// <summary>Görünür uyarıları <paramref name="top"/> altına alt alta çizer.</summary>
        /// <returns>Son şeridin alt kenarı; uyarı yoksa <paramref name="top"/>.</returns>
        public float Draw(SystemAlerts alerts, float screenWidth, float top)
        {
            int count = alerts.VisibleCount;
            if (count == 0)
            {
                return top;
            }

            float pulse = 0.5f + (0.5f * Mathf.Sin(Time.unscaledTime * 7.5f));
            Color back = Color.Lerp(BackDim, BackBright, pulse);
            Color edge = Color.Lerp(RedDim, RedBright, pulse);
            float y = top + 6f;
            for (int i = 0; i < count; i++)
            {
                SystemAlertEntry alert = alerts.GetVisible(i);
                var rect = new Rect((screenWidth - Width) * 0.5f, y, Width, Height);
                Fill(rect, back);
                Fill(new Rect(rect.x, rect.y, 5f, rect.height), edge);
                Fill(new Rect(rect.x, rect.y, rect.width, 1.5f), edge);
                Fill(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f), edge);
                Text(new Rect(rect.x + 12f, rect.y, 62f, rect.height), "UYARI", _labelStyle, RedBright);
                Text(new Rect(rect.x + 76f, rect.y, rect.width - 84f, rect.height), TextOf(in alert), _textStyle, OffWhite);
                y += Height + Gap;
            }

            return y - Gap;
        }
    }
}
