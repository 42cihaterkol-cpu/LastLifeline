using System;
using UnityEngine;
using Game.Collections;

namespace Game.Runtime
{
    /// <summary>
    /// Mermi ve asteroid nesneleri için <see cref="ObjectPool{T}"/> (<c>ArrayStack&lt;T&gt;</c> tabanlı)
    /// Zero-GC havuz yöneticisi. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Tüm nesneler <c>Awake</c> içinde önceden ısıtılır (<c>Prewarm</c>); oyun döngüsünde
    /// <c>Instantiate</c>/<c>Destroy</c> çağrılmaz ve aktif varlıklar tek bir <c>FixedUpdate</c> döngüsünde ilerletilir.
    /// </para>
    /// </summary>
    public sealed class SectorPoolManager : MonoBehaviour
    {
        [SerializeField] private PooledEntity projectilePrefab;
        [SerializeField, Min(1)] private int projectilePrewarm = 32;
        [SerializeField, Min(1)] private int projectileMaxPool = 64;

        [SerializeField] private PooledEntity asteroidPrefab;
        [SerializeField, Min(1)] private int asteroidPrewarm = 24;
        [SerializeField, Min(1)] private int asteroidMaxPool = 48;

        [SerializeField] private Transform poolRoot;

        private ObjectPool<PooledEntity> _projectilePool;
        private ObjectPool<PooledEntity> _asteroidPool;

        private PooledEntity[] _activeProjectiles;
        private int _activeProjectileCount;

        private PooledEntity[] _activeAsteroids;
        private int _activeAsteroidCount;

        public int ActiveProjectileCount => _activeProjectileCount;
        public int AvailableProjectileCount => _projectilePool != null ? _projectilePool.AvailableCount : 0;
        public int ActiveAsteroidCount => _activeAsteroidCount;
        public int AvailableAsteroidCount => _asteroidPool != null ? _asteroidPool.AvailableCount : 0;

        private void Awake()
        {
            if (poolRoot == null)
            {
                poolRoot = transform;
            }

            _activeProjectiles = new PooledEntity[projectileMaxPool];
            _activeAsteroids = new PooledEntity[asteroidMaxPool];

            if (projectilePrefab != null)
            {
                _projectilePool = new ObjectPool<PooledEntity>(
                    factory: CreateProjectile,
                    onReturn: OnEntityReturned,
                    initialCapacity: projectilePrewarm,
                    maxSize: projectileMaxPool,
                    onDiscard: OnEntityDiscarded);
                _projectilePool.Prewarm(projectilePrewarm);
            }

            if (asteroidPrefab != null)
            {
                _asteroidPool = new ObjectPool<PooledEntity>(
                    factory: CreateAsteroid,
                    onReturn: OnEntityReturned,
                    initialCapacity: asteroidPrewarm,
                    maxSize: asteroidMaxPool,
                    onDiscard: OnEntityDiscarded);
                _asteroidPool.Prewarm(asteroidPrewarm);
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            TickActiveArray(_activeProjectiles, ref _activeProjectileCount, _projectilePool, dt);
            TickActiveArray(_activeAsteroids, ref _activeAsteroidCount, _asteroidPool, dt);
        }

        private void OnDestroy()
        {
            _projectilePool?.Clear();
            _asteroidPool?.Clear();
        }

        /// <summary>Havuzdan bir mermi çeker ve fırlatır. Ön-ısıtma dahilinde O(1), 0 GC.</summary>
        public PooledEntity SpawnProjectile(Vector3 position, Quaternion rotation, Vector3 velocity, float lifetimeSeconds)
        {
            if (_projectilePool == null)
            {
                return null;
            }

            PooledEntity entity = _projectilePool.Rent();
            entity.Activate(position, rotation, velocity, lifetimeSeconds);
            TrackActive(ref _activeProjectiles, ref _activeProjectileCount, entity);
            return entity;
        }

        /// <summary>Havuzdan bir asteroid çeker ve sektöre bırakır. Ön-ısıtma dahilinde O(1), 0 GC.</summary>
        public PooledEntity SpawnAsteroid(Vector3 position, Quaternion rotation, Vector3 velocity, float lifetimeSeconds)
        {
            if (_asteroidPool == null)
            {
                return null;
            }

            PooledEntity entity = _asteroidPool.Rent();
            entity.Activate(position, rotation, velocity, lifetimeSeconds);
            TrackActive(ref _activeAsteroids, ref _activeAsteroidCount, entity);
            return entity;
        }

        /// <summary>Aktif bir mermiyi erken iade eder (örn. çarpışma sonrası). O(1), 0 GC.</summary>
        public void ReturnProjectile(PooledEntity entity)
        {
            if (entity == null || _projectilePool == null)
            {
                return;
            }

            UntrackActive(_activeProjectiles, ref _activeProjectileCount, entity);
            _projectilePool.Return(entity);
        }

        /// <summary>Aktif bir asteroidi erken iade eder. O(1), 0 GC.</summary>
        public void ReturnAsteroid(PooledEntity entity)
        {
            if (entity == null || _asteroidPool == null)
            {
                return;
            }

            UntrackActive(_activeAsteroids, ref _activeAsteroidCount, entity);
            _asteroidPool.Return(entity);
        }

        private PooledEntity CreateProjectile()
        {
            PooledEntity instance = Instantiate(projectilePrefab, poolRoot);
            instance.Deactivate();
            return instance;
        }

        private PooledEntity CreateAsteroid()
        {
            PooledEntity instance = Instantiate(asteroidPrefab, poolRoot);
            instance.Deactivate();
            return instance;
        }

        private static void OnEntityReturned(PooledEntity entity)
        {
            entity.Deactivate();
        }

        private static void OnEntityDiscarded(PooledEntity entity)
        {
            if (entity != null)
            {
                Destroy(entity.gameObject);
            }
        }

        private static void TrackActive(ref PooledEntity[] array, ref int count, PooledEntity entity)
        {
            if (count == array.Length)
            {
                Array.Resize(ref array, array.Length * 2);
            }

            entity.ActiveIndex = count;
            array[count] = entity;
            count++;
        }

        private static void UntrackActive(PooledEntity[] array, ref int count, PooledEntity entity)
        {
            int idx = entity.ActiveIndex;
            if (idx < 0 || idx >= count || !ReferenceEquals(array[idx], entity))
            {
                return;
            }

            int last = count - 1;
            if (idx != last)
            {
                PooledEntity moved = array[last];
                array[idx] = moved;
                moved.ActiveIndex = idx;
            }

            array[last] = null;
            count--;
            entity.ActiveIndex = -1;
        }

        private static void TickActiveArray(PooledEntity[] array, ref int count, ObjectPool<PooledEntity> pool, float dt)
        {
            if (pool == null || count == 0)
            {
                return;
            }

            for (int i = count - 1; i >= 0; i--)
            {
                PooledEntity entity = array[i];
                if (entity.StepLifetimeAndMove(dt))
                {
                    UntrackActive(array, ref count, entity);
                    pool.Return(entity);
                }
            }
        }
    }
}
