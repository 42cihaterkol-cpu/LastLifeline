using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Ekranların ortak renkleri ve çizim parçaları: dolgu, yazı, ikon, panel ve düz renkli düğme. Yalnızca
    /// <c>OnGUI</c> içinden çağrılır; durum tutmaz, değiştirdiği <c>GUI</c> rengini geri yükler. Katman: <c>Game.Runtime</c>.
    /// <para>Tüm işlemler O(1), 0 GC.</para>
    /// </summary>
    public static class UiPainter
    {
        // Arayüz paleti (sarı yalnızca arızalı vagonlara ayrıldığı için burada yoktur)
        public static readonly Color Navy = new Color(0.05f, 0.08f, 0.16f, 1f);

        /// <summary>Satır ve kart zemini.</summary>
        public static readonly Color Row = new Color(0.09f, 0.13f, 0.23f, 1f);
        public static readonly Color Slate = new Color(0.17f, 0.23f, 0.36f, 1f);
        public static readonly Color Turquoise = new Color(0.25f, 0.82f, 0.88f, 1f);
        public static readonly Color OffWhite = new Color(0.92f, 0.94f, 0.97f, 1f);
        public static readonly Color Muted = new Color(0.62f, 0.68f, 0.78f, 1f);
        public static readonly Color Warning = new Color(0.95f, 0.5f, 0.32f, 1f);
        public static readonly Color StormOrange = new Color(1f, 0.48f, 0.12f, 1f);

        private const float AccentWidth = 6f;
        private const float HoverLighten = 0.18f;
        private const float DisabledFillDim = 0.65f;
        private const float DisabledTextDim = 0.35f;

        /// <summary>Dikdörtgeni tek renge boyar.</summary>
        public static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Dokuyu oranını bozmadan sığdırır; doku yoksa bir şey çizmez.</summary>
        public static void Icon(Rect rect, Texture2D texture, Color tint)
        {
            if (texture == null)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        public static void Text(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = old;
        }

        /// <summary>Solunda turkuaz şerit olan lacivert panel zemini.</summary>
        public static void Panel(Rect panel)
        {
            Fill(panel, Navy);
            Fill(new Rect(panel.x, panel.y, AccentWidth, panel.height), Turquoise);
        }

        /// <summary>Düz renkli düğme; kapalıyken soluk çizilir ve tıklanamaz. Tıklanınca ses çalar ve <c>true</c> döner.</summary>
        public static bool Button(Rect rect, string label, bool enabled, Color background, GUIStyle style)
        {
            bool hover = enabled && GUI.enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect, ButtonFill(enabled, hover, background));
            Text(rect, label, style, ButtonText(enabled, background));
            if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                AudioFeedback.Current?.Play(SfxKind.Click);
                return true;
            }

            return false;
        }

        /// <summary>Turkuaz çerçeveli, her zaman açık düğme.</summary>
        public static bool BorderButton(Rect rect, string label, Color background, GUIStyle style)
        {
            Fill(rect, Turquoise);
            return Button(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), label, true, background, style);
        }

        /// <summary>Düğme zemini: imleç üstündeyken açılır, kapalıyken laciverte yaklaşır.</summary>
        public static Color ButtonFill(bool enabled, bool hover, Color background)
        {
            if (!enabled)
            {
                return Color.Lerp(background, Navy, DisabledFillDim);
            }

            return hover ? Color.Lerp(background, Color.white, HoverLighten) : background;
        }

        /// <summary>Düğme yazısı: turkuaz zeminde lacivert, diğerlerinde kırık beyaz, kapalıyken soluk.</summary>
        public static Color ButtonText(bool enabled, Color background)
        {
            if (!enabled)
            {
                return Color.Lerp(Muted, Navy, DisabledTextDim);
            }

            return background == Turquoise ? Navy : OffWhite;
        }
    }
}
