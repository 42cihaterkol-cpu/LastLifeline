using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Seferdeki alt panellerin yeri: solda tuşlar, ortada hız ve kit, sağda görevler, hızın üstünde durum yazısı. Hiçbiri
    /// diğerine binmez; ekran darsa orta panel yan panellerin üstüne çıkar, yanlar da sığmıyorsa eşit daralır.
    /// Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public readonly struct FlightHudLayout
    {
        public const float SideHeight = 122f;
        public const float CenterHeight = 58f;
        public const float FooterHeight = 40f;

        private const float KeyWidth = 330f;
        private const float MissionWidth = 380f;
        private const float CenterWidth = 260f;
        private const float Edge = 10f;
        private const float Bottom = 8f;
        private const float Gap = 12f;
        private const float FooterGap = 4f;

        /// <summary>Uçuş ekranı yüksek çözünürlükte bu oranda büyür.</summary>
        public static float ScaleFor(float height) => Mathf.Max(1f, height / 900f);

        /// <summary>Alt panellerin ve durum yazısının üst kenarı, ölçeklenmemiş piksel; tehdit yazıları bunun üstünde kalır.</summary>
        public static float TopInPixels(float width, float height)
        {
            float scale = ScaleFor(height);
            var layout = new FlightHudLayout(width / scale, height / scale);
            return Mathf.Min(layout.Keys.y, layout.Footer.y) * scale;
        }

        public readonly Rect Keys;
        public readonly Rect Center;
        public readonly Rect Missions;

        /// <summary>Durum satırı; en çok iki satır yazı.</summary>
        public readonly Rect Footer;

        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="screenHeight">Ölçeklenmiş ekran yüksekliği.</param>
        public FlightHudLayout(float screenWidth, float screenHeight)
        {
            float shrink = Mathf.Min(1f, (screenWidth - (2f * Edge) - Gap) / (KeyWidth + MissionWidth));
            float sideY = screenHeight - Bottom - SideHeight;
            Keys = new Rect(Edge, sideY, KeyWidth * shrink, SideHeight);
            Missions = new Rect(screenWidth - Edge - (MissionWidth * shrink), sideY, MissionWidth * shrink, SideHeight);

            // Orta panel ve durum yazısı, yan panellerin arasındaki boşluğun ortasında durur
            float left = Keys.xMax + Gap;
            float right = Missions.xMin - Gap;
            float centerY = screenHeight - Bottom - CenterHeight;
            if (right - left < CenterWidth)
            {
                left = Edge;
                right = screenWidth - Edge;
                centerY = sideY - Gap - CenterHeight;
            }

            Center = new Rect(((left + right) * 0.5f) - (CenterWidth * 0.5f), centerY, CenterWidth, CenterHeight);
            Footer = new Rect(left, centerY - FooterGap - FooterHeight, right - left, FooterHeight);
        }
    }
}
