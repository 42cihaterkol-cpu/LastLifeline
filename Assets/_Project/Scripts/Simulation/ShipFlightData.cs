using System;

namespace Game.Simulation
{
    /// <summary>
    /// Mekiğin yatay koridor uçuşu, itici, kütle ölçekleme ve yakıt parametreleri
    /// (<c>ScriptableObject</c>'ten kopyalanan salt-okunur değer tipi).
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm erişimler O(1), 0 GC.
    /// </summary>
    public readonly struct ShipFlightSpec
    {
        /// <summary>İleri itici ivmesi (m/s²).</summary>
        public readonly float MainThrust;

        /// <summary>Fren / koridor üzeri geri itici ivmesi (m/s²).</summary>
        public readonly float ReverseThrust;

        /// <summary>Eski prototip uyumluluğu için saklanan açısal hız alanı (koridor kilitli uçuşta dönüş kapalıdır).</summary>
        public readonly float TurnSpeedRadians;

        /// <summary>Normal maksimum doğrusal hız (m/s).</summary>
        public readonly float MaxSpeed;

        /// <summary>Doğrusal sönümleme katsayısı (1/s).</summary>
        public readonly float LinearDrag;

        /// <summary>Takviye itici (boost) ivme ve azami hız çarpanı.</summary>
        public readonly float BoostMultiplier;

        /// <summary>Tam gazda saniyelik yakıt tüketimi.</summary>
        public readonly float FuelBurnPerSecond;

        /// <summary>Boost sırasında yakıt tüketim çarpanı.</summary>
        public readonly float BoostFuelMultiplier;

        /// <summary>Referans kokpit kütlesi (toplam vagon kütlesi arttıkça ivme/frenleme ölçeklenir).</summary>
        public readonly float ReferenceMass;

        /// <summary>Rölanti / yağmur beklerken saniyelik taban yakıt tüketimi.</summary>
        public readonly float IdleFuelBurnPerSecond;

        /// <summary>Hafif tren, referans kütleye göre en fazla bu kadar kat çevik olur.</summary>
        public readonly float MaxMassScale;

        /// <summary>Referanstan ağır her kilonun hıza etki eden payı (0..1): 1 tam ağırlık, 0 ağırlık hiç yavaşlatmaz.</summary>
        public readonly float MassInfluence;

        public ShipFlightSpec(
            float mainThrust,
            float reverseThrust,
            float turnSpeedRadians,
            float maxSpeed,
            float linearDrag,
            float boostMultiplier = 1.5f,
            float fuelBurnPerSecond = 2.5f,
            float boostFuelMultiplier = 2f,
            float referenceMass = 25f,
            float idleFuelBurnPerSecond = 0.4f,
            float maxMassScale = 1.5f,
            float massInfluence = 1f)
        {
            if (mainThrust <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mainThrust), "Ana itici pozitif olmalıdır.");
            }

