using System;

namespace Game.Simulation
{
    /// <summary>
    /// Yatay uçuş düzlemi (XZ) için Unity'den bağımsız 2B vektör. Katman: <c>Game.Simulation</c> (saf C#).
    /// Tüm işlemler O(1) zaman ve O(1) alan karmaşıklığındadır; <c>readonly struct</c> olduğu için GC tahsisi yapmaz.
    /// </summary>
    public readonly struct FlightVector2 : IEquatable<FlightVector2>
    {
        public static readonly FlightVector2 Zero = new FlightVector2(0f, 0f);
        public static readonly FlightVector2 Forward = new FlightVector2(0f, 1f);

        public readonly float X;
        public readonly float Z;

        public FlightVector2(float x, float z)
        {
            X = x;
            Z = z;
        }

        /// <summary>Vektör uzunluğunun karesi. O(1).</summary>
        public float LengthSquared => (X * X) + (Z * Z);

        /// <summary>Vektör uzunluğu. O(1).</summary>
        public float Length => MathF.Sqrt(LengthSquared);

        /// <summary>Birim vektör döndürür; sıfır vektörse <see cref="Zero"/> döner. O(1).</summary>
        public FlightVector2 Normalized()
        {
            float len = Length;
            return len > 1e-6f ? new FlightVector2(X / len, Z / len) : Zero;
        }

        public static FlightVector2 operator +(FlightVector2 a, FlightVector2 b) => new FlightVector2(a.X + b.X, a.Z + b.Z);
        public static FlightVector2 operator -(FlightVector2 a, FlightVector2 b) => new FlightVector2(a.X - b.X, a.Z - b.Z);
        public static FlightVector2 operator *(FlightVector2 v, float scalar) => new FlightVector2(v.X * scalar, v.Z * scalar);
        public static FlightVector2 operator *(float scalar, FlightVector2 v) => new FlightVector2(v.X * scalar, v.Z * scalar);

        public bool Equals(FlightVector2 other) => X.Equals(other.X) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is FlightVector2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X:F2}, {Z:F2})";
    }
}
