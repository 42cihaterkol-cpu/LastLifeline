using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Sol üstteki fırtına, VIP ve telgraf şeritleri. Mesajın süresini <see cref="TelegraphDisplay"/>, yazısını
    /// <see cref="TelegraphTexts"/> tutar. Katman: <c>Game.Runtime</c>.
    /// <para>Tüm işlemler O(1), 0 GC; yalnızca teslimat yazısı mesaj başına bir kez kurulur.</para>
    /// </summary>
    public sealed class TelegraphBanner
    {
        /// <summary>Geri sayımlı olay şeridinin genişliği.</summary>
        public const float EventWidth = 470f;

        private const float TelegraphWidth = 540f;
        private const float RowHeight = 28f;
        private const float RowStep = RowHeight + 6f;
        private const float Left = 10f;

        private readonly TelegraphTexts _texts;
        private readonly TelegraphDisplay _display;
        private string _text = string.Empty;
        private GUIStyle _textStyle;
        private GUIStyle _numberStyle;
        private GUIStyle _labelStyle;

        public TelegraphBanner(TelegraphTexts texts, TelegraphDisplay display)
        {
            _texts = texts;
            _display = display;
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle text, GUIStyle number, GUIStyle label)
        {
            _textStyle = text;
            _numberStyle = number;
            _labelStyle = label;
        }

        /// <summary>Kuyruktan sırası gelen mesajı ekrana alır; yazısı olmayan türleri atlar.</summary>
        public void Receive(in RadioSignal signal)
        {
            string text = _texts.ForSignal(in signal);
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _text = text;
            _display.Show(in signal);
        }

        /// <summary>Telgraf haritada, istasyon panellerinde, liderlik, zafer ve hikâye ekranlarında görünmez.</summary>
        public static bool IsShownOn(GameScreen screen)
            => screen != GameScreen.StarMapEditor && screen != GameScreen.Station
                && screen != GameScreen.Leaderboard && screen != GameScreen.Victory
                && screen != GameScreen.Intro && screen != GameScreen.StoryNote;

        /// <summary>Üstte fırtına, altında VIP, en altta telgraf şeridini çizer.</summary>
        /// <param name="top">İlk şeridin üst kenarı.</param>
        /// <param name="events">Fırtına ve VIP durumu.</param>
        /// <param name="stormSeconds">Fırtına geri sayımının hazır yazısı.</param>
        /// <param name="vipSeconds">VIP geri sayımının hazır yazısı.</param>
        public void Draw(float top, WorldEvents events, string stormSeconds, string vipSeconds)
        {
            float y = top;
            if (events.Storm != StormPhase.None)
            {
                DrawEvent(new Rect(Left, y, EventWidth, RowHeight),
                    _texts.Storm(events.Storm, events.StormFromNodeId, events.StormToNodeId), stormSeconds, StormOrange);
                y += RowStep;
            }

            if (events.IsVipWaiting)
            {
                DrawEvent(new Rect(Left, y, EventWidth, RowHeight), _texts.VipWaiting(events.VipStationId), vipSeconds, Turquoise);
            }

            if (_display.IsVisible)
            {
                // Olay şeritlerinin altında sabit yer: şerit gelip gidince mesaj kaymaz
                DrawTelegraph(new Rect(Left, top + (2f * RowStep), TelegraphWidth, RowHeight));
            }
        }

        /// <summary>Yazı ve sağda geri sayım olan tek şerit.</summary>
        public void DrawEvent(Rect rect, string text, string seconds, Color color)
        {
            Fill(rect, Navy);
            Fill(new Rect(rect.x, rect.y, 5f, rect.height), color);
            Text(new Rect(rect.x + 14f, rect.y, rect.width - 80f, rect.height), text, _textStyle, color);
            Text(new Rect(rect.xMax - 62f, rect.y, 30f, rect.height), seconds, _numberStyle, OffWhite);
            Text(new Rect(rect.xMax - 28f, rect.y, 26f, rect.height), "sn", _textStyle, OffWhite);
        }

        private void DrawTelegraph(Rect rect)
        {
            if (_display.TryTakeDelivery(out int stationId, out int pay))
            {
                _text = _texts.Delivery(stationId, pay);
            }

            Color color = ColorOf(_display.Priority);
            Fill(rect, Navy);
            Fill(new Rect(rect.x, rect.y, 5f, rect.height), color);
            Text(new Rect(rect.x + 14f, rect.y, 70f, rect.height), "TELGRAF", _labelStyle, Muted);
            Text(new Rect(rect.x + 84f, rect.y, rect.width - 92f, rect.height), _text, _textStyle, color);
        }

        private static Color ColorOf(SignalPriority priority) => priority switch
        {
            SignalPriority.Distress => Warning,
            SignalPriority.Hazard => StormOrange,
            _ => Turquoise,
        };
    }
}