            if (reverseThrust < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(reverseThrust), "Fren/geri itici negatif olamaz.");
            }

            if (turnSpeedRadians <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(turnSpeedRadians), "Dönüş hızı pozitif olmalıdır.");
            }

            if (maxSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSpeed), "Maksimum hız pozitif olmalıdır.");
            }

            if (linearDrag < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(linearDrag), "Sönümleme negatif olamaz.");
            }

            if (boostMultiplier < 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(boostMultiplier), "Boost çarpanı en az 1 olmalıdır.");
            }

            if (fuelBurnPerSecond < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fuelBurnPerSecond), "Yakıt tüketimi negatif olamaz.");
            }

            if (boostFuelMultiplier < 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(boostFuelMultiplier), "Boost yakıt çarpanı en az 1 olmalıdır.");
            }

            if (referenceMass <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(referenceMass), "Referans kütle pozitif olmalıdır.");
            }

            if (idleFuelBurnPerSecond < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(idleFuelBurnPerSecond), "Rölanti yakıt tüketimi negatif olamaz.");
            }

            if (!(maxMassScale > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(maxMassScale), "Kütle çarpanı sınırı pozitif olmalıdır.");
            }

            if (!(massInfluence >= 0f && massInfluence <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(massInfluence), "Ağırlık etkisi 0 ile 1 arasında olmalıdır.");
            }

            MainThrust = mainThrust;
            ReverseThrust = reverseThrust;
            TurnSpeedRadians = turnSpeedRadians;
            MaxSpeed = maxSpeed;
            LinearDrag = linearDrag;
            BoostMultiplier = boostMultiplier;
            FuelBurnPerSecond = fuelBurnPerSecond;
            BoostFuelMultiplier = boostFuelMultiplier;
            ReferenceMass = referenceMass;
            IdleFuelBurnPerSecond = idleFuelBurnPerSecond;
            MaxMassScale = maxMassScale;
            MassInfluence = massInfluence;
        }

        /// <summary>
        /// Trenin ağırlığına göre itki çarpanı: referans kütlede 1, ağırlaştıkça azalır, hafifte en çok
        /// <see cref="MaxMassScale"/>. Uçuş ve rota tahmini aynı hesabı kullanır. Kütle verilmezse (0) 1. O(1), 0 GC.
        /// </summary>
        public float MassScale(float totalMass)
        {
            if (totalMass <= 0f)
            {
                return 1f;
            }

            float felt = totalMass > ReferenceMass ? ReferenceMass + ((totalMass - ReferenceMass) * MassInfluence) : totalMass;
            return MathF.Min(MaxMassScale, ReferenceMass / felt);
        }

        /// <summary>Varsayılan başlangıç mekiği itici ve yakıt değerleri.</summary>
        public static ShipFlightSpec Default => new ShipFlightSpec(
            mainThrust: 18f,
            reverseThrust: 12f,
            turnSpeedRadians: 2.8f,
            maxSpeed: 20f,
            linearDrag: 1.5f,
            boostMultiplier: 1.5f,
            fuelBurnPerSecond: 2.5f,
            boostFuelMultiplier: 2f,
            referenceMass: 25f,
            idleFuelBurnPerSecond: 0.4f);
    }

    /// <summary>
    /// Bir fizik adımı için mekik kontrol girdisi. Katman: <c>Game.Simulation</c> (saf C#).
    /// Yatay koridor kuralı gereği <c>Throttle</c> gaz/fren kontrolünü sağlar; <c>Turn</c> koridor kilitli uçuşta yoksayılır.
    /// O(1), 0 GC.
    /// </summary>
    public readonly struct ShipFlightInput
    {
        public readonly float Throttle;
        public readonly float Turn;
        public readonly bool Boost;

        public ShipFlightInput(float throttle, float turn = 0f, bool boost = false)
        {
            Throttle = Clamp(throttle, -1f, 1f);
            Turn = Clamp(turn, -1f, 1f);
            Boost = boost;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    /// <summary>
    /// Mekiğin çalışma zamanı koridor uçuş durumu (saf C# <c>struct</c>; <c>ChronoDrive</c> anlık görüntülerine
    /// doğrudan 0 GC ile kaydedilebilir). Katman: <c>Game.Simulation</c>. O(1).
    /// </summary>
    public struct ShipFlightState
    {
        public FlightVector2 Position;
        public FlightVector2 Velocity;

        /// <summary>Sabit koridor ekseninin yönelim açısı (radyan, [-π, π); 0 = +Z, +π/2 = +X yatay eksen).</summary>
        public float HeadingRadians;

        /// <summary>Koridor boyunca katedilen işaretli mesafe (m).</summary>
        public float CorridorDistance;

        /// <summary>Kalan yakıt miktarı.</summary>
        public float Fuel;

        /// <summary>Azami yakıt kapasitesi.</summary>
        public float MaxFuel;

        public ShipFlightState(
            FlightVector2 position,
            FlightVector2 velocity,
            float headingRadians,
            float corridorDistance = 0f,
            float fuel = 100f,
            float maxFuel = 100f)
        {
            Position = position;
            Velocity = velocity;
            HeadingRadians = headingRadians;
            CorridorDistance = corridorDistance;
            MaxFuel = maxFuel < 0f ? 0f : maxFuel;
            Fuel = fuel < 0f ? 0f : (fuel > MaxFuel ? MaxFuel : fuel);
        }

        /// <summary>Sabit koridor ekseni birim vektörü. O(1).</summary>
        public FlightVector2 Forward => new FlightVector2(MathF.Sin(HeadingRadians), MathF.Cos(HeadingRadians));

        /// <summary>Anlık doğrusal sürat (m/s). O(1).</summary>
        public float Speed => Velocity.Length;

        /// <summary>Yakıt tükendiyse <c>true</c>. O(1).</summary>
        public bool IsOutOfFuel => Fuel <= 0f;
    }
}
