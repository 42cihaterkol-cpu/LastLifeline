using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// İstasyon kenetlenme kuyruğunda bekleyen yolcu/personel sınıfları. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum PassengerRole
    {
        Colonist = 0,
        Engineer = 1,
        Scientist = 2,
        Medic = 3,
    }

    /// <summary>
    /// <see cref="DockQueue"/> içinde bekleyen tekil yolcu bileti. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Referans tipidir: bekleme/sabır süresi dolduğunda <see cref="IsCanceled"/> bayrağı O(1) sürede işaretlenir ve
    /// <see cref="RingQueue{T}"/> çıkış sırasında (<c>Dequeue</c>/<c>Peek</c>) bu bileti otomatik atlar.
    /// Zero-GC döngülerde <see cref="Reset"/> ile yeniden kullanılabilir.
    /// </para>
    /// </summary>
    public sealed class PassengerTicket
    {
        internal int WaiterIndex = -1;

        public PassengerTicket(int id, PassengerRole role, float maxPatience)
        {
            Reset(id, role, maxPatience);
        }

        public int Id { get; private set; }
        public PassengerRole Role { get; private set; }
        public float MaxPatience { get; private set; }
        public float RemainingPatience { get; private set; }
        public bool IsCanceled { get; private set; }
        public bool IsBoarded { get; private set; }

        /// <summary>Bileti yeni bir yolcu için sıfırlar (havuz/yeniden kullanım için 0 GC). O(1).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPatience"/> pozitif değilse.</exception>
        public void Reset(int id, PassengerRole role, float maxPatience)
        {
            if (maxPatience <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPatience), maxPatience, "Sabır süresi pozitif olmalıdır.");
            }

            Id = id;
            Role = role;
            MaxPatience = maxPatience;
            RemainingPatience = maxPatience;
            IsCanceled = false;
            IsBoarded = false;
            WaiterIndex = -1;
        }

        /// <summary>Rolün bekleme süresi katsayısı: sağlıkçı en az, kolonist en çok bekler. O(1).</summary>
        public static float PatienceFactor(PassengerRole role) => role switch
        {
            PassengerRole.Medic => 0.75f,
            PassengerRole.Scientist => 1.25f,
            PassengerRole.Colonist => 1.5f,
            _ => 1f,
        };

        internal bool AdvancePatience(float deltaTime)
        {
            RemainingPatience = MathF.Max(0f, RemainingPatience - deltaTime);
            if (RemainingPatience <= 0f)
            {
                IsCanceled = true;
                return true;
            }

            return false;
        }

        internal void MarkCanceled() => IsCanceled = true;
        internal void MarkBoarded() => IsBoarded = true;
    }

    /// <summary>
    /// İstasyon kenetlenme ve yolcu alım kuyruğu. Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Arka planda iptal bayraklı <see cref="RingQueue{T}"/> kullanır. Bekleme (sabır) süresi dolan veya
    /// manuel iptal edilen yolcular kuyruğun ortasından O(n) kaydırmayla silinmez; iptal bayrağı alır ve
    /// <see cref="TryBoardNext"/> / <see cref="TryPeekNext"/> çağrılarında amortize O(1) ile atlanır.
    /// </para>
    /// <para>
    /// Öncelikli yolcular (VIP) <see cref="MinHeap{TItem, TPriority}"/> içinde bekler ve her zaman önce biner; iki kuyruk da
    /// kendi içinde geliş sırasını korur.
    /// </para>
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Enqueue</c>: amortize O(1).</item>
    /// <item><c>TryBoardNext</c> / <c>TryPeekNext</c>: amortize O(1) (iptalli biletleri atlar, slotları temizler).</item>
    /// <item><c>CancelPassenger</c>: O(1) (bayrak + aktif liste swap-remove).</item>
    /// <item><c>Tick(dt)</c>: O(w) (w = aktif bekleyen yolcu sayısı), 0 GC.</item>
    /// <item><c>Clear</c>: O(n), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class DockQueue
    {
        private static readonly Func<PassengerTicket, bool> IsTicketCanceled = t => t == null || t.IsCanceled;

        private readonly RingQueue<PassengerTicket> _queue;
        // VIP'ler öncelik kuyruğunda: küçük öncelik önce, eşit öncelikte geliş sırası (MinHeap ikinci anahtarı)
        private const int VipPriority = 0;
        private readonly MinHeap<PassengerTicket, int> _vipQueue;
        private PassengerTicket[] _activeWaiters;
        private int _activeWaiterCount;
        private int _nextTicketId = 1;

        /// <summary>Yeni bir yolcu kuyruğa girdiğinde tetiklenir.</summary>
        public event Action<PassengerTicket> PassengerArrived;

        /// <summary>Sıradaki geçerli yolcu gemiye alındığında tetiklenir.</summary>
        public event Action<PassengerTicket> PassengerBoarded;

        /// <summary>Bir yolcunun sabır süresi dolduğunda veya iptal edildiğinde tetiklenir.</summary>
        public event Action<PassengerTicket> PassengerCanceled;

        /// <summary>Verilen başlangıç kapasitesiyle boş istasyon kuyruğu oluşturur. O(initialCapacity) alan.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="initialCapacity"/> negatifse.</exception>
        public DockQueue(int initialCapacity = 16)
        {
            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "Kapasite negatif olamaz.");
            }

            _queue = new RingQueue<PassengerTicket>(initialCapacity, IsTicketCanceled);
            _vipQueue = new MinHeap<PassengerTicket, int>(4);
            _activeWaiters = initialCapacity == 0 ? Array.Empty<PassengerTicket>() : new PassengerTicket[initialCapacity];
        }

        /// <summary>Şu anda iptal edilmemiş, aktif olarak bekleyen yolcu sayısı. O(1).</summary>
        public int WaitingCount => _activeWaiterCount;

        /// <summary>Henüz <c>Dequeue</c> sırasında atlanmamış iptalli biletler dahil tampondaki kayıt sayısı. O(1).</summary>
        public int BufferedCount => _queue.Count + _vipQueue.Count;

        /// <summary>Aktif bekleyen yolcu yoksa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _activeWaiterCount == 0;

        /// <summary>Yeni bir yolcu bileti oluşturup kuyruğa ekler. Amortize O(1).</summary>
        public PassengerTicket Enqueue(PassengerRole role, float maxPatience)
        {
            var ticket = new PassengerTicket(_nextTicketId++, role, maxPatience);
            Enqueue(ticket);
            return ticket;
        }

        /// <summary>Hazır (ör. havuzlanmış) bir yolcu biletini kuyruğa ekler. Kapasite içinde O(1), 0 GC.</summary>
        /// <param name="ticket">Sıraya girecek bilet.</param>
        /// <param name="priority"><c>true</c> ise normal sıradakilerin önüne geçer (VIP).</param>
        /// <exception cref="ArgumentNullException"><paramref name="ticket"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="ticket"/> zaten kuyrukta, iptal edilmiş veya binmişse.</exception>
        public void Enqueue(PassengerTicket ticket, bool priority = false)
        {
            if (ticket == null)
            {
                throw new ArgumentNullException(nameof(ticket));
            }

            if (ticket.WaiterIndex >= 0 || ticket.IsCanceled || ticket.IsBoarded)
            {
                throw new InvalidOperationException("Bilet zaten aktif, iptal edilmiş veya gemiye alınmış.");
            }

            if (_activeWaiterCount == _activeWaiters.Length)
            {
                int newLen = _activeWaiters.Length == 0 ? 4 : _activeWaiters.Length * 2;
                Array.Resize(ref _activeWaiters, newLen);
            }

            ticket.WaiterIndex = _activeWaiterCount;
            _activeWaiters[_activeWaiterCount] = ticket;
            _activeWaiterCount++;

            if (priority)
            {
                _vipQueue.Push(ticket, VipPriority); // O(log v)
            }
            else
            {
                _queue.Enqueue(ticket);
            }

            PassengerArrived?.Invoke(ticket);
        }

        /// <summary>
        /// Kuyruk başındaki iptal edilmiş biletleri atlar ve sıradaki geçerli yolcuyu gemiye alır.
        /// Amortize O(1), 0 GC.
        /// </summary>
        public bool TryBoardNext(out PassengerTicket ticket)
        {
            if (!_vipQueue.TryPop(out ticket, out _) && !_queue.TryDequeue(out ticket))
            {
                return false;
            }

            RemoveFromActiveWaiters(ticket);
            ticket.MarkBoarded();
            PassengerBoarded?.Invoke(ticket);
            return true;
        }

        /// <summary>
        /// Kuyruk başındaki iptal edilmiş biletleri atlar ve sıradaki geçerli yolcuyu çıkarmadan döndürür.
        /// Amortize O(1), 0 GC.
        /// </summary>
        public bool TryPeekNext(out PassengerTicket ticket)
            => _vipQueue.TryPeek(out ticket, out _) || _queue.TryPeek(out ticket);

        /// <summary>Sıradaki geçerli yolcu <paramref name="ticketId"/> kimlikli olan mı. Amortize O(1), 0 GC.</summary>
        public bool IsNext(int ticketId) => TryPeekNext(out PassengerTicket next) && next.Id == ticketId;

        /// <summary>Bekleyen bir yolcuyu O(1) sürede iptal bayrağıyla işaretler (0 GC).</summary>
        public bool CancelPassenger(PassengerTicket ticket)
        {
            if (ticket == null || ticket.WaiterIndex < 0 || ticket.IsCanceled)
            {
                return false;
            }

            ticket.MarkCanceled();
            RemoveFromActiveWaiters(ticket);
            RemoveFromVipQueue(ticket);
            PassengerCanceled?.Invoke(ticket);
            return true;
        }

        /// <summary>
        /// Aktif bekleyen tüm yolcuların sabır süresini <paramref name="deltaTime"/> kadar azaltır;
        /// süresi dolanları iptal bayrağıyla işaretler. O(w), 0 GC.
        /// </summary>
        /// <returns>Bu adımda süresi dolup iptal edilen yolcu sayısı.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public int Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (deltaTime == 0f || _activeWaiterCount == 0)
            {
                return 0;
            }

            int expiredCount = 0;
            // Geriye doğru tarama: swap-remove mevcut dizini güvenli tutar
            for (int i = _activeWaiterCount - 1; i >= 0; i--)
            {
                PassengerTicket ticket = _activeWaiters[i];
                if (ticket.AdvancePatience(deltaTime))
                {
                    RemoveFromActiveWaitersAt(i);
                    RemoveFromVipQueue(ticket);
                    expiredCount++;
                    PassengerCanceled?.Invoke(ticket);
                }
            }

            return expiredCount;
        }

        /// <summary>Kuyruğu ve aktif bekleyen listesini temizler (referanslar sıfırlanır). O(n), 0 GC.</summary>
        public void Clear()
        {
            for (int i = 0; i < _activeWaiterCount; i++)
            {
                _activeWaiters[i].WaiterIndex = -1;
                _activeWaiters[i] = null;
            }

            _activeWaiterCount = 0;
            _queue.Clear();
            _vipQueue.Clear();
        }

        // İptal edilen VIP hemen çıkarılır: en öne alınıp alınır. O(log v), 0 GC.
        private void RemoveFromVipQueue(PassengerTicket ticket)
        {
            if (_vipQueue.TryUpdatePriority(ticket, int.MinValue))
            {
                _vipQueue.Pop();
            }
        }

        private void RemoveFromActiveWaiters(PassengerTicket ticket)
        {
            int idx = ticket.WaiterIndex;
            if (idx >= 0 && idx < _activeWaiterCount && ReferenceEquals(_activeWaiters[idx], ticket))
            {
                RemoveFromActiveWaitersAt(idx);
            }
        }

        private void RemoveFromActiveWaitersAt(int index)
        {
            int lastIndex = _activeWaiterCount - 1;
            PassengerTicket removed = _activeWaiters[index];
            if (index != lastIndex)
            {
                PassengerTicket moved = _activeWaiters[lastIndex];
                _activeWaiters[index] = moved;
                moved.WaiterIndex = index;
            }

            _activeWaiters[lastIndex] = null; // referans temizliği
            _activeWaiterCount--;
            removed.WaiterIndex = -1;
        }
    }
}
