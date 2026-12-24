using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Bir sektör istasyonunun statik tanım varlığı (<c>ScriptableObject</c>).
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// durumları burada tutulmaz; <see cref="ToStarNode"/> ile saf C# <see cref="StarNode"/> değer tipine aktarılır.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "StationDefinition", menuName = "Last Lifeline/Station Definition")]
    public sealed class StationDefinition : ScriptableObject
    {
        [SerializeField] private string stationName = "Alpha Dock";
        [SerializeField] private Vector2 mapPosition;
        [SerializeField] private bool hasDerelictSignal;
        [SerializeField] private ColonyCrisisTag activeCrisis = ColonyCrisisTag.None;
        [SerializeField, Min(0.1f)] private float fuelPriceMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float repairPriceMultiplier = 1f;

        public string StationName => stationName;
        public Vector2 MapPosition => mapPosition;
        public bool HasDerelictSignal => hasDerelictSignal;
        public ColonyCrisisTag ActiveCrisis => activeCrisis;
        public float FuelPriceMultiplier => fuelPriceMultiplier;
        public float RepairPriceMultiplier => repairPriceMultiplier;

        /// <summary>Statik istasyon verisini saf C# <see cref="StarNode"/> değer tipine dönüştürür. O(1), 0 GC.</summary>
        public StarNode ToStarNode(int nodeId) => new StarNode(
            nodeId,
            string.IsNullOrEmpty(stationName) ? name : stationName,
            mapPosition.x,
            mapPosition.y,
            hasDerelictSignal);
    }
}
