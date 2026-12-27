using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tamirin ışıkları: kol uçlarında beyaz-turkuaz kaynak parlaması ile kırmızı kıvılcımlar, tamir bitince turkuaz halka.
    /// Hazır <see cref="BlastPool"/> nesnelerini kullanır. Katman: <c>Game.Runtime</c>. Kurulum dışında O(açık ışık), 0 GC.
    /// </summary>
    public sealed class RepairEffects
    {
        private const int PoolSize = 16;
        private const float TurnDegrees = 137.5f; // her parlamada kıvılcımlar başka yöne

        private readonly RepairShowTuning _tuning;
        private readonly BlastPool _lights;
        private float _untilWeld;
        private float _yaw;
        private int _nextArm;

        /// <param name="tuning">Işıkların boyu, süresi ve sıklığı.</param>
        /// <param name="parent">Işık nesnelerinin duracağı yer; sabit olmalıdır.</param>
        public RepairEffects(in RepairShowTuning tuning, Transform parent)
        {
            _tuning = tuning;
            _lights = new BlastPool(parent, PoolSize);
        }

        /// <summary>Ekranda duran ışık sayısı.</summary>
        public int ActiveCount => _lights.ActiveCount;

        /// <summary>Işıkları ilerletir; her kare çağrılır.</summary>
        public void Tick(float deltaTime) => _lights.Tick(deltaTime);

        /// <summary>Kollar tutarken her kare çağrılır; parlamalar iki kol arasında sırayla çıkar.</summary>
        public void Weld(RepairArm arm, float deltaTime)
        {
            _untilWeld -= deltaTime;
            if (_untilWeld > 0f)
            {
                return;
            }

            _untilWeld = _tuning.WeldInterval;
            _yaw = Mathf.Repeat(_yaw + TurnDegrees, 360f);
            _lights.Spawn(BlastKind.RepairWeld, arm.GripPoint(_nextArm), Vector3.zero, in _tuning.Weld, _yaw);
            _nextArm = (_nextArm + 1) % RepairArm.Count;
        }

        /// <summary>Onarılan vagonun çevresinde halka açar.</summary>
        public void Ring(Vector3 center) => _lights.Spawn(BlastKind.RepairRing, center, Vector3.zero, in _tuning.Ring, 0f);

        /// <summary>Üretilen mesh'i siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose() => _lights.Dispose();
    }
}
