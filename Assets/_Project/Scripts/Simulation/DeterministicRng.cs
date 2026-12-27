namespace Game.Simulation
{
    /// <summary>
    /// <c>System.Random</c> ve <c>UnityEngine.Random</c> bağımlılığı olmadan çalışan, saf C# deterministik
    /// <c>xorshift32</c> sözde rastgele sayı üreteci (<c>struct</c>, 0 GC).
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık: Tüm üretim metotları O(1) zaman, O(1) alan, 0 GC.
    /// <c>seed == 0</c> durumunda otomatik olarak sıfırdan farklı <see cref="DefaultSeed"/> sabitine düşer.
    /// </para>
    /// </summary>
    public struct XorShift32
    {
        /// <summary><c>seed == 0</c> verildiğinde kullanılan sıfırdan farklı varsayılan başlangıç tohumu.</summary>
        public const uint DefaultSeed = 0x6D2B79F5u;

        private uint _state;

        /// <summary>Verilen tohumla deterministik üreteci başlatır (<c>0</c> ise <see cref="DefaultSeed"/> kullanılır). O(1).</summary>
        public XorShift32(uint seed)
        {
            _state = seed != 0u ? seed : DefaultSeed;
        }

        /// <summary>Üretecin mevcut iç durum değeri. O(1).</summary>
        public uint State => _state;

        /// <summary>Sonraki 32-bit işaretsiz deterministik tam sayıyı üretir. O(1), 0 GC.</summary>
        public uint NextUInt()
        {
            uint x = _state;
            if (x == 0u)
            {
                x = DefaultSeed;
            }

            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary><c>[0, 1)</c> aralığında tekdüze dağılımlı <c>float</c> üretir. O(1), 0 GC.</summary>
        public float NextFloat01()
        {
            return (NextUInt() & 0x00FFFFFFu) * (1f / 16777216f);
        }

        /// <summary><c>[minInclusive, maxExclusive)</c> aralığında tekdüze dağılımlı <c>float</c> üretir. O(1), 0 GC.</summary>
        public float NextRange(float minInclusive, float maxExclusive)
        {
            return minInclusive + (NextFloat01() * (maxExclusive - minInclusive));
        }

        /// <summary>
        /// İki bağımsız <c>[0, 1)</c> örneğinin ortalamasını <c>[-1, 1)</c> aralığına eşleyerek merkezde yoğunlaşıp
        /// kenarlara doğru seyrelen üçgen dağılımlı bir değer üretir. O(1), 0 GC.
        /// </summary>
        public float NextCenteredTriangular()
        {
            float avg = (NextFloat01() + NextFloat01()) * 0.5f;
            return (avg * 2f) - 1f;
        }

        /// <summary>Eşit olasılıklı <c>bool</c> değeri üretir. O(1), 0 GC.</summary>
        public bool NextBool()
        {
            return (NextUInt() & 1u) != 0u;
        }
    }
}
