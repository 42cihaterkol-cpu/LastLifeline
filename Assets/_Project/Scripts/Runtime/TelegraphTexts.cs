using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Telgraf, fırtına ve VIP yazıları. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Hepsi kurucuda hazırlanır. Alanlar bilerek <c>static</c> değildir: static yazılar ilk mesaj gelince, yani uçuşta
    /// <c>FixedUpdate</c> içinde oluşup GC ayırması yapabilir. Sorgular O(1), 0 GC; alan O(istasyon²).
    /// </para>
    /// </summary>
    public sealed class TelegraphTexts
    {
        private readonly string _raiderTop = "Korsan gemisi yaklaşıyor: üst taraf";
        private readonly string _raiderBottom = "Korsan gemisi yaklaşıyor: alt taraf";
        private readonly string _stormEnded = "Güneş fırtınası sona erdi.";
        private readonly string _delivery = "Teslimat";
        private readonly string _wreckBottom = "Enkaz sinyali: ileride, alt şeritte.";
        private readonly string _wreckTop = "Enkaz sinyali: ileride, üst şeritte.";
        private readonly string _wreckIntactBio = "Enkazdan çıkan: sağlam biyo kargo.";
        private readonly string _wreckSpoiledBio = "Enkazdan çıkan: bozulmuş biyo kargo.";
        private readonly string _wreckPassengers = "Enkazdan çıkan: hayatta kalan yolcular.";
        private readonly string _wreckRepairKits = "Enkazdan çıkan: tamir kitleri.";
        private readonly string _wreckEmpty = "Enkazdan çıkan: boş vagon.";

        // Dizin istasyon numarasıdır, 0 boştur; fırtınada hattın iki ucu
        private readonly string[] _names;
        private readonly string[] _vipWaiting;
        private readonly string[] _vipLeft;
        private readonly string[,] _stormWarning;
        private readonly string[,] _stormActive;

        /// <param name="map">İstasyon adlarının okunduğu harita.</param>
        public TelegraphTexts(StarMap map)
        {
            const int Count = StationContracts.StationCount + 1;
            _names = new string[Count];
            _vipWaiting = new string[Count];
            _vipLeft = new string[Count];
            _stormWarning = new string[Count, Count];
            _stormActive = new string[Count, Count];
            for (int id = 1; id < Count; id++)
            {
                _names[id] = map.TryGetNode(id, out StarNode node) ? node.Name : string.Empty;
            }

            for (int a = 1; a < Count; a++)
            {
                _vipWaiting[a] = "VIP yolcu: " + _names[a] + " pazarında";
                _vipLeft[a] = "VIP yolcu ayrıldı: " + _names[a];
                for (int b = 1; b < Count; b++)
                {
                    string line = _names[a] + " - " + _names[b];
                    _stormWarning[a, b] = "Fırtına geliyor: " + line;
                    _stormActive[a, b] = "GÜNEŞ FIRTINASI: " + line;
                }
            }
        }

        /// <summary>Mesajın yazısı; telgrafta gösterilmeyen türlerde <c>null</c>.</summary>
        public string ForSignal(in RadioSignal signal)
        {
            TelegraphKind kind = TelegraphCode.Decode(signal.MessageCode, out int argument);
            switch (kind)
            {
                case TelegraphKind.Raider:
                    return argument == (int)ThreatSide.Top ? _raiderTop : _raiderBottom;
                case TelegraphKind.StormWarning:
                    TelegraphCode.SplitLine(argument, out int warnFrom, out int warnTo);
                    return _stormWarning[warnFrom, warnTo];
                case TelegraphKind.StormStarted:
                    TelegraphCode.SplitLine(argument, out int stormFrom, out int stormTo);
                    return _stormActive[stormFrom, stormTo];
                case TelegraphKind.StormEnded:
                    return _stormEnded;
                case TelegraphKind.VipArrived:
                    return _vipWaiting[argument];
                case TelegraphKind.VipLeft:
                    return _vipLeft[argument];
                case TelegraphKind.Delivery:
                    return _delivery;
                case TelegraphKind.WreckSighted:
                    return argument == 0 ? _wreckBottom : _wreckTop;
                case TelegraphKind.WreckRevealed:
                    return WreckContent((DerelictRevealOutcome)argument);
                default:
                    // Asteroit, yağmur ve kopan vagonun kendi uyarıları vardır
                    return null;
            }
        }

        /// <summary>Fırtına uyarısı veya durumu; fırtına yoksa <c>null</c>.</summary>
        public string Storm(StormPhase phase, int fromNodeId, int toNodeId) => phase switch
        {
            StormPhase.Warning => _stormWarning[fromNodeId, toNodeId],
            StormPhase.Active => _stormActive[fromNodeId, toNodeId],
            _ => null,
        };

        /// <summary>Pazarda bekleyen VIP yolcunun yazısı.</summary>
        public string VipWaiting(int stationId) => _vipWaiting[stationId];

        /// <summary>Tutarlı teslimat yazısı; bellek ayırır, bu yüzden yalnızca <c>OnGUI</c> içinde bir kez kurulur.</summary>
        public string Delivery(int stationId, int pay) => "Teslimat: " + _names[stationId] + ", +" + pay + " kr";

        private string WreckContent(DerelictRevealOutcome outcome) => outcome switch
        {
            DerelictRevealOutcome.IntactBioCargo => _wreckIntactBio,
            DerelictRevealOutcome.SpoiledBioCargo => _wreckSpoiledBio,
            DerelictRevealOutcome.SurvivingPassengers => _wreckPassengers,
            DerelictRevealOutcome.SparePartsFreight => _wreckRepairKits,
            _ => _wreckEmpty,
        };
    }
}
