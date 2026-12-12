using System;

namespace Game.Simulation
{
    /// <summary>
    /// Mekiğin statik uçuş ve itici parametreleri (<c>ScriptableObject</c>'ten kopyalanan salt-okunur değer tipi).
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm erişimler O(1), 0 GC.
    /// </summary>
    public readonly struct ShipFlightSpec
    {
        /// <summary>İleri itici ivmesi (m/s²).</summary>
        public readonly float MainThrust;

        /// <summary>Geri/fren itici ivmesi (m/s²).</summary>
        public readonly float ReverseThrust;

        /// <summary>Açısal dönüş hızı (rad/s).</summary>
        public readonly float TurnSpeedRadians;

        /// <summary>Normal maksimum doğrusal hız (m/s).</summary>
        public readonly float MaxSpeed;

        /// <summary>Doğrusal sönümleme katsayısı (1/s).</summary>
        public readonly float LinearDrag;

        /// <summary>Takviye itici (boost) ivme ve azami hız çarpanı.</summary>
        public readonly float BoostMultiplier;

        public ShipFlightSpec(
            float mainThrust,
            float reverseThrust,
            float turnSpeedRadians,
            float maxSpeed,
            float linearDrag,
            float boostMultiplier = 1.5f)
        {
            if (mainThrust <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mainThrust), "Ana itici pozitif olmalıdır.");
            }

            if (reverseThrust < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(reverseThrust), "Geri itici negatif olamaz.");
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

            MainThrust = mainThrust;
            ReverseThrust = reverseThrust;
            TurnSpeedRadians = turnSpeedRadians;
            MaxSpeed = maxSpeed;
            LinearDrag = linearDrag;
            BoostMultiplier = boostMultiplier;
        }

        /// <summary>Varsayılan başlangıç mekiği itici değerleri.</summary>
        public static ShipFlightSpec Default => new ShipFlightSpec(
            mainThrust: 18f,
            reverseThrust: 10f,
            turnSpeedRadians: 2.8f,
            maxSpeed: 20f,
            linearDrag: 1.5f,
            boostMultiplier: 1.5f);
    }

    /// <summary>
    /// Bir fizik adımı için mekik kontrol girdisi. Katman: <c>Game.Simulation</c> (saf C#).
    /// <c>Throttle</c> ve <c>Turn</c> değerleri [-1, 1] aralığına kırpılır. O(1), 0 GC.
    /// </summary>
    public readonly struct ShipFlightInput
    {
        public readonly float Throttle;
        public readonly float Turn;
        public readonly bool Boost;

        public ShipFlightInput(float throttle, float turn, bool boost = false)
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
    /// Mekiğin çalışma zamanı fizik durumu (saf C# <c>struct</c>; <c>ScriptableObject</c> üzerinde tutulmaz,
    /// ileride <c>ChronoDrive</c> anlık görüntülerine doğrudan 0 GC ile kaydedilebilir).
    /// Katman: <c>Game.Simulation</c>. O(1).
    /// </summary>
    public struct ShipFlightState
    {
        public FlightVector2 Position;
        public FlightVector2 Velocity;

        /// <summary>Y ekseni etrafında yönelim açısı (radyan, [-π, π); 0 = +Z ileri, +π/2 = +X sağ).</summary>
        public float HeadingRadians;

        public ShipFlightState(FlightVector2 position, FlightVector2 velocity, float headingRadians)
        {
            Position = position;
            Velocity = velocity;
            HeadingRadians = headingRadians;
        }

        /// <summary>Mekiğin mevcut bakış yönü birim vektörü (+Z ileri ekseni). O(1).</summary>
        public FlightVector2 Forward => new FlightVector2(MathF.Sin(HeadingRadians), MathF.Cos(HeadingRadians));

        /// <summary>Anlık doğrusal sürat (m/s). O(1).</summary>
        public float Speed => Velocity.Length;
    }
}
