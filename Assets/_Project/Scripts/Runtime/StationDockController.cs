using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// İstasyon kenetlenme kuyruğunu (<see cref="DockQueue"/>) ve havuzlanmış yolcu biletlerini
    /// (<see cref="ObjectPool{T}"/>) Unity yaşam döngüsüne bağlayan ince bileşen. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yaşam döngüsü: <c>Awake</c> (havuz ısıtma + kuyruk kurulumu) → <c>OnEnable</c>/<c>OnDisable</c>
    /// (eşli C# event abonelikleri) → <c>Update</c> (test tuşları) → <c>FixedUpdate</c> (50 Hz sabır sayacı, 0 GC).
    /// </para>
    /// </summary>
    public sealed class StationDockController : MonoBehaviour
    {
        [SerializeField, Min(1)] private int initialCapacity = 16;
        [SerializeField, Min(0.5f)] private float defaultPatienceSeconds = 8f;
        [SerializeField] private bool enableDebugHotkeys = true;
        [SerializeField] private bool logEvents = true;

        private ObjectPool<PassengerTicket> _ticketPool;
        private DockQueue _dockQueue;
        private int _nextTicketId = 1;
        private int _nextRoleIndex;

        private bool _enqueueRequested;
        private bool _boardRequested;

        /// <summary>Arka plandaki saf C# istasyon yolcu kuyruğu. O(1).</summary>
        public DockQueue Queue => _dockQueue;

        private void Awake()
        {
            _ticketPool = new ObjectPool<PassengerTicket>(
                factory: CreatePooledTicket,
                initialCapacity: initialCapacity,
                maxSize: initialCapacity * 2);
            _ticketPool.Prewarm(initialCapacity);

            _dockQueue = new DockQueue(initialCapacity);
        }

        private void OnEnable()
        {
            if (_dockQueue == null)
            {
                return;
            }

            _dockQueue.PassengerArrived += HandlePassengerArrived;
            _dockQueue.PassengerBoarded += HandlePassengerBoarded;
            _dockQueue.PassengerCanceled += HandlePassengerCanceled;
        }

        private void Update()
        {
            if (!enableDebugHotkeys)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.pKey.wasPressedThisFrame) _enqueueRequested = true;
            if (kb.eKey.wasPressedThisFrame) _boardRequested = true;
        }

        private void FixedUpdate()
        {
            if (_enqueueRequested)
            {
                _enqueueRequested = false;
                PassengerRole role = (PassengerRole)(_nextRoleIndex % 4);
                _nextRoleIndex++;
                EnqueuePassenger(role, defaultPatienceSeconds);
            }

            if (_boardRequested)
            {
                _boardRequested = false;
                BoardNextPassenger();
            }

            _dockQueue.Tick(Time.fixedDeltaTime);
        }

        private void OnDisable()
        {
            if (_dockQueue == null)
            {
                return;
            }

            _dockQueue.PassengerArrived -= HandlePassengerArrived;
            _dockQueue.PassengerBoarded -= HandlePassengerBoarded;
            _dockQueue.PassengerCanceled -= HandlePassengerCanceled;
        }

        /// <summary>Havuzdan bilet çekip yeni yolcuyu istasyon sırasına ekler. Kapasite içinde O(1), 0 GC.</summary>
        public PassengerTicket EnqueuePassenger(PassengerRole role, float maxPatience)
        {
            PassengerTicket ticket = _ticketPool.Rent();
            ticket.Reset(_nextTicketId++, role, maxPatience);
            _dockQueue.Enqueue(ticket);
            return ticket;
        }

        /// <summary>
        /// Sıradaki ilk geçerli yolcuyu (iptal bayraklıları atlayarak) gemiye alır ve bileti havuza iade eder.
        /// Amortize O(1), 0 GC.
        /// </summary>
        public bool BoardNextPassenger()
        {
            if (!_dockQueue.TryBoardNext(out PassengerTicket boarded))
            {
                return false;
            }

            // Bilet artık RingQueue'dan çıktığı için havuza güvenle iade edilebilir
            _ticketPool.Return(boarded);
            return true;
        }

        private PassengerTicket CreatePooledTicket() =>
            new PassengerTicket(0, PassengerRole.Colonist, defaultPatienceSeconds);

        private void HandlePassengerArrived(PassengerTicket ticket)
        {
            if (logEvents)
            {
                Debug.Log($"[StationDock] Yolcu sıraya girdi: #{ticket.Id} ({ticket.Role}, Sabır: {ticket.MaxPatience:F1}s) | Bekleyen: {_dockQueue.WaitingCount}");
            }
        }

        private void HandlePassengerBoarded(PassengerTicket ticket)
        {
            if (logEvents)
            {
                Debug.Log($"[StationDock] Yolcu gemiye alındı: #{ticket.Id} ({ticket.Role}) | Kalan bekleyen: {_dockQueue.WaitingCount}");
            }
        }

        private void HandlePassengerCanceled(PassengerTicket ticket)
        {
            if (logEvents)
            {
                Debug.Log($"[StationDock] Yolcu sabrı doldu (iptal bayrağı): #{ticket.Id} ({ticket.Role}) | Kalan bekleyen: {_dockQueue.WaitingCount}");
            }
        }
    }
}
