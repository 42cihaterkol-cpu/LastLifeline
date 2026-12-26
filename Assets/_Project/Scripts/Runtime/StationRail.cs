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
    /// Panelin solundaki PAZAR, VAGON BAKIM ve ROTA düğmeleri ile panelin ortak ölçüsü; üç ekranda da aynı yerde durur.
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

        private GUIStyle _buttonStyle;

        /// <summary>Yazı stilini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle button) => _buttonStyle = button;

        /// <summary>Düğmeleri alt alta çizer; açık olan ekranınki turkuaz dolguludur ve ona basmak bir şey değiştirmez.</summary>
        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="open">Açık olan ekran.</param>
        public DockAction Draw(float screenWidth, StationTab open)
        {
            DockAction action = DockAction.None;
            var rect = new Rect(PanelLeft(screenWidth) - PanelGap - Width, Top, Width, ButtonHeight);
            if (TabButton(rect, StationTab.Market, open))
            {
                action = DockAction.OpenMarket;
            }

            rect.y += ButtonHeight + Gap;
            if (TabButton(rect, StationTab.Wagons, open))
            {
                action = DockAction.OpenWagons;
            }

            rect.y += ButtonHeight + Gap;
            if (TabButton(rect, StationTab.Route, open))
            {
                action = DockAction.OpenRoute;
            }

            return action;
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
