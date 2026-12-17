using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// İzometrik kamerayı yatay koridor ekseni (<c>X</c>) boyunca ana kokpite (<c>Hull / Head</c>) kilitleyen
    /// Zero-GC kamera takip bileşeni. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <see cref="DefaultExecutionOrder"/> (<c>200</c>) ile <see cref="ShipController"/> ve
    /// <see cref="ShipChainController"/> güncellemelerinden sonra <c>LateUpdate</c> içinde çalışır.
    /// Başlangıçtaki <c>Y</c>, <c>Z</c>, rotasyon ve isteğe bağlı olarak <c>X</c> kadraj farkını korur;
    /// böylece <see cref="CorridorDefenseController"/> asimetrik <c>+Z/-Z</c> ekran dışı sınırları bozulmaz.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class CorridorCameraFollow : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private ShipController shipController;

        [Header("Framing & Follow")]
        [SerializeField] private bool preserveInitialOffset = true;
        [SerializeField] private bool hardLock = true;
        [SerializeField, Min(0.1f)] private float followSharpness = 10f;
        [SerializeField, Min(0f)] private float maxLookAheadX = 0f;
        [SerializeField, Min(0.1f)] private float lookAheadSpeedReference = 20f;

        private float _initialOffsetX;
        private float _fixedY;
        private float _fixedZ;
        private bool _initialized;

        private void Awake()
        {
            Vector3 pos = transform.position;
            _fixedY = pos.y;
            _fixedZ = pos.z;
            ResolveTargetOnce();
        }

        private void Start()
        {
            if (target == null)
            {
                ResolveTargetOnce();
            }

            InitializeOffsetIfReady();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            if (!_initialized)
            {
                InitializeOffsetIfReady();
            }

            float lookAheadX = 0f;
            if (maxLookAheadX > 0f && shipController != null)
            {
                float speedNorm = Mathf.Clamp(shipController.CurrentState.Speed / lookAheadSpeedReference, -1f, 1f);
                lookAheadX = speedNorm * maxLookAheadX;
            }

            float desiredX = target.position.x + _initialOffsetX + lookAheadX;
            float nextX = hardLock
                ? desiredX
                : Mathf.Lerp(transform.position.x, desiredX, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));

            transform.position = new Vector3(nextX, _fixedY, _fixedZ);
        }

        private void ResolveTargetOnce()
        {
            if (shipController == null && target != null)
            {
                shipController = target.GetComponent<ShipController>();
            }

            if (chainController == null)
            {
                if (target != null)
                {
                    chainController = target.GetComponent<ShipChainController>();
                }
                else if (shipController != null)
                {
                    chainController = shipController.GetComponent<ShipChainController>();
                }
                else
                {
                    chainController = FindAnyObjectByType<ShipChainController>();
                }
            }

            if (shipController == null)
            {
                shipController = chainController != null
                    ? chainController.GetComponent<ShipController>()
                    : FindAnyObjectByType<ShipController>();
            }

            if (target == null)
            {
                if (shipController != null)
                {
                    target = shipController.transform;
                }
                else if (chainController != null)
                {
                    target = chainController.transform;
                }
            }
        }

        private void InitializeOffsetIfReady()
        {
            if (target == null || _initialized)
            {
                return;
            }

            _initialOffsetX = preserveInitialOffset ? (transform.position.x - target.position.x) : 0f;
            _initialized = true;
        }
    }
}
