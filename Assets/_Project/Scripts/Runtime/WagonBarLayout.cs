using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Vagon çubuğunun ölçüleri: ekran yüksekliğinin en fazla %8'i kadar yüksek, vagon sayısı artınca daralır, sağdaki kredi
    /// paneline çarpmaz. Katman: <c>Game.Runtime</c>. O(1), 0 GC.
    /// </summary>
    public readonly struct WagonBarLayout
    {
        private const float MaxHeightRatio = 0.08f;
        private const float Margin = 10f;
        private const float Top = 8f;

        /// <summary>Çubuğun zemini.</summary>
        public readonly Rect Panel;
        public readonly float CardY;
        public readonly float CardHeight;
        public readonly float CardInset;

        /// <summary>Bir vagona düşen genişlik.</summary>
        public readonly float Pitch;
        public readonly float LineHeight;
        public readonly float GaugeY;
        public readonly float GaugeHeight;
        public readonly float SilhouetteWidth;
        public readonly float SilhouetteHeight;
        public readonly float SilhouetteY;
        public readonly int LabelFontSize;

        private readonly float _right;
        private readonly float _detachedGap;

        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="screenHeight">Ölçeklenmiş ekran yüksekliği.</param>
        /// <param name="count">Çizilecek vagon sayısı; en az 1.</param>
        /// <param name="hasDetached">Kopuk vagon varsa trenle arasına boşluk konur.</param>
        public WagonBarLayout(float screenWidth, float screenHeight, int count, bool hasDetached)
        {
            float height = Mathf.Max(36f, Mathf.Floor(screenHeight * MaxHeightRatio));
            float outerPad = Mathf.Max(2f, Mathf.Floor(height * 0.045f));
            CardHeight = height - (outerPad * 2f);
            float rowHeight = Mathf.Max(12f, Mathf.Floor(CardHeight * 0.44f));
            GaugeHeight = Mathf.Max(2f, Mathf.Floor(CardHeight * 0.065f));
            LineHeight = Mathf.Max(9f, (CardHeight - rowHeight - GaugeHeight - 4f) * 0.5f);

            float padLeft = Mathf.Max(10f, Mathf.Floor(height * 0.16f));
            float padRight = Mathf.Max(6f, Mathf.Floor(height * 0.10f));
            float basePitch = height * 1.12f;
            float baseGap = hasDetached ? Mathf.Max(6f, basePitch * 0.16f) : 0f;

            // Sağ üstteki kredi paneline çarpmadan ve sol kenardan taşmadan 12+ vagon sığar
            float maxRight = screenWidth - FlightHudScreen.CreditPanelWidth - 18f;
            float maxWidth = Mathf.Max(180f, maxRight - Margin);
            float maxContent = Mathf.Max(120f, maxWidth - padLeft - padRight);
            float naturalContent = (count * basePitch) + baseGap;
            float fit = naturalContent > maxContent ? (maxContent / naturalContent) : 1f;

            Pitch = basePitch * fit;
            _detachedGap = baseGap * fit;
            float content = naturalContent * fit;
            float width = content + padLeft + padRight;
            float x = (screenWidth - width) * 0.5f;
            if (x + width > maxRight)
            {
                x = maxRight - width;
            }

            if (x < Margin)
            {
                x = Margin;
            }

            Panel = new Rect(x, Top, width, height);
            CardY = Top + outerPad;
            CardInset = Pitch > 28f ? 1.5f : 0.5f;
            _right = x + padLeft + content;

            SilhouetteWidth = Mathf.Min(rowHeight * 2f, Mathf.Max(16f, Pitch - 4f));
            SilhouetteHeight = SilhouetteWidth * 0.5f;
            SilhouetteY = CardY + 2f + ((rowHeight - SilhouetteHeight) * 0.5f);
            GaugeY = CardY + 2f + rowHeight + 1f;
            LabelFontSize = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(LineHeight * 0.78f, Pitch * 0.165f)), 8, 12);
        }

        /// <summary>Vagonun sol kenarı; kokpit en sağdadır.</summary>
        public float WagonX(int index, bool detached) => _right - ((index + 1) * Pitch) - (detached ? _detachedGap : 0f);
    }
}
