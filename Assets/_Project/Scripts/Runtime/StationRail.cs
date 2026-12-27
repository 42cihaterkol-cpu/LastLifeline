using UnityEngine;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>İstasyonda sağdaki düğmelerle geçilen ekranlar.</summary>
    public enum StationTab
    {
        Wagons = 0,
        Market = 1,
        Route = 2,
    }

    /// <summary>Sağdaki istasyon düğmelerinin isteği; işi ekran değil, onu açan sınıf yapar.</summary>
    public enum DockAction
    {
        None = 0,
        OpenMarket,
        OpenWagons,
        OpenRoute,
    }

    /// <summary>
    /// Pazar ve Vagon Bakım panelinin yeri: sağdaki düğmelerin ve kredi panelinin solunda kalan boşluğun ortası. Boşluk
    /// darsa panel yazılarıyla birlikte küçülür. Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public readonly struct StationPanelLayout
    {
        /// <summary>Panelin genişliği; pazardaki en uzun yazılar kesilmeden sığar.</summary>
        public const float PanelWidth = 1400f;

        private const float MaxPanelHeight = 960f;
        private const float Margin = 12f;
        private const float VerticalMargin = 20f;

        public StationPanelLayout(float pixelWidth, float pixelHeight)
        {
            var map = new RouteMapLayout(pixelWidth, pixelHeight);
            float right = Mathf.Min(map.LabelRight * map.Scale, FlightHudScreen.CreditLeftInPixels(pixelWidth, pixelHeight));
            Scale = Mathf.Min(pixelHeight / 1080f, right / (PanelWidth + (2f * Margin)));
            Width = pixelWidth / Scale;
            Height = pixelHeight / Scale;

            float height = Mathf.Min(MaxPanelHeight, Height - (2f * VerticalMargin));
            Panel = new Rect(((right / Scale) - PanelWidth) * 0.5f, (Height - height) * 0.5f, PanelWidth, height);
        }

        public float Scale { get; }

        /// <summary>Ölçeklenmiş ekran.</summary>
        public float Width { get; }
        public float Height { get; }
        public Rect Panel { get; }
    }

    /// <summary>
    /// Sağ ortadaki ROTA, PAZAR ve VAGON BAKIM düğmeleri; istasyonun ilk ekranında, Pazar'da, Vagon Bakım'da ve rota
    /// haritasında aynı yerde durur, rota haritasının sol düğmeleriyle aynı tarzdadır. Yalnızca çizer ve basılan düğmeyi
    /// bildirir. Katman: <c>Game.Runtime</c>. O(1), ilk çizimden sonra 0 GC.
    /// </summary>
    public sealed class StationRail
    {
        // Yukarıdan aşağıya; bütün ekranlar bu sırayı kullanır
        private static readonly StationTab[] Order = { StationTab.Route, StationTab.Market, StationTab.Wagons };

        private GUIStyle _plateStyle;

        public static int TabCount => Order.Length;

        /// <summary>Yukarıdan sayılan sıradaki ekran. O(1).</summary>
        public static StationTab TabAt(int row) => Order[row];

        /// <summary>
        /// Düğmeleri kendi ölçeğiyle, diğer ekranların üstüne çizer. Açık olan ekranınki turkuaz dolguludur ve basılmaz.
        /// </summary>
        /// <param name="open">Açık olan ekran; istasyonun ilk ekranında <c>null</c>.</param>
        public DockAction Draw(StationTab? open)
        {
            var layout = new RouteMapLayout(Screen.width, Screen.height);
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(layout.Scale, layout.Scale, 1f));
            GUI.depth = -10;

            _plateStyle = _plateStyle ?? RouteMapPanel.CreatePlateStyle();
            _plateStyle.fontSize = layout.PlateFontSize;
            DockAction action = DockAction.None;
            for (int row = 0; row < TabCount; row++)
            {
                StationTab tab = TabAt(row);
                bool isOpen = open == tab;
                if (RouteMapPanel.PlateButton(
                    layout.Right(row), Title(tab), isOpen ? OffWhite : RouteMapPanel.PlateEdge, true,
                    isOpen ? Turquoise : RouteMapPanel.Plate, !isOpen, false, _plateStyle))
                {
                    action = ActionOf(tab);
                }
            }

            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
            return action;
        }

        /// <summary>Ekranın düğmede ve panel başlığında yazan adı.</summary>
        public static string Title(StationTab tab) => tab switch
        {
            StationTab.Market => "PAZAR",
            StationTab.Wagons => "VAGON BAKIM",
            _ => "ROTA",
        };

        private static DockAction ActionOf(StationTab tab) => tab switch
        {
            StationTab.Market => DockAction.OpenMarket,
            StationTab.Wagons => DockAction.OpenWagons,
            _ => DockAction.OpenRoute,
        };
    }
}
