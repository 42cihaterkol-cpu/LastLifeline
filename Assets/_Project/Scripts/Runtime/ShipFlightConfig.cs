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

        [Header("Yakıt")]
        [Tooltip("Tam gazda saniyede yakılan yakıt.")]
        [SerializeField, Min(0f)] private float fuelBurnPerSecond = 2.5f;
        [Tooltip("Shift'te tüketim bu kadar katına çıkar.")]
        [SerializeField, Min(1f)] private float boostFuelMultiplier = 2f;
        [Tooltip("Gaza basmadan saniyede yakılan yakıt.")]
        [SerializeField, Min(0f)] private float idleFuelBurnPerSecond = 0.4f;
        [Tooltip("İtki ve tüketimin ölçüldüğü kütle; tren bundan ağırsa yavaşlar.")]
        [SerializeField, Min(0.1f)] private float referenceMass = 25f;
        [Tooltip("Hafif tren, ölçü kütleye göre en fazla bu kadar kat çevik olur.")]
        [SerializeField, Min(0.1f)] private float maxMassScale = 1.5f;
        [Tooltip("Vagon ağırlığının hıza etkisi: 1 = tam, 0 = ağırlık yavaşlatmaz.")]
        [SerializeField, Range(0f, 1f)] private float massInfluence = 0.11f;

        [Header("Kokpit")]
        [SerializeField, Min(0.1f)] private float hullMass = 25f;
        [SerializeField, Min(1f)] private float hullIntegrity = 200f;
        [SerializeField, Min(0f)] private float hullFuelCapacity = 100f;
        [SerializeField, Min(0.5f)] private float hullSpacing = 2.5f;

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
            boostMultiplier,
            fuelBurnPerSecond,
            boostFuelMultiplier,
            referenceMass,
            idleFuelBurnPerSecond,
            maxMassScale,
            massInfluence);

        /// <summary>Kokpitin kütlesini, canını, deposunu ve aralığını simülasyonun tanımına çevirir. O(1), 0 GC.</summary>
        public ModuleSpec ToHullSpec() => ModuleSpec.CreateHull(hullMass, hullIntegrity, hullFuelCapacity, hullSpacing);
    }
}
