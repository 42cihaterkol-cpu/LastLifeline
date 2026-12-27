using System;

namespace Game.Simulation
{
    /// <summary>
    /// Sahnede duran istasyonların taşlara engel olan yüzeyleri. Kalkılan ve gidilen istasyon aynı anda durabilir. İstasyon
    /// hasar almaz; yalnızca taşın değip değmediğini söyler. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Yerleştirme ve kaldırma O(1), sorgu O(istasyon + taşın kapladığı kare), 0 GC.</para>
    /// </summary>
    public sealed class StationObstacles
    {
        private struct Slot
        {
            public StationFootprint Footprint;
            public float X;
            public float Z;
        }

        private readonly Slot[] _slots;

        /// <param name="count">İstasyon sayısı.</param>
        /// <exception cref="ArgumentOutOfRangeException">Sayı pozitif değilse.</exception>
        public StationObstacles(int count)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "İstasyon sayısı pozitif olmalıdır.");
            }

            _slots = new Slot[count];
        }

        /// <summary>İstasyonu yerine koyar veya taşır; <paramref name="footprint"/> yoksa engel olmaz. O(1), 0 GC.</summary>
        public void Place(int index, StationFootprint footprint, float x, float z)
            => _slots[index] = new Slot { Footprint = footprint, X = x, Z = z };

        /// <summary>İstasyon sahneden kalktı; artık engel değildir. O(1), 0 GC.</summary>
        public void Remove(int index) => _slots[index] = default;

        /// <summary>
        /// <paramref name="from"/> noktasından <paramref name="to"/> noktasına düz giden cisim bir istasyona değer mi.
        /// O(yolun boyu × istasyon), 0 GC.
        /// </summary>
        /// <param name="from">Yolun başı.</param>
        /// <param name="to">Yolun sonu.</param>
        /// <param name="radius">Cismin yarı genişliği; en çok <see cref="StationFootprint.MaxRadius"/> sayılır.</param>
        public bool TouchesPath(FlightVector2 from, FlightVector2 to, float radius)
        {
            const float Step = 0.5f;
            float dx = to.X - from.X;
            float dz = to.Z - from.Z;
            int steps = (int)MathF.Ceiling(MathF.Sqrt((dx * dx) + (dz * dz)) / Step);
            for (int i = 0; i <= steps; i++)
            {
                float share = steps > 0 ? (float)i / steps : 0f;
                if (Touches(from.X + (dx * share), from.Z + (dz * share), radius))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Taş, sahnedeki istasyonlardan birine değiyor mu.</summary>
        public bool Touches(float x, float z, float radius)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                ref readonly Slot slot = ref _slots[i];
                if (slot.Footprint != null && slot.Footprint.Touches(x - slot.X, z - slot.Z, radius))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
