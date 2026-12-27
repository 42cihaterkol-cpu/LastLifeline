using System;

namespace Game.Simulation
{
    /// <summary>
    /// Vagon Bakım listesinde az önce onarılan vagonların çerçevesi: hangileri, ne kadar parlak. Vagonu kimliğiyle izler, sıra
    /// değişse de çerçeve doğru satırda kalır. Yalnızca görüntüdür. Katman: <c>Game.Simulation</c> (saf C#).
    /// Tüm işlemler O(k) (k = aynı anda yanan satır sınırı), 0 GC.
    /// </summary>
    public sealed class RepairFlash
    {
        private readonly int[] _moduleIds;
        private readonly float[] _startedAt;
        private readonly float _seconds;
        private readonly int _blinks;

        /// <param name="capacity">Aynı anda yanabilecek en çok satır.</param>
        /// <param name="seconds">Toplam süre (sn); 0 ise çerçeve çıkmaz.</param>
        /// <param name="blinks">Bu sürede kaç kez yanıp söndüğü.</param>
        /// <exception cref="ArgumentOutOfRangeException">Sınır veya sayı pozitif değilse, süre negatifse.</exception>
        public RepairFlash(int capacity, float seconds, int blinks)
        {
            if (capacity <= 0 || !(seconds >= 0f) || blinks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), "Sınır ve sayı pozitif, süre sıfır veya pozitif olmalıdır.");
            }

            _moduleIds = new int[capacity];
            _startedAt = new float[capacity];
            _seconds = seconds;
            _blinks = blinks;
            for (int i = 0; i < capacity; i++)
            {
                _moduleIds[i] = -1;
                _startedAt[i] = float.MinValue;
            }
        }

        /// <summary>Vagonun çerçevesini baştan yakar; yer kalmadıysa en eskisinin yerine geçer.</summary>
        public void Show(int moduleId, float now)
        {
            int slot = 0;
            for (int i = 0; i < _moduleIds.Length; i++)
            {
                if (_moduleIds[i] == moduleId)
                {
                    slot = i;
                    break;
                }

                if (_startedAt[i] < _startedAt[slot])
                {
                    slot = i;
                }
            }

            _moduleIds[slot] = moduleId;
            _startedAt[slot] = now;
        }

        /// <summary>Çerçevenin parlaklığı: 1 tam, 0 yok.</summary>
        public float AlphaAt(int moduleId, float now)
        {
            for (int i = 0; i < _moduleIds.Length; i++)
            {
                if (_moduleIds[i] == moduleId)
                {
                    float elapsed = now - _startedAt[i];
                    return elapsed >= 0f && elapsed < _seconds
                        ? MathF.Abs(MathF.Sin(MathF.PI * _blinks * elapsed / _seconds))
                        : 0f;
                }
            }

            return 0f;
        }
    }
}
