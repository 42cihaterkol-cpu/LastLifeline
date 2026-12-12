using UnityEngine;
using UnityEngine.InputSystem;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="ShipFlightSimulation"/> çekirdeğini sahnedeki mekik objesine bağlayan ince <c>MonoBehaviour</c> köprüsü.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Yaşam döngüsü: <c>Awake</c> (referans önbellekleme + simülasyon kurulumu) →
    /// <c>Update</c> (girdi okuma) → <c>FixedUpdate</c> (50 Hz simülasyon adımı) →
    /// <c>LateUpdate</c> (görsel transform senkronizasyonu).
    /// </para>
    /// </summary>
    public sealed class ShipController : MonoBehaviour
    {
        [SerializeField] private ShipFlightConfig flightConfig;
        [SerializeField] private float flightPlaneY;

        private Transform _cachedTransform;
        private ShipFlightSimulation _simulation;
        private ShipFlightInput _pendingInput;

        /// <summary>Mekiğin anlık saf C# uçuş durumu (kamera ve takip eden modüller için). O(1).</summary>
        public ShipFlightState CurrentState => _simulation != null ? _simulation.State : default;

        private void Awake()
        {
            _cachedTransform = transform;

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
            float startHeadingRad = _cachedTransform.eulerAngles.y * Mathf.Deg2Rad;

            var initialState = new ShipFlightState(
                new FlightVector2(startPos.x, startPos.z),
                FlightVector2.Zero,
                startHeadingRad);

            _simulation = new ShipFlightSimulation(spec, initialState);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                _pendingInput = default;
                return;
            }

            float throttle = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;

            float turn = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turn += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turn -= 1f;

            bool boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            _pendingInput = new ShipFlightInput(throttle, turn, boost);
        }

        private void FixedUpdate()
        {
            _simulation.Step(in _pendingInput, Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            ShipFlightState state = _simulation.State;
            _cachedTransform.position = new Vector3(state.Position.X, flightPlaneY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);
        }

        /// <summary>Mekiği belirtilen konum ve yönelime sıfırlar. O(1).</summary>
        public void ResetFlight(Vector3 worldPosition, float headingDegrees)
        {
            flightPlaneY = worldPosition.y;
            _simulation.Reset(new ShipFlightState(
                new FlightVector2(worldPosition.x, worldPosition.z),
                FlightVector2.Zero,
                headingDegrees * Mathf.Deg2Rad));
        }
    }
}
