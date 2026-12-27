using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Vagon panelinde basılan düğme; işi panel değil, onu açan sınıf yapar.</summary>
    public enum WagonAction
    {
        None = 0,
        TacticalSort,
        Reverse,
        Refuel,
        RefillAmmo,
        RepairAll,

        /// <summary>Yalnızca satırdaki vagonu onarır.</summary>
        Repair,
        MoveForward,
        MoveBack,

        /// <summary>Sat düğmesine basıldı; onay henüz alınmamış olabilir.</summary>
        Sell,

        /// <summary>Hurda düğmesine basıldı; onay henüz alınmamış olabilir.</summary>
        Scrap,
        Buy,
    }

    /// <summary>Vagon satırındaki yazı ve düğmelerin yatay yeri; hepsi satırın içinde, soldan sağa. O(1), 0 GC.</summary>
    public readonly struct WagonRowLayout
    {
        public const float ArrowWidth = 44f;
        private const float Left = 14f;
        private const float Gap = 8f;

        /// <param name="innerWidth">Satırın genişliği.</param>
        public WagonRowLayout(float innerWidth)
        {
            TradeWidth = innerWidth * 0.17f;
            RepairWidth = innerWidth * 0.14f;
            ScrapX = innerWidth - TradeWidth - Gap;
            SellX = ScrapX - TradeWidth - Gap;
            RepairX = SellX - RepairWidth - Gap;
            DownX = RepairX - ArrowWidth - 12f;
            UpX = DownX - ArrowWidth - 6f;
            NameX = Left;
            NameWidth = innerWidth * 0.2f;
            HealthX = NameX + NameWidth;
            HealthWidth = UpX - HealthX - Gap;
        }

        public float NameX { get; }
        public float NameWidth { get; }
        public float HealthX { get; }
        public float HealthWidth { get; }
        public float UpX { get; }
        public float DownX { get; }
        public float RepairX { get; }
        public float RepairWidth { get; }
        public float SellX { get; }
        public float ScrapX { get; }

        /// <summary>Sat ve Hurda düğmelerinin genişliği.</summary>
        public float TradeWidth { get; }
    }

    /// <summary>
    /// İstasyonun Vagon paneli: dizme, yakıt, cephane ve onarım düğmeleri, vagon listesi ve satın alma kartları. Yalnızca çizer
    /// ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. Çizim O(n), 0 GC.
    /// </summary>
    public sealed class WagonPanel
    {
        /// <summary>Onay bekleyen veya yükü yok edecek düğmenin rengi.</summary>
        public static readonly Color Danger = new Color(0.55f, 0.2f, 0.2f, 1f);

        private const string LabelTacticalSort = "Taktiksel Diz";
        private const string LabelReverse = "Ters Çevir";
        private const string LabelBuyHeader = "VAGON SATIN AL";
        private const string LabelNoWagons = "Kokpit dışında bağlı vagon yok.";
        private const float ButtonGap = 10f;
        private const float RowHeight = 54f;
        private const float ButtonHeight = 42f;
        private const float ScrollBarWidth = 22f;
        private const int CardColumns = 3;
        private const float CardHeight = 100f;
        private const float CardGap = 8f;

        private readonly WagonPanelTexts _texts;
        private readonly ConfirmTimer _confirm;
        private readonly Texture2D[] _silhouettes;
        private readonly RepairFlash _flash;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _noteStyle;
        private GUIStyle _buttonStyle;
        private Vector2 _scroll;
        private WagonAction _action;
        private int _index;

        /// <param name="texts">Panelin hazır yazıları.</param>
        /// <param name="confirm">İkinci tıklamayı bekleyen düğmeyi kırmızı çizmek için okunur.</param>
        /// <param name="silhouettes">Sırası <see cref="ModuleKind"/> değeri olan vagon siluetleri.</param>
        /// <param name="flash">Az önce onarılan satırların çerçevesi.</param>
        public WagonPanel(WagonPanelTexts texts, ConfirmTimer confirm, Texture2D[] silhouettes, RepairFlash flash)
        {
            _texts = texts;
            _confirm = confirm;
            _silhouettes = silhouettes;
            _flash = flash;
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle text, GUIStyle small, GUIStyle note, GUIStyle button)
        {
            _textStyle = text;
            _smallStyle = small;
            _noteStyle = note;
            _buttonStyle = button;
        }

        /// <param name="x">Panel içeriğinin sol kenarı.</param>
        /// <param name="y">Panel içeriğinin üst kenarı.</param>
        /// <param name="width">İçeriğin genişliği.</param>
        /// <param name="bottom">İçeriğin alt kenarı.</param>
        /// <param name="index">Basılan düğmenin vagon satırı veya satın alma kartı.</param>
        public WagonAction Draw(float x, float y, float width, float bottom, out int index)
        {
            _action = WagonAction.None;
            _index = 0;
            DrawServiceButtons(x, y, width);

            int cardRows = (_texts.CardCount + CardColumns - 1) / CardColumns;
            float cardsY = bottom - 34f - (cardRows * (CardHeight + CardGap));
            DrawRows(x, y + 62f, width, cardsY);
            DrawCards(x, cardsY, width);

            index = _index;
            return _action;
        }

        private void Press(Rect rect, string label, bool enabled, Color background, WagonAction action, int index = 0)
        {
            if (Button(rect, label, enabled, background, _buttonStyle))
            {
                _action = action;
                _index = index;
            }
        }

        private void DrawServiceButtons(float x, float y, float width)
        {
            float small = (width - (ButtonGap * 4f)) * 0.14f;
            float big = (width - (ButtonGap * 4f) - (small * 2f)) / 3f;
            Press(new Rect(x, y, small, 50f), LabelTacticalSort, true, Slate, WagonAction.TacticalSort);
            x += small + ButtonGap;
            Press(new Rect(x, y, small, 50f), LabelReverse, true, Slate, WagonAction.Reverse);
            x += small + ButtonGap;
            Press(new Rect(x, y, big, 50f), _texts.RefuelLabel, _texts.CanRefuel, Slate, WagonAction.Refuel);
            x += big + ButtonGap;
            Press(new Rect(x, y, big, 50f), _texts.AmmoLabel, _texts.CanRefillAmmo, Slate, WagonAction.RefillAmmo);
            x += big + ButtonGap;
            Press(new Rect(x, y, big, 50f), _texts.RepairLabel, _texts.CanRepair, Slate, WagonAction.RepairAll);
        }

        private void DrawRows(float x, float y, float width, float cardsY)
        {
            float innerWidth = width - ScrollBarWidth;
            var at = new WagonRowLayout(innerWidth);
            Text(new Rect(x + at.NameX, y, at.NameWidth, 28f), "VAGON", _smallStyle, Muted);
            Text(new Rect(x + at.HealthX, y, at.HealthWidth, 28f), "CAN", _smallStyle, Muted);
            y += 30f;

            int count = _texts.RowCount;
            float listHeight = Mathf.Max(54f, cardsY - y - 10f);
            _scroll = GUI.BeginScrollView(
                new Rect(x, y, width, listHeight),
                _scroll,
                new Rect(0f, 0f, innerWidth, Mathf.Max(listHeight, count * RowHeight)));

            if (count == 0)
            {
                Text(new Rect(14f, 8f, innerWidth - 28f, 36f), LabelNoWagons, _textStyle, Muted);
            }

            for (int i = 0; i < count; i++)
            {
                float rowY = i * RowHeight;
                ref readonly WagonRow row = ref _texts.GetRow(i);
                int moduleId = row.Node.Value.ModuleId;
                DrawRowBack(new Rect(0f, rowY, innerWidth, RowHeight - 4f), _flash.AlphaAt(moduleId, Time.unscaledTime));
                Text(new Rect(at.NameX, rowY + 7f, at.NameWidth, 36f), row.Name, _textStyle, OffWhite);
                Text(new Rect(at.HealthX, rowY + 7f, at.HealthWidth, 36f), row.Health, _textStyle, row.IsDamaged ? Warning : OffWhite);

                float buttonY = rowY + 4f;
                Press(new Rect(at.UpX, buttonY, WagonRowLayout.ArrowWidth, ButtonHeight), "▲", i > 0, Slate, WagonAction.MoveForward, i);
                Press(new Rect(at.DownX, buttonY, WagonRowLayout.ArrowWidth, ButtonHeight), "▼", i < count - 1, Slate, WagonAction.MoveBack, i);
                Press(new Rect(at.RepairX, buttonY, at.RepairWidth, ButtonHeight),
                    row.RepairLabel, row.CanRepair, Slate, WagonAction.Repair, i);

                bool sellArmed = _confirm.IsArmed(moduleId, ConfirmKind.Sell);
                bool scrapArmed = _confirm.IsArmed(moduleId, ConfirmKind.Scrap);
                Press(new Rect(at.SellX, buttonY, at.TradeWidth, ButtonHeight),
                    sellArmed ? row.SellConfirmLabel : row.SellLabel, !row.IsDamaged, sellArmed ? Danger : Slate, WagonAction.Sell, i);
                Press(new Rect(at.ScrapX, buttonY, at.TradeWidth, ButtonHeight),
                    scrapArmed ? row.ScrapConfirmLabel : row.ScrapLabel, true, scrapArmed ? Danger : Slate, WagonAction.Scrap, i);
            }

            GUI.EndScrollView();
        }

        /// <summary>Satırın zemini; yeni onarılan satırda turkuaz çerçeve belirir. Çerçeve düğmelerin dışında kalır.</summary>
        private static void DrawRowBack(Rect rect, float flash)
        {
            const float Border = 3f;
            if (flash > 0f)
            {
                Fill(rect, Color.Lerp(Row, Turquoise, flash));
                rect = new Rect(rect.x + Border, rect.y + Border, rect.width - (Border * 2f), rect.height - (Border * 2f));
            }

            Fill(rect, Row);
        }

        private void DrawCards(float x, float y, float width)
        {
            Text(new Rect(x, y, width, 30f), LabelBuyHeader, _smallStyle, Turquoise);
            y += 34f;
            float cardWidth = (width - (CardGap * (CardColumns - 1))) / CardColumns;
            for (int i = 0; i < _texts.CardCount; i++)
            {
                int column = i % CardColumns;
                int row = i / CardColumns;
                var rect = new Rect(x + (column * (cardWidth + CardGap)), y + (row * (CardHeight + CardGap)), cardWidth, CardHeight);
                if (DrawCard(rect, in _texts.GetCard(i)))
                {
                    _action = WagonAction.Buy;
                    _index = i;
                }
            }
        }

        /// <summary>Tek vagon kartı; alınamıyorsa soluk çizilir ve tıklanamaz.</summary>
        private bool DrawCard(Rect rect, in WagonCard card)
        {
            bool hover = card.CanBuy && GUI.enabled && rect.Contains(Event.current.mousePosition);
            float fade = card.CanBuy ? 0f : 0.6f;
            Color bright = Color.Lerp(OffWhite, Row, fade);

            Fill(rect, hover ? Turquoise : Row);
            Fill(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), hover ? Slate : Row);

            int kind = (int)card.Definition.Kind;
            Icon(new Rect(rect.x + 10f, rect.y + 20f, 112f, 56f),
                kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null, bright);

            float textX = rect.x + 132f;
            float textW = rect.width - 140f;
            Text(new Rect(textX, rect.y + 8f, textW, 28f), card.Name, _textStyle, bright);
            Text(new Rect(textX, rect.y + 38f, textW, 24f), card.Price, _smallStyle, Color.Lerp(Turquoise, Row, fade));
            Text(new Rect(textX, rect.y + 62f, textW, 22f), card.Capacity, _noteStyle, bright);
            Text(new Rect(rect.x + 10f, rect.y + 79f, rect.width - 14f, 20f), card.Description, _noteStyle,
                Color.Lerp(Muted, Row, fade));

            if (card.CanBuy && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }
    }
}
