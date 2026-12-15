using System;

namespace Game.Simulation
{
    /// <summary>
    /// Mekiği oluşturan modül türleri. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public enum ModuleKind
    {
        Hull = 0,
        Cargo = 1,
        Shield = 2,
        Turret = 3,
    }

    /// <summary>
    /// Modülün statik tanım verisi (<c>ScriptableObject</c> üzerinden aktarılan salt-okunur değer tipi).
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm erişimler O(1), 0 GC.
    /// </summary>
    public readonly struct ModuleSpec
    {
        public readonly int DefinitionId;
        public readonly ModuleKind Kind;
        public readonly float Mass;
        public readonly int CargoCapacity;
        public readonly float MaxIntegrity;
        public readonly float ShieldCapacity;
        public readonly float Spacing;

        public ModuleSpec(
            int definitionId,
            ModuleKind kind,
            float mass,
            int cargoCapacity,
            float maxIntegrity,
            float shieldCapacity,
            float spacing)
        {
            if (mass <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mass), mass, "Modül kütlesi pozitif olmalıdır.");
            }

            if (cargoCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cargoCapacity), cargoCapacity, "Kargo kapasitesi negatif olamaz.");
            }

            if (maxIntegrity <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxIntegrity), maxIntegrity, "Azami bütünlük pozitif olmalıdır.");
            }

            if (shieldCapacity < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(shieldCapacity), shieldCapacity, "Kalkan kapasitesi negatif olamaz.");
            }

            if (spacing <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "Modül aralığı pozitif olmalıdır.");
            }

            DefinitionId = definitionId;
            Kind = kind;
            Mass = mass;
            CargoCapacity = cargoCapacity;
            MaxIntegrity = maxIntegrity;
            ShieldCapacity = shieldCapacity;
            Spacing = spacing;
        }

        /// <summary>Varsayılan ana gövde (<c>Hull</c>) tanımı üretir. O(1).</summary>
        public static ModuleSpec CreateHull(float mass = 25f, float maxIntegrity = 200f, float spacing = 2.5f)
            => new ModuleSpec(0, ModuleKind.Hull, mass, 0, maxIntegrity, 0f, spacing);
    }

    /// <summary>
    /// Bir modülün çalışma zamanı durumu (<c>DLNode&lt;ShipModuleState&gt;.Value</c> içinde yerinde güncellenir, 0 GC).
    /// <c>ScriptableObject</c> üzerinde tutulmaz; Play Mode kalıcılığına neden olmaz.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct ShipModuleState
    {
        public int ModuleId;
        public int DefinitionId;
        public ModuleKind Kind;
        public float Mass;
        public int CargoCapacity;
        public int CurrentLoad;
        public float Integrity;
        public float MaxIntegrity;
        public float ShieldCapacity;
        public float Spacing;
        public float CorridorDistance;
        public FlightVector2 Position;
        public FlightVector2 Velocity;
        public float HeadingRadians;

        /// <summary>Modülün mevcut bakış yönü birim vektörü (+Z ileri ekseni). O(1).</summary>
        public FlightVector2 Forward => new FlightVector2(MathF.Sin(HeadingRadians), MathF.Cos(HeadingRadians));
    }

    /// <summary>
    /// Hasar uygulaması sonucu. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct ModuleDamageResult
    {
        public readonly bool Detached;
        public readonly float RemainingIntegrity;

        public ModuleDamageResult(bool detached, float remainingIntegrity)
        {
            Detached = detached;
            RemainingIntegrity = remainingIntegrity;
        }
    }
}
