using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Modülün statik tanım varlığı (<c>ScriptableObject</c>). Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// durumları burada tutulmaz; <see cref="ToSpec"/> ile saf C# <see cref="ModuleSpec"/> değer tipine aktarılır.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "ModuleDefinition", menuName = "Star Caravan/Module Definition")]
    public sealed class ModuleDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Cargo Module";
        [SerializeField] private ModuleKind kind = ModuleKind.Cargo;
        [SerializeField, Min(0.1f)] private float mass = 12f;
        [SerializeField, Min(0)] private int cargoCapacity = 20;
        [SerializeField, Min(1f)] private float maxIntegrity = 100f;
        [SerializeField, Min(0f)] private float shieldCapacity;
        [SerializeField, Min(0.5f)] private float spacing = 2.5f;
        [SerializeField] private GameObject prefab;

        public string DisplayName => displayName;
        public ModuleKind Kind => kind;
        public float Mass => mass;
        public int CargoCapacity => cargoCapacity;
        public float MaxIntegrity => maxIntegrity;
        public float ShieldCapacity => shieldCapacity;
        public float Spacing => spacing;
        public GameObject Prefab => prefab;

        /// <summary>Statik varlık verisini saf C# <see cref="ModuleSpec"/> değer tipine dönüştürür. O(1), 0 GC.</summary>
        public ModuleSpec ToSpec(int definitionId) => new ModuleSpec(
            definitionId,
            kind,
            mass,
            cargoCapacity,
            maxIntegrity,
            shieldCapacity,
            spacing);
    }
}
