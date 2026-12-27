using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Asteroit yağmurunun sıradaki tek dalgası. Katman: <c>Game.Simulation</c> (saf C#, 0 GC).</summary>
    public readonly struct AsteroidWave
    {
        /// <summary>1 tabanlı dalga numarası.</summary>
        public readonly int Number;
        public readonly int AsteroidCount;

        /// <summary>Önceki dalgadan bu kadar sonra gelir (sn); ilk dalgada 0.</summary>
        public readonly float DelaySeconds;

        public AsteroidWave(int number, int asteroidCount, float delaySeconds)
        {
            Number = number;
            AsteroidCount = asteroidCount;
            DelaySeconds = delaySeconds;
        }
    }

    /// <summary>
    /// Asteroit yağmurunun dalgalarını <see cref="RingQueue{T}"/> içinde bekletir ve sırası gelince teker teker verir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: <see cref="Fill"/> O(w) (w = dalga sayısı), <see cref="Step"/> O(1), <see cref="Clear"/> O(w).
    /// Alan O(w); bellek yalnızca yağmur başlarken ve kapasite yetmezse ayrılır, uçuşta 0 GC.
    /// </para>
    /// </summary>
    public sealed class WaveQueue
    {
        private readonly RingQueue<AsteroidWave> _waves;
        private float _elapsed;

        /// <summary>Boş dalga kuyruğu oluşturur. O(capacity) alan.</summary>
        public WaveQueue(int capacity = 16)
        {
            _waves = new RingQueue<AsteroidWave>(capacity);
        }

        /// <summary>Henüz gelmemiş dalga sayısı. O(1).</summary>
        public int PendingCount => _waves.Count;

        public bool IsEmpty => _waves.IsEmpty;

        /// <summary>Eski dalgaları siler, yeni yağmurun dalgalarını geliş sırasıyla ekler. O(w).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Parametrelerden biri geçersizse.</exception>
        public void Fill(int waveCount, int asteroidsPerWave, float gapSeconds)
        {
            if (waveCount <= 0 || asteroidsPerWave <= 0 || !(gapSeconds > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(waveCount), "Dalga sayısı, asteroit sayısı ve aralık pozitif olmalıdır.");
            }

            Clear();
            _waves.EnsureCapacity(waveCount);
            for (int i = 1; i <= waveCount; i++)
            {
                _waves.Enqueue(new AsteroidWave(i, asteroidsPerWave, i == 1 ? 0f : gapSeconds));
            }
        }

        /// <summary>Zamanı ilerletir; baştaki dalganın sırası geldiyse kuyruktan çıkarır (çağrı başına en fazla bir dalga). O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public bool Step(float deltaTime, out AsteroidWave wave)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (!_waves.TryPeek(out wave))
            {
                return false;
            }

            _elapsed += deltaTime;
            if (_elapsed < wave.DelaySeconds)
            {
                return false;
            }

            _elapsed -= wave.DelaySeconds;
            _waves.Dequeue();
            return true;
        }

        /// <summary>Bekleyen dalgaları ve sayacı siler. O(w), 0 GC.</summary>
        public void Clear()
        {
            _waves.Clear();
            _elapsed = 0f;
        }
    }
}
