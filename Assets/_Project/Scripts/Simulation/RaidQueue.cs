using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Baskında sırasını bekleyen tek korsan gemisi (saf C#, 0 GC).</summary>
    public readonly struct RaidOrder
    {
        public readonly RaiderType Type;
        public readonly ThreatSide Side;
        public readonly float WarningSeconds;

        /// <summary>Önceki gemiden bu kadar sonra kuyruktan çıkar (sn); ilk gemide 0.</summary>
        public readonly float DelaySeconds;

        public RaidOrder(RaiderType type, ThreatSide side, float warningSeconds, float delaySeconds)
        {
            Type = type;
            Side = side;
            WarningSeconds = warningSeconds;
            DelaySeconds = delaySeconds;
        }
    }

    /// <summary>
    /// Korsan baskınının gemilerini <see cref="RingQueue{T}"/> içinde bekletir ve sırası gelince teker teker verir.
    /// Ekleme ve <see cref="Step"/> O(1); kapasite içinde 0 GC.
    /// </summary>
    public sealed class RaidQueue
    {
        private readonly RingQueue<RaidOrder> _orders;
        private float _elapsed;

        public RaidQueue(int capacity = 8)
        {
            _orders = new RingQueue<RaidOrder>(capacity);
        }

        public int PendingCount => _orders.Count;

        public void Enqueue(in RaidOrder order) => _orders.Enqueue(order);

        public bool Step(float deltaTime, out RaidOrder order)
        {
            if (!_orders.TryPeek(out order))
            {
                return false;
            }

            _elapsed += deltaTime;
            if (_elapsed < order.DelaySeconds)
            {
                return false;
            }

            _elapsed = 0f;
            _orders.Dequeue();
            return true;
        }

        public void Clear()
        {
            _orders.Clear();
            _elapsed = 0f;
        }
    }
}
