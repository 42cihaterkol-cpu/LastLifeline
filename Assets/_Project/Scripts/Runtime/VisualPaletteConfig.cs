using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Last Lifeline stilize NASA-punk görsel paletini ve paylaşımlı URP materyal referanslarını tutan
    /// veri odaklı <c>ScriptableObject</c> varlığı. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode kalıcılığı nedeniyle çalışma zamanında bu varlık üzerine yazım yapılmaz; tüm alanlar
    /// salt-okunur özelliklerle paylaşılır (0 GC, SRP Batcher uyumlu).
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "VisualPalette", menuName = "Last Lifeline/Visual Palette")]
    public sealed class VisualPaletteConfig : ScriptableObject
    {
        [Header("Space & StarMap Backgrounds")]
        [SerializeField] private Color spaceBackgroundColor = new Color(0.047f, 0.075f, 0.125f, 1f);
        [SerializeField] private Color starMapBackgroundColor = new Color(0.039f, 0.063f, 0.110f, 1f);

        [Header("NASA-Punk Base Palette")]
        [SerializeField] private Color hullOffWhiteColor = new Color(0.894f, 0.902f, 0.910f, 1f);
        [SerializeField] private Color panelWarmGreyColor = new Color(0.682f, 0.698f, 0.714f, 1f);
        [SerializeField] private Color chassisDarkSlateColor = new Color(0.169f, 0.196f, 0.235f, 1f);
        [SerializeField] private Color bioCryoCyanColor = new Color(0.141f, 0.722f, 0.788f, 1f);
        [SerializeField] private Color freightMutedOrangeColor = new Color(0.788f, 0.416f, 0.169f, 1f);
        [SerializeField] private Color passengerWarmWindowColor = new Color(0.949f, 0.788f, 0.541f, 1f);
        [SerializeField] private Color turretDarkAccentColor = new Color(0.208f, 0.239f, 0.282f, 1f);
        [SerializeField] private Color thrusterExhaustColor = new Color(0.361f, 0.882f, 1.000f, 1f);

        [Header("Reserved State Colors (Bright Yellow = Malfunctioning Only)")]
        [SerializeField] private Color malfunctioningYellowColor = new Color(0.969f, 0.776f, 0.102f, 1f);
        [SerializeField] private Color detachedWarningColor = new Color(0.788f, 0.337f, 0.196f, 1f);
        [SerializeField] private Color derelictSlateColor = new Color(0.498f, 0.533f, 0.588f, 1f);

        [Header("Shared URP Materials (Low Draw Call / SRP Batcher)")]
        [SerializeField] private Material hullOffWhiteMaterial;
        [SerializeField] private Material panelWarmGreyMaterial;
        [SerializeField] private Material chassisDarkSlateMaterial;
        [SerializeField] private Material bioCryoCyanMaterial;
        [SerializeField] private Material freightMutedOrangeMaterial;
        [SerializeField] private Material passengerWarmWindowMaterial;
        [SerializeField] private Material turretDarkAccentMaterial;
        [SerializeField] private Material thrusterExhaustMaterial;
        [SerializeField] private Material malfunctioningStateMaterial;
        [SerializeField] private Material detachedStateMaterial;
        [SerializeField] private Material derelictStateMaterial;
        [SerializeField] private Material backdropGuideLineMaterial;
        [SerializeField] private Material backdropStarMaterial;

        public Color SpaceBackgroundColor => spaceBackgroundColor;
        public Color StarMapBackgroundColor => starMapBackgroundColor;
        public Color HullOffWhiteColor => hullOffWhiteColor;
        public Color PanelWarmGreyColor => panelWarmGreyColor;
        public Color ChassisDarkSlateColor => chassisDarkSlateColor;
        public Color BioCryoCyanColor => bioCryoCyanColor;
        public Color FreightMutedOrangeColor => freightMutedOrangeColor;
        public Color PassengerWarmWindowColor => passengerWarmWindowColor;
        public Color TurretDarkAccentColor => turretDarkAccentColor;
        public Color ThrusterExhaustColor => thrusterExhaustColor;
        public Color MalfunctioningYellowColor => malfunctioningYellowColor;
        public Color DetachedWarningColor => detachedWarningColor;
        public Color DerelictSlateColor => derelictSlateColor;

        public Material HullOffWhiteMaterial => hullOffWhiteMaterial;
        public Material PanelWarmGreyMaterial => panelWarmGreyMaterial;
        public Material ChassisDarkSlateMaterial => chassisDarkSlateMaterial;
        public Material BioCryoCyanMaterial => bioCryoCyanMaterial;
        public Material FreightMutedOrangeMaterial => freightMutedOrangeMaterial;
        public Material PassengerWarmWindowMaterial => passengerWarmWindowMaterial;
        public Material TurretDarkAccentMaterial => turretDarkAccentMaterial;
        public Material ThrusterExhaustMaterial => thrusterExhaustMaterial;
        public Material MalfunctioningStateMaterial => malfunctioningStateMaterial;
        public Material DetachedStateMaterial => detachedStateMaterial;
        public Material DerelictStateMaterial => derelictStateMaterial;
        public Material BackdropGuideLineMaterial => backdropGuideLineMaterial;
        public Material BackdropStarMaterial => backdropStarMaterial;
    }
}
