using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>İstasyonda yan düğmelerle geçilen ekranlar.</summary>
    public enum StationTab
    {
        Wagons = 0,
        Market = 1,
        Route = 2,
    }

    /// <summary>
    /// Panelin solundaki ROTA, PAZAR ve VAGON BAKIM düğmeleri ile panelin ortak ölçüsü; Pazar ve Vagon
    /// ekranlarında aynı yerdedir, rota haritasında sağ ortada ve harita düğmelerinin tarzındadır.
    /// Yalnızca çizer ve basılan düğmeyi bildirir. Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public sealed class StationRail
    {
        /// <summary>İstasyon panelinin genişliği.</summary>
        public const float PanelWidth = 1240f;

        private const float ReferenceHeight = 1080f;
        private const float ScreenMargin = 20f;
        private const float Width = 190f;
        private const float Top = 24f;
        private const float ButtonHeight = 78f;
        private const float Gap = 12f;
        private const float PanelGap = 14f;

        // Yukarıdan aşağıya; bütün ekranlar bu sırayı kullanır
        private static readonly StationTab[] Order = { StationTab.Route, StationTab.Market, StationTab.Wagons };

        private GUIStyle _buttonStyle;
        private GUIStyle _plateStyle;

        /// <summary>Yazı stilini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle button) => _buttonStyle = button;

        /// <summary>Düğmeleri alt alta çizer; açık olan ekranınki turkuaz dolguludur ve ona basmak bir şey değiştirmez.</summary>
        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="open">Açık olan ekran.</param>
        public DockAction Draw(float screenWidth, StationTab open)
        {
            DockAction action = DockAction.None;
            var rect = new Rect(PanelLeft(screenWidth) - PanelGap - Width, Top, Width, ButtonHeight);
            for (int row = 0; row < TabCount; row++)
            {
                if (TabButton(rect, TabAt(row), open))
                {
                    action = ActionOf(TabAt(row));
                }

                rect.y += ButtonHeight + Gap;
            }

            return action;
        }

        public static int TabCount => Order.Length;

        /// <summary>Yukarıdan sayılan sıradaki ekran. O(1).</summary>
        public static StationTab TabAt(int row) => Order[row];

        private static DockAction ActionOf(StationTab tab) => tab switch
        {
            StationTab.Market => DockAction.OpenMarket,
            StationTab.Wagons => DockAction.OpenWagons,
            _ => DockAction.OpenRoute,
        };

        /// <summary>
        /// Rota haritasında aynı üç düğmeyi sağ ortaya, soldaki harita düğmelerinin aynalanmış haliyle çizer. Açık olan ROTA
        /// turkuaz dolguludur. İlk çizimden sonra 0 GC.
        /// </summary>
        public DockAction DrawOnRoute(in RouteMapLayout layout)
        {
            _plateStyle = _plateStyle ?? RouteMapPanel.CreatePlateStyle();
            _plateStyle.fontSize = layout.PlateFontSize;
            DockAction action = DockAction.None;
            for (int row = 0; row < TabCount; row++)
            {
                if (PlateTab(layout.Right(row), TabAt(row)))
                {
                    action = ActionOf(TabAt(row));
                }
            }

            return action;
        }

        private bool PlateTab(Rect rect, StationTab tab)
        {
            bool isOpen = tab == StationTab.Route;
            return RouteMapPanel.PlateButton(
                rect, Title(tab), isOpen ? OffWhite : RouteMapPanel.PlateEdge, stripOnRight: true,
                isOpen ? Turquoise : RouteMapPanel.Plate, clickable: !isOpen, dimmed: false, _plateStyle);
        }

        /// <summary>Ekranın düğmede ve panel başlığında yazan adı.</summary>
        public static string Title(StationTab tab) => tab switch
        {
            StationTab.Market => "PAZAR",
            StationTab.Wagons => "VAGON BAKIM",
            _ => "ROTA",
        };

        /// <summary>Panel ile yan düğmeler dar ekranda da yan yana sığacak ölçek.</summary>
        public static float ScaleFor(float width, float height)
        {
            const float NeededWidth = PanelWidth + Width + PanelGap + (2f * ScreenMargin);
            return Mathf.Min(height / ReferenceHeight, width / NeededWidth);
        }

        /// <summary>Panel ortada durur; solunda düğmelere yer kalmıyorsa gerektiği kadar sağa kayar.</summary>
        public static float PanelLeft(float screenWidth)
            => Mathf.Max((screenWidth - PanelWidth) * 0.5f, ScreenMargin + Width + PanelGap);

        private bool TabButton(Rect rect, StationTab tab, StationTab open)
            => BorderButton(rect, Title(tab), tab == open ? Turquoise : Navy, _buttonStyle) && tab != open;
    }
}
