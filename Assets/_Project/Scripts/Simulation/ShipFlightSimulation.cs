using System;

namespace Game.Simulation
{
    /// <summary>
    /// Last Lifeline yatay koridor uçuş simülasyonu. Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Tasarım kuralı: 360° serbest uçuş veya sağa-sola manevra yoktur. Mekik sabit koridor ekseninde
    /// (başlangıç <c>HeadingRadians</c> doğrultusu) yalnızca gaz (hızlanma), fren/geri itki ve yakıt tüketimiyle
    /// ilerler; toplam vagon kütlesi (<c>Freight</c> vb.) ivmelenme ve frenleme mesafesini ölçekler.
    /// </para>
    /// <para>
    /// Karmaşıklık: <see cref="Step"/>, <see cref="Reset"/>, <see cref="Refuel"/> ve <see cref="SetMaxFuel"/>
    /// işlemleri O(1) zaman, O(1) alan karmaşıklığındadır ve 0 GC tahsisi yapar.
    /// </para>
    /// </summary>
    public sealed class ShipFlightSimulation
    {
        private const float TwoPi = MathF.PI * 2f;

        private readonly ShipFlightSpec _spec;
        private ShipFlightState _state;

        /// <summary>Verilen statik tanım ve başlangıç durumuyla koridor uçuş simülasyonunu başlatır. O(1).</summary>
        public ShipFlightSimulation(ShipFlightSpec spec, ShipFlightState initialState = default)
        {
            _spec = spec;

            // Default struct (MaxFuel == 0) geldiğinde başlangıç yakıtını 100 ile başlat
            float maxFuel = initialState.MaxFuel > 0f ? initialState.MaxFuel : 100f;
            float fuel = initialState.MaxFuel > 0f ? initialState.Fuel : maxFuel;

            _state = new ShipFlightState(
                initialState.Position,
                initialState.Velocity,
                WrapAngle(initialState.HeadingRadians),
                initialState.CorridorDistance,
                fuel,
                maxFuel);
        }

        /// <summary>Simülasyonun statik itici ve yakıt parametreleri. O(1).</summary>
        public ShipFlightSpec Spec => _spec;

        /// <summary>Mekiğin anlık konum, hız, koridor mesafesi ve yakıt durumu. O(1).</summary>
        public ShipFlightState State => _state;

        /// <summary>Durumu belirtilen anlık görüntüye sıfırlar (sahne başlangıcı veya <c>ChronoDrive</c> geri sarma). O(1).</summary>
        public void Reset(ShipFlightState state)
        {
            float maxFuel = state.MaxFuel > 0f ? state.MaxFuel : _state.MaxFuel;
            float fuel = state.MaxFuel > 0f ? state.Fuel : _state.Fuel;

            _state = new ShipFlightState(
                state.Position,
                state.Velocity,
                WrapAngle(state.HeadingRadians),
                state.CorridorDistance,
                fuel,
                maxFuel);
        }

        /// <summary>Azami yakıt kapasitesini günceller (ör. <c>ShipChain.CalculateTotalFuelCapacity</c> değişiminde). O(1), 0 GC.</summary>
        public void SetMaxFuel(float maxFuel, bool refill = false)
        {
            if (maxFuel < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxFuel), maxFuel, "Azami yakıt negatif olamaz.");
            }

            _state.MaxFuel = maxFuel;
            if (refill)
            {
                _state.Fuel = maxFuel;
            }
            else if (_state.Fuel > maxFuel)
            {
                _state.Fuel = maxFuel;
            }
        }

        /// <summary>Yakıt deposunu <paramref name="amount"/> kadar doldurur (<c>MaxFuel</c> ile sınırlı). O(1), 0 GC.</summary>
        public void Refuel(float amount)
        {
            if (amount < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Yakıt miktarı negatif olamaz.");
            }

            _state.Fuel = MathF.Min(_state.MaxFuel, _state.Fuel + amount);
        }

        /// <summary>
        /// Simülasyonu sabit koridor ekseni boyunca <paramref name="deltaTime"/> kadar ilerletir. O(1), 0 GC.
        /// <para>
        /// <paramref name="input"/> içindeki <c>Turn</c> değeri koridor kilitli hareket kuralı gereği yoksayılır.
        /// <paramref name="totalMass"/> pozitif verilirse ivmelenme ve frenleme <c>ReferenceMass / totalMass</c> ile ölçeklenir.
        /// </para>
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> veya <paramref name="totalMass"/> negatifse.</exception>
        public void Step(in ShipFlightInput input, float deltaTime, float totalMass = 0f)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (totalMass < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(totalMass), totalMass, "Toplam kütle negatif olamaz.");
            }

            if (deltaTime == 0f)
            {
                return;
            }

            // 1. Koridor ekseni sabit kalır (360° dönüş kapalı)
            float heading = _state.HeadingRadians;
            float axisX = MathF.Sin(heading);
            float axisZ = MathF.Cos(heading);

            // Mevcut hızın sabit koridor ekseni üzerindeki işaretli bileşeni
            float corridorSpeed = (_state.Velocity.X * axisX) + (_state.Velocity.Z * axisZ);

            // 2. Kütle ölçekleme (ağır Freight vagonları hızlanma ve fren mesafesini artırır)
            float massScale = totalMass > 0f
                ? MathF.Min(1.5f, _spec.ReferenceMass / totalMass)
                : 1f;

            // 3. Gaz / Fren ve yakıt tüketimi
            float fuel = _state.Fuel;
            float accel = 0f;
            bool boostActive = input.Boost && input.Throttle > 0f && fuel > 0f;

            if (input.Throttle > 0f)
            {
                if (fuel > 0f)
                {
                    float burnRate = _spec.FuelBurnPerSecond * input.Throttle * (boostActive ? _spec.BoostFuelMultiplier : 1f);
                    fuel = MathF.Max(0f, fuel - (burnRate * deltaTime));
                    float boostScale = boostActive ? _spec.BoostMultiplier : 1f;
                    accel = input.Throttle * _spec.MainThrust * boostScale * massScale;
                }
            }
            else if (input.Throttle < 0f)
            {
                // Frenleme ve kopan vagona geri kenetlenme manevrası (düşük tüketim veya acil geri itki)
                accel = input.Throttle * _spec.ReverseThrust * massScale;
            }

            corridorSpeed += accel * deltaTime;

            // 4. Kararlı doğrusal sönümleme
            if (_spec.LinearDrag > 0f)
            {
                float damping = 1f / (1f + (_spec.LinearDrag * deltaTime));
                corridorSpeed *= damping;
            }

            // 5. Azami hız sınırı
            float effectiveMaxSpeed = boostActive
                ? _spec.MaxSpeed * _spec.BoostMultiplier
                : _spec.MaxSpeed;

            if (corridorSpeed > effectiveMaxSpeed)
            {
                corridorSpeed = effectiveMaxSpeed;
            }
            else if (corridorSpeed < -_spec.MaxSpeed)
            {
                corridorSpeed = -_spec.MaxSpeed;
            }

            // 6. Konum ve koridor mesafesi entegrasyonu (yalnızca sabit eksen boyunca)
            float vx = axisX * corridorSpeed;
            float vz = axisZ * corridorSpeed;
            float px = _state.Position.X + (vx * deltaTime);
            float pz = _state.Position.Z + (vz * deltaTime);
            float corridorDistance = _state.CorridorDistance + (corridorSpeed * deltaTime);

            _state = new ShipFlightState(
                new FlightVector2(px, pz),
                new FlightVector2(vx, vz),
                heading,
                corridorDistance,
                fuel,
                _state.MaxFuel);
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
