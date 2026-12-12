using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Uzay mekiğinin statik uçuş ve itici tanımı (<c>ScriptableObject</c>).
    /// Katman: <c>Game.Runtime</c>. Çalışma zamanı durumu burada tutulmaz; <see cref="ToSpec"/> ile
    /// saf C# <see cref="ShipFlightSpec"/> değer tipine aktarılır.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipFlightConfig", menuName = "Star Caravan/Ship Flight Config")]
    public sealed class ShipFlightConfig : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float mainThrust = 18f;
        [SerializeField, Min(0f)] private float reverseThrust = 10f;
        [SerializeField, Min(1f)] private float turnSpeedDegrees = 160f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 20f;
        [SerializeField, Min(0f)] private float linearDrag = 1.5f;
        [SerializeField, Min(1f)] private float boostMultiplier = 1.5f;

        public float MainThrust => mainThrust;
        public float ReverseThrust => reverseThrust;
        public float TurnSpeedDegrees => turnSpeedDegrees;
        public float MaxSpeed => maxSpeed;
        public float LinearDrag => linearDrag;
        public float BoostMultiplier => boostMultiplier;

        /// <summary>Statik SO verisini saf C# <see cref="ShipFlightSpec"/> yapısına dönüştürür. O(1), 0 GC.</summary>
        public ShipFlightSpec ToSpec() => new ShipFlightSpec(
            mainThrust,
            reverseThrust,
            turnSpeedDegrees * Mathf.Deg2Rad,
            maxSpeed,
            linearDrag,
            boostMultiplier);
    }
}
