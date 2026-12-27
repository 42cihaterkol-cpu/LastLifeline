using UnityEngine;
using UnityEngine.Rendering;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Patlamanın rengi. Sırası <see cref="BlastPool"/> malzemelerinin sırasıdır.</summary>
    public enum BlastKind
    {
        Rock = 0,
        Raider = 1,
        Wagon = 2,

        /// <summary>Tamir kolunun kaynak ışığı.</summary>
        RepairWeld = 3,

        /// <summary>Biten tamirin halkası.</summary>
        RepairRing = 4,
    }

    /// <summary>
    /// Hazır patlama ışıkları: parlama, genişleyen halka, kıvılcımlar ve hafif duman. Hepsi tek mesh'tir; hareketi
    /// <c>LastLifeline/Glow</c> shader'ı yapar, buradan yalnızca geçen süre verilir. Bir patlama tek çizimdir.
    /// Katman: <c>Game.Runtime</c>. Kurulum dışında 0 GC; uçuşta nesne üretilmez veya silinmez.
    /// </summary>
    public sealed class BlastPool
    {
        private const int SmokePuffs = 7;

        // Shader'ın parça türleri
        private const float Smoke = 0f;
        private const float Ring = 1f;
        private const float Flash = 2f;
        private const float Spark = 3f;

        private static readonly string[] MaterialPaths =
        {
            "Effects/LL_Blast_Rock", "Effects/LL_Blast_Raider", "Effects/LL_Blast_Wagon",
            "Effects/LL_Repair_Weld", "Effects/LL_Repair_Ring",
        };

        private static readonly int AgeId = Shader.PropertyToID("_Age");
        private static readonly int SparksId = Shader.PropertyToID("_Sparks");

        private sealed class Blast
        {
            public GameObject Root;
            public Transform Place;
            public MeshRenderer Renderer;
            public Vector3 Drift;
            public BlastSettings Settings;
            public float Elapsed;
        }

        private readonly Material[] _materials = new Material[MaterialPaths.Length];
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly ArrayStack<Blast> _free;
        private readonly Blast[] _active;
        private readonly Mesh _mesh;
        private int _activeCount;

        /// <summary>Bütün patlama nesnelerini hazırlar. Yalnızca oyun açılırken. O(havuz).</summary>
        /// <param name="parent">Nesnelerin duracağı yer.</param>
        /// <param name="size">Aynı anda görünebilecek en çok patlama.</param>
        public BlastPool(Transform parent, int size)
        {
            for (int i = 0; i < _materials.Length; i++)
            {
                _materials[i] = Resources.Load<Material>(MaterialPaths[i]);
                if (_materials[i] == null)
                {
                    Debug.LogWarning("[BlastPool] Patlama malzemesi bulunamadı: " + MaterialPaths[i], parent);
                }
            }

            _mesh = BuildMesh();
            _free = new ArrayStack<Blast>(size);
            _active = new Blast[size];
            for (int i = 0; i < size; i++)
            {
                GameObject root = CorridorBackdropController.CreateBackdropObject("Blast", parent, _mesh, null, 0);
                root.SetActive(false);
                _free.Push(new Blast { Root = root, Place = root.transform, Renderer = root.GetComponent<MeshRenderer>() });
            }
        }

        public int ActiveCount => _activeCount;

        /// <summary>Patlamayı başlatır; havuz boşsa çizilmez. O(1), 0 GC.</summary>
        /// <param name="kind">Renk.</param>
        /// <param name="center">Patlamanın yeri.</param>
        /// <param name="drift">Patlamanın kayma hızı.</param>
        /// <param name="settings">Boy, süre ve kıvılcım sayısı.</param>
        /// <param name="yaw">Kıvılcımlar her seferinde başka yöne gitsin diye dönüş (derece).</param>
        public void Spawn(BlastKind kind, Vector3 center, Vector3 drift, in BlastSettings settings, float yaw)
        {
            Material material = _materials[(int)kind];
            if (material == null || _free.Count == 0)
            {
                return;
            }

            Blast blast = _free.Pop();
            blast.Drift = drift;
            blast.Settings = settings;
            blast.Elapsed = 0f;
            blast.Place.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            blast.Place.localScale = Vector3.one * settings.Radius;
            blast.Renderer.sharedMaterial = material;
            Show(blast, 0f);
            blast.Root.SetActive(true);
            _active[_activeCount++] = blast;
        }

        /// <summary>Patlamaları ilerletir, bitenleri havuza geri koyar. O(açık patlama), 0 GC.</summary>
        public void Tick(float deltaTime)
        {
            for (int i = _activeCount - 1; i >= 0; i--)
            {
                Blast blast = _active[i];
                blast.Elapsed += deltaTime;
                float progress = blast.Settings.Progress(blast.Elapsed);
                if (progress >= 1f)
                {
                    blast.Root.SetActive(false);
                    _active[i] = _active[--_activeCount];
                    _active[_activeCount] = null;
                    _free.Push(blast);
                    continue;
                }

                blast.Place.position += blast.Drift * deltaTime;
                Show(blast, progress);
            }
        }

        /// <summary>Üretilen mesh'i siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose() => Object.Destroy(_mesh);

        private void Show(Blast blast, float progress)
        {
            _properties.SetFloat(AgeId, progress);
            _properties.SetFloat(SparksId, blast.Settings.Sparks);
            blast.Renderer.SetPropertyBlock(_properties);
        }

        /// <summary>
        /// Her parça bir dörtgendir. Köşe konumu parçanın yönünü ve hızını, UV ise köşeyi, türü ve boyu (kıvılcımda sırayı)
        /// taşır. Yarıçap 1'e göre kurulur. Yalnızca kurulumda çağrılır. O(parça).
        /// </summary>
        private static Mesh BuildMesh()
        {
            const int Quads = SmokePuffs + 2 + BlastSettings.MaxSparks;
            var directions = new Vector3[Quads * 4];
            var data = new Vector4[Quads * 4];
            var triangles = new int[Quads * 6];
            var random = new XorShift32(0x5EED1234u);
            int quad = 0;
            for (int i = 0; i < SmokePuffs; i++)
            {
                float angle = (i * 2f * Mathf.PI / SmokePuffs) + random.NextRange(-0.4f, 0.4f);
                float reach = random.NextRange(0.2f, 0.5f);
                var direction = new Vector3(Mathf.Cos(angle) * reach, 0f, Mathf.Sin(angle) * reach);
                AddQuad(directions, data, triangles, quad++, direction, Smoke, random.NextRange(0.26f, 0.4f));
            }

            AddQuad(directions, data, triangles, quad++, Vector3.zero, Ring, 0f);
            AddQuad(directions, data, triangles, quad++, Vector3.zero, Flash, 0f);
            for (int i = 0; i < BlastSettings.MaxSparks; i++)
            {
                // Altın açı: kaç kıvılcım çizilirse çizilsin çepeçevre dağılırlar
                float angle = i * 2.39996f;
                float lift = random.NextRange(-0.35f, 0.7f);
                float speed = random.NextRange(0.6f, 1.2f);
                Vector3 direction = new Vector3(
                    Mathf.Cos(angle) * Mathf.Cos(lift), Mathf.Sin(lift), Mathf.Sin(angle) * Mathf.Cos(lift)) * speed;
                AddQuad(directions, data, triangles, quad++, direction, Spark, i);
            }

            var mesh = new Mesh { name = "BlastMesh" };
            mesh.vertices = directions;
            mesh.SetUVs(0, data);
            mesh.triangles = triangles;

            // Gerçek boyu shader verir; köşelerden hesaplanan sınır küçük kalırdı
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3.2f);
            return mesh;
        }

        private static void AddQuad(
            Vector3[] directions, Vector4[] data, int[] triangles, int quad, Vector3 direction, float type, float value)
        {
            int v = quad * 4;
            for (int corner = 0; corner < 4; corner++)
            {
                directions[v + corner] = direction;
                data[v + corner] = new Vector4(corner == 0 || corner == 3 ? -1f : 1f, corner < 2 ? -1f : 1f, type, value);
            }

            int t = quad * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
    }
}
