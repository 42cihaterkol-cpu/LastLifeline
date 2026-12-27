using System;

namespace Game.Simulation
{
    /// <summary>
    /// İstasyonlar arası seferin ilerlemesini tutar: ayrılış, varışta veya geri dönünce otomatik kenetlenme.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Tüm işlemler O(1) alan ve 0 GC; varış O(L), hat arama O(E).</para>
    /// </summary>
    public sealed class Voyage
    {
        private readonly RoutePlan _plan;
        private int _originNodeId;
        private int _destinationNodeId;
        private float _legLength;
        private float _progress;
        private bool _isActive;

        /// <summary>Verilen rota planı üzerinde çalışan sefer takipçisi oluşturur. O(1).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="plan"/> null ise.</exception>
        public Voyage(RoutePlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        }

        /// <summary>Mekik bir etapta yol alıyorsa <c>true</c>. O(1).</summary>
        public bool IsActive => _isActive;

        /// <summary>Etabın kalkış istasyonu. O(1).</summary>
        public int OriginNodeId => _originNodeId;

        /// <summary>Etabın hedef istasyonu. O(1).</summary>
        public int DestinationNodeId => _destinationNodeId;

        /// <summary>Etabın toplam uzunluğu. O(1).</summary>
        public float LegLength => _legLength;

        /// <summary>Etapta alınan yol (<c>0 .. LegLength</c>). O(1).</summary>
        public float Progress => _progress;

        /// <summary>Hedefe kalan yol. O(1).</summary>
        public float Remaining => _legLength - _progress;

        /// <summary>
        /// Trenin <paramref name="range"/> yakınındaki istasyon: önce hedef, sonra kalkış istasyonu; ikisi de uzaktaysa veya
        /// sefer yoksa 0. O(1), 0 GC.
        /// </summary>
        public int NearbyStation(float range)
            => !_isActive ? 0 : Remaining <= range ? _destinationNodeId : _progress <= range ? _originNodeId : 0;

        /// <summary>
        /// İstasyondan rotanın ilk etabına ayrılır. Kenetli değilse veya rotada etap yoksa <c>false</c>. O(E), 0 GC.
        /// </summary>
        public bool TryDepart()
        {
            if (_isActive || !_plan.IsDocked || _plan.EdgeCount == 0
                || !_plan.Map.TryGetEdge(_plan.GetEdgeIdAt(0), out RouteEdge edge))
            {
                return false;
            }

            _originNodeId = edge.FromNodeId;
            _destinationNodeId = edge.ToNodeId;
            _legLength = edge.Distance;
            _progress = 0f;
            _isActive = true;
            _plan.SetDocked(false);
            return true;
        }

        /// <summary>
        /// Kare içinde alınan yolu ekler (geri itki negatif verir). Hedefe ulaşılırsa otomatik kenetlenir ve
        /// yalnızca o çağrıda <c>true</c> döner. O(L), 0 GC.
        /// </summary>
        public bool Advance(float distanceDelta)
        {
            if (!_isActive)
            {
                return false;
            }

            _progress = MathF.Max(0f, MathF.Min(_legLength, _progress + distanceDelta));
            if (_progress < _legLength)
            {
                return false;
            }

            _isActive = false;
            _plan.ArriveAtNextStop();
            return true;
        }

        /// <summary>
        /// Geri giden tren kalkış noktasına ulaştıysa aynı istasyona yeniden kenetler ve <c>true</c> döner. Rota değişmez;
        /// oyuncu yeniden kalkabilir. Diğer durumlarda hiçbir şey değişmez. O(1), 0 GC.
        /// </summary>
        /// <param name="distanceDelta">Kare içinde alınan yol; geri giderken negatiftir.</param>
        public bool TryReturn(float distanceDelta)
        {
            if (!_isActive || distanceDelta >= 0f || _progress + distanceDelta > 0f)
            {
                return false;
            }

            _progress = 0f;
            _isActive = false;
            _plan.SetDocked(true);
            return true;
        }

        /// <summary>Zaman Pusulası geri sarınca etapta alınan yolu kayıttaki değere döndürür; sefer yoksa etkisizdir. O(1), 0 GC.</summary>
        public void RestoreProgress(float progress)
        {
            if (_isActive)
            {
                _progress = MathF.Max(0f, MathF.Min(_legLength, progress));
            }
        }
    }
}
