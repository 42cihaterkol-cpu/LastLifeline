using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Rota önerisinin sonucu; ekran yazıyı buna göre seçer. Katman: <c>Game.Simulation</c>.</summary>
    public enum RouteAdviceResult
    {
        /// <summary>Öneri rotaya yazıldı.</summary>
        Shown = 0,

        /// <summary>Trendeki yüklerle kâr getiren rota yok.</summary>
        NoProfitableRoute = 1,

        /// <summary>Vagonlar boş ve depo hiçbir etaba yetmiyor.</summary>
        TankTooSmall = 2,

        /// <summary>Öneri rotaya sığmadı; hiçbir şey değişmedi.</summary>
        NotApplied = 3,

        /// <summary>Trendeki yüklerin hepsi henüz açılmamış istasyonlara gidiyor; keşif seferini oyuncu seçer.</summary>
        OnlyLockedCargo = 4,
    }

    /// <summary>Planlı rotanın yakıt durumu, en kötüden iyiye. Katman: <c>Game.Simulation</c>.</summary>
    public enum RouteFuelVerdict
    {
        /// <summary>En uzun etap dolu depoya bile sığmıyor.</summary>
        LegTooLong = 0,

        /// <summary>Depodaki yakıt ilk etaba yetmiyor.</summary>
        NotEnoughForFirstLeg = 1,

        /// <summary>İlk etaba yetiyor, yolda ikmal gerekiyor.</summary>
        RefuelOnTheWay = 2,

        /// <summary>Tüm rotaya yetiyor.</summary>
        Enough = 3,
    }

    /// <summary>
    /// "Önerilen Rota" düğmesinin ve yakıt uyarılarının kuralları. Rotaları <see cref="RoutePlanner"/> hesaplar; burası
    /// yüke ve fırtınaya göre hangisinin isteneceğine, sıradaki öneriye ve yakıt uyarısına karar verir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: <see cref="Suggest"/> en fazla iki <see cref="RoutePlanner"/> aramasıdır ve geçmişe eklenen komut için
    /// bellek ayırır (istasyonda, tıklamayla). Diğer sorgular O(1) veya O(L) (<c>L</c> etap), 0 GC.
    /// </para>
    /// </summary>
    public sealed class RouteAdvisor
    {
        /// <summary>Yakıt uyarısından sonra bu süre içinde yeniden gaz verilirse tren kalkar (sn).</summary>
        public const float FuelWarningSeconds = 4f;

        /// <summary><see cref="BuildCosts"/> için iki örnekten kısa olanın mesafesi; diğeri iki katıdır.</summary>
        public const float SampleDistance = 100f;

        private readonly RoutePlan _plan;
        private readonly RouteDraft _draft;
        private readonly RouteEditHistory _history;
        private readonly RoutePlanner _planner;
        private readonly float _stormCostFactor;
        private readonly int[] _edges = new int[RouteDraft.MaxTourEdges];
        private int _shownHash;
        private bool _hasStorm;
        private int _stormFrom;
        private int _stormTo;
        private float _fuelWarnedUntil;

        /// <param name="plan">Önerinin yazılacağı rota.</param>
        /// <param name="draft">Öneri yazılınca sıfırlanan seçim.</param>
        /// <param name="history">Önerinin tek adımda geri alınabildiği geçmiş.</param>
        /// <param name="planner">Rota hesaplayıcısı.</param>
        /// <param name="stormCostFactor">Fırtınalı hattın kaç kat uzun sayılacağı.</param>
        /// <exception cref="ArgumentNullException">Nesnelerden biri null ise.</exception>
        public RouteAdvisor(RoutePlan plan, RouteDraft draft, RouteEditHistory history, RoutePlanner planner, float stormCostFactor)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _draft = draft ?? throw new ArgumentNullException(nameof(draft));
            _history = history ?? throw new ArgumentNullException(nameof(history));
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _stormCostFactor = stormCostFactor;
        }

        /// <summary>Son önerinin sırası (0 = en iyi). O(1).</summary>
        public int Rank { get; private set; }

        /// <summary>Son aramada bulunan öneri sayısı. O(1).</summary>
        public int Count { get; private set; }

        /// <summary>Son öneri trendeki yüklere göre miydi; boş trende <c>false</c>. O(1).</summary>
        public bool IsForCargo { get; private set; }

        /// <summary>Son önerinin geliri, yakıtı ve süresi. O(1).</summary>
        public RouteSuggestion Suggestion { get; private set; }

        /// <summary>Rota hâlâ son önerinin aynısı mı. O(L), 0 GC.</summary>
        public bool IsShown => _shownHash != 0 && HashOf(_plan) == _shownHash;

        /// <summary>Öneriler fırtınalı hattan kaçınır; ekrandaki öneri geçersiz sayılır. O(1), 0 GC.</summary>
        public void SetStorm(int nodeA, int nodeB)
        {
            _hasStorm = true;
            _stormFrom = nodeA;
            _stormTo = nodeB;
            ApplyStorm();
            Forget();
        }

        /// <summary>Fırtına bitti; ekrandaki öneri geçersiz sayılır. O(1), 0 GC.</summary>
        public void ClearStorm()
        {
            _hasStorm = false;
            ApplyStorm();
            Forget();
        }

        /// <summary>Ekrandaki öneriyi unutur; sonraki öneri yeniden en iyiden başlar. O(1), 0 GC.</summary>
        public void Forget() => _shownHash = 0;

        /// <summary>
        /// Trendeki yüklere göre en kârlı rotayı, vagonlar boşsa yakıta sığan en ucuz rotayı yazar; öneri zaten
        /// ekrandaysa sıradakine geçer. Eski rota tek geri alma adımıyla gelir. Dolaşmak kâr bırakmıyorsa fırtınadan geçen
        /// rota önerilir.
        /// </summary>
        public RouteAdviceResult Suggest(ShipChain chain, ReputationModel reputation, in RouteCostModel costs)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            bool forCargo = HasTargetedCargo(chain);
            if (forCargo && !_planner.HasOpenDestination(chain))
            {
                return RouteAdviceResult.OnlyLockedCargo;
            }

            int count = Find(forCargo, chain, reputation, in costs);
            if (count == 0 && _hasStorm)
            {
                _planner.ClearStorm();
                count = Find(forCargo, chain, reputation, in costs);
                ApplyStorm();
            }

            if (count == 0)
            {
                return forCargo ? RouteAdviceResult.NoProfitableRoute : RouteAdviceResult.TankTooSmall;
            }

            bool showing = _draft.Count == 0 && IsShown;
            int rank = showing ? (Rank + 1) % count : 0;
            Rank = rank;
            int edges = _planner.CopySuggestionEdges(rank, _edges);
            if (edges == 0)
            {
                return RouteAdviceResult.NotApplied;
            }

            _draft.Reset();
            // Tek öneri ekrandakinin aynısıysa geçmişe adım eklenmez; yük değiştiyse rota da değişir
            if (!showing || count > 1 || !IsPlanned(edges))
            {
                _history.Do(new ReplaceRouteCommand(_plan, _edges, edges));
            }

            Count = count;
            IsForCargo = forCargo;
            Suggestion = _planner.GetSuggestion(rank);
            _shownHash = HashOf(_plan);
            return RouteAdviceResult.Shown;
        }

        /// <summary>
        /// Kalkışta yakıt denetimi: yetmiyorsa ilk denemede uyarır, <see cref="FuelWarningSeconds"/> içindeki ikinci
        /// denemede geçirir. O(1), 0 GC.
        /// </summary>
        /// <param name="needed">İlk etabın yakıtı.</param>
        /// <param name="tank">Depodaki yakıt.</param>
        /// <param name="now">Şu anki zaman (sn).</param>
        /// <returns>Oyuncu uyarılmalı ve tren kalkmamalıysa <c>true</c>.</returns>
        public bool ShouldWarnFuel(float needed, float tank, float now)
        {
            if (needed > tank && now > _fuelWarnedUntil)
            {
                _fuelWarnedUntil = now + FuelWarningSeconds;
                return true;
            }

            return false;
        }

        /// <summary>Tren kalktı; sonraki istasyonda uyarı yeniden verilir. O(1), 0 GC.</summary>
        public void ResetFuelWarning() => _fuelWarnedUntil = 0f;

        /// <summary>Planlı rotanın yakıt durumu. O(1), 0 GC.</summary>
        /// <param name="longestLeg">En çok yakıt isteyen etap.</param>
        /// <param name="firstLeg">İlk etabın yakıtı.</param>
        /// <param name="total">Tüm rotanın yakıtı.</param>
        /// <param name="tank">Depodaki yakıt.</param>
        /// <param name="capacity">Dolu depo.</param>
        public static RouteFuelVerdict CheckFuel(float longestLeg, float firstLeg, float total, float tank, float capacity)
        {
            return longestLeg > capacity ? RouteFuelVerdict.LegTooLong
                : firstLeg > tank ? RouteFuelVerdict.NotEnoughForFirstLeg
                : total > tank ? RouteFuelVerdict.RefuelOnTheWay
                : RouteFuelVerdict.Enough;
        }

        /// <summary>
        /// Süre tahmini mesafeyle doğrusaldır; <see cref="SampleDistance"/> ve iki katı için alınan iki örnekten birim
        /// süreyi ve kalkış payını çıkarır. O(1), 0 GC.
        /// </summary>
        public static RouteCostModel BuildCosts(
            float sampleFuel, float sampleSeconds, float doubleSampleSeconds, float tankCapacity, float fuelPrice)
        {
            float perUnit = (doubleSampleSeconds - sampleSeconds) / SampleDistance;
            return new RouteCostModel(
                perUnit, sampleSeconds - (perUnit * SampleDistance), sampleFuel / sampleSeconds, tankCapacity, fuelPrice);
        }

        /// <summary>Rotanın değişip değişmediğini anlamak için özet sayı. O(L), 0 GC.</summary>
        public static int HashOf(RoutePlan plan)
        {
            int hash = (17 * 31) + plan.StartNodeId;
            hash = (hash * 31) + plan.EdgeCount;
            for (int i = 0; i < plan.EdgeCount; i++)
            {
                hash = (hash * 31) + plan.GetEdgeIdAt(i);
            }

            return hash;
        }

        private int Find(bool forCargo, ShipChain chain, ReputationModel reputation, in RouteCostModel costs)
            => forCargo
                ? _planner.FindTopRoutes(_plan.StartNodeId, chain, reputation, in costs)
                : _planner.FindEmptyTrainRoutes(_plan.StartNodeId, reputation, in costs);

        /// <summary>Bulunan hatlar planlı rotanın aynısı mı. O(L), 0 GC.</summary>
        private bool IsPlanned(int edgeCount)
        {
            if (_plan.EdgeCount != edgeCount)
            {
                return false;
            }

            for (int i = 0; i < edgeCount; i++)
            {
                if (_plan.GetEdgeIdAt(i) != _edges[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void ApplyStorm()
        {
            if (_hasStorm)
            {
                _planner.SetStorm(_stormFrom, _stormTo, _stormCostFactor);
            }
            else
            {
                _planner.ClearStorm();
            }
        }

        private static bool HasTargetedCargo(ShipChain chain)
        {
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.HasPayload && n.Value.CargoDestinationId != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
