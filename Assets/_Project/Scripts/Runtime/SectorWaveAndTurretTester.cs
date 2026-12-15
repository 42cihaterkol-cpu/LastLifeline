using UnityEngine;
using UnityEngine.InputSystem;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="SectorPoolManager"/> havuzlarını sahnede test etmek için örnek mermi fırlatıcı ve
    /// asteroid dalga üretici bileşeni. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <c>Space</c>: mekiğin önünden havuzdan mermi fırlatır (0 GC).
    /// <c>G</c> veya otomatik dalga sayacı: mekiğin ilerisinden havuzdan asteroid dalgası üretir (0 GC)
    /// ve bağlıysa <see cref="RadioSignalFeed"/> üzerinden <c>Hazard</c> telsiz sinyali yayınlar.
    /// </para>
    /// </summary>
    public sealed class SectorWaveAndTurretTester : MonoBehaviour
    {
        [SerializeField] private SectorPoolManager poolManager;
        [SerializeField] private ShipController shipController;
        [SerializeField] private RadioSignalFeed radioFeed;

        [Header("Projectile Settings")]
        [SerializeField, Min(1f)] private float projectileSpeed = 35f;
        [SerializeField, Min(0.2f)] private float projectileLifetime = 2.5f;
        [SerializeField, Min(0.5f)] private float muzzleOffset = 2f;

        [Header("Asteroid Wave Settings")]
        [SerializeField] private bool autoSpawnWaves = true;
        [SerializeField, Min(1f)] private float waveIntervalSeconds = 5f;
        [SerializeField, Min(1)] private int asteroidsPerWave = 3;
        [SerializeField, Min(5f)] private float waveSpawnAheadDistance = 28f;
        [SerializeField, Min(1f)] private float waveLateralSpread = 10f;
        [SerializeField, Min(1f)] private float asteroidSpeed = 9f;
        [SerializeField, Min(1f)] private float asteroidLifetime = 6f;

        private Transform _shipTransform;
        private float _waveTimer;
        private int _waveCounter;
        private bool _fireRequested;
        private bool _waveRequested;

        private void Awake()
        {
            if (shipController == null)
            {
                shipController = GetComponent<ShipController>();
            }

            _shipTransform = shipController != null ? shipController.transform : transform;
            _waveTimer = waveIntervalSeconds;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.spaceKey.wasPressedThisFrame) _fireRequested = true;
            if (kb.gKey.wasPressedThisFrame) _waveRequested = true;
        }

        private void FixedUpdate()
        {
            if (poolManager == null)
            {
                return;
            }

            if (_fireRequested)
            {
                _fireRequested = false;
                FireProjectile();
            }

            if (autoSpawnWaves)
            {
                _waveTimer -= Time.fixedDeltaTime;
                if (_waveTimer <= 0f)
                {
                    _waveTimer = waveIntervalSeconds;
                    _waveRequested = true;
                }
            }

            if (_waveRequested)
            {
                _waveRequested = false;
                SpawnAsteroidWave();
            }
        }

        /// <summary>Mekiğin burnundan havuzdan mermi fırlatır. O(1), 0 GC.</summary>
        public void FireProjectile()
        {
            Vector3 forward = _shipTransform.forward;
            Vector3 spawnPos = _shipTransform.position + (forward * muzzleOffset);
            poolManager.SpawnProjectile(spawnPos, _shipTransform.rotation, forward * projectileSpeed, projectileLifetime);
        }

        /// <summary>Mekiğin ilerisinden havuzdan asteroid dalgası üretir ve varsa telsiz uyarısı yollar. O(k), 0 GC.</summary>
        public void SpawnAsteroidWave()
        {
            _waveCounter++;
            Vector3 origin = _shipTransform.position;
            Vector3 forward = _shipTransform.forward;
            Vector3 right = _shipTransform.right;
            Vector3 incomingVelocity = -forward * asteroidSpeed;

            for (int i = 0; i < asteroidsPerWave; i++)
            {
                float t = asteroidsPerWave == 1 ? 0f : ((float)i / (asteroidsPerWave - 1)) * 2f - 1f;
                Vector3 spawnPos = origin + (forward * waveSpawnAheadDistance) + (right * (t * waveLateralSpread));
                poolManager.SpawnAsteroid(spawnPos, Quaternion.identity, incomingVelocity, asteroidLifetime);
            }

            if (radioFeed != null)
            {
                radioFeed.PublishSignal(SignalPriority.Hazard, senderSectorId: 1, messageCode: 2000 + _waveCounter);
            }
        }
    }
}
