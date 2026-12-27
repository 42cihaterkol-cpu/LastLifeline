using System;

namespace Game.Simulation
{
    /// <summary>Patlamada saçılan parçaların sayısı, hızı, dönüşü ve ömrü. Yalnızca görüntüdür; hasar vermez, çarpışmaz.</summary>
    [Serializable]
    public struct DebrisSettings
    {
        public int Pieces;
        public float SpeedMin;
        public float SpeedMax;

        /// <summary>Parçanın düzlemden yukarı veya aşağı sapan en büyük hızı.</summary>
        public float LiftMax;
        public float LifetimeMin;
        public float LifetimeMax;

        /// <summary>Saniyede dönüş (derece).</summary>
        public float SpinMin;
        public float SpinMax;
        public float Scale;

        /// <summary>Parçalar patlamanın ortasından bu kadar uzakta belirir.</summary>
        public float StartRadius;

        /// <summary>Ömrünün son bu payında parça küçülerek kaybolur (0..1).</summary>
        public float ShrinkShare;

        /// <summary>Asteroit parçaları.</summary>
        public static DebrisSettings Rock => new DebrisSettings
        {
            Pieces = 6, SpeedMin = 2.5f, SpeedMax = 6.5f, LiftMax = 1.5f, LifetimeMin = 0.55f, LifetimeMax = 1f,
            SpinMin = 120f, SpinMax = 420f, Scale = 0.5f, StartRadius = 0.3f, ShrinkShare = 0.5f,
        };

        /// <summary>Gemi parçaları.</summary>
        public static DebrisSettings Metal => new DebrisSettings
        {
            Pieces = 6, SpeedMin = 3f, SpeedMax = 8f, LiftMax = 2f, LifetimeMin = 0.6f, LifetimeMax = 1.1f,
            SpinMin = 180f, SpinMax = 620f, Scale = 0.6f, StartRadius = 0.3f, ShrinkShare = 0.5f,
        };
    }

    /// <summary>Tek parçanın fırlatılışı. Y yukarıdır.</summary>
    public struct DebrisPiece
    {
        /// <summary>Düzlemdeki birim yön.</summary>
        public float DirectionX;
        public float DirectionZ;
        public float Speed;
        public float Lift;

        /// <summary>Eksen başına saniyede dönüş (derece).</summary>
        public float SpinX;
        public float SpinY;
        public float SpinZ;
        public float Lifetime;
    }

    /// <summary>
    /// Patlama parçalarını çepeçevre dağıtır: her parça kendi diliminde, rastgele bir açı, hız ve dönüşle uçar. Aynı tohum
    /// aynı patlamayı verir. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public static class DebrisPattern
    {
        /// <param name="index">Parçanın sırası.</param>
        /// <param name="seed">Patlamanın tohumu.</param>
        /// <param name="settings">Parça ayarları.</param>
        public static DebrisPiece Create(int index, uint seed, in DebrisSettings settings)
        {
            uint burst = Mix(seed + 1u);
            float turn = Next(ref burst);

            uint state = Mix((seed * 31u) + (uint)index + 7u);
            int count = Math.Max(1, settings.Pieces);
            float angle = (index + turn + ((Next(ref state) - 0.5f) * 0.7f)) * (2f * MathF.PI / count);
            return new DebrisPiece
            {
                DirectionX = MathF.Cos(angle),
                DirectionZ = MathF.Sin(angle),
                Speed = Range(ref state, settings.SpeedMin, settings.SpeedMax),
                Lift = Range(ref state, -settings.LiftMax, settings.LiftMax),
                SpinX = Spin(ref state, in settings),
                SpinY = Spin(ref state, in settings),
                SpinZ = Spin(ref state, in settings),
                Lifetime = MathF.Max(0.05f, Range(ref state, settings.LifetimeMin, settings.LifetimeMax)),
            };
        }

        private static float Spin(ref uint state, in DebrisSettings settings)
        {
            float sign = Next(ref state) < 0.5f ? -1f : 1f;
            return sign * Range(ref state, settings.SpinMin, settings.SpinMax);
        }

        private static float Range(ref uint state, float min, float max) => min + ((max - min) * Next(ref state));

        /// <summary>0 (dahil) ile 1 (hariç) arasında sayı.</summary>
        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }

        /// <summary>Ardışık tohumları birbirine benzemeyen, sıfırdan farklı sayılara çevirir.</summary>
        private static uint Mix(uint value)
        {
            value = (value ^ (value >> 16)) * 0x45D9F3Bu;
            value = (value ^ (value >> 16)) * 0x45D9F3Bu;
            value ^= value >> 16;
            return value != 0u ? value : 1u;
        }
    }
}
