using System;
using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Patlamada saçılan parçaların türü.</summary>
    public enum DebrisKind
    {
        Rock = 0,
        Metal = 1,
    }

    /// <summary>
    /// Mermi, patlama parçası ve asteroid nesneleri için <see cref="ObjectPool{T}"/> (<c>ArrayStack&lt;T&gt;</c> tabanlı)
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

        [Header("Mermi Görünümü (taret turkuaz, korsan kırmızı)")]
        [SerializeField, Min(0.1f)] private float turretShotLength = 1.1f;
        [SerializeField, Min(1)] private int raiderShotPrewarm = 8;
        [SerializeField, Min(0.1f)] private float raiderShotLength = 1.1f;

        [Header("Patlama Parçaları (yalnızca görünüm)")]
        [Tooltip("Aynı anda uçabilecek en çok parça; hepsi oyun açılırken hazırlanır, fazlası çizilmez.")]
        [SerializeField, Min(6)] private int debrisPoolSize = 96;
        [Tooltip("Aynı anda görünebilecek en çok patlama ışığı; hepsi oyun açılırken hazırlanır, fazlası çizilmez.")]
        [SerializeField, Min(1)] private int blastPoolSize = 16;

        [SerializeField] private Transform poolRoot;

        [Header("Tehdit Modelleri (yalnızca görünüm; çarpışma alanı simülasyondadır)")]
        [SerializeField, Min(0.1f)] private float asteroidModelSize = 1.4f;
        [SerializeField, Min(0.1f)] private float raiderModelLength = 2.2f;
        [Tooltip("Hızlı avcı ince olduğu için uzaktan seçilsin diye daha uzundur.")]
        [SerializeField, Min(0.1f)] private float hunterModelLength = 2.9f;

        /// <summary><see cref="SetThreatModel"/> için model sıraları; 0..2 asteroitlerdir.</summary>
        public const int HeavyModel = 3;
        public const int HunterModel = 4;

        private static readonly string[] ThreatModelPaths =
        {
            "Threats/LL_Asteroid_A", "Threats/LL_Asteroid_B", "Threats/LL_Asteroid_C", "Threats/LL_Enemy_Raider",
            "Threats/LL_Enemy_Hunter",
        };

        // Sırası DebrisKind değeridir
        private static readonly string[] DebrisPaths = { "Threats/LL_Asteroid_Chunks", "Threats/LL_Raider_Debris" };

        private readonly GameObject[] _threatModels = new GameObject[5];
        private bool _hasThreatModels;
        private int _firstModelChild;
        private readonly bool[] _noseIsBackward = new bool[5];

        private struct DebrisModel
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        // Parça havuzunun görünüm bileşenleri; varlıkla aynı sırada durur
        private sealed class DebrisView
        {
            public PooledEntity Entity;
            public Transform Model;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }

        private readonly DebrisModel[][] _debrisModels = new DebrisModel[2][];
        private ArrayStack<DebrisView> _freeDebris;
        private DebrisView[] _activeDebris;
        private int _activeDebrisCount;
        private BlastPool _blasts;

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
        public int ActiveDebrisCount => _activeDebrisCount;
        public int DebrisPoolSize => debrisPoolSize;
        public int ActiveBlastCount => _blasts != null ? _blasts.ActiveCount : 0;
        public int BlastPoolSize => blastPoolSize;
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
            PrepareDebris();
            _blasts = new BlastPool(poolRoot, blastPoolSize);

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
            TickDebris(dt);
        }

        // Kısa görüntü, ekran hızında akmalı; duraklatmada deltaTime 0'dır
        private void Update() => _blasts.Tick(Time.deltaTime);

        private void OnDestroy()
        {
            _blasts?.Dispose();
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

        /// <summary>
        /// Patlama: hazır parçaları çepeçevre saçar. Havuz boşsa kalan parçalar çizilmez; uçuşta yeni nesne üretilmez.
        /// O(parça), 0 GC.
        /// </summary>
        /// <param name="kind">Taş veya metal.</param>
        /// <param name="center">Patlamanın yeri.</param>
        /// <param name="drift">Bütün parçalara eklenen hız.</param>
        /// <param name="settings">Parça sayısı, hızı, dönüşü ve ömrü.</param>
        /// <param name="seed">Dağılımın tohumu.</param>
        public void SpawnDebris(DebrisKind kind, Vector3 center, Vector3 drift, in DebrisSettings settings, uint seed)
        {
            DebrisModel[] models = _debrisModels[(int)kind];
            if (models == null || models.Length == 0)
            {
                return;
            }

            for (int i = 0; i < settings.Pieces && _freeDebris.Count > 0; i++)
            {
                DebrisPiece piece = DebrisPattern.Create(i, seed, in settings);
                ref readonly DebrisModel model = ref models[i % models.Length];
                DebrisView view = _freeDebris.Pop();
                view.Filter.sharedMesh = model.Mesh;
                view.Renderer.sharedMaterials = model.Materials;
                view.Model.localRotation = model.Rotation;
                view.Model.localScale = model.Scale;

                var direction = new Vector3(piece.DirectionX, 0f, piece.DirectionZ);
                Vector3 velocity = drift + (direction * piece.Speed) + new Vector3(0f, piece.Lift, 0f);
                var spin = new Vector3(piece.SpinX, piece.SpinY, piece.SpinZ);
                view.Entity.Throw(center + (direction * settings.StartRadius), Quaternion.Euler(spin), velocity, piece.Lifetime,
                    spin, settings.Scale, settings.ShrinkShare);
                _activeDebris[_activeDebrisCount++] = view;
            }
        }

        /// <summary>
        /// Patlama ışığını gösterir: parlama, genişleyen halka, kıvılcım ve duman. Parçaları <see cref="SpawnDebris"/> saçar.
        /// Havuz boşsa çizilmez. O(1), 0 GC.
        /// </summary>
        /// <param name="kind">Renk.</param>
        /// <param name="center">Patlamanın yeri.</param>
        /// <param name="drift">Patlamanın kayma hızı.</param>
        /// <param name="settings">Boy, süre ve kıvılcım sayısı.</param>
        /// <param name="seed">Kıvılcımların yönünü değiştiren tohum.</param>
        public void SpawnBlast(BlastKind kind, Vector3 center, Vector3 drift, in BlastSettings settings, uint seed)
            => _blasts?.Spawn(kind, center, drift, in settings, (seed * 137u) % 360u);

        private void TickDebris(float dt)
        {
            for (int i = _activeDebrisCount - 1; i >= 0; i--)
            {
                DebrisView view = _activeDebris[i];
                if (view.Entity.StepLifetimeAndMove(dt))
                {
                    view.Entity.Deactivate();
                    _activeDebris[i] = _activeDebris[--_activeDebrisCount];
                    _activeDebris[_activeDebrisCount] = null;
                    _freeDebris.Push(view);
                }
            }
        }

        /// <summary>Parça modellerini okur ve bütün parça nesnelerini hazırlar. Yalnızca <c>Awake</c>. O(havuz).</summary>
        private void PrepareDebris()
        {
            for (int kind = 0; kind < DebrisPaths.Length; kind++)
            {
                var prefab = Resources.Load<GameObject>(DebrisPaths[kind]);
                if (prefab == null)
                {
                    Debug.LogWarning("[SectorPoolManager] Parça modeli bulunamadı: " + DebrisPaths[kind], this);
                    continue;
                }

                MeshFilter[] parts = prefab.GetComponentsInChildren<MeshFilter>(true);
                var models = new DebrisModel[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    models[i] = new DebrisModel
                    {
                        Mesh = parts[i].sharedMesh,
                        Materials = parts[i].GetComponent<MeshRenderer>().sharedMaterials,
                        Rotation = parts[i].transform.rotation,
                        Scale = parts[i].transform.lossyScale,
                    };
                }

                _debrisModels[kind] = models;
            }

            _freeDebris = new ArrayStack<DebrisView>(debrisPoolSize);
            _activeDebris = new DebrisView[debrisPoolSize];
            for (int i = 0; i < debrisPoolSize; i++)
            {
                var root = new GameObject("Debris");
                root.transform.SetParent(poolRoot, worldPositionStays: false);
                var model = new GameObject("Piece");
                model.transform.SetParent(root.transform, worldPositionStays: false);
                var view = new DebrisView
                {
                    Entity = root.AddComponent<PooledEntity>(),
                    Model = model.transform,
                    Filter = model.AddComponent<MeshFilter>(),
                    Renderer = model.AddComponent<MeshRenderer>(),
                };
                view.Entity.Deactivate();
                _freeDebris.Push(view);
            }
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
            return CreateShot("Threats/LL_Shot_Turret", "Threats/LL_Shot_Teal", turretShotLength);
        }

        private PooledEntity CreateRaiderShot()
        {
            return CreateShot("Threats/LL_Shot_Raider", "Threats/LL_Shot_Red", raiderShotLength);
        }

        /// <summary>
        /// Mermi prefab'ının kutusunu gizleyip yerine modeli koyar; model eksikse kutu kalır. Yalnızca havuz kurulurken çağrılır.
        /// </summary>
        private PooledEntity CreateShot(string modelPath, string materialPath, float length)
        {
            PooledEntity instance = Instantiate(projectilePrefab, poolRoot);
            var prefab = Resources.Load<GameObject>(modelPath);
            if (prefab != null)
            {
                foreach (Renderer box in instance.GetComponentsInChildren<Renderer>(true))
                {
                    box.enabled = false;
                }

                // Merminin kuyruğu, başından uzundur; mermi kendi ileri (Z) yönünde uçar
                Transform holder = AttachModel(instance.transform, prefab, length, out float centerX);
                holder.localRotation = Quaternion.Euler(0f, centerX > 0f ? 90f : -90f, 0f);
                var material = Resources.Load<Material>(materialPath);
                foreach (Renderer part in holder.GetComponentsInChildren<Renderer>(true))
                {
                    part.sharedMaterial = material != null ? material : part.sharedMaterial;
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            instance.Deactivate();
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
        public void AimRaiderModel(PooledEntity entity, int model, Vector3 heading)
        {
            if (_hasThreatModels && entity != null && heading.sqrMagnitude > 1e-4f)
            {
                entity.transform.GetChild(_firstModelChild + model).localRotation = RaiderRotation(heading, _noseIsBackward[model]);
            }
        }

        /// <summary>
        /// Burnu düzlemde <paramref name="heading"/> yönüne bakan dönüş. Yalnızca Y ekseninde döner; gemi hiçbir yönde ters
        /// dönmez veya yatmaz. O(1), 0 GC.
        /// </summary>
        /// <param name="heading">Gidiş yönü; yüksekliği yok sayılır.</param>
        /// <param name="noseIsBackward">Burun modelde -X yönünde mi (FBX içe aktarma X'i çevirir).</param>
        public static Quaternion RaiderRotation(Vector3 heading, bool noseIsBackward)
        {
            float yaw = Mathf.Atan2(-heading.z, heading.x) * Mathf.Rad2Deg;
            return Quaternion.Euler(0f, noseIsBackward ? yaw + 180f : yaw, 0f);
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

                holder.localRotation = i >= HeavyModel && heading.sqrMagnitude > 1e-4f
                    ? RaiderRotation(heading, _noseIsBackward[i])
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

        /// <summary>Tehdit modellerini varlığa bir kez ekler, boyutlandırıp ortalar ve eski küreyi gizler. Yalnızca havuz kurulurken çağrılır.</summary>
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
                float length = i == HunterModel ? hunterModelLength : i == HeavyModel ? raiderModelLength : asteroidModelSize;
                Transform holder = AttachModel(root, _threatModels[i], length, out float centerX);

                // Burun, model başlangıç noktasından daha uzağa uzanan uçtur (modelde +X, içe aktarma çevirebilir)
                _noseIsBackward[i] = centerX < 0f;
                holder.gameObject.SetActive(false);
            }
        }

        /// <summary>Modeli kendi boş nesnesinin altına ortalar ve en uzun kenarını <paramref name="length"/> yapar. O(köşe).</summary>
        /// <param name="root">Havuz varlığı.</param>
        /// <param name="prefab">Model.</param>
        /// <param name="length">Dünya birimiyle en uzun kenar.</param>
        /// <param name="centerX">Ortalanmadan önce model merkezinin X'i; burnun yönünü verir.</param>
        private static Transform AttachModel(Transform root, GameObject prefab, float length, out float centerX)
        {
            Transform holder = new GameObject("ThreatModel").transform;
            holder.SetParent(root, worldPositionStays: false);
            Transform model = Instantiate(prefab, holder).transform;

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
            holder.localScale = Vector3.one * (length / longest);
            centerX = center.x;
            return holder;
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
