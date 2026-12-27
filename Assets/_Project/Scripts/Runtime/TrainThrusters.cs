using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Kokpitin ve vagonların yan iticilerindeki alevler. Hepsi aynı mesh'i ve aynı malzemeyi kullanır; boy ve parlaklık her
    /// karede malzemeye bir kez yazılır. Kuralı <see cref="ThrusterFlame"/> bilir. Katman: <c>Game.Runtime</c>.
    /// <para>Kurulum ve vagon ekleme dışında 0 GC.</para>
    /// </summary>
    public sealed class TrainThrusters
    {
        /// <summary>Alev nesnesinin adı.</summary>
        public const string FlameName = "ThrusterFlame";

        private const string MaterialPath = "Effects/LL_Thruster_Flame";

        // İticilerin vagon modelindeki yeri (Models/Wagon_*.fbx): yandaki uzaklık, yükseklik ve lüle ağzı
        private const float NozzleX = 0.53f;
        private const float NozzleY = -0.235f;
        private const float NozzleZ = 0.62f;
        private const float OuterRadius = 0.085f;
        private const float CoreRadius = 0.045f;
        private const int Corners = 12;

        // Shader'ın parça türleri
        private const float Outer = 4f;
        private const float Core = 5f;

        // Alev boyunca: yer (0..1), kalınlık, parlaklık
        private static readonly Vector3[] Profile =
        {
            new Vector3(0f, 0.75f, 1f), new Vector3(0.12f, 1f, 1f), new Vector3(0.4f, 0.8f, 0.6f),
            new Vector3(0.72f, 0.45f, 0.22f), new Vector3(1f, 0.05f, 0f),
        };

        private static readonly int LengthId = Shader.PropertyToID("_Length");
        private static readonly int WidthId = Shader.PropertyToID("_Width");
        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

        private readonly ThrusterFlame _flame = new ThrusterFlame(ThrusterTuning.Default);
        private readonly Material _material;
        private readonly Mesh _mesh;

        /// <summary>Ortak mesh'i ve malzemeyi hazırlar. Yalnızca oyun açılırken.</summary>
        public TrainThrusters()
        {
            var source = Resources.Load<Material>(MaterialPath);
            if (source == null)
            {
                Debug.LogWarning("[TrainThrusters] Alev malzemesi bulunamadı: " + MaterialPath);
                return;
            }

            // Asset'in kendisi değişmesin diye kopyası kullanılır
            _material = new Material(source);
            _mesh = BuildMesh();
            Show();
        }

        /// <summary>Alevin o anki hâli.</summary>
        public ThrusterFlame Flame => _flame;

        /// <summary>Boy, genişlik ve parlaklık ayarlarını verir. O(1), 0 GC.</summary>
        public void Configure(in ThrusterTuning tuning)
        {
            _flame.Configure(in tuning);
            Show();
        }

        /// <summary>Vagona veya kokpite alev ekler; malzeme yoksa <c>null</c>. Vagon üretilirken bir kez çağrılır.</summary>
        public GameObject Attach(Transform wagon)
            => _material == null ? null : CorridorBackdropController.CreateBackdropObject(FlameName, wagon, _mesh, _material, 0);

        /// <summary>Alevleri trenin hareketine uydurur. O(1), 0 GC.</summary>
        /// <param name="forwardSpeed">Öne doğru hız; geri giderken eksidir.</param>
        /// <param name="boosting">Shift ile hızlanıyor mu.</param>
        /// <param name="deltaTime">Zaman adımı.</param>
        public void Tick(float forwardSpeed, bool boosting, float deltaTime)
        {
            _flame.Step(forwardSpeed, boosting, deltaTime);
            Show();
        }

        /// <summary>Üretilen mesh'i ve malzemeyi siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose()
        {
            if (_material != null)
            {
                Object.Destroy(_material);
                Object.Destroy(_mesh);
            }
        }

        private void Show()
        {
            if (_material == null)
            {
                return;
            }

            _material.SetFloat(LengthId, _flame.Length);
            _material.SetFloat(WidthId, _flame.Width);
            _material.SetFloat(BrightnessId, _flame.Brightness);
        }

        /// <summary>
        /// İki yandaki alev: her yanda dış alev ve parlak öz. Köşe konumu lülenin yerini ve alev boyunca payı, normal kalınlığı,
        /// UV parlaklığı, türü ve lüle ağzını taşır; asıl konumu shader hesaplar. Yalnızca kurulumda çağrılır.
        /// </summary>
        private static Mesh BuildMesh()
        {
            const int Tubes = 4;
            int rings = Profile.Length;
            var places = new Vector3[Tubes * rings * Corners];
            var offsets = new Vector3[places.Length];
            var data = new Vector4[places.Length];
            var triangles = new int[Tubes * (rings - 1) * Corners * 6];
            int t = 0;
            for (int tube = 0; tube < Tubes; tube++)
            {
                float x = tube < 2 ? NozzleX : -NozzleX;
                bool core = tube % 2 == 1;
                float radius = core ? CoreRadius : OuterRadius;
                int first = tube * rings * Corners;
                for (int ring = 0; ring < rings; ring++)
                {
                    Vector3 profile = Profile[ring];
                    for (int corner = 0; corner < Corners; corner++)
                    {
                        float angle = corner * 2f * Mathf.PI / Corners;
                        int v = first + (ring * Corners) + corner;
                        places[v] = new Vector3(x, NozzleY, profile.x);
                        offsets[v] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (radius * profile.y);
                        data[v] = new Vector4(profile.z, 0f, core ? Core : Outer, NozzleZ);
                        if (ring == rings - 1)
                        {
                            continue;
                        }

                        int next = first + (ring * Corners) + ((corner + 1) % Corners);
                        triangles[t++] = v;
                        triangles[t++] = next;
                        triangles[t++] = next + Corners;
                        triangles[t++] = v;
                        triangles[t++] = next + Corners;
                        triangles[t++] = v + Corners;
                    }
                }
            }

            var mesh = new Mesh { name = "ThrusterFlameMesh" };
            mesh.vertices = places;
            mesh.normals = offsets;
            mesh.SetUVs(0, data);
            mesh.triangles = triangles;

            // Alev iki uçtan da çıkabilir; gerçek boyu shader verir
            mesh.bounds = new Bounds(new Vector3(0f, NozzleY, 0f), new Vector3(1.6f, 0.6f, 5f));
            return mesh;
        }
    }
}
