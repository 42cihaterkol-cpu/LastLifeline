using System;
using System.Runtime.InteropServices;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Zamanı bekleyen tek olay. Eşitlik yalnızca <see cref="Id"/> ile kurulur. Katman: <c>Game.Simulation</c>.</summary>
    public readonly struct ScheduledEvent : IEquatable<ScheduledEvent>
    {
        public readonly int Id;

        /// <summary>Olayın türü; anlamını olayı ekleyen belirler.</summary>
        public readonly int Kind;

        /// <summary>Olaya eklenen isteğe bağlı değer (ör. istasyon kimliği).</summary>
        public readonly int Payload;

        public ScheduledEvent(int id, int kind, int payload)
        {
            Id = id;
            Kind = kind;
            Payload = payload;
        }

        public bool Equals(ScheduledEvent other) => Id == other.Id;
        public override bool Equals(object obj) => obj is ScheduledEvent other && Equals(other);
        public override int GetHashCode() => Id;
    }

    /// <summary>Olay sırasının anlık görüntüsü: saat, sıradaki kimlik ve bekleyen olaylar. Referans tutmaz. Katman: <c>Game.Simulation</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct EventSchedulerState
    {
        /// <summary>Görüntüye sığan en fazla bekleyen olay.</summary>
        public const int MaxEvents = 4;

        public struct Entry
        {
            public ScheduledEvent Event;
            public double DueAt;
        }

        public double Now;
        public int NextId;
        public int Count;

        // Dizi yerine art arda alanlar: görüntü tek parça struct kalır ve bellek ayırmaz
#pragma warning disable CS0169 // yalnızca EntriesOf üzerinden okunur
        private Entry _e0, _e1, _e2, _e3;
#pragma warning restore CS0169

        /// <summary>Bekleyen olaylar, eklenme sırasıyla. O(1), 0 GC.</summary>
        public static Span<Entry> EntriesOf(ref EventSchedulerState state)
            => MemoryMarshal.CreateSpan(ref state._e0, MaxEvents);
    }

    /// <summary>
    /// Zamanlı olay sırası: olaylar <see cref="MinHeap{TItem, TPriority}"/> içinde zamana göre bekler, zamanı gelince
    /// sırayla çalışır; eşit zamanda ilk eklenen önce çalışır. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: <see cref="Schedule"/>, <see cref="TryReschedule"/> ve <see cref="TryCancel"/> O(log n);
    /// <see cref="Advance"/> çalışan k olay için O(k log n), olay yoksa O(1). Alan O(n).
    /// Kapasite yettiği sürece 0 GC.
    /// </para>
    /// </summary>
    public sealed class EventScheduler
    {
        private readonly MinHeap<ScheduledEvent, double> _queue;
        private int _nextId = 1;
        private double _now;

        /// <summary>Zamanı gelen olay için tetiklenir. İşleyici yeni olay ekleyebilir.</summary>
        public event Action<ScheduledEvent> EventDue;

        /// <summary>Boş sıra oluşturur. O(capacity) alan.</summary>
        public EventScheduler(int capacity = 16)
        {
            _queue = new MinHeap<ScheduledEvent, double>(capacity);
        }

        /// <summary>Geçen oyun süresi (sn). Olay çalışırken o olayın zamanıdır. O(1).</summary>
        public double Now => _now;

        /// <summary>Bekleyen olay sayısı. O(1).</summary>
        public int Count => _queue.Count;

        /// <summary>Olayı şu andan <paramref name="delaySeconds"/> sonraya ekler. O(log n).</summary>
        /// <returns>Erteleme ve iptalde kullanılacak kimlik.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="delaySeconds"/> negatif veya sayı değilse.</exception>
        public int Schedule(int kind, float delaySeconds, int payload = 0)
        {
            ValidateDelay(delaySeconds);
            int id = _nextId++;
            _queue.Push(new ScheduledEvent(id, kind, payload), _now + delaySeconds);
            return id;
        }

        /// <summary>
        /// Bekleyen olayı erteler veya öne alır; yeni zaman şu andan <paramref name="delaySeconds"/> sonradır.
        /// Eşit zamanda ilk eklenme sırası korunur. O(log n), 0 GC.
        /// </summary>
        /// <returns>Olay çalıştıysa veya iptal edildiyse <c>false</c>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="delaySeconds"/> negatif veya sayı değilse.</exception>
        public bool TryReschedule(int eventId, float delaySeconds)
        {
            ValidateDelay(delaySeconds);
            return _queue.TryUpdatePriority(new ScheduledEvent(eventId, 0, 0), _now + delaySeconds);
        }

        /// <summary>Bekleyen olayı çalıştırmadan siler. O(log n), 0 GC.</summary>
        public bool TryCancel(int eventId)
        {
            // En öne alınıp çıkarılır
            if (!_queue.TryUpdatePriority(new ScheduledEvent(eventId, 0, 0), double.NegativeInfinity))
            {
                return false;
            }

            _queue.Pop();
            return true;
        }

        /// <summary>
        /// Zamanı ilerletir ve zamanı gelen tüm olayları sırayla çalıştırır; bu sırada eklenip zamanı gelenler de çalışır.
        /// O(k log n), 0 GC.
        /// </summary>
        /// <returns>Çalışan olay sayısı.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaSeconds"/> negatif veya sayı değilse.</exception>
        public int Advance(float deltaSeconds)
        {
            ValidateDelay(deltaSeconds);
            double target = _now + deltaSeconds;
            int fired = 0;
            while (_queue.TryPeek(out _, out double due) && due <= target)
            {
                _queue.TryPop(out ScheduledEvent item, out _);
                _now = due;
                fired++;
                EventDue?.Invoke(item);
            }

            _now = target;
            return fired;
        }

        /// <summary>
        /// Saati ve bekleyen olayları görüntüye yazar; sıra değişmez. O(n²), n ≤ <see cref="EventSchedulerState.MaxEvents"/>, 0 GC.
        /// </summary>
        /// <returns>Olaylar görüntüye sığmıyorsa <c>false</c>; görüntü o zaman kullanılmamalıdır.</returns>
        public bool TryCapture(ref EventSchedulerState state)
        {
            int count = _queue.Count;
            if (count > EventSchedulerState.MaxEvents)
            {
                return false;
            }

            Span<EventSchedulerState.Entry> entries = EventSchedulerState.EntriesOf(ref state);
            for (int i = 0; i < count; i++)
            {
                _queue.GetAt(i, out ScheduledEvent item, out double dueAt);

                // Kimliğe göre araya eklenir: geri yüklerken eşit zamanlı olayların eklenme sırası korunur
                int slot = i;
                while (slot > 0 && entries[slot - 1].Event.Id > item.Id)
                {
                    entries[slot] = entries[slot - 1];
                    slot--;
                }

                entries[slot].Event = item;
                entries[slot].DueAt = dueAt;
            }

            state.Now = _now;
            state.NextId = _nextId;
            state.Count = count;
            return true;
        }

        /// <summary>
        /// Saati ve bekleyen olayları görüntüdeki hâline getirir: sonradan eklenenler silinir, çalışmış olanlar yeniden
        /// bekler. Olay çalıştırmaz. O(n log n + kapasite), kapasite yettiği sürece 0 GC.
        /// </summary>
        public void Restore(ref EventSchedulerState state)
        {
            _queue.Clear();
            _now = state.Now;
            _nextId = state.NextId;
            Span<EventSchedulerState.Entry> entries = EventSchedulerState.EntriesOf(ref state);
            for (int i = 0; i < state.Count; i++)
            {
                _queue.Push(entries[i].Event, entries[i].DueAt);
            }
        }

        private static void ValidateDelay(float seconds)
        {
            if (!(seconds >= 0f) || float.IsInfinity(seconds))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Süre negatif veya sonsuz olamaz.");
            }
        }
    }

    /// <summary>Güneş fırtınasının aşaması. Katman: <c>Game.Simulation</c>.</summary>
    public enum StormPhase
    {
        None = 0,

        /// <summary>Hat belli, fırtına henüz başlamadı.</summary>
        Warning = 1,
        Active = 2,
    }

    /// <summary>Fırtına ve VIP zamanlaması; Inspector değerleri buradan aktarılır (sn). Katman: <c>Game.Simulation</c>.</summary>
    public struct WorldEventSettings
    {
        /// <summary>Oyun başından ilk fırtına uyarısına kadar geçen süre.</summary>
        public float FirstStormDelay;
        public float StormWarning;
        public float StormDuration;

        /// <summary>Bir fırtına bitince sonraki uyarıya kadar en az / en çok süre.</summary>
        public float StormGapMin;
        public float StormGapMax;

        public float FirstVipDelay;
        public float VipStay;

        /// <summary>Bir VIP ayrılınca sonrakine kadar en az / en çok süre.</summary>
        public float VipGapMin;
        public float VipGapMax;

        public static WorldEventSettings Default => new WorldEventSettings
        {
            FirstStormDelay = 60f,
            StormWarning = 20f,
            StormDuration = 75f,
            StormGapMin = 60f,
            StormGapMax = 120f,
            FirstVipDelay = 30f,
            VipStay = 90f,
            VipGapMin = 60f,
            VipGapMax = 120f,
        };
    }

    /// <summary>
    /// Fırtına ve VIP döngüsünün anlık görüntüsü; <see cref="BlackBoxRecorder"/> her kayda ekler. Rastgele üreteç de
    /// içindedir: geri sarılan süre yeniden oynanınca aynı olaylar aynı anda çıkar. Katman: <c>Game.Simulation</c>.
    /// </summary>
    public struct WorldEventsState
    {
        internal EventSchedulerState Scheduler;
        internal XorShift32 Rng;
        internal StormPhase Storm;
        internal int StormLine;
        internal double StormChangeAt;
        internal bool IsVipWaiting;
        internal int VipStationId;
        internal int VipDestinationId;
        internal double VipLeavesAt;
        internal int VipLeaveEventId;
    }

    /// <summary>
    /// <see cref="EventScheduler"/> üzerinde güneş fırtınası ve VIP yolcu döngüsü. Aynı anda en fazla bir fırtına ve bir
    /// VIP olur. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para><see cref="Tick"/>: olay yoksa O(1), fırtına seçerken O(güvenli hat). 0 GC.</para>
    /// </summary>
    public sealed class WorldEvents
    {
        private const int StormWarningEvent = 1;
        private const int StormStartEvent = 2;
        private const int StormEndEvent = 3;
        private const int VipArriveEvent = 4;
        private const int VipLeaveEvent = 5;

        private readonly EventScheduler _scheduler = new EventScheduler(8);
        private readonly WorldEventSettings _settings;
        private readonly int[] _lineFrom;
        private readonly int[] _lineTo;
        private readonly int _lineCount;
        private readonly int[] _stations;
        private readonly TrackNetwork _tracks;
        private XorShift32 _rng;

        private int _playerStationId;
        private int _busyFrom;
        private int _busyTo;
        private int _stormLine = -1;
        private double _stormChangeAt;
        private double _vipLeavesAt;
        private int _vipLeaveEventId;
        private bool _vipBoarding;

        /// <summary>Fırtına aşaması veya hattı değişince tetiklenir.</summary>
        public event Action StormChanged;

        /// <summary>VIP yolcu <see cref="VipStationId"/> istasyonuna gelince tetiklenir; geri yüklemede tetiklenmez.</summary>
        public event Action VipArrived;

        /// <summary>VIP'nin süresi dolup gidince tetiklenir; trene binerse tetiklenmez.</summary>
        public event Action VipLeft;

        /// <param name="map">Fırtına hatlarının ve VIP hedeflerinin okunduğu harita.</param>
        /// <param name="settings">Süreler.</param>
        /// <param name="seed">Rastgele sayı tohumu.</param>
        /// <param name="tracks">
        /// Verilirse fırtına ve VIP yalnızca açık istasyonları seçer; diğerleri için rastgele sayı çekilmez.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="map"/> null ise.</exception>
        public WorldEvents(StarMap map, in WorldEventSettings settings, uint seed, TrackNetwork tracks = null)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            _settings = settings;
            _tracks = tracks;
            _rng = new XorShift32(seed);
            _stations = new int[map.NodeCount];
            for (int i = 0; i < _stations.Length; i++)
            {
                _stations[i] = map.GetNodeAt(i).NodeId;
            }

            // Fırtına güvenli hatlarda çıkar (kestirmeler zaten tehlikeli); iki yön tek hat sayılır
            _lineFrom = new int[map.EdgeCount];
            _lineTo = new int[map.EdgeCount];
            for (int i = 0; i < map.EdgeCount; i++)
            {
                RouteEdge edge = map.GetEdgeAt(i);
                if (edge.Kind == RouteEdgeKind.Safe && !HasLine(edge.FromNodeId, edge.ToNodeId))
                {
                    _lineFrom[_lineCount] = edge.FromNodeId;
                    _lineTo[_lineCount++] = edge.ToNodeId;
                }
            }

            _scheduler.EventDue += HandleEvent;
            _scheduler.Schedule(StormWarningEvent, Math.Max(0f, settings.FirstStormDelay));
            _scheduler.Schedule(VipArriveEvent, Math.Max(0f, settings.FirstVipDelay));
        }

        public StormPhase Storm { get; private set; }

        /// <summary>Fırtınalı hattın uçları; fırtına yoksa <c>0</c>. O(1).</summary>
        public int StormFromNodeId => _stormLine >= 0 ? _lineFrom[_stormLine] : 0;

        public int StormToNodeId => _stormLine >= 0 ? _lineTo[_stormLine] : 0;

        /// <summary>Fırtınanın başlamasına (uyarıda) veya bitmesine kalan süre. O(1).</summary>
        public float StormSecondsLeft => Storm == StormPhase.None ? 0f : Remaining(_stormChangeAt);

        /// <summary>VIP yolcu pazarda bekliyorsa <c>true</c>. O(1).</summary>
        public bool IsVipWaiting { get; private set; }

        public int VipStationId { get; private set; }

        public int VipDestinationId { get; private set; }

        public float VipSecondsLeft => IsVipWaiting ? Remaining(_vipLeavesAt) : 0f;

        /// <summary>Verilen iki istasyon arası, yönden bağımsız, uyarılı veya aktif fırtına hattı mı. O(1).</summary>
        public bool IsStormLine(int a, int b)
        {
            return Storm != StormPhase.None
                && ((a == StormFromNodeId && b == StormToNodeId) || (a == StormToNodeId && b == StormFromNodeId));
        }

        /// <summary>Zamanı ilerletir. O(1); olay varsa O(güvenli hat), 0 GC.</summary>
        /// <param name="deltaSeconds">Geçen oyun süresi.</param>
        /// <param name="playerStationId">Oyuncunun bulunduğu veya gitmekte olduğu istasyon; VIP oraya gelir.</param>
        /// <param name="legFromNodeId">Seferdeki etabın başı; istasyondaysa <c>0</c>. Bu hatta yeni fırtına çıkmaz.</param>
        /// <param name="legToNodeId">Seferdeki etabın sonu; istasyondaysa <c>0</c>.</param>
        public void Tick(float deltaSeconds, int playerStationId, int legFromNodeId = 0, int legToNodeId = 0)
        {
            _playerStationId = playerStationId;
            _busyFrom = legFromNodeId;
            _busyTo = legToNodeId;
            _scheduler.Advance(deltaSeconds);
        }

        /// <summary>VIP trene bindi: ayrılış olayı öne alınır, pazardan hemen çıkar. O(log n), 0 GC.</summary>
        public void TakeVip()
        {
            if (IsVipWaiting && _scheduler.TryReschedule(_vipLeaveEventId, 0f))
            {
                _vipBoarding = true;
                _scheduler.Advance(0f);
                _vipBoarding = false;
            }
        }

        /// <summary>Olay saatini, fırtınayı ve VIP'yi görüntüye yazar. O(1) (en fazla 4 olay), 0 GC.</summary>
        /// <returns>Bekleyen olaylar sığmıyorsa <c>false</c>.</returns>
        public bool TryCapture(ref WorldEventsState state)
        {
            if (!_scheduler.TryCapture(ref state.Scheduler))
            {
                return false;
            }

            state.Rng = _rng;
            state.Storm = Storm;
            state.StormLine = _stormLine;
            state.StormChangeAt = _stormChangeAt;
            state.IsVipWaiting = IsVipWaiting;
            state.VipStationId = VipStationId;
            state.VipDestinationId = VipDestinationId;
            state.VipLeavesAt = _vipLeavesAt;
            state.VipLeaveEventId = _vipLeaveEventId;
            return true;
        }

        /// <summary>
        /// Olay saatini görüntüdeki ana döndürür: kalan süreler geri artar; arada başlayan veya biten olay eski hâline
        /// döner ve zamanı gelince bir kez çalışır. <see cref="StormChanged"/> yalnızca fırtına değiştiyse tetiklenir.
        /// O(1) (en fazla 4 olay), 0 GC.
        /// </summary>
        public void Restore(ref WorldEventsState state)
        {
            bool stormChanged = Storm != state.Storm || _stormLine != state.StormLine;
            _scheduler.Restore(ref state.Scheduler);
            _rng = state.Rng;
            Storm = state.Storm;
            _stormLine = state.StormLine;
            _stormChangeAt = state.StormChangeAt;
            IsVipWaiting = state.IsVipWaiting;
            VipStationId = state.VipStationId;
            VipDestinationId = state.VipDestinationId;
            _vipLeavesAt = state.VipLeavesAt;
            _vipLeaveEventId = state.VipLeaveEventId;
            if (stormChanged)
            {
                StormChanged?.Invoke();
            }
        }

        private float Remaining(double at) => (float)Math.Max(0.0, at - _scheduler.Now);

        private float NextGap(float min, float max)
        {
            // En az 1 sn: sıfır süreli ayar olay döngüsünü kilitlemesin
            return Math.Max(1f, _rng.NextRange(min, Math.Max(min, max)));
        }

        private void HandleEvent(ScheduledEvent item)
        {
            switch (item.Kind)
            {
                case StormWarningEvent:
                    _stormLine = PickStormLine();
                    if (_stormLine < 0)
                    {
                        _scheduler.Schedule(StormWarningEvent, NextGap(_settings.StormGapMin, _settings.StormGapMax));
                        return;
                    }

                    SetStorm(StormPhase.Warning, StormStartEvent, _settings.StormWarning);
                    break;
                case StormStartEvent:
                    SetStorm(StormPhase.Active, StormEndEvent, _settings.StormDuration);
                    break;
                case StormEndEvent:
                    _stormLine = -1;
                    SetStorm(StormPhase.None, StormWarningEvent, NextGap(_settings.StormGapMin, _settings.StormGapMax));
                    break;
                case VipArriveEvent:
                    ArriveVip();
                    break;
                case VipLeaveEvent:
                    IsVipWaiting = false;
                    _scheduler.Schedule(VipArriveEvent, NextGap(_settings.VipGapMin, _settings.VipGapMax));
                    if (!_vipBoarding)
                    {
                        VipLeft?.Invoke();
                    }

                    break;
            }
        }

        private void SetStorm(StormPhase phase, int nextEvent, float delay)
        {
            Storm = phase;
            delay = Math.Max(0f, delay);
            _stormChangeAt = _scheduler.Now + delay;
            _scheduler.Schedule(nextEvent, delay);
            StormChanged?.Invoke();
        }

        private void ArriveVip()
        {
            // Keşif seferinde varılacak istasyon henüz açık değildir; VIP bir sonraki sefere kalır
            if (!IsOpen(_playerStationId))
            {
                _scheduler.Schedule(VipArriveEvent, NextGap(_settings.VipGapMin, _settings.VipGapMax));
                return;
            }

            int target = 0;
            int choices = 0;
            for (int i = 0; i < _stations.Length; i++)
            {
                // Tek geçişte eşit olasılıklı seçim
                if (_stations[i] != _playerStationId && IsOpen(_stations[i]) && _rng.NextFloat01() * ++choices < 1f)
                {
                    target = _stations[i];
                }
            }

            if (target == 0)
            {
                if (_tracks != null)
                {
                    _scheduler.Schedule(VipArriveEvent, NextGap(_settings.VipGapMin, _settings.VipGapMax));
                }

                return;
            }

            float stay = Math.Max(1f, _settings.VipStay);
            VipStationId = _playerStationId;
            VipDestinationId = target;
            IsVipWaiting = true;
            _vipLeavesAt = _scheduler.Now + stay;
            _vipLeaveEventId = _scheduler.Schedule(VipLeaveEvent, stay);
            VipArrived?.Invoke();
        }

        private bool IsOpen(int nodeId) => _tracks == null || _tracks.IsOpen(nodeId);

        private int PickStormLine()
        {
            int picked = -1;
            int choices = 0;
            for (int i = 0; i < _lineCount; i++)
            {
                bool busy = (_lineFrom[i] == _busyFrom && _lineTo[i] == _busyTo)
                    || (_lineFrom[i] == _busyTo && _lineTo[i] == _busyFrom);
                if (!busy && IsOpen(_lineFrom[i]) && IsOpen(_lineTo[i]) && _rng.NextFloat01() * ++choices < 1f)
                {
                    picked = i;
                }
            }

            return picked;
        }

        private bool HasLine(int a, int b)
        {
            for (int i = 0; i < _lineCount; i++)
            {
                if ((_lineFrom[i] == a && _lineTo[i] == b) || (_lineFrom[i] == b && _lineTo[i] == a))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
