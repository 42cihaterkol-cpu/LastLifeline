using System;

namespace Game.Simulation
{
    /// <summary>İstasyon modelinin bir köşesi; X trenin yönü, Y uçuş düzleminden yükseklik, Z yan yöndür.</summary>
    public readonly struct ModelPoint
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public ModelPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>
    /// İstasyon modelinin taşlara değen yüzeyi. Model üçgenleri küçük karelere işlenir; her kare, yüzeyin uçuş düzlemine en
    /// yakın olduğu yüksekliği tutar. Taş bir küredir: alçak peronun üstünden sıyıran küçük taş geçer, duvara gelen taş
    /// değer. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Kurulum O(yüzey alanı), alan O(kare sayısı); sorgu taşın kapladığı kare kadar, 0 GC.</para>
    /// </summary>
    public sealed class StationFootprint
    {
        /// <summary>Bundan büyük yarıçaplı taş bu yarıçapla sorgulanır.</summary>
        public const float MaxRadius = 1.5f;

        // Kareden küçük adım: yüzeyde delik kalmaz
        private const float CellSize = 0.25f;
        private const float Step = 0.2f;

        private readonly float _minX;
        private readonly float _minZ;
        private readonly int _columns;
        private readonly int _rows;
        private readonly float[] _gaps;

        // Kırpılan üçgenin köşeleri; yalnızca kurulumda kullanılır
        private readonly ModelPoint[] _clip = new ModelPoint[8];
        private readonly ModelPoint[] _clipNext = new ModelPoint[8];

        /// <param name="minX">Modelin X yönündeki başı.</param>
        /// <param name="minZ">Modelin Z yönündeki başı.</param>
        /// <param name="maxX">Modelin X yönündeki sonu.</param>
        /// <param name="maxZ">Modelin Z yönündeki sonu.</param>
        /// <exception cref="ArgumentOutOfRangeException">Alan ters veya sayı değilse.</exception>
        public StationFootprint(float minX, float minZ, float maxX, float maxZ)
        {
            if (!(maxX >= minX && maxZ >= minZ) || float.IsInfinity(maxX - minX) || float.IsInfinity(maxZ - minZ))
            {
                throw new ArgumentOutOfRangeException(nameof(maxX), "İstasyon alanı geçersiz.");
            }

            _minX = minX;
            _minZ = minZ;
            _columns = (int)((maxX - minX) / CellSize) + 1;
            _rows = (int)((maxZ - minZ) / CellSize) + 1;
            _gaps = new float[_columns * _rows];
            for (int i = 0; i < _gaps.Length; i++)
            {
                _gaps[i] = float.MaxValue;
            }
        }

        /// <summary>Modelin bir üçgenini işler. Taşların ulaşamayacağı yükseklikteki kısmı atılır. O(üçgenin alanı).</summary>
        public void AddTriangle(in ModelPoint a, in ModelPoint b, in ModelPoint c)
        {
            _clip[0] = a;
            _clip[1] = b;
            _clip[2] = c;
            int count = Clip(3, 1f);
            count = Clip(count, -1f);
            for (int i = 2; i < count; i++)
            {
                Mark(in _clip[0], in _clip[i - 1], in _clip[i]);
            }
        }

        /// <summary>Merkezi uçuş düzleminde duran taş modele değiyor mu. O(taşın kapladığı kare), 0 GC.</summary>
        /// <param name="x">Modelin merkezine göre X.</param>
        /// <param name="z">Modelin merkezine göre Z.</param>
        /// <param name="radius">Taşın yarıçapı.</param>
        public bool Touches(float x, float z, float radius)
        {
            float reach = MathF.Min(radius, MaxRadius);
            float localX = x - _minX;
            float localZ = z - _minZ;
            if (!(reach > 0f) || localX < -reach || localZ < -reach
                || localX > (_columns * CellSize) + reach || localZ > (_rows * CellSize) + reach)
            {
                return false;
            }

            int firstColumn = Math.Max(0, (int)((localX - reach) / CellSize));
            int lastColumn = Math.Min(_columns - 1, (int)((localX + reach) / CellSize));
            int firstRow = Math.Max(0, (int)((localZ - reach) / CellSize));
            int lastRow = Math.Min(_rows - 1, (int)((localZ + reach) / CellSize));
            float reachSq = reach * reach;
            for (int row = firstRow; row <= lastRow; row++)
            {
                float dz = ((row + 0.5f) * CellSize) - localZ;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    float gap = _gaps[(row * _columns) + column];
                    if (gap >= reach)
                    {
                        continue;
                    }

                    float dx = ((column + 0.5f) * CellSize) - localX;
                    if ((dx * dx) + (dz * dz) + (gap * gap) <= reachSq)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Çokgenin <c>sign * Y &lt;= MaxRadius</c> kalan kısmını bırakır; yeni köşe sayısını döner.</summary>
        private int Clip(int count, float sign)
        {
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                ModelPoint from = _clip[i];
                ModelPoint to = _clip[(i + 1) % count];
                float over = (sign * from.Y) - MaxRadius;
                float overNext = (sign * to.Y) - MaxRadius;
                if (over <= 0f)
                {
                    _clipNext[kept++] = from;
                }

                if ((over < 0f && overNext > 0f) || (over > 0f && overNext < 0f))
                {
                    float share = over / (over - overNext);
                    _clipNext[kept++] = new ModelPoint(
                        from.X + ((to.X - from.X) * share), from.Y + ((to.Y - from.Y) * share), from.Z + ((to.Z - from.Z) * share));
                }
            }

            Array.Copy(_clipNext, _clip, kept);
            return kept;
        }

        /// <summary>Üçgeni en uzun kenarından ikiye böle böle küçültür ve köşelerini işler.</summary>
        private void Mark(in ModelPoint a, in ModelPoint b, in ModelPoint c)
        {
            float ab = DistanceSq(in a, in b);
            float bc = DistanceSq(in b, in c);
            float ca = DistanceSq(in c, in a);
            if (MathF.Max(ab, MathF.Max(bc, ca)) <= Step * Step)
            {
                MarkPoint(in a);
                MarkPoint(in b);
                MarkPoint(in c);
            }
            else if (ab >= bc && ab >= ca)
            {
                ModelPoint middle = Middle(in a, in b);
                Mark(in a, in middle, in c);
                Mark(in middle, in b, in c);
            }
            else if (bc >= ca)
            {
                ModelPoint middle = Middle(in b, in c);
                Mark(in b, in middle, in a);
                Mark(in middle, in c, in a);
            }
            else
            {
                ModelPoint middle = Middle(in c, in a);
                Mark(in c, in middle, in b);
                Mark(in middle, in a, in b);
            }
        }

        private void MarkPoint(in ModelPoint point)
        {
            int column = Math.Clamp((int)((point.X - _minX) / CellSize), 0, _columns - 1);
            int row = Math.Clamp((int)((point.Z - _minZ) / CellSize), 0, _rows - 1);
            ref float gap = ref _gaps[(row * _columns) + column];
            gap = MathF.Min(gap, MathF.Abs(point.Y));
        }

        private static ModelPoint Middle(in ModelPoint a, in ModelPoint b)
            => new ModelPoint((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f, (a.Z + b.Z) * 0.5f);

        private static float DistanceSq(in ModelPoint a, in ModelPoint b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return (dx * dx) + (dy * dy) + (dz * dz);
        }
    }
}
