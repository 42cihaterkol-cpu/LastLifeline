using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Kenetlenilen istasyonun peron kuyruğunu (<see cref="DockQueue"/>) ve havuzlanmış yolcu biletlerini
    /// (<see cref="ObjectPool{T}"/>) Unity yaşam döngüsüne bağlayan ince bileşen. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Kuyruğu <see cref="StationScreenController"/> doldurur ve kalkışta boşaltır; bilet kimliği pazar teklifinin
    /// kimliğidir. <c>FixedUpdate</c> sabır sayaçlarını ilerletir (50 Hz, 0 GC).
    /// </para>
    /// </summary>
    public sealed class StationDockController : MonoBehaviour
    {
        [SerializeField, Min(1)] private int initialCapacity = 16;

        private ObjectPool<PassengerTicket> _ticketPool;
        private DockQueue _dockQueue;
        private PassengerTicket[] _issuedTickets;
        private int _issuedCount;

        /// <summary>Yolcu gruplarının bekleme süreleri; istasyon ekranı <c>Awake</c> içinde asset'ten verir. O(1).</summary>
        public PassengerPatience Patience { get; set; } = PassengerPatience.Default;

        /// <summary>Peron kuyruğu; ilk erişimde kurulur, böylece bileşenlerin uyanma sırası önemli değildir. O(1).</summary>
        public DockQueue Queue
        {
            get
            {
                if (_dockQueue == null)
                {
                    CreateQueue();
                }

                return _dockQueue;
            }
        }

        private void Awake()
        {
            _ = Queue;
        }

        private void FixedUpdate()
        {
            _dockQueue.Tick(Time.fixedDeltaTime);
        }

        /// <summary>Yolcu grubunu sıranın sonuna ekler; sabır süresi role göredir. Kapasite içinde O(1), 0 GC.</summary>
        public PassengerTicket EnqueueGroup(int offerId, PassengerRole role)
            => Enqueue(offerId, role, Patience.SecondsFor(role), priority: false);

        /// <summary>VIP'yi sıranın başına ekler. Kalan süresini olay saati tuttuğu için bileti kendiliğinden dolmaz. O(1), 0 GC.</summary>
        public PassengerTicket EnqueueVip(int offerId)
            => Enqueue(offerId, PassengerRole.Colonist, float.PositiveInfinity, priority: true);

        /// <summary>Peronu boşaltır ve biletleri havuza döndürür (kalkış veya yeni istasyon). O(n), 0 GC.</summary>
        public void ClearPlatform()
        {
            Queue.Clear();
            for (int i = 0; i < _issuedCount; i++)
            {
                _ticketPool.Return(_issuedTickets[i]);
                _issuedTickets[i] = null;
            }

            _issuedCount = 0;
        }

        private PassengerTicket Enqueue(int offerId, PassengerRole role, float patience, bool priority)
        {
            DockQueue queue = Queue;
            PassengerTicket ticket = _ticketPool.Rent();
            ticket.Reset(offerId, role, patience);
            queue.Enqueue(ticket, priority);

            // İptal edilen bilet kuyrukta kalabilir; hepsi ancak peron boşalınca havuza güvenle döner
            if (_issuedCount < _issuedTickets.Length)
            {
                _issuedTickets[_issuedCount++] = ticket;
            }

            return ticket;
        }

        private void CreateQueue()
        {
            _ticketPool = new ObjectPool<PassengerTicket>(
                factory: CreatePooledTicket,
                initialCapacity: initialCapacity,
                maxSize: initialCapacity * 2);
            _ticketPool.Prewarm(initialCapacity);
            _issuedTickets = new PassengerTicket[initialCapacity * 2];
            _dockQueue = new DockQueue(initialCapacity);
        }

        private static PassengerTicket CreatePooledTicket() => new PassengerTicket(0, PassengerRole.Colonist, 1f);
    }
}
