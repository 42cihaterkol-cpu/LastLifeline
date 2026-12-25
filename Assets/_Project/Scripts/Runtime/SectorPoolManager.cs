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

        [Header("Korsan Mermisi (kırmızı; mermi prefab'ının havuzlanmış kopyası)")]
        [SerializeField, Min(1)] private int raiderShotPrewarm = 8;
        [SerializeField, Min(0.1f)] private float raiderShotScale = 1.6f;
        [Tooltip("Boşsa Ceres istasyonunun kırmızı ışık malzemesi kullanılır.")]
        [SerializeField] private Material raiderShotMaterial;

        [SerializeField] private Transform poolRoot;

        [Header("Tehdit Modelleri (yalnızca görünüm; çarpışma alanı simülasyondadır)")]
        [SerializeField, Min(0.1f)] private float asteroidModelSize = 1.4f;
        [SerializeField, Min(0.1f)] private float raiderModelLength = 2.2f;

        /// <summary><see cref="SetThreatModel"/> için korsan gemisinin sıra numarası; 0..2 asteroitlerdir.</summary>
        public const int RaiderModel = 3;

        private static readonly string[] ThreatModelPaths =
        {
            "Threats/LL_Asteroid_A", "Threats/LL_Asteroid_B", "Threats/LL_Asteroid_C", "Threats/LL_Enemy_Raider",
        };

        private readonly GameObject[] _threatModels = new GameObject[4];
        private bool _hasThreatModels;
        private int _firstModelChild;
        private float _raiderNoseSign = 1f;

        private ObjectPool<PooledEntity> _projectilePool;
        private ObjectPool<PooledEntity> _asteroidPool;

        private ObjectPool<PooledEntity> _raiderShotPool;
        private PooledEntity[] _activeRaiderShots;
        private int _activeRaiderShotCount;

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

                if (raiderShotMaterial == null)
                {
                    raiderShotMaterial = Resources.Load<Material>("Stations/Ceres/Ceres_Station_RedGlow");
                }

                _activeRaiderShots = new PooledEntity[raiderShotPrewarm * 2];
                _raiderShotPool = new ObjectPool<PooledEntity>(
                    factory: CreateRaiderShot,
                    onReturn: OnEntityReturned,
                    initialCapacity: raiderShotPrewarm,
                    maxSize: raiderShotPrewarm * 2,
                    onDiscard: OnEntityDiscarded);
                _raiderShotPool.Prewarm(raiderShotPrewarm);
            }

            LoadThreatModels();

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
            TickActiveArray(_activeRaiderShots, ref _activeRaiderShotCount, _raiderShotPool, dt);
            TickActiveArray(_activeAsteroids, ref _activeAsteroidCount, _asteroidPool, dt);
        }

        private void OnDestroy()
        {
            _projectilePool?.Clear();
            _raiderShotPool?.Clear();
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

        /// <summary>Havuzdan kırmızı bir korsan mermisi çeker ve fırlatır. Ön-ısıtma dahilinde O(1), 0 GC.</summary>
        public void SpawnRaiderShot(Vector3 position, Quaternion rotation, Vector3 velocity, float lifetimeSeconds)
        {
            if (_raiderShotPool == null)
            {
                return;
            }

            PooledEntity entity = _raiderShotPool.Rent();
            entity.Activate(position, rotation, velocity, lifetimeSeconds);
            TrackActive(ref _activeRaiderShots, ref _activeRaiderShotCount, entity);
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

        private PooledEntity CreateRaiderShot()
        {
            PooledEntity instance = CreateProjectile();
            instance.transform.localScale *= raiderShotScale;
            if (raiderShotMaterial != null)
            {
                foreach (Renderer shotRenderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    shotRenderer.sharedMaterial = raiderShotMaterial;
                }
            }

            return instance;
        }

        private PooledEntity CreateAsteroid()
        {
            PooledEntity instance = Instantiate(asteroidPrefab, poolRoot);
            AttachThreatModels(instance.transform);
            instance.Deactivate();
            return instance;
        }

        /// <summary>Görünen korsan modelinin burnunu uçuş yönüne çevirir. O(1), 0 GC.</summary>
        public void AimRaiderModel(PooledEntity entity, Vector3 heading)
        {
            if (_hasThreatModels && entity != null && heading.sqrMagnitude > 1e-4f)
            {
                entity.transform.GetChild(_firstModelChild + RaiderModel).localRotation =
                    Quaternion.FromToRotation(Vector3.right * _raiderNoseSign, heading.normalized);
            }
        }

        /// <summary>
        /// Havuzdaki tehdidin görünen modelini seçer ve çevirir. <paramref name="heading"/> korsanın gittiği yöndür;
        /// asteroitlerde yalnızca Y açısı <paramref name="yawDegrees"/> kullanılır. O(1), 0 GC.
        /// </summary>
        public void SetThreatModel(PooledEntity entity, int model, Vector3 heading, float yawDegrees)
        {
            if (!_hasThreatModels || entity == null)
            {
                return;
            }

            Transform root = entity.transform;
            for (int i = 0; i < ThreatModelPaths.Length; i++)
            {
                Transform holder = root.GetChild(_firstModelChild + i);
                bool selected = i == model;
                holder.gameObject.SetActive(selected);
                if (!selected)
                {
                    continue;
                }

                holder.localRotation = i == RaiderModel && heading.sqrMagnitude > 1e-4f
                    ? Quaternion.FromToRotation(Vector3.right * _raiderNoseSign, heading.normalized)
                    : Quaternion.Euler(0f, yawDegrees, 0f);
            }
        }

        private void LoadThreatModels()
        {
            _hasThreatModels = true;
            for (int i = 0; i < ThreatModelPaths.Length; i++)
            {
                _threatModels[i] = Resources.Load<GameObject>(ThreatModelPaths[i]);
                if (_threatModels[i] == null)
                {
                    Debug.LogWarning("[SectorPoolManager] Tehdit modeli bulunamadı: " + ThreatModelPaths[i], this);
                    _hasThreatModels = false;
                }
            }
        }

        /// <summary>Dört modeli varlığa bir kez ekler, boyutlandırıp ortalar ve eski küreyi gizler. Yalnızca havuz kurulurken çağrılır.</summary>
        private void AttachThreatModels(Transform root)
        {
            if (!_hasThreatModels)
            {
                return;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                root.GetChild(i).gameObject.SetActive(false);
            }

            if (root.TryGetComponent(out MeshRenderer ownRenderer))
            {
                ownRenderer.enabled = false;
            }

            _firstModelChild = root.childCount;
            for (int i = 0; i < ThreatModelPaths.Length; i++)
            {
                Transform holder = new GameObject("ThreatModel").transform;
                holder.SetParent(root, worldPositionStays: false);
                Transform model = Instantiate(_threatModels[i], holder).transform;

                Vector3 min = Vector3.positiveInfinity;
                Vector3 max = Vector3.negativeInfinity;
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    Bounds bounds = filter.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var sign = new Vector3(
                            (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                        Vector3 point = holder.InverseTransformPoint(
                            filter.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)));
                        min = Vector3.Min(min, point);
                        max = Vector3.Max(max, point);
                    }
                }

                Vector3 size = max - min;
                Vector3 center = (min + max) * 0.5f;
                float longest = Mathf.Max(0.001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                model.localPosition -= center;
                holder.localScale = Vector3.one * ((i == RaiderModel ? raiderModelLength : asteroidModelSize) / longest);

                if (i == RaiderModel)
                {
                    // Burun, model başlangıç noktasından daha uzağa uzanan uçtur (modelde +X, içe aktarma çevirebilir)
                    _raiderNoseSign = center.x >= 0f ? 1f : -1f;
                }

                holder.gameObject.SetActive(false);
            }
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
