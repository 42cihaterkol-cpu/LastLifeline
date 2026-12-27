using UnityEngine;
using UnityEngine.InputSystem;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="ShipFlightSimulation"/> yatay koridor çekirdeğini sahnedeki mekik gövdesine bağlayan ince
    /// <c>MonoBehaviour</c> köprüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yatay koridor kuralı: 360° dönüş yoktur; <c>D</c>/<c>W</c>/<c>→</c> gaz (hızlanma),
    /// <c>A</c>/<c>S</c>/<c>←</c> fren/geri kenetlenme itkisi, <c>Shift</c> boost sağlar.
    /// Toplam vagon kütlesi (<c>Freight</c> etkisi) ve yakıt kapasitesi (<c>FuelCryo</c>) bağlı
    /// <see cref="ShipChainController"/> üzerinden okunur.
    /// </para>
    /// </summary>
    public sealed class ShipController : MonoBehaviour
    {
        [SerializeField] private ShipFlightConfig flightConfig;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private bool lockToHorizontalCorridor = true;
        [SerializeField] private float corridorHeadingDegrees = 90f;
        [SerializeField] private float flightPlaneY;

        private Transform _cachedTransform;
        private ShipFlightSimulation _simulation;
        private ShipFlightInput _pendingInput;
        private bool _inputLocked;
        private bool _docked;
        private bool _rewinding;
        private bool _held;

        /// <summary>Kokpitin asset'teki değerleri; bileşenlerin uyanma sırası önemli değildir. O(1), 0 GC.</summary>
        public ModuleSpec HullSpec => flightConfig != null ? flightConfig.ToHullSpec() : ModuleSpec.CreateHull();

        /// <summary>Mekiğin anlık saf C# koridor uçuş durumu. O(1).</summary>
        public ShipFlightState CurrentState => _simulation != null ? _simulation.State : default;

        /// <summary>Arka plandaki saf C# uçuş simülasyonu. O(1).</summary>
        public ShipFlightSimulation Simulation => _simulation;

        /// <summary>Verilen mesafe için mevcut vagon dizilimiyle yakıt ve süre tahmini (boost'suz). O(n), 0 GC.</summary>
        public float EstimateFuel(float distance, out float seconds)
        {
            seconds = 0f;
            if (_simulation == null)
            {
                return 0f;
            }

            ShipFlightSpec spec = _simulation.Spec;
            float totalMass = 0f;
            float thrustMultiplier = 1f;
            float maxSpeedMultiplier = 1f;
            float fuelBurnMultiplier = 1f;

            if (chainController != null && chainController.Chain != null)
            {
                ShipPropulsionBonuses bonuses = chainController.Chain.CalculatePropulsionBonuses();
                totalMass = bonuses.TotalMass;
                thrustMultiplier = 1f + (bonuses.TotalExtraThrust / spec.MainThrust);
                maxSpeedMultiplier = 1f + (bonuses.TotalMaxSpeedBonus / spec.MaxSpeed);
                fuelBurnMultiplier = bonuses.TotalFuelBurnMultiplier;
            }

            return TravelEstimator.Estimate(in spec, distance, totalMass, thrustMultiplier,
                maxSpeedMultiplier, fuelBurnMultiplier, out seconds);
        }

        /// <summary>Mevcut vagon dizilimiyle, Shift'siz ulaşılan sabit hız. O(n), 0 GC.</summary>
        public float EstimateCruiseSpeed()
        {
            if (_simulation == null || chainController == null || chainController.Chain == null)
            {
                return 0f;
            }

            ShipFlightSpec spec = _simulation.Spec;
            ShipPropulsionBonuses bonuses = chainController.Chain.CalculatePropulsionBonuses();
            return TravelEstimator.CruiseSpeed(in spec, bonuses.TotalMass,
                1f + (bonuses.TotalExtraThrust / spec.MainThrust), 1f + (bonuses.TotalMaxSpeedBonus / spec.MaxSpeed));
        }

        /// <summary>Yatay uçuş düzlemi Y yüksekliği. O(1).</summary>
        public float FlightPlaneY => flightPlaneY;

        /// <summary>Shift ile hızlanıyor mu: gaz basılı, yakıt var ve tren serbest. Alevin görüntüsü içindir. O(1), 0 GC.</summary>
        public bool IsBoosting => _pendingInput.Boost && _pendingInput.Throttle > 0f && !CurrentState.IsOutOfFuel
            && !_docked && !_rewinding && !_held;

        /// <summary>Öne doğru hız; geri giderken eksidir. O(1), 0 GC.</summary>
        public float ForwardSpeed
        {
            get
            {
                ShipFlightState state = CurrentState;
                FlightVector2 ahead = state.Forward;
                return (state.Velocity.X * ahead.X) + (state.Velocity.Z * ahead.Z);
            }
        }

        /// <summary>Shift'in azami hıza katkısı. O(1), 0 GC.</summary>
        public float BoostMultiplier => _simulation != null ? _simulation.Spec.BoostMultiplier : 1f;

        /// <summary>Uçuş girdisi kilitliyse (ör. Game Over) <c>true</c>. O(1).</summary>
        public bool IsInputLocked => _inputLocked;

        /// <summary>Uçuş girdisini kilitler veya açar; kilitlendiğinde bekleyen girdi sıfırlanır. O(1), 0 GC.</summary>
        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (locked)
            {
                _pendingInput = default;
            }
        }

        /// <summary>Mekik bir istasyona kenetli mi. O(1), 0 GC.</summary>
        public bool IsDocked => _docked;

        /// <summary>Kenetliyken mekiği durdurur ve uçuş simülasyonunu (rölanti yakıtı dahil) bekletir. O(1), 0 GC.</summary>
        public void SetDocked(bool docked)
        {
            _docked = docked;
            if (docked)
            {
                _pendingInput = default;
                StopShip();
            }
        }

        /// <summary>Yakıt tankeri gelirken treni durdurur ve yerinde tutar. O(1), 0 GC.</summary>
        public void SetHeld(bool held)
        {
            _held = held;
            if (held)
            {
                StopShip();
            }
        }

        /// <summary>Zaman Pusulası geri sararken uçuş adımını bekletir; konumu ve yakıtı kayıt belirler. O(1), 0 GC.</summary>
        public void SetRewinding(bool rewinding) => _rewinding = rewinding;

        private void Awake()
        {
            _cachedTransform = transform;
            if (chainController == null)
            {
                chainController = GetComponent<ShipChainController>();
            }

            ShipFlightSpec spec;
            if (flightConfig != null)
            {
                spec = flightConfig.ToSpec();
            }
            else
            {
                Debug.LogWarning("[ShipController] flightConfig atanmadı; varsayılan itici değerleri kullanılıyor.", this);
                spec = ShipFlightSpec.Default;
            }

            Vector3 startPos = _cachedTransform.position;
            flightPlaneY = startPos.y;
            float headingDeg = lockToHorizontalCorridor ? corridorHeadingDegrees : _cachedTransform.eulerAngles.y;

            var initialState = new ShipFlightState(
                new FlightVector2(startPos.x, startPos.z),
                FlightVector2.Zero,
                headingDeg * Mathf.Deg2Rad,
                corridorDistance: 0f,
                fuel: 100f,
                maxFuel: 100f);

            _simulation = new ShipFlightSimulation(spec, initialState);
        }

        private void Start()
        {
            SyncFuelCapacity(refill: true);
        }

        private void Update()
        {
            if (_inputLocked)
            {
                _pendingInput = default;
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                _pendingInput = default;
                return;
            }

            // Yatay koridor kontrolü: D/W/Right/Up = gaz, A/S/Left/Down = fren/geri; dönüş ekseni kapalıdır
            float throttle = 0f;
            if (kb.dKey.isPressed || kb.wKey.isPressed || kb.rightArrowKey.isPressed || kb.upArrowKey.isPressed)
            {
                throttle += 1f;
            }

            if (kb.aKey.isPressed || kb.sKey.isPressed || kb.leftArrowKey.isPressed || kb.downArrowKey.isPressed)
            {
                throttle -= 1f;
            }

            bool boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            _pendingInput = new ShipFlightInput(throttle, turn: 0f, boost: boost);
        }

        private void FixedUpdate()
        {
            if (_docked || _rewinding || _held)
            {
                return;
            }

            float totalMass = 0f;
            float thrustMultiplier = 1f;
            float maxSpeedMultiplier = 1f;
            float fuelBurnMultiplier = 1f;

            if (chainController != null && chainController.Chain != null)
            {
                ShipPropulsionBonuses bonuses = chainController.Chain.CalculatePropulsionBonuses();
                totalMass = bonuses.TotalMass;
                thrustMultiplier = 1f + (bonuses.TotalExtraThrust / _simulation.Spec.MainThrust);
                maxSpeedMultiplier = 1f + (bonuses.TotalMaxSpeedBonus / _simulation.Spec.MaxSpeed);
                fuelBurnMultiplier = bonuses.TotalFuelBurnMultiplier;
            }

            _simulation.Step(
                in _pendingInput,
                Time.fixedDeltaTime,
                totalMass,
                thrustMultiplier,
                maxSpeedMultiplier,
                fuelBurnMultiplier);
        }

        private void LateUpdate()
        {
            ShipFlightState state = _simulation.State;
            _cachedTransform.position = new Vector3(state.Position.X, flightPlaneY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);
        }

        /// <summary>Bağlı zincirdeki toplam yakıt kapasitesini (<c>Hull</c> + <c>FuelCryo</c>) uçuş simülasyonuna aktarır. O(n), 0 GC.</summary>
        public void SyncFuelCapacity(bool refill = false)
        {
            if (_simulation == null || chainController == null || chainController.Chain == null)
            {
                return;
            }

            float totalFuel = chainController.Chain.CalculateTotalFuelCapacity();
            _simulation.SetMaxFuel(totalFuel, refill);
        }

        /// <summary>Hızı sıfırlar; konum ve yakıt değişmez. O(1), 0 GC.</summary>
        private void StopShip()
        {
            if (_simulation == null)
            {
                return;
            }

            ShipFlightState state = _simulation.State;
            _simulation.Reset(new ShipFlightState(
                state.Position,
                FlightVector2.Zero,
                state.HeadingRadians,
                state.CorridorDistance,
                state.Fuel,
                state.MaxFuel));
        }

        /// <summary>Mekiği belirtilen konum ve koridor yönelimine sıfırlar. O(1).</summary>
        public void ResetFlight(Vector3 worldPosition, float headingDegrees)
        {
            flightPlaneY = worldPosition.y;
            float maxFuel = _simulation.State.MaxFuel;
            _simulation.Reset(new ShipFlightState(
                new FlightVector2(worldPosition.x, worldPosition.z),
                FlightVector2.Zero,
                headingDegrees * Mathf.Deg2Rad,
                corridorDistance: 0f,
                fuel: maxFuel,
                maxFuel: maxFuel));
        }
    }
}
