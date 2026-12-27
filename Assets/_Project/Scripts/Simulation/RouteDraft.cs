using System;

namespace Game.Simulation
{
    /// <summary>Haritadaki rota düzenlemesinin sonucu; ekran uyarı yazısını buna göre seçer. Katman: <c>Game.Simulation</c>.</summary>
    public enum RouteDraftResult
    {
        Done = 0,

        /// <summary>Rota zaten tıklanan istasyonda bitiyor.</summary>
        AlreadyThere = 1,

        /// <summary>Önce istasyon seçilmeli.</summary>
        NothingSelected = 2,

        /// <summary>Planda değiştirilecek durak yok.</summary>
        NoStopToChange = 3,

        /// <summary>Seçilen istasyonlara yol bulunamadı veya yol çok uzun.</summary>
        NoPath = 4,

        /// <summary>İstasyon kilitli; önce hattı satın alınmalı.</summary>
        StationLocked = 5,

        /// <summary>Rota, henüz varılmamış bir istasyonda bitiyor; keşif seferi oradan devam edemez.</summary>
        ExpeditionEndsHere = 6,
    }

    /// <summary>
    /// Haritada sırayla tıklanan istasyonlar ve bunlardan rota kurma, temizleme, geri alma kuralları.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Onaylanan rota <see cref="RoutePlan"/> içindedir ve <see cref="RouteEditHistory"/> ile değişir; seçim ise burada
    /// durur. Bu yüzden geri alma önce seçimi, seçim yoksa rotayı geri alır.
    /// </para>
    /// <para>
    /// Karmaşıklık (<c>W</c> seçili istasyon): seçim ve geri alma O(W); yol kurma O(W · (V² + V · E)). Diziler kurucuda
    /// ayrılır; yalnızca geçmişe eklenen komutlar bellek ayırır (istasyonda, tıklamayla).
    /// </para>
    /// </summary>
    public sealed class RouteDraft
    {
        /// <summary>Sırayla seçilebilecek en fazla istasyon.</summary>
        public const int MaxWaypoints = 12;

        /// <summary>Tek seferde kurulabilecek en uzun yolun hat sayısı.</summary>
        public const int MaxTourEdges = 64;

        private readonly StarMap _map;
        private readonly RoutePlan _plan;
        private readonly RouteEditHistory _history;
        private readonly SafePathFinder _pathFinder;
        private readonly TrackNetwork _tracks;
        private readonly int[] _waypoints = new int[MaxWaypoints];
        private readonly int[] _cleared = new int[MaxWaypoints];
        private readonly int[] _tour = new int[MaxTourEdges];
        private readonly int[] _segment;
        private int _clearedCount;

        // Rotayı kuran seçim: başlangıçtan sonra uğranacak istasyonlar. Rota türü değişince aynı duraklar yeniden kurulur
        private int[] _choice = Array.Empty<int>();
        private int _choiceHash;

        /// <param name="plan">Düzenlenen rota.</param>
        /// <param name="history">Geri alma geçmişi.</param>
        /// <param name="tracks">Kilitli istasyonlar; verilmezse bütün istasyonlar açıktır.</param>
        /// <exception cref="ArgumentNullException">Rota veya geçmiş null ise.</exception>
        public RouteDraft(RoutePlan plan, RouteEditHistory history, TrackNetwork tracks = null)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _history = history ?? throw new ArgumentNullException(nameof(history));
            _map = plan.Map;
            _pathFinder = new SafePathFinder(_map, tracks);
            _tracks = tracks;
            _segment = new int[_map.NodeCount];
        }

        /// <summary>Seçili istasyon sayısı. O(1).</summary>
        public int Count { get; private set; }

