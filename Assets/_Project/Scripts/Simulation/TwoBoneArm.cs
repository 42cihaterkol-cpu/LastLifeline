using System;

namespace Game.Simulation
{
    /// <summary>
    /// İki eklemli kolun dirseğini bulur: omuz ve bilek bellidir, dirsek yukarı bakar. Kol tek düzlemdedir.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct TwoBoneArm
    {
        private readonly float _upper;
        private readonly float _lower;

        /// <param name="upper">Omuzdan dirseğe uzunluk (m).</param>
        /// <param name="lower">Dirsekten bileğe uzunluk (m).</param>
        /// <exception cref="ArgumentOutOfRangeException">Uzunluklardan biri pozitif değilse.</exception>
        public TwoBoneArm(float upper, float lower)
        {
            if (!(upper > 0f) || !(lower > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(upper), "Kol uzunlukları pozitif olmalıdır.");
            }

            _upper = upper;
            _lower = lower;
        }

        /// <summary>Dirseğin yerini verir; hedef kolun boyunu aşıyorsa bilek, kolun yetiştiği en uzak noktaya çekilir.</summary>
        public void Solve(
            float shoulderX, float shoulderY, ref float wristX, ref float wristY, out float elbowX, out float elbowY)
        {
            float dx = wristX - shoulderX;
            float dy = wristY - shoulderY;
            float distance = MathF.Sqrt((dx * dx) + (dy * dy));
            if (distance < 1e-4f)
            {
                dx = 1f;
                dy = 0f;
                distance = 1f;
            }

            dx /= distance;
            dy /= distance;
            float reach = Math.Clamp(distance, MathF.Abs(_upper - _lower) + 1e-3f, _upper + _lower - 1e-3f);
            wristX = shoulderX + (dx * reach);
            wristY = shoulderY + (dy * reach);

            float along = ((_upper * _upper) - (_lower * _lower) + (reach * reach)) / (2f * reach);
            float up = MathF.Sqrt(MathF.Max(0f, (_upper * _upper) - (along * along)));

            // Kola dik iki yönden yukarı bakanı
            float side = dx >= 0f ? 1f : -1f;
            elbowX = shoulderX + (dx * along) - (dy * up * side);
            elbowY = shoulderY + (dy * along) + (dx * up * side);
        }
    }
}
