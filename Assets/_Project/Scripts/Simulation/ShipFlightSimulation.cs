using System;

namespace Game.Simulation
{
    /// <summary>
    /// Uzay mekiğinin yatay sektör düzlemindeki temel hareket, yönelim ve itici fiziği simülasyonu.
    /// Katman: <c>Game.Simulation</c> (saf C#, <c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık: <see cref="Step"/> ve <see cref="Reset"/> işlemleri O(1) zaman, O(1) alan karmaşıklığındadır
    /// ve çalışma zamanında 0 GC tahsisi yapar.
    /// </para>
    /// </summary>
    public sealed class ShipFlightSimulation
    {
        private const float TwoPi = MathF.PI * 2f;

        private readonly ShipFlightSpec _spec;
        private ShipFlightState _state;

        /// <summary>Verilen statik tanım ve başlangıç durumuyla simülasyonu başlatır. O(1).</summary>
        public ShipFlightSimulation(ShipFlightSpec spec, ShipFlightState initialState = default)
        {
            _spec = spec;
            _state = new ShipFlightState(
                initialState.Position,
                initialState.Velocity,
                WrapAngle(initialState.HeadingRadians));
        }

        /// <summary>Simülasyonun statik itici parametreleri. O(1).</summary>
        public ShipFlightSpec Spec => _spec;

        /// <summary>Mekiğin anlık konum, hız ve yönelim durumu. O(1).</summary>
        public ShipFlightState State => _state;

        /// <summary>Durumu belirtilen anlık görüntüye sıfırlar (örn. sahne başlangıcı veya geri sarma). O(1).</summary>
        public void Reset(ShipFlightState state)
        {
            _state = new ShipFlightState(
                state.Position,
                state.Velocity,
                WrapAngle(state.HeadingRadians));
        }

        /// <summary>
        /// Simülasyonu sabit zaman adımı (<paramref name="deltaTime"/>) kadar ilerletir. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public void Step(in ShipFlightInput input, float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (deltaTime == 0f)
            {
                return;
            }

            // 1. Yönelim güncellemesi (Y ekseni etrafında dönüş)
            float heading = WrapAngle(_state.HeadingRadians + (input.Turn * _spec.TurnSpeedRadians * deltaTime));
            float forwardX = MathF.Sin(heading);
            float forwardZ = MathF.Cos(heading);

            // 2. İtici ivmesi
            float accel = 0f;
            if (input.Throttle > 0f)
            {
                float boostScale = input.Boost ? _spec.BoostMultiplier : 1f;
                accel = input.Throttle * _spec.MainThrust * boostScale;
            }
            else if (input.Throttle < 0f)
            {
                accel = input.Throttle * _spec.ReverseThrust;
            }

            float vx = _state.Velocity.X + (forwardX * accel * deltaTime);
            float vz = _state.Velocity.Z + (forwardZ * accel * deltaTime);

            // 3. Kararlı doğrusal sönümleme (yön değiştirmeden yavaşlatır)
            if (_spec.LinearDrag > 0f)
            {
                float damping = 1f / (1f + (_spec.LinearDrag * deltaTime));
                vx *= damping;
                vz *= damping;
            }

            // 4. Azami hız sınırı
            float effectiveMaxSpeed = input.Boost && input.Throttle > 0f
                ? _spec.MaxSpeed * _spec.BoostMultiplier
                : _spec.MaxSpeed;

            float speedSq = (vx * vx) + (vz * vz);
            float maxSpeedSq = effectiveMaxSpeed * effectiveMaxSpeed;
            if (speedSq > maxSpeedSq)
            {
                float scale = effectiveMaxSpeed / MathF.Sqrt(speedSq);
                vx *= scale;
                vz *= scale;
            }

            // 5. Konum entegrasyonu
            float px = _state.Position.X + (vx * deltaTime);
            float pz = _state.Position.Z + (vz * deltaTime);

            _state = new ShipFlightState(
                new FlightVector2(px, pz),
                new FlightVector2(vx, vz),
                heading);
        }

        /// <summary>Açıyı [-π, π) aralığına sarar. O(1).</summary>
        private static float WrapAngle(float radians)
        {
            float wrapped = (radians + MathF.PI) % TwoPi;
            if (wrapped < 0f)
            {
                wrapped += TwoPi;
            }

            return wrapped - MathF.PI;
        }
    }
}
