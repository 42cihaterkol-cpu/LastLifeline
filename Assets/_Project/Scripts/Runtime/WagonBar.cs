using UnityEngine;
using Game.Collections;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Üstteki vagon çubuğu: treni yandan siluet olarak, canı ve en önemli bilgisiyle çizer. Ölçüleri
    /// <see cref="WagonBarLayout"/>, bilgiyi <see cref="WagonReadout"/>, yazıları <see cref="WagonTexts"/> verir.
    /// Katman: <c>Game.Runtime</c>. Çizim O(n), 0 GC.
    /// </summary>
    public sealed class WagonBar
    {
        private const int MaxSlots = 16;
        private const float SilhouetteBottom = 0.047f;
        private static readonly float[] SilhouetteTops = { 0.953f, 0.922f, 0.938f, 1f, 1f, 0.844f, 0.891f };

        // Yalnızca arızalı vagon sarıdır
        private static readonly Color Faulty = new Color(1f, 0.85f, 0.15f, 1f);
        private static readonly Color EmptySilhouette = new Color(0.45f, 0.48f, 0.58f, 0.4f);

        private readonly WagonTelemetryEntry[] _slots = new WagonTelemetryEntry[MaxSlots];
        private readonly WagonTexts _texts;
        private readonly HudTexts _numbers;
        private readonly Texture2D[] _silhouettes;
        private GUIStyle _labelStyle;
        private GUIStyle _countdownStyle;

        /// <param name="numbers">Tamir geri sayımının hazır sayıları.</param>
        /// <param name="silhouettes">Sırası <see cref="ModuleKind"/> değeri olan vagon siluetleri.</param>
        /// <param name="turretAmmo">Dolu şarjördeki mermi.</param>
        public WagonBar(HudTexts numbers, Texture2D[] silhouettes, int turretAmmo)
        {
            _texts = new WagonTexts(MaxSlots, turretAmmo);
            _numbers = numbers;
            _silhouettes = silhouettes;
        }

        /// <summary>Son çizilen çubuğun sol kenarı; çubuk çizilmediyse ekranın sağı.</summary>
        public float Left { get; private set; }

        /// <summary>Yazı stillerini verir; ikisinin de boyutu çizerken ekrana göre değişir.</summary>
        public void SetStyles(GUIStyle label, GUIStyle countdown)
        {
            _labelStyle = label;
            _countdownStyle = countdown;
        }

        /// <param name="chain">Tren; yoksa bir şey çizilmez.</param>
        /// <param name="fuel">Depodaki toplam yakıt.</param>
        /// <param name="screenWidth">Ölçeklenmiş ekran genişliği.</param>
        /// <param name="screenHeight">Ölçeklenmiş ekran yüksekliği.</param>
        /// <returns>Çubuğun alt kenarı; çizilmediyse 0.</returns>
        public float Draw(ShipChain chain, float fuel, float screenWidth, float screenHeight)
        {
            int count = chain != null ? chain.FillTelemetryOrder(_slots) : 0;
            Left = screenWidth;
            if (count == 0)
            {
                return 0f;
            }

            bool hasDetached = false;
            for (int i = 0; i < count; i++)
            {
                hasDetached |= _slots[i].IsDetached;
            }

            var layout = new WagonBarLayout(screenWidth, screenHeight, count, hasDetached);
            _labelStyle.fontSize = layout.LabelFontSize;
            Panel(layout.Panel);
            Left = layout.Panel.x;

            // Satır zeminleri önce çizilir; her kart panel içinde hizalı kalır
            for (int i = 0; i < count; i++)
            {
                Fill(new Rect(layout.WagonX(i, _slots[i].IsDetached) + layout.CardInset, layout.CardY,
                    layout.Pitch - (layout.CardInset * 2f), layout.CardHeight), Row);
            }

            DLNode<ShipModuleState> node = chain.Hull;
            for (int i = 0; i < count; i++)
            {
                DrawWagon(in layout, i, chain, node, ref fuel);
                node = node != null ? node.Next : null;
            }

            return layout.Panel.yMax;
        }

        private void DrawWagon(in WagonBarLayout layout, int index, ShipChain chain, DLNode<ShipModuleState> node, ref float fuelLeft)
        {
            ref readonly WagonTelemetryEntry slot = ref _slots[index];
            bool unknown = slot.IsDetached;
            bool repairing = !unknown && chain.IsRepairing && slot.ModuleId == chain.RepairingModuleId;
            float health = unknown ? 1f : Mathf.Clamp01(slot.IntegrityRatio);
            Color color = unknown || repairing ? Muted : HealthColor(slot.HealthStage, health);

            float x = layout.WagonX(index, unknown);
            var silhouette = new Rect(x + ((layout.Pitch - layout.SilhouetteWidth) * 0.5f), layout.SilhouetteY,
                layout.SilhouetteWidth, layout.SilhouetteHeight);
            DrawSilhouette(silhouette, (int)slot.Kind, repairing ? 1f : health, color);
            if (repairing)
            {
                DrawCountdown(silhouette, chain.RepairRemainingSeconds, chain.RepairSeconds);
            }

            float nameY = layout.GaugeY + layout.GaugeHeight + 1f;
            Text(new Rect(x, nameY, layout.Pitch, layout.LineHeight),
                _texts.Name(slot.Kind, unknown, Mathf.RoundToInt(health * 100f)), _labelStyle, color);

            if (unknown || node == null)
            {
                return;
            }

            ref readonly ShipModuleState state = ref node.Value;
            WagonReadout readout = WagonReadout.Read(in state, repairing, ref fuelLeft);
            if (readout.HasGauge)
            {
                float pad = Mathf.Min(4f, layout.Pitch * 0.08f);
                var gauge = new Rect(x + pad, layout.GaugeY, Mathf.Max(4f, layout.Pitch - (pad * 2f)), layout.GaugeHeight);
                Fill(gauge, Slate);
                Fill(new Rect(gauge.x, gauge.y, gauge.width * readout.Ratio, gauge.height), MenuWindow.LitWindow);
            }

            Text(new Rect(x, nameY + layout.LineHeight, layout.Pitch, layout.LineHeight),
                _texts.Info(index, in readout, state.CargoCapacity), _labelStyle, OffWhite);
        }

        /// <summary>Arızalı vagon sarı, canı %60'ın üstündeki turkuaz, altındaki turuncudur.</summary>
        public static Color HealthColor(ModuleHealthStage stage, float health)
            => stage == ModuleHealthStage.Malfunctioning ? Faulty : health > 0.6f ? Turquoise : Warning;

        private void DrawCountdown(Rect rect, float remainingSeconds, float repairSeconds)
        {
            string text = _numbers.Whole(Mathf.Clamp(Mathf.CeilToInt(remainingSeconds), 1, Mathf.CeilToInt(repairSeconds)));
            _countdownStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(rect.height * 0.85f), 11, 20);
            Text(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, _countdownStyle, Navy);
            Text(rect, text, _countdownStyle, OffWhite);
        }

        /// <summary>Silueti soluk zemin olarak, can oranı kadarını alttan dolu renkte çizer.</summary>
        private void DrawSilhouette(Rect rect, int kind, float ratio, Color color)
        {
            Texture2D silhouette = kind >= 0 && kind < _silhouettes.Length ? _silhouettes[kind] : null;
            if (silhouette == null)
            {
                Fill(rect, Slate);
                return;
            }

            GUI.color = EmptySilhouette;
            GUI.DrawTexture(rect, silhouette, ScaleMode.StretchToFill, true);

            // Doluluk, dokudaki boş kenarlara göre değil siluetin kendi yüksekliğine göre hesaplanır
            float top = SilhouetteBottom + ((SilhouetteTops[kind] - SilhouetteBottom) * ratio);
            GUI.color = color;
            GUI.DrawTextureWithTexCoords(
                new Rect(rect.x, rect.y + (rect.height * (1f - top)), rect.width, rect.height * (top - SilhouetteBottom)),
                silhouette,
                new Rect(0f, SilhouetteBottom, 1f, top - SilhouetteBottom),
                true);
            GUI.color = Color.white;
        }
    }
}
