using System;
using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Pazar panelinde basılan düğme; işi panel değil, onu açan sınıf yapar.</summary>
    public enum MarketAction
    {
        None = 0,

        /// <summary>Değer: vagonun kimliği veya <see cref="MarketRules.AllWagons"/>.</summary>
        SelectWagon,
        AutoLoad,

        /// <summary>Değer: <see cref="MarketSortColumn"/>.</summary>
        Sort,

        /// <summary>Seçili vagonun yükünü bırakma düğmesi; onay henüz alınmamış olabilir.</summary>
        Drop,
        BuyRepairKit,

        /// <summary>Değer: teklifin kimliği.</summary>
        LoadOffer,
    }

    /// <summary>
    /// İstasyonun Pazar paneli: vagon şeridi, sıralanabilen teklif listesi, seçili vagonun yükü ve tamir kiti. Yalnızca çizer
    /// ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. Çizim O(n + t + k), 0 GC.
    /// </summary>
    public sealed class MarketPanel
    {
        private const string LabelAutoLoad = "Otomatik Yükle";
        private const string LabelNoOffers = "Pazarda teklif bulunmuyor.";
        private const string LabelAll = "TÜMÜ";
        private const string LabelInWagon = "VAGONDAKİ YÜK";
        private const string LabelForWagon = "BU VAGONA UYGUN YÜKLER";
        private const string LabelWagonEmpty = "Bu vagon boş.";
        private const string LabelNoCargoWagon = "Bu vagon yük taşımaz.";
        private const string LabelNoOffersForWagon = "Bu istasyonda bu vagona uygun yük yok.";
        private const string LabelKit = "Tamir Kiti";
        private const string LabelKitTarget = "Envanter";
        private const string LabelLocked = "kilitli";
        private const string LabelKitNote = "Özel • Durunca R: %100";
        private const int ColumnCount = 8;
        private const int TargetColumn = 2;
        private const int CrisisColumn = 5;
        private const int RarityColumn = 6;
        private const float BuyColumnWidth = 0.10f;
        private const float StripHeight = 104f;
        private const float StripGap = 6f;
        private const float RowHeight = 52f;
        private const float IconSize = 44f;
        private const float ContentsTitleHeight = 32f;
        private const float ContentsRowHeight = 52f;
        private const float OffersTitleHeight = 40f;
        private static readonly string[] ColumnTitles = { "Ad", "Teslim ücreti", "Hedef", "Kütle", "Oran", "Kriz", "Nadirlik", "Vagon" };
        private static readonly float[] ColumnWidths = { 0.207f, 0.102f, 0.127f, 0.046f, 0.043f, 0.165f, 0.083f, 0.127f };

        private readonly MarketPanelTexts _texts;
        private readonly WagonPanelTexts _wagons;
        private readonly StationMarket _market;
        private readonly ConfirmTimer _confirm;
        private readonly Texture2D[] _silhouettes;
        private readonly Texture2D _kitIcon;
        private readonly Func<float, string> _secondsText;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _noteStyle;
        private GUIStyle _buttonStyle;
        private Vector2 _scroll;
        private MarketAction _action;
        private int _value;

        /// <param name="texts">Panelin hazır yazıları.</param>
        /// <param name="wagons">Vagon satırlarının hazır yazıları.</param>
        /// <param name="market">Seçili sütun ve yolcuların kalan sabrı buradan okunur.</param>
        /// <param name="confirm">İkinci tıklamayı bekleyen bırakma düğmesini kırmızı çizmek için okunur.</param>
        /// <param name="silhouettes">Sırası <see cref="ModuleKind"/> değeri olan vagon siluetleri.</param>
        /// <param name="kitIcon">Tamir kiti ikonu.</param>
        /// <param name="secondsText">Kalan süreyi bellek ayırmadan yazıya çevirir.</param>
        public MarketPanel(
            MarketPanelTexts texts, WagonPanelTexts wagons, StationMarket market, ConfirmTimer confirm, Texture2D[] silhouettes,
            Texture2D kitIcon, Func<float, string> secondsText)
        {
            _texts = texts;
            _wagons = wagons;
            _market = market;
            _confirm = confirm;
            _silhouettes = silhouettes;
            _kitIcon = kitIcon;
            _secondsText = secondsText;
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle text, GUIStyle small, GUIStyle center, GUIStyle note, GUIStyle button)
        {
            _textStyle = text;
            _smallStyle = small;
            _centerStyle = center;
            _noteStyle = note;
            _buttonStyle = button;
        }

        /// <param name="x">Panel içeriğinin sol kenarı.</param>
        /// <param name="y">Panel içeriğinin üst kenarı.</param>
        /// <param name="width">İçeriğin genişliği.</param>
        /// <param name="bottom">İçeriğin alt kenarı.</param>
        /// <param name="events">VIP'nin kalan süresi buradan okunur.</param>
        /// <param name="value">Basılan düğmenin değeri; anlamı <see cref="MarketAction"/> içinde yazar.</param>
        public MarketAction Draw(float x, float y, float width, float bottom, WorldEvents events, out int value)
        {
            _action = MarketAction.None;
            _value = 0;
            DrawStrip(x, y, width);
            y += StripHeight + 10f;

            Press(new Rect(x, y, 280f, 50f), LabelAutoLoad, true, Slate, MarketAction.AutoLoad);
            Text(new Rect(x + 300f, y, width - 300f, 50f), _texts.HintText, _textStyle, Muted);
            y += 62f;
            float innerWidth = width - 22f;
            DrawColumnTitles(x, y, innerWidth);
            y += 50f;

            int wagon = _texts.SelectedRow;
            float listHeight = Mathf.Max(80f, bottom - y);
            float topHeight = wagon < 0 ? RowHeight
                : ContentsTitleHeight + ContentsRowHeight + (_texts.ItemCount * RowHeight) + OffersTitleHeight
                    + (_texts.RowCount == 0 ? 44f : 0f);
            _scroll = GUI.BeginScrollView(
                new Rect(x, y, width, listHeight),
                _scroll,
                new Rect(0f, 0f, innerWidth, Mathf.Max(listHeight, topHeight + (_texts.RowCount * RowHeight))));

            float rowY = wagon < 0 ? DrawRepairKit(innerWidth) : DrawWagonContents(in _wagons.GetRow(wagon), innerWidth);
            if (_texts.RowCount == 0)
            {
                Text(new Rect(14f, rowY + 4f, innerWidth - 28f, 36f), EmptyText(wagon), _textStyle, Muted);
            }

            for (int i = 0; i < _texts.RowCount; i++)
            {
                DrawOffer(in _texts.GetRow(i), innerWidth, rowY, events);
                rowY += RowHeight;
            }

            GUI.EndScrollView();
            value = _value;
            return _action;
        }

        private void Press(Rect rect, string label, bool enabled, Color background, MarketAction action, int value = 0)
        {
            if (Button(rect, label, enabled, background, _buttonStyle))
            {
                _action = action;
                _value = value;
            }
        }

        private string EmptyText(int wagon) => wagon < 0 ? LabelNoOffers
            : MarketRules.CarriesCargo(_wagons.GetRow(wagon).Node.Value.Kind) ? LabelNoOffersForWagon
            : LabelNoCargoWagon;

        /// <summary>Sütun başlıkları; vagon sütunu dışında basınca sıralar, seçili sütun turkuazdır.</summary>
        private void DrawColumnTitles(float x, float y, float innerWidth)
        {
            for (int c = 0; c < ColumnCount; c++)
            {
                float width = innerWidth * ColumnWidths[c];
                bool sortable = c < ColumnCount - 1;
                bool selected = sortable && _market.SortColumn == ColumnAt(c);
                Press(new Rect(x, y, width - 4f, 42f), ColumnTitles[c], true, selected ? Turquoise : Row,
                    sortable ? MarketAction.Sort : MarketAction.None, sortable ? (int)ColumnAt(c) : 0);
                x += width;
            }
        }

        /// <summary>Başlığın sıraladığı değer; vagon sütunu sıralanmaz.</summary>
        public static MarketSortColumn ColumnAt(int index) => index switch
        {
            0 => MarketSortColumn.Name,
            1 => MarketSortColumn.Value,
            2 => MarketSortColumn.Destination,
            3 => MarketSortColumn.Mass,
            4 => MarketSortColumn.ValuePerMass,
            5 => MarketSortColumn.CrisisTag,
            _ => MarketSortColumn.Rarity,
        };

        /// <summary>Üst şerit: TÜMÜ ve tren sırasıyla vagon siluetleri, can barları ve yükleri.</summary>
        private void DrawStrip(float x, float y, float width)
        {
            float cellW = Mathf.Min(112f, (width - (StripGap * (ShipChain.MaxChainLength - 1))) / ShipChain.MaxChainLength);
            var all = new Rect(x, y, cellW, StripHeight);
            DrawStripCell(all, _texts.SelectedRow < 0, MarketRules.AllWagons);
            Text(new Rect(all.x, all.y + 22f, cellW, 32f), LabelAll, _buttonStyle, OffWhite);
            Text(new Rect(all.x, all.y + 58f, cellW, 26f), _texts.AllWagonsText, _centerStyle, Muted);

            for (int i = 0; i < _wagons.RowCount; i++)
            {
                ref readonly WagonRow wagon = ref _wagons.GetRow(i);
                ref readonly ShipModuleState state = ref wagon.Node.Value;
                var rect = new Rect(x + ((i + 1) * (cellW + StripGap)), y, cellW, StripHeight);
                DrawStripCell(rect, i == _texts.SelectedRow, state.ModuleId);

                float imageW = cellW - 14f;
                int kind = (int)state.Kind;
                Icon(new Rect(rect.x + 7f, rect.y + 18f, imageW, imageW * 0.5f),
                    kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null,
                    wagon.IsDamaged ? Warning : OffWhite);
                Text(new Rect(rect.x + 8f, rect.y + 5f, 30f, 20f), _texts.StripNumber(i), _smallStyle, Muted);

                var track = new Rect(rect.x + 8f, rect.y + 70f, cellW - 16f, 7f);
                Fill(track, Navy);
                Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(state.IntegrityRatio), track.height),
                    wagon.IsDamaged ? Warning : Turquoise);
                Text(new Rect(rect.x, rect.y + 78f, cellW, 24f), _texts.StripLoad(i), _centerStyle, OffWhite);
            }
        }

        private void DrawStripCell(Rect rect, bool selected, int moduleId)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Fill(rect, selected ? Turquoise : Row);
            Fill(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), selected || hover ? Slate : Row);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                _action = MarketAction.SelectWagon;
                _value = moduleId;
                _scroll = Vector2.zero;
            }
        }

        /// <summary>Seçili vagonun yükü, "Burada bırak" düğmesi ve yük kalemleri.</summary>
        /// <returns>Sonraki satırın üst kenarı.</returns>
        private float DrawWagonContents(in WagonRow wagon, float innerWidth)
        {
            Text(new Rect(14f, 0f, innerWidth - 28f, 28f), LabelInWagon, _smallStyle, Turquoise);
            float rowY = ContentsTitleHeight;

            bool hasCargo = wagon.Target != null;
            Fill(new Rect(0f, rowY, innerWidth, 48f), Slate);
            Text(new Rect(14f, rowY + 6f, 170f, 36f), wagon.Name, _textStyle, OffWhite);
            Text(new Rect(190f, rowY + 6f, 210f, 36f), wagon.Load, _textStyle, wagon.IsDamaged ? Warning : OffWhite);
            Text(new Rect(410f, rowY + 6f, innerWidth - 410f - 356f, 36f),
                hasCargo ? wagon.Target : LabelWagonEmpty, _textStyle, hasCargo ? Turquoise : Muted);
            if (hasCargo)
            {
                bool armed = _confirm.IsArmed(wagon.Node.Value.ModuleId, ConfirmKind.Drop);
                Press(new Rect(innerWidth - 346f, rowY + 5f, 340f, 38f), armed ? wagon.DropConfirmLabel : wagon.DropLabel, true,
                    armed ? WagonPanel.Danger : Row, MarketAction.Drop);
            }

            rowY += ContentsRowHeight;
            float feeX = innerWidth * ColumnWidths[0];
            float targetX = feeX + (innerWidth * ColumnWidths[1]);
            float unitX = innerWidth * (1f - BuyColumnWidth - ColumnWidths[ColumnCount - 1]);
            for (int i = 0; i < _texts.ItemCount; i++)
            {
                ref readonly CargoItem item = ref _texts.GetItem(i);
                Fill(new Rect(0f, rowY, innerWidth, RowHeight - 4f), Row);
                Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), item.Icon, Color.white);
                Text(new Rect(IconSize + 18f, rowY + 6f, feeX - IconSize - 20f, 36f), item.Name, _textStyle, OffWhite);
                Text(new Rect(feeX + 12f, rowY + 6f, targetX - feeX - 14f, 36f), item.Reward, _textStyle, OffWhite);
                Text(new Rect(targetX + 12f, rowY + 6f, unitX - targetX - 14f, 36f), _texts.ItemTarget, _textStyle, OffWhite);
                Text(new Rect(unitX + 12f, rowY + 6f, innerWidth - unitX - 14f, 36f), item.Units, _textStyle, OffWhite);
                rowY += RowHeight;
            }

            Text(new Rect(14f, rowY + 6f, innerWidth - 28f, 28f), LabelForWagon, _smallStyle, Turquoise);
            return rowY + OffersTitleHeight;
        }

        /// <summary>
        /// Listenin üstünde duran, VIP gibi turkuaz işaretli Tamir Kiti satırı. Vagona yük olarak girmez, envanterde sayılır.
        /// </summary>
        /// <returns>Sonraki satırın üst kenarı.</returns>
        private float DrawRepairKit(float innerWidth)
        {
            Fill(new Rect(0f, 0f, innerWidth, RowHeight - 4f), Row);
            Fill(new Rect(0f, 0f, 4f, RowHeight - 4f), Turquoise);
            Icon(new Rect(8f, 2f, IconSize, IconSize), _kitIcon, Color.white);

            float x = 0f;
            for (int c = 0; c < ColumnCount; c++)
            {
                float width = innerWidth * ColumnWidths[c];
                float indent = IndentOf(c);
                Text(new Rect(x + indent, 6f, width - indent - 2f, 36f), KitCell(c),
                    c == CrisisColumn ? _smallStyle : _textStyle, Turquoise);
                x += width;
            }

            Press(BuyRect(x, 0f, innerWidth), _texts.KitBuyLabel, _texts.CanBuyKit, Slate, MarketAction.BuyRepairKit);
            return RowHeight;
        }

        private string KitCell(int column) => column switch
        {
            0 => LabelKit,
            1 => _texts.KitPriceText,
            2 => LabelKitTarget,
            CrisisColumn => LabelKitNote,
            ColumnCount - 1 => _texts.KitStockText,
            _ => "-",
        };

        private void DrawOffer(in MarketRow offer, float innerWidth, float rowY, WorldEvents events)
        {
            Fill(new Rect(0f, rowY, innerWidth, RowHeight - 4f), Row);
            Icon(new Rect(8f, rowY + 2f, IconSize, IconSize), offer.Icon, Color.white);
            bool isVip = offer.OfferId == StationMarket.VipOfferId;
            PassengerTicket ticket = isVip ? null : _market.GetTicket(offer.OfferId);

            float x = 0f;
            for (int c = 0; c < ColumnCount; c++)
            {
                float width = innerWidth * ColumnWidths[c];
                float indent = IndentOf(c);
                bool locked = offer.IsTargetLocked && c == TargetColumn;
                bool raised = locked || (ticket != null && c == CrisisColumn);
                Text(new Rect(x + indent, rowY + (raised ? -3f : 6f), width - indent - 2f, 36f), offer.Cell(c),
                    c == CrisisColumn || c == RarityColumn ? _smallStyle : _textStyle, isVip ? Turquoise : OffWhite);
                if (c == CrisisColumn)
                {
                    DrawWaitTime(x + indent, rowY, width - indent, ticket, isVip, events);
                }
                else if (locked)
                {
                    Text(new Rect(x + indent, rowY + 25f, width - indent - 2f, 20f), LabelLocked, _noteStyle, Muted);
                }

                x += width;
            }

            Press(BuyRect(x, rowY, innerWidth), offer.BuyLabel, offer.CanBuy, Slate, MarketAction.LoadOffer, offer.OfferId);
        }

        /// <summary>Kriz sütununda VIP'nin kalan süresi; yolcu grubunda krizin altında perondaki kalan sabrı.</summary>
        private void DrawWaitTime(float x, float rowY, float width, PassengerTicket ticket, bool isVip, WorldEvents events)
        {
            if (isVip)
            {
                Text(new Rect(x, rowY + 6f, 40f, 36f), _secondsText(events.VipSecondsLeft), _textStyle, Turquoise);
                Text(new Rect(x + 44f, rowY + 6f, width - 46f, 36f), "sn kaldı", _smallStyle, Turquoise);
            }
            else if (ticket != null)
            {
                Text(new Rect(x, rowY + 25f, 30f, 20f), _secondsText(ticket.RemainingPatience), _noteStyle, Turquoise);
                Text(new Rect(x + 32f, rowY + 25f, width - 34f, 20f), "sn bekler", _noteStyle, Muted);
            }
        }

        private static float IndentOf(int column) => column == 0 ? IconSize + 18f : 12f;

        private static Rect BuyRect(float x, float rowY, float innerWidth)
            => new Rect(x + 2f, rowY + 5f, (innerWidth * BuyColumnWidth) - 6f, 38f);
    }
}
