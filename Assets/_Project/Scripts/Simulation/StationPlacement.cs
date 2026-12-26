using System;

namespace Game.Simulation
{
    /// <summary>
    /// İstasyon modellerinin yol üzerindeki yerleri. Görünen bir istasyon ne gizlenir ne de yer değiştirir; istek,
    /// istasyon kameranın dışına çıkana kadar bekler. Yerleşmiş istasyon, tren uzayıp kısaldı diye hiç oynamaz; yalnızca
    /// uzak bir yere (başka bir etabın ucuna) taşınır. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Tüm işlemler O(1), alan O(istasyon sayısı), 0 GC.</para>
    /// </summary>
    public sealed class StationPlacement
    {
        private struct Slot
        {
            public bool Wanted;
            public bool Placed;
            public float WantedX;
            public float X;
        }

        private readonly Slot[] _slots;
        private readonly float _tolerance;

        /// <param name="count">İstasyon sayısı.</param>
        /// <param name="tolerance">Yerleşmiş istasyon, istenen yere bu kadar yakınsa oynatılmaz.</param>
        /// <exception cref="ArgumentOutOfRangeException">Sayı pozitif değilse veya pay negatifse.</exception>
        public StationPlacement(int count, float tolerance)
        {
            if (!(tolerance >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "Pay negatif olamaz.");
            }

            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "İstasyon sayısı pozitif olmalıdır.");
            }

            _slots = new Slot[count];
            _tolerance = tolerance;
        }

        public int Count => _slots.Length;

        /// <summary>İstasyon şu an sahnede mi. O(1).</summary>
        public bool IsPlaced(int index) => _slots[index].Placed;

        /// <summary>İstasyonun sahnede durması isteniyor mu. O(1).</summary>
        public bool IsWanted(int index) => _slots[index].Wanted;

        /// <summary>İstasyonun sahnedeki yeri. O(1).</summary>
        public float PositionOf(int index) => _slots[index].X;

        /// <summary>İstasyonun durması istenen yer. O(1).</summary>
        public float WantedPositionOf(int index) => _slots[index].WantedX;

        /// <summary>İstasyonun <paramref name="x"/> konumunda durmasını ister; yerleşme <see cref="Step"/> ile olur. O(1), 0 GC.</summary>
        public void Request(int index, float x)
        {
            _slots[index].Wanted = true;
            _slots[index].WantedX = x;
        }

        /// <summary>İstasyona artık gerek yok; görünmediği ilk anda kaldırılır. O(1), 0 GC.</summary>
        public void Release(int index) => _slots[index].Wanted = false;

        /// <summary>
        /// Trenin yanaştığı istasyon mutlaka burada olmalıdır: zaten yakınsa kıpırdamaz, değilse hemen buraya konur. O(1), 0 GC.
        /// </summary>
        public void Dock(int index, float x)
        {
            ref Slot slot = ref _slots[index];
            slot.Wanted = true;
            slot.WantedX = x;
            if (!slot.Placed || IsFarFromWanted(in slot))
            {
                slot.Placed = true;
                slot.X = x;
            }
        }

        /// <summary>
        /// Bekleyen isteği, oyuncu görmeyecekse uygular. Yeri veya görünürlüğü değiştiyse <c>true</c> döner. O(1), 0 GC.
        /// </summary>
        /// <param name="index">İstasyon.</param>
        /// <param name="isSeen">Şimdiki yeri kameranın içinde mi.</param>
        /// <param name="wouldBeSeen">İstenen yeri kameranın içinde mi.</param>
        public bool Step(int index, bool isSeen, bool wouldBeSeen)
        {
            ref Slot slot = ref _slots[index];
            if (slot.Placed && isSeen)
            {
                return false;
            }

            if (!slot.Wanted)
            {
                bool wasPlaced = slot.Placed;
                slot.Placed = false;
                return wasPlaced;
            }

            if (wouldBeSeen || (slot.Placed && !IsFarFromWanted(in slot)))
            {
                return false;
            }

            slot.Placed = true;
            slot.X = slot.WantedX;
            return true;
        }

        private bool IsFarFromWanted(in Slot slot) => MathF.Abs(slot.X - slot.WantedX) > _tolerance;
    }
}
