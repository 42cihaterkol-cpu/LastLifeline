using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Galaktik Pazar'daki bir kargo/kontrat türünün statik tanım varlığı (<c>ScriptableObject</c>).
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// durumları burada tutulmaz; <see cref="ToOffer"/> ile saf C# <see cref="CargoOffer"/> değer tipine aktarılır.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "CargoDefinition", menuName = "Last Lifeline/Cargo Definition")]
    public sealed class CargoDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Bio-Tissue Crate";
        [SerializeField, Min(0f)] private float baseValue = 120f;
        [SerializeField, Min(0.1f)] private float mass = 4f;
        [SerializeField, Min(1)] private int volume = 4;
        [SerializeField] private ModuleKind requiredModuleKind = ModuleKind.BioCargo;
        [SerializeField] private ColonyCrisisTag crisisTag = ColonyCrisisTag.None;

        [SerializeField] private CargoRarity rarity = CargoRarity.Common;

        public string DisplayName => displayName;
        public CargoRarity Rarity => rarity;
        public float BaseValue => baseValue;
        public float Mass => mass;
        public int Volume => volume;
        public ModuleKind RequiredModuleKind => requiredModuleKind;
        public ColonyCrisisTag CrisisTag => crisisTag;

        /// <summary>Statik varlık verisini saf C# <see cref="CargoOffer"/> değer tipine dönüştürür. O(1), 0 GC.</summary>
        public CargoOffer ToOffer(int offerId) => new CargoOffer(
            offerId,
            string.IsNullOrEmpty(displayName) ? name : displayName,
            baseValue,
            mass,
            volume,
            requiredModuleKind,
            crisisTag,
            rarity: rarity);
    }
}
