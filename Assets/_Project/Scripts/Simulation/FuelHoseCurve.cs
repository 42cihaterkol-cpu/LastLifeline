using System;

namespace Game.Simulation
{
    /// <summary>
    /// Yakıt borusunun şekli: tankerin direğinden yükselip kokpitin tepesine inen yay. Yatay eksen tankerden trene doğrudur.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct FuelHoseCurve
    {
        private readonly float _length;
        private readonly float _startHeight;
        private readonly float _endHeight;
        private readonly float _peak;

        /// <param name="length">Tankerden kokpite yatay uzaklık (m).</param>
        /// <param name="startHeight">Borunun çıktığı yükseklik.</param>
        /// <param name="endHeight">Bağlandığı yükseklik.</param>
        /// <param name="arch">Yayın, iki ucun yükseğinin üstüne çıkan denetim noktası (m).</param>
        public FuelHoseCurve(float length, float startHeight, float endHeight, float arch)
        {
            _length = length;
            _startHeight = startHeight;
            _endHeight = endHeight;
            _peak = Math.Max(startHeight, endHeight) + arch;
        }

        /// <summary>Yayın <paramref name="t"/> payındaki noktası: 0 tanker, 1 kokpit.</summary>
        public void PointAt(float t, out float across, out float height)
        {
            t = Math.Clamp(t, 0f, 1f);
            float left = 1f - t;
            across = _length * t;
            height = (left * left * _startHeight) + (2f * left * t * _peak) + (t * t * _endHeight);
        }
    }
}
