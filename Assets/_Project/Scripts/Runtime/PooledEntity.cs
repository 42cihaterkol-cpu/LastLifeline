using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="SectorPoolManager"/> tarafından yönetilen havuzlanmış mermi, asteroid veya patlama parçası.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <c>Transform</c> yalnızca <c>Awake</c> içinde önbelleklenir; yaşam süresi dolduğunda <c>Destroy</c>
    /// çağrılmaz, 0 GC ile havuza iade edilir.
    /// </para>
    /// </summary>
    public sealed class PooledEntity : MonoBehaviour
    {
        internal int ActiveIndex = -1;

        private Transform _cachedTransform;
        private Vector3 _velocity;
        private float _remainingLifetime;
        private bool _isActive;

        // Yalnızca fırlatılan parçada: dönüş (derece/sn), tam boy ve küçülme süresi
        private bool _isThrown;
        private Vector3 _spin;
        private float _scale;
        private float _shrinkSeconds;

        /// <summary>Varlık şu anda sahnede aktifse <c>true</c>. O(1).</summary>
        public bool IsActive => _isActive;

        private void Awake()
        {
            _cachedTransform = transform;
        }

        /// <summary>Varlığı verilen konum, yönelim, hız ve yaşam süresiyle etkinleştirir. O(1), 0 GC.</summary>
        public void Activate(Vector3 position, Quaternion rotation, Vector3 velocity, float lifetimeSeconds)
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            _cachedTransform.SetPositionAndRotation(position, rotation);
            _velocity = velocity;
            _remainingLifetime = lifetimeSeconds;
            _isActive = true;
            _isThrown = false;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Patlama parçasını fırlatır: <see cref="Activate"/> gibidir; parça ayrıca döner ve ömrünün sonunda küçülerek
        /// kaybolur. O(1), 0 GC.
        /// </summary>
        public void Throw(
            Vector3 position, Quaternion rotation, Vector3 velocity, float lifetimeSeconds, Vector3 spin, float scale, float shrinkShare)
        {
            Activate(position, rotation, velocity, lifetimeSeconds);
            _isThrown = true;
            _spin = spin;
            _scale = scale;
            _shrinkSeconds = lifetimeSeconds * shrinkShare;
            _cachedTransform.localScale = Vector3.one * scale;
        }

        /// <summary>Varlığı devre dışı bırakır (havuza iade sırasında çağrılır). O(1), 0 GC.</summary>
        public void Deactivate()
        {
            _isActive = false;
            _velocity = Vector3.zero;
            _remainingLifetime = 0f;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Varlığı <paramref name="deltaTime"/> kadar ilerletir. Yaşam süresi dolduysa <c>true</c> döner. O(1), 0 GC.
        /// </summary>
        public bool StepLifetimeAndMove(float deltaTime)
        {
            if (!_isActive)
            {
                return false;
            }

            _cachedTransform.position += _velocity * deltaTime;
            _remainingLifetime -= deltaTime;
            if (_isThrown)
            {
                _cachedTransform.Rotate(_spin * deltaTime, Space.World);
                if (_remainingLifetime < _shrinkSeconds)
                {
                    _cachedTransform.localScale = Vector3.one * (_scale * Mathf.Clamp01(_remainingLifetime / _shrinkSeconds));
                }
            }

            return _remainingLifetime <= 0f;
        }
    }
}
