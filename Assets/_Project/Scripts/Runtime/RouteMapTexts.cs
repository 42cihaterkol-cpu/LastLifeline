using System;
using System.Text;
using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Mesafeye göre yakıtı ve süreyi trenin o anki dizilimiyle tahmin eder.</summary>
    public delegate float LegEstimate(float distance, out float seconds);

    /// <summary>Etapta yağmur çıkma olasılığı (yüzde).</summary>
    public delegate int ShowerChance(bool shortcut, bool storm);

    /// <summary>
    /// Rota haritasının bütün yazıları: rota, yakıt, seçim ve öneri satırları, Rota Bilgisi değerleri, istasyon adları ve
    /// istasyonlara giden yükün özeti. Haritayı ve düğmeleri bilmez. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yazılar yalnızca <see cref="Refresh"/> çağrılınca veya yük değişince kurulur; okumak O(1), 0 GC.
    /// </para>
    /// </summary>
    public sealed class RouteMapTexts
    {
        private const string SuggestLabel = "ÖNERİLEN ROTA";
        private const string NextSuggestLabel = "SONRAKİ ÖNERİ";

        private readonly StarMap _map;
        private readonly RoutePlan _plan;
        private readonly RouteDraft _draft;
        private readonly TrackNetwork _tracks;
        private readonly RoutePlanner _planner;
        private readonly RouteAdvisor _advisor;
        private readonly WorldEvents _worldEvents;
        private readonly ReputationModel _reputation;
        private readonly EconomyRules _economy;
        private readonly LegEstimate _estimateLeg;
        private readonly ShowerChance _showerPercent;
        private readonly StringBuilder _builder = new StringBuilder(320);
        private readonly int[] _tour = new int[RouteDraft.MaxTourEdges];
        private readonly int[] _hops = new int[RouteMapView.StationCount];
        private readonly string[] _order = { "", "", "", "", "", "" };
        private readonly string[] _info = { "", "", "", "" };
        private readonly string[] _stationLabels = new string[RouteMapView.StationCount];
        private readonly string[] _cargoLabels = new string[RouteMapView.StationCount];
        private readonly float[] _cargoValues = new float[RouteMapView.StationCount];
        private readonly int[] _cargoWagons = new int[RouteMapView.StationCount];
        private int _cargoHash;
        private string _suggestionText = string.Empty;

        /// <param name="map">Yıldız haritası.</param>
        /// <param name="plan">Oyuncunun rotası.</param>
        /// <param name="draft">Haritada seçilen istasyonlar.</param>
        /// <param name="tracks">Kilitli istasyonlar ve alınan hatlar.</param>
        /// <param name="planner">Durak sayılarını hesaplar.</param>
        /// <param name="advisor">Gösterilen rota önerisi.</param>
        /// <param name="worldEvents">Fırtınalı hat.</param>
        /// <param name="reputation">Teslim ücretinin çarpanı.</param>
        /// <param name="economy">Yük ücretinin oranları.</param>
        /// <param name="estimateLeg">Etabın yakıtı ve süresi.</param>
        /// <param name="showerPercent">Etabın yağmur olasılığı.</param>
        public RouteMapTexts(
            StarMap map, RoutePlan plan, RouteDraft draft, TrackNetwork tracks, RoutePlanner planner, RouteAdvisor advisor,
            WorldEvents worldEvents, ReputationModel reputation, EconomyRules economy, LegEstimate estimateLeg,
            ShowerChance showerPercent)
        {
            _map = map;
            _plan = plan;
            _draft = draft;
            _tracks = tracks;
            _planner = planner;
            _advisor = advisor;
            _worldEvents = worldEvents;
            _reputation = reputation;
            _economy = economy;
            _estimateLeg = estimateLeg;
            _showerPercent = showerPercent;
        }

        /// <summary>Planlı rotanın durakları ve uzunluğu.</summary>
        public string RouteText { get; private set; } = string.Empty;

        /// <summary>Depo, ilk etap, tüm rota ve yakıtın yetip yetmediği.</summary>
        public string FuelText { get; private set; } = string.Empty;

        /// <summary>Seçilen istasyonlar, gösterilen öneri veya fırtına notu; yoksa boş.</summary>
        public string SelectionText { get; private set; } = string.Empty;

        /// <summary>Kilitli güzergâhın durakları, altında varsa öneri veya fırtına notu; <see cref="ShowConfirmation"/> kurar.</summary>
        public string ConfirmText { get; private set; } = string.Empty;

        /// <summary>Öneri düğmesinin yazısı.</summary>
        public string SuggestButtonText { get; private set; } = SuggestLabel;

        /// <summary>Planlı rotanın bir etabı dolu depoya bile sığmıyor mu.</summary>
        public bool IsRouteTooLong { get; private set; }

        /// <summary>Rota Bilgisi satırı: istasyon, mesafe, risk, süre. O(1), 0 GC.</summary>
        public string Info(int row) => _info[row];

        /// <summary>İstasyonun adı, sırası ve uzaklığı; kilitliyse boş. O(1), 0 GC.</summary>
        public string StationLabel(int index) => _stationLabels[index];

        /// <summary>İstasyona giden yükün özeti; yük yoksa <c>null</c>. O(1), 0 GC.</summary>
        public string CargoLabel(int index) => _cargoLabels[index];

        /// <summary>Önerilen rotanın yazısını kurar; sonraki <see cref="Refresh"/> gösterir. O(1).</summary>
        public void ShowSuggestion()
        {
            RouteSuggestion suggestion = _advisor.Suggestion;
            _suggestionText = _advisor.IsForCargo
                ? $"Öneri {_advisor.Rank + 1}/{_advisor.Count}: net +{suggestion.NetProfit:F0} kr "
                    + $"(teslimat {suggestion.Income:F0}, yakıt -{suggestion.FuelCost:F0}), yaklaşık {suggestion.Seconds:F0} sn. "
                    + "Hasar hesaba katılmaz."
                : $"Boş sefer önerisi {_advisor.Rank + 1}/{_advisor.Count}: yakıt ~{suggestion.FuelCost:F0} kr, "
                    + $"yaklaşık {suggestion.Seconds:F0} sn.";
            SuggestButtonText = _advisor.Count > 1 ? NextSuggestLabel : SuggestLabel;
        }

        /// <summary>Öneri düğmesini ilk haline döndürür. O(1), 0 GC.</summary>
        public void ForgetSuggestion() => SuggestButtonText = SuggestLabel;

        /// <summary>Kilitli güzergâhın yazısını kurar; <see cref="Refresh"/> sonrasında çağrılır. O(n).</summary>
        public void ShowConfirmation()
        {
            _builder.Clear();
            _builder.Append("Güzergâh kilitli: ");
            for (int i = 0; i < _plan.StopCount; i++)
            {
                if (i > 0)
                {
                    _builder.Append("  ->  ").Append(i).Append(". ");
                }

                _builder.Append(NameOf(_plan.GetStopAt(i)));
            }

            if (SelectionText.Length > 0)
            {
                _builder.Append('\n').Append(SelectionText);
            }

            ConfirmText = _builder.ToString();
        }

        /// <summary>Rota, yakıt, risk ve istasyon yazılarını yeniler; yalnızca bir şey değişince çağrılır. O(L + V + E).</summary>
        /// <param name="tank">Depodaki yakıt.</param>
        /// <param name="capacity">Deponun aldığı yakıt.</param>
        public void Refresh(float tank, float capacity)
        {
            for (int i = 0; i < _order.Length; i++)
            {
                _order[i] = string.Empty;
            }

            _builder.Clear();
            _builder.Append("Rota: ");
            float longestLeg = 0f;
            float totalFuel = 0f;
            float firstFuel = 0f;
            float totalSeconds = 0f;
            int plannedShowers = 0;
            bool plannedStorm = false;
            for (int i = 0; i < _plan.StopCount; i++)
            {
                int stop = _plan.GetStopAt(i);
                _builder.Append(NameOf(stop));
                if (i > 0 && _draft.Count == 0)
                {
                    AddOrderNumber(stop, i);
                }

                if (i < _plan.EdgeCount && _map.TryGetEdge(_plan.GetEdgeIdAt(i), out RouteEdge leg))
                {
                    _builder.Append(leg.Kind == RouteEdgeKind.Shortcut ? " =[KESTİRME]=> " : " -> ");
                    float fuel = _estimateLeg(leg.Distance, out float legSeconds);
                    totalFuel += fuel;
                    totalSeconds += legSeconds;
                    plannedShowers += leg.Kind == RouteEdgeKind.Shortcut ? 1 : 0;
                    plannedStorm |= _worldEvents.IsStormLine(leg.FromNodeId, leg.ToNodeId);
                    longestLeg = Mathf.Max(longestLeg, fuel);
                    if (i == 0)
                    {
                        firstFuel = fuel;
                    }
                }
            }

            _builder.Append("   (").Append(_plan.CalculateTotalDistance().ToString("F0")).Append(" birim)");
            RouteText = _builder.ToString();

            RouteFuelVerdict fuelVerdict = RouteAdvisor.CheckFuel(longestLeg, firstFuel, totalFuel, tank, capacity);
            IsRouteTooLong = _plan.EdgeCount > 0 && fuelVerdict == RouteFuelVerdict.LegTooLong;
            if (_plan.EdgeCount == 0)
            {
                FuelText = $"Depo: {tank:F0}/{capacity:F0} yakıt. İstasyonları sırayla tıkla, sonra Güvenli veya Kestirme.";
            }
            else
            {
                string verdict = fuelVerdict switch
                {
                    RouteFuelVerdict.LegTooLong =>
                        "<color=#FF6060>Bir etap depoya sığmıyor: yakıt vagonu ekle veya rotayı değiştir.</color>",
                    RouteFuelVerdict.NotEnoughForFirstLeg => "<color=#FF6060>YETMEZ: T ile yakıt al.</color>",
                    RouteFuelVerdict.RefuelOnTheWay => "<color=#FFA050>İlk etap yeter; yolda ikmal gerekecek.</color>",
                    _ => "<color=#40F0C0>Yakıt tüm rotaya yeter.</color>",
                };
                FuelText = $"Depo: {tank:F0}/{capacity:F0} | İlk etap: ~{firstFuel:F0} | Tüm rota: ~{totalFuel:F0} | {verdict}";
            }

            _info[0] = "Seç...";
            _info[1] = _info[2] = _info[3] = "-";
            SelectionText = string.Empty;

            if (_draft.Count == 0)
            {
                if (_plan.EdgeCount > 0)
                {
                    _info[0] = $"{_plan.EdgeCount} durak";
                    _info[1] = $"{_plan.CalculateTotalDistance():F0}";
                    _info[2] = plannedStorm
                        ? $"<color=#FF6154>Fırtına: yağmur riski %{_showerPercent(plannedShowers > 0, true)}</color>"
                        : plannedShowers > 0
                            ? $"<color=#FF6060>Yağmur riski %{_showerPercent(true, false)}</color>"
                            : $"<color=#40F0C0>Yağmur riski %{_showerPercent(false, false)}</color>";
                    _info[3] = $"{totalSeconds:F0}s";
                }

                bool suggested = _advisor.IsShown;
                string stormNote = plannedStorm ? "<color=#FF6154>Rota fırtına alanından geçiyor.</color>" : string.Empty;
                SelectionText = !suggested ? stormNote : plannedStorm ? _suggestionText + " " + stormNote : _suggestionText;
                if (!suggested)
                {
                    SuggestButtonText = SuggestLabel;
                }

                RefreshStationLabels();
                return;
            }

            SuggestButtonText = SuggestLabel;
            for (int i = 0; i < _draft.Count; i++)
            {
                AddOrderNumber(_draft[i], i + 1);
            }

            PreviewTour(RouteEdgeKind.Safe, out float safeDistance, out float safeFuel, out float safeSeconds, out _, out bool safeStorm);
            PreviewTour(RouteEdgeKind.Shortcut, out float quickDistance, out float quickFuel, out float quickSeconds, out int showers, out bool quickStorm);

            _info[0] = _draft.Count == 1
                ? NameOf(_draft[0])
                : $"{_draft.Count} durak";
            _info[1] = $"<color=#40F0C0>{safeDistance:F0}</color> / <color=#FF6060>{quickDistance:F0}</color>";
            _info[2] = $"<color=#40F0C0>Risk %{_showerPercent(false, safeStorm)}</color> / <color=#FF6060>%{_showerPercent(showers > 0, quickStorm)}</color>";
            _info[3] = $"<color=#40F0C0>{safeSeconds:F0}s</color> / <color=#FF6060>{quickSeconds:F0}s</color>";

            _builder.Clear();
            _builder.Append("Seçim: ");
            for (int i = 0; i < _draft.Count; i++)
            {
                _builder.Append(i + 1).Append(". ").Append(NameOf(_draft[i])).Append("  ");
            }

            _builder.Append("| Yakıt: Güvenli ~").Append(safeFuel.ToString("F0"))
                .Append(" / Kestirme: ~").Append(quickFuel.ToString("F0"));
            SelectionText = _builder.ToString();
            RefreshStationLabels();
        }

        /// <summary>
        /// İstasyon adını, ziyaret sırasını ve güvenli hatlarla kaç durak uzakta olduğunu yazar; kilitlinin adı görünmez.
        /// O(V + E).
        /// </summary>
        private void RefreshStationLabels()
        {
            _planner.ComputeHops(_plan.StartNodeId, _hops);
            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                TrackState state = _tracks.StateOf(i + 1);
                if (state == TrackState.Locked)
                {
                    _stationLabels[i] = string.Empty;
                    continue;
                }

                string label = _order[i].Length == 0 ? NameOf(i + 1) : $"[{_order[i]}] {NameOf(i + 1)}";
                label = _hops[i] > 0 ? $"{label} ({_hops[i]} durak)" : label;
                _stationLabels[i] = state == TrackState.Connected ? label + " - keşfedilmedi" : label;
            }
        }

        /// <summary>İstasyonlara giden yükün özetini yalnızca yük değişince yeniler. O(n); değişiklik yoksa 0 GC.</summary>
        /// <param name="chain">Oyuncunun treni; yoksa <c>null</c>.</param>
        public void RefreshCargo(ShipChain chain)
        {
            int hash = 17;
            if (chain != null)
            {
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
                {
                    TripEconomy.EstimateWagon(in n.Value, out float current, out _, _economy);
                    hash = unchecked((((hash * 31) + n.Value.CargoDestinationId) * 31) + Mathf.RoundToInt(current) + (n.Value.HasPayload ? 1 : 0));
                }
            }

            if (hash == _cargoHash)
            {
                return;
            }

            _cargoHash = hash;
            Array.Clear(_cargoValues, 0, _cargoValues.Length);
            Array.Clear(_cargoWagons, 0, _cargoWagons.Length);
            if (chain != null)
            {
                for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
                {
                    int index = n.Value.CargoDestinationId - 1;
                    if (n.Value.HasPayload && index >= 0 && index < RouteMapView.StationCount)
                    {
                        TripEconomy.EstimateWagon(in n.Value, out float current, out _, _economy);
                        _cargoValues[index] += current;
                        _cargoWagons[index]++;
                    }
                }
            }

            for (int i = 0; i < RouteMapView.StationCount; i++)
            {
                _cargoLabels[i] = _cargoWagons[i] == 0
                    ? null
                    : $"Teslim: {_cargoWagons[i]} vagon, {Mathf.RoundToInt(_reputation.CalculateReward(_cargoValues[i]))} kr";
            }
        }

        private void PreviewTour(RouteEdgeKind kind, out float distance, out float fuel, out float seconds, out int showers, out bool storm)
        {
            distance = 0f;
            fuel = 0f;
            seconds = 0f;
            showers = 0;
            storm = false;

            int count = _draft.BuildTour(kind, _tour);
            for (int i = 0; i < count; i++)
            {
                if (_map.TryGetEdge(_tour[i], out RouteEdge step))
                {
                    distance += step.Distance;
                    fuel += _estimateLeg(step.Distance, out float stepSeconds);
                    seconds += stepSeconds;
                    showers += step.Kind == RouteEdgeKind.Shortcut ? 1 : 0;
                    storm |= _worldEvents.IsStormLine(step.FromNodeId, step.ToNodeId);
                }
            }
        }

        private void AddOrderNumber(int nodeId, int number)
        {
            int index = nodeId - 1;
            _order[index] = _order[index].Length == 0 ? number.ToString() : _order[index] + ", " + number;
        }

        private string NameOf(int nodeId) => _map.TryGetNode(nodeId, out StarNode node) ? node.Name : string.Empty;
    }
}
