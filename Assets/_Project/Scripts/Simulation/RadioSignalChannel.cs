using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Telsiz sinyali öncelik sınıfı. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum SignalPriority
    {
        Routine = 0,
        Trade = 1,
        Hazard = 2,
        Distress = 3,
    }

    /// <summary>
    /// Sıfır tahsisli telsiz sinyal veri paketi (<c>readonly struct</c>; string birleştirme içermez).
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct RadioSignal : IEquatable<RadioSignal>
    {
        public readonly int SignalId;
        public readonly SignalPriority Priority;
        public readonly int SenderSectorId;
        public readonly int MessageCode;
        public readonly float Timestamp;

        public RadioSignal(int signalId, SignalPriority priority, int senderSectorId, int messageCode, float timestamp)
        {
            SignalId = signalId;
            Priority = priority;
            SenderSectorId = senderSectorId;
            MessageCode = messageCode;
            Timestamp = timestamp;
        }

        public bool Equals(RadioSignal other) =>
            SignalId == other.SignalId
            && Priority == other.Priority
            && SenderSectorId == other.SenderSectorId
            && MessageCode == other.MessageCode
            && Timestamp.Equals(other.Timestamp);

        public override bool Equals(object obj) => obj is RadioSignal other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(SignalId, Priority, SenderSectorId, MessageCode, Timestamp);
    }

    /// <summary>
    /// Standart <see cref="RingQueue{T}"/> ve C# <c>event</c> tabanlı telsiz/sinyal akış kanalı.
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Gelen sinyaller FIFO sırasıyla tamponlanır ve belirlenen yayın aralığıyla (<see cref="DispatchInterval"/>)
    /// abonelere (<see cref="SignalDispatched"/>) iletilir. <c>SendMessage</c> veya string tabanlı event kullanılmaz.
    /// </para>
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Publish</c>: amortize O(1) (kapasite içinde 0 GC).</item>
    /// <item><c>TryDispatchNext</c>: O(1), 0 GC.</item>
    /// <item><c>Step(dt)</c>: O(k) (k = bu adımda yayınlanan sinyal sayısı), 0 GC.</item>
    /// <item><c>Clear</c>: O(n), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class RadioSignalChannel
    {
        private readonly RingQueue<RadioSignal> _queue;
        private readonly float _dispatchInterval;
        private float _cooldownRemaining;

        /// <summary>Yeni bir sinyal kuyruğa eklendiğinde tetiklenir.</summary>
        public event Action<RadioSignal> SignalQueued;

        /// <summary>Sıradaki sinyal yayınlanıp abonelere iletildiğinde tetiklenir.</summary>
        public event Action<RadioSignal> SignalDispatched;

        /// <summary>Telsiz kanalını oluşturur. O(initialCapacity) alan.</summary>
        /// <param name="dispatchInterval">İki sinyal yayını arasındaki asgari süre (sn; <c>0</c> = anında yayın).</param>
        /// <param name="initialCapacity">İç <see cref="RingQueue{T}"/> başlangıç kapasitesi.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dispatchInterval"/> veya <paramref name="initialCapacity"/> negatifse.</exception>
        public RadioSignalChannel(float dispatchInterval = 0f, int initialCapacity = 16)
        {
            if (dispatchInterval < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(dispatchInterval), dispatchInterval, "Yayın aralığı negatif olamaz.");
            }

            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "Kapasite negatif olamaz.");
            }

            _dispatchInterval = dispatchInterval;
            _queue = new RingQueue<RadioSignal>(initialCapacity);
        }

        /// <summary>Yayınlanmayı bekleyen sinyal sayısı. O(1).</summary>
        public int PendingCount => _queue.Count;

        /// <summary>Bekleyen sinyal varsa <c>true</c>. O(1).</summary>
        public bool HasPending => !_queue.IsEmpty;

        /// <summary>İki sinyal yayını arasındaki asgari süre (sn). O(1).</summary>
        public float DispatchInterval => _dispatchInterval;

        /// <summary>Sinyali FIFO kuyruğuna ekler ve <see cref="SignalQueued"/> olayını tetikler. Amortize O(1), kapasite içinde 0 GC.</summary>
        public void Publish(in RadioSignal signal)
        {
            _queue.Enqueue(signal);
            SignalQueued?.Invoke(signal);
        }

        /// <summary>Bekleyen ilk sinyali hemen çıkarıp <see cref="SignalDispatched"/> ile yayınlar. O(1), 0 GC.</summary>
        public bool TryDispatchNext(out RadioSignal signal)
        {
            if (!_queue.TryDequeue(out signal))
            {
                return false;
            }

            SignalDispatched?.Invoke(signal);
            return true;
        }

        /// <summary>
        /// Zamanlayıcıyı <paramref name="deltaTime"/> kadar ilerletir ve yayın zamanı gelen sinyalleri sırayla iletir.
        /// O(k) (k = yayınlanan sinyal sayısı), 0 GC.
        /// </summary>
        /// <returns>Bu adımda yayınlanan sinyal sayısı.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public int Step(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (_queue.IsEmpty)
            {
                _cooldownRemaining = MathF.Max(0f, _cooldownRemaining - deltaTime);
                return 0;
            }

            if (_dispatchInterval == 0f)
            {
                int count = 0;
                while (_queue.TryDequeue(out RadioSignal signal))
                {
                    SignalDispatched?.Invoke(signal);
                    count++;
                }

                return count;
            }

            _cooldownRemaining -= deltaTime;
            int dispatched = 0;
            while (_cooldownRemaining <= 0f && _queue.TryDequeue(out RadioSignal signal))
            {
                SignalDispatched?.Invoke(signal);
                dispatched++;
                _cooldownRemaining += _dispatchInterval;
            }

            if (_queue.IsEmpty && _cooldownRemaining < 0f)
            {
                _cooldownRemaining = 0f;
            }

            return dispatched;
        }

        /// <summary>
        /// Zamanı <paramref name="oldest"/> ile <paramref name="newest"/> dışında kalan bekleyen sinyalleri siler;
        /// kalanların sırası korunur. O(n), 0 GC.
        /// </summary>
        /// <returns>Silinen sinyal sayısı.</returns>
        public int RemoveOutside(float oldest, float newest)
        {
            int removed = 0;
            for (int i = _queue.Count; i > 0; i--)
            {
                // Kuyruk bir tur döner: kalacak sinyal sona geri eklenir
                RadioSignal signal = _queue.Dequeue();
                if (signal.Timestamp >= oldest && signal.Timestamp <= newest)
                {
                    _queue.Enqueue(signal);
                }
                else
                {
                    removed++;
                }
            }

            return removed;
        }

        /// <summary>Bekleyen tüm sinyalleri temizler ve yayın zamanlayıcısını sıfırlar. O(n), 0 GC.</summary>
        public void Clear()
        {
            _queue.Clear();
            _cooldownRemaining = 0f;
        }
    }
}
