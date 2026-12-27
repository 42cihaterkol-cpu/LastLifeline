using System;

namespace Game.Simulation
{
    /// <summary>
    /// Arka arkaya iki vagonun arasındaki boşluk: körüklü geçiş buraya oturur. Vagonların yerini değiştirmez, yalnızca ölçer.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct WagonGap
    {
        /// <summary>Vagon merkezinden körüğün takıldığı uca uzaklık (m).</summary>
        public const float BodyHalfLength = 0.86f;

        /// <summary>Bundan uzun boşluk kopmuş sayılır, körük çizilmez (m).</summary>
        public const float MaxLength = 1.6f;

        private const float MinLength = 0.05f;

        public readonly FlightVector2 Center;

        /// <summary>Arkadaki vagondan öndekine bakan yön (radyan).</summary>
        public readonly float HeadingRadians;
        public readonly float Length;

        /// <summary>Boşluk körükle kapatılabilir mi.</summary>
        public readonly bool IsBridged;

        /// <param name="front">Öndeki vagon.</param>
        /// <param name="rear">Hemen arkasındaki vagon.</param>
        public WagonGap(in ShipModuleState front, in ShipModuleState rear)
        {
            float frontX = front.Position.X - (MathF.Sin(front.HeadingRadians) * BodyHalfLength);
            float frontZ = front.Position.Z - (MathF.Cos(front.HeadingRadians) * BodyHalfLength);
            float rearX = rear.Position.X + (MathF.Sin(rear.HeadingRadians) * BodyHalfLength);
            float rearZ = rear.Position.Z + (MathF.Cos(rear.HeadingRadians) * BodyHalfLength);
            float dx = frontX - rearX;
            float dz = frontZ - rearZ;
            Center = new FlightVector2((frontX + rearX) * 0.5f, (frontZ + rearZ) * 0.5f);
            HeadingRadians = MathF.Atan2(dx, dz);
            Length = MathF.Sqrt((dx * dx) + (dz * dz));

            // İç içe duran vagonlarda öndekinin arka ucu geride kalır
            bool isOpen = (dx * MathF.Sin(front.HeadingRadians)) + (dz * MathF.Cos(front.HeadingRadians)) > 0f;
            IsBridged = isOpen && Length > MinLength && Length < MaxLength;
        }
    }
}
