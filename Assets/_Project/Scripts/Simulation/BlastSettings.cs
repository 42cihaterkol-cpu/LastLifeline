using System;

namespace Game.Simulation
{
    /// <summary>Patlama ışığının boyu, süresi ve kıvılcım sayısı. Yalnızca görüntüdür; hasar vermez, çarpışmaz.</summary>
    [Serializable]
    public struct BlastSettings
    {
        /// <summary>Genişleyen halkanın son yarıçapı.</summary>
        public float Radius;
        public float Seconds;

        /// <summary>En çok <see cref="MaxSparks"/>.</summary>
        public int Sparks;

        /// <summary>Hazır görüntüde bulunan en çok kıvılcım.</summary>
        public const int MaxSparks = 24;

        /// <summary>Asteroit: en küçük patlama.</summary>
        public static BlastSettings Rock => new BlastSettings { Radius = 1.45f, Seconds = 0.5f, Sparks = 9 };

        /// <summary>Korsan gemisi.</summary>
        public static BlastSettings Raider => new BlastSettings { Radius = 2.1f, Seconds = 0.7f, Sparks = 14 };

        /// <summary>Vagon: en büyük patlama.</summary>
        public static BlastSettings Wagon => new BlastSettings { Radius = 3.2f, Seconds = 1f, Sparks = 22 };

        /// <summary>Patlamanın geçen payı: 0 başlangıç, 1 bitti. Süre 0 veya altındaysa hemen biter. O(1), 0 GC.</summary>
        public float Progress(float elapsed)
        {
            if (!(Seconds > 0f) || elapsed >= Seconds)
            {
                return 1f;
            }

            return elapsed > 0f ? elapsed / Seconds : 0f;
        }
    }
}
