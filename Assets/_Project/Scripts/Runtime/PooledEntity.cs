using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="SectorPoolManager"/> tarafından yönetilen havuzlanmış mermi veya asteroid varlığı.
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
            gameObject.SetActive(true);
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
            return _remainingLifetime <= 0f;
        }
    }
}
