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

        [Header("Train Zoom")]
        [Tooltip("Başlangıç uzunluğundaki (kokpit + 3 vagon) trenin ekran genişliğinde kapladığı oran.")]
        [SerializeField, Range(0.2f, 0.8f)] private float shortTrainScreenFill = 0.4f;
        [Tooltip("En uzun trende bile aşılmayacak ekran genişliği oranı.")]
        [SerializeField, Range(0.5f, 0.95f)] private float maxTrainScreenFill = 0.85f;
        [SerializeField, Min(0.1f)] private float zoomSharpness = 3f;

        [Header("Station")]
        [Tooltip("İstasyon modellerinin büyütme katsayısı (oyun başlarken uygulanır).")]
        [SerializeField, Range(1f, 4f)] private float stationScale = 2.5f;

        // Kenetliyken ekranın üst/alt ve yan kenarlarında bırakılan pay
        private const float DockedVerticalFill = 0.68f;
        private const float DockedHorizontalFill = 0.92f;

        private const float ShortTrainLength = 9.6f;
        private const float ModuleLength = 2.1f;
        private const float WidthPerExtraMetre = 1.2f;

        private Camera _camera;
        private float _distance;
        private Vector3 _aimOffset;
        private bool _hasStation;
        private Vector3 _stationMin;
        private Vector3 _stationMax;
        private float _aimZ;
        private bool _framed;
        private float _initialOffsetX;
        private float _fixedY;
        private float _fixedZ;
        private bool _initialized;
        private Vector2 _shake;

        /// <summary>İstasyon modellerinin büyütme katsayısı.</summary>
        public float StationScale => stationScale;

        /// <summary>Kenetliyken kadraja alınacak istasyonun dünya sınırları. O(1), 0 GC.</summary>
        public void SetStation(Vector3 min, Vector3 max)
        {
            _stationMin = min;
            _stationMax = max;
            _hasStation = true;
        }

        /// <summary>İstasyonu kadrajdan çıkarır. O(1).</summary>
        public void ClearStation() => _hasStation = false;

        /// <summary>Kamerayı bu kare için sağa ve yukarı kaydırır (m); fırtına titreşimi verir. O(1), 0 GC.</summary>
        public void SetShake(float right, float up) => _shake = new Vector2(right, up);

        private void Awake()
        {
            Vector3 pos = transform.position;
            _fixedY = pos.y;
            _fixedZ = pos.z;
            _camera = GetComponent<Camera>();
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

            if (_camera == null || _camera.orthographic || chainController == null || chainController.Chain == null)
            {
                transform.position = new Vector3(nextX, _fixedY, _fixedZ) + ShakeOffset();
                return;
            }

            FrameTrain(desiredX);
        }

        private Vector3 ShakeOffset() => (transform.right * _shake.x) + (transform.up * _shake.y);

        /// <summary>
        /// Kamerayı açısını değiştirmeden bakış ekseni boyunca yaklaştırır veya uzaklaştırır. Seferde bağlı tren
        /// ortalanır; kenetliyken tren ve istasyon birlikte kadraja alınır. Kopan parçalar hesaba katılmaz. O(n), 0 GC.
        /// </summary>
        private void FrameTrain(float followX)
        {
            float hullX = target.position.x;
            float minX = hullX;
            float maxX = hullX;
            for (var node = chainController.Chain.Attached.Head; node != null; node = node.Next)
            {
                float x = node.Value.Position.X;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
            }

            float tanVertical = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanHorizontal = tanVertical * _camera.aspect;
            Vector3 aim;
            float distance;

            if (_hasStation && shipController != null && shipController.IsDocked)
            {
                float left = Mathf.Min(minX - (ModuleLength * 0.5f), _stationMin.x);
                float right = Mathf.Max(maxX + (ModuleLength * 0.5f), _stationMax.x);
                float shipY = target.position.y;

                // Kameranın yukarı yönünde tren ile istasyonun en uzak köşesinin orta noktası
                Vector3 up = transform.up;
                float top = (up.y * (_stationMax.y - shipY)) + (up.z * (_stationMax.z - _aimZ));
                float bottom = -ModuleLength;
                float middle = (top + bottom) * 0.5f;
                aim = new Vector3((left + right) * 0.5f, shipY, _aimZ + (middle / Mathf.Max(0.1f, up.z)));

                distance = Mathf.Max(
                    FitDistance(new Vector3(left, shipY, _aimZ - ModuleLength), aim, tanHorizontal, tanVertical),
                    FitDistance(new Vector3(right, shipY, _aimZ - ModuleLength), aim, tanHorizontal, tanVertical));
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? _stationMin.x : _stationMax.x,
                        (corner & 2) == 0 ? _stationMin.y : _stationMax.y,
                        (corner & 4) == 0 ? _stationMin.z : _stationMax.z);
                    distance = Mathf.Max(distance, FitDistance(point, aim, tanHorizontal, tanVertical));
                }
            }
            else
            {
                float length = maxX - minX + ModuleLength;
                float width = (ShortTrainLength / shortTrainScreenFill)
                    + (Mathf.Max(0f, length - ShortTrainLength) * WidthPerExtraMetre);
                width = Mathf.Max(width, length / maxTrainScreenFill);
                distance = width / (2f * tanHorizontal);
                aim = new Vector3(followX + ((minX + maxX) * 0.5f) - hullX, target.position.y, _aimZ);
            }

            // X takibi anında, yakınlaşma ve kadraj kayması yumuşak
            var offset = new Vector3(aim.x - followX, aim.y - target.position.y, aim.z - _aimZ);
            float blend = _framed ? 1f - Mathf.Exp(-zoomSharpness * Time.deltaTime) : 1f;
            _distance = Mathf.Lerp(_distance, distance, blend);
            _aimOffset = Vector3.Lerp(_aimOffset, offset, blend);
            _framed = true;

            var smoothed = new Vector3(followX, target.position.y, _aimZ) + _aimOffset;
            transform.position = smoothed - (transform.forward * _distance) + ShakeOffset();
        }

        /// <summary>Noktanın, kenar payları içinde görünmesi için gereken kamera uzaklığı. O(1), 0 GC.</summary>
        private float FitDistance(Vector3 point, Vector3 aim, float tanHorizontal, float tanVertical)
        {
            Vector3 relative = point - aim;
            float depth = Vector3.Dot(relative, transform.forward);
            float side = Mathf.Abs(Vector3.Dot(relative, transform.right)) / (tanHorizontal * DockedHorizontalFill);
            float height = Mathf.Abs(Vector3.Dot(relative, transform.up)) / (tanVertical * DockedVerticalFill);
            return Mathf.Max(side, height) - depth;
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
            _aimZ = target.position.z;
            _initialized = true;
        }
    }
}