        /// <summary>Tıklama sırasıyla <paramref name="index"/> numaralı istasyon. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> seçimin dışındaysa.</exception>
        public int this[int index]
        {
            get
            {
                if (index < 0 || index >= Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, "Seçili istasyon yok.");
                }

                return _waypoints[index];
            }
        }

        /// <summary>İstasyondayken temizlenecek seçim veya rota var mı. O(1).</summary>
        public bool CanClear => _plan.IsDocked && (_plan.EdgeCount > 0 || Count > 0);

        /// <summary>
        /// Tıklanan istasyonu sıraya ekler; sıradaki son istasyona tekrar tıklamak onu çıkarır. Sıra doluysa değişmez.
        /// O(1), 0 GC.
        /// </summary>
        /// <returns>
        /// Seçim boşken rotanın bittiği istasyona tıklandıysa <see cref="RouteDraftResult.AlreadyThere"/>; istasyon kilitliyse
        /// veya sıradaki son istasyon henüz keşfedilmediyse seçim değişmez ve nedeni döner.
        /// </returns>
        public RouteDraftResult Toggle(int nodeId)
        {
            _clearedCount = 0;
            if (Count > 0 && _waypoints[Count - 1] == nodeId)
            {
                Count--;
            }
            else if (Count == 0 && nodeId == _plan.CurrentEndNodeId)
            {
                return RouteDraftResult.AlreadyThere;
            }
            else if (_tracks != null && !_tracks.CanVisit(nodeId))
            {
                return RouteDraftResult.StationLocked;
            }
            else if (_tracks != null && Count > 0 && !_tracks.IsOpen(_waypoints[Count - 1]))
            {
                return RouteDraftResult.ExpeditionEndsHere;
            }
            else if (Count < _waypoints.Length)
            {
                _waypoints[Count++] = nodeId;
            }

            return RouteDraftResult.Done;
        }

        /// <summary>
        /// Seçilen istasyonları tıklama sırasıyla gezen yolu rotanın sonuna tek geri alma adımında ekler. Yol yoksa
        /// seçim korunur.
        /// </summary>
        public RouteDraftResult Plan(RouteEdgeKind kind)
        {
            if (Count == 0)
            {
                return SwitchKind(kind);
            }

            if (_plan.EdgeCount > 0 && _tracks != null && !_tracks.IsOpen(_plan.CurrentEndNodeId))
            {
                return RouteDraftResult.ExpeditionEndsHere;
            }

            int count = BuildTour(kind, _tour);
            if (count == 0)
            {
                return RouteDraftResult.NoPath;
            }

            int[] choice = ExtendedChoice();
            Reset();
            _history.Do(new ChoiceCommand(this, new AddPathCommand(_plan, _tour, count), choice));
            return RouteDraftResult.Done;
        }

        /// <summary>Son seçimi unutur: kalkıştan ve varıştan sonra rota türü yalnızca yeni seçimle değişir. O(1), 0 GC.</summary>
        public void ForgetChoice() => _choice = Array.Empty<int>();

        /// <summary>
        /// Yeni istasyon seçilmeden basılan rota türü: son seçilen durakları bu türle yeniden kurar. Rota zaten öyleyse geçmişe
        /// adım eklenmez.
        /// </summary>
        private RouteDraftResult SwitchKind(RouteEdgeKind kind)
        {
            if (_choice.Length == 0)
            {
                return RouteDraftResult.NothingSelected;
            }

            int count = BuildTour(_plan.StartNodeId, _choice, _choice.Length, kind, _tour);
            if (count == 0)
            {
                return RouteDraftResult.NoPath;
            }

            Reset();
            if (!IsPlanned(count))
            {
                _history.Do(new ChoiceCommand(this, new ReplaceRouteCommand(_plan, _tour, count), _choice));
            }

            return RouteDraftResult.Done;
        }

        private bool IsPlanned(int count)
        {
            if (_plan.EdgeCount != count)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (_plan.GetEdgeIdAt(i) != _tour[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Rotanın durakları ile yeni seçilenler. Rota son seçimden kurulmadıysa (ör. öneri) bütün durakları sayılır.</summary>
        private int[] ExtendedChoice()
        {
            int[] before = _plan.EdgeCount == 0 ? Array.Empty<int>()
                : _choice.Length > 0 && _choiceHash == RouteAdvisor.HashOf(_plan) ? _choice
                : PlannedStops();
            var choice = new int[before.Length + Count];
            Array.Copy(before, choice, before.Length);
            Array.Copy(_waypoints, 0, choice, before.Length, Count);
            return choice;
        }

        private int[] PlannedStops()
        {
            var stops = new int[_plan.EdgeCount];
            for (int i = 0; i < stops.Length; i++)
            {
                stops[i] = _plan.GetStopAt(i + 1);
            }

            return stops;
        }

        /// <summary>
        /// Rotanın son durağını, son seçilen istasyonla değiştirir; yeni yol eski etabın türünde (güvenli/kestirme) kurulur.
        /// </summary>
        public RouteDraftResult ChangeLastStop()
        {
            if (_plan.EdgeCount == 0)
            {
                return RouteDraftResult.NoStopToChange;
            }

            int leg = _plan.EdgeCount - 1;
            int from = _plan.GetStopAt(leg);
            int target = Count > 0 ? _waypoints[Count - 1] : 0;
            if (target == 0 || target == from || target == _plan.CurrentEndNodeId)
            {
                return RouteDraftResult.NothingSelected;
            }

            _map.TryGetEdge(_plan.GetEdgeIdAt(leg), out RouteEdge current);
            int count = BuildSegment(from, target, current.Kind);
            if (count == 0)
            {
                return RouteDraftResult.NoPath;
            }

            Reset();
            _history.Do(new ChoiceCommand(this, new AddPathCommand(_plan, _segment, count, replaceLast: true), null));
            return RouteDraftResult.Done;
        }

        /// <summary>
        /// Rota varsa rotayı ve seçimi, yoksa yalnızca seçimi temizler. İkisi de <see cref="Undo"/> ile geri gelir; rotayla
        /// birlikte silinen seçim gelmez.
        /// </summary>
        /// <returns>Temizlenecek bir şey yoksa <c>false</c>.</returns>
        public bool Clear()
        {
            if (!CanClear)
            {
                return false;
            }

            if (_plan.EdgeCount > 0)
            {
                Reset();
                _history.Do(new ChoiceCommand(this, new ClearRouteCommand(_plan), Array.Empty<int>()));
            }
            else
            {
                Array.Copy(_waypoints, _cleared, Count);
                _clearedCount = Count;
                Count = 0;
            }

            return true;
        }

        /// <summary>
        /// Sırasıyla dener: son seçilen istasyonu çıkarır, temizlenen seçimi geri getirir, rotadaki son hamleyi geri alır.
        /// </summary>
        /// <returns>Geri alınacak bir şey yoksa <c>false</c>.</returns>
        public bool Undo()
        {
            if (Count > 0)
            {
                Count--;
                _clearedCount = 0;
                return true;
            }

            if (_clearedCount > 0)
            {
                Array.Copy(_cleared, _waypoints, _clearedCount);
                Count = _clearedCount;
                _clearedCount = 0;
                return true;
            }

            return _history.Undo();
        }

        /// <summary>Seçimi ve temizlenmiş seçimi unutur (harita kapandı veya rota başka yoldan kuruldu). O(1), 0 GC.</summary>
        public void Reset()
        {
            Count = 0;
            _clearedCount = 0;
        }

        /// <summary>
        /// Rotanın sonundan başlayıp seçili istasyonları gezen hatları <paramref name="edgeBuffer"/> içine yazar; rotayı
        /// değiştirmez. Zaman O(W · (V² + V · E)), 0 GC.
        /// </summary>
        /// <returns>Hat sayısı; seçim boşsa, yol yoksa veya diziye sığmıyorsa 0.</returns>
        public int BuildTour(RouteEdgeKind kind, int[] edgeBuffer)
        {
            if (edgeBuffer == null)
            {
                throw new ArgumentNullException(nameof(edgeBuffer));
            }

            return BuildTour(_plan.CurrentEndNodeId, _waypoints, Count, kind, edgeBuffer);
        }

        private int BuildTour(int from, int[] stops, int stopCount, RouteEdgeKind kind, int[] edgeBuffer)
        {
            int total = 0;
            for (int i = 0; i < stopCount; i++)
            {
                int length = BuildSegment(from, stops[i], kind);
                if (length == 0 || total + length > edgeBuffer.Length)
                {
                    return 0;
                }

                Array.Copy(_segment, 0, edgeBuffer, total, length);
                total += length;
                from = stops[i];
            }

            return total;
        }

        /// <summary>
        /// Kestirmede doğrudan hat; komşularda (ve güvenli rotada) güvenli yol. Kilitli istasyona ve keşfedilmemiş
        /// istasyondan öteye yol yoktur.
        /// </summary>
        private int BuildSegment(int from, int to, RouteEdgeKind kind)
        {
            if (_tracks != null && (!_tracks.IsOpen(from) || !_tracks.CanVisit(to)))
            {
                return 0;
            }

            if (kind == RouteEdgeKind.Shortcut
                && _map.TryFindEdge(from, to, RouteEdgeKind.Shortcut, out RouteEdge direct))
            {
                _segment[0] = direct.EdgeId;
                return 1;
            }

            return _pathFinder.Find(from, to, _segment);
        }

        /// <summary>Rotayı değiştiren komutu, o rotayı kuran seçimle birlikte yapar ve geri alır.</summary>
        private sealed class ChoiceCommand : INavigationCommand
        {
            private readonly RouteDraft _draft;
            private readonly INavigationCommand _inner;
            private readonly int[] _newChoice;
            private int[] _oldChoice;
            private int _oldHash;

            /// <param name="draft">Seçimi tutan sınıf.</param>
            /// <param name="inner">Rotayı değiştiren komut.</param>
            /// <param name="newChoice">Yeni rotanın durakları; <c>null</c> ise değişen rotadan okunur.</param>
            public ChoiceCommand(RouteDraft draft, INavigationCommand inner, int[] newChoice)
            {
                _draft = draft;
                _inner = inner;
                _newChoice = newChoice;
            }

            public void Execute()
            {
                _oldChoice = _draft._choice;
                _oldHash = _draft._choiceHash;
                _inner.Execute();
                _draft._choice = _newChoice ?? _draft.PlannedStops();
                _draft._choiceHash = RouteAdvisor.HashOf(_draft._plan);
            }

            public void Undo()
            {
                _inner.Undo();
                _draft._choice = _oldChoice;
                _draft._choiceHash = _oldHash;
            }
        }
    }
}
