using UnityEngine;
using UnityEngine.Rendering;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Kamera trene kilitliyken ileri (<c>+X</c>) ve geri (<c>-X</c>) hareket hissini sağlayan Zero-GC
    /// döngüsel uzak yıldız alanı ve bulutsu kontrolcüsü. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <see cref="DefaultExecutionOrder"/> (<c>250</c>) ile <see cref="CorridorCameraFollow"/> (<c>200</c>)
    /// sonrasında <c>LateUpdate</c> içinde çalışır. Katman başına 1 paylaşımlı prosedürel <see cref="Mesh"/> ve
    /// 3 bitişik döngüsel tile kullanır; <c>LateUpdate</c> içinde <c>Find*</c>, <c>Camera.main</c>, <c>new</c>,
    /// <c>Instantiate</c>/<c>Destroy</c> veya string birleştirme yapmaz (0 GC).
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class CorridorBackdropController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private VisualPaletteConfig visualPalette;
        [SerializeField] private Material starMaterial;

        [Header("Distant Starfield Layer (Y ≈ -18m, subtle parallax)")]
        [SerializeField] private float starPlaneY = -18f;
        [SerializeField, Min(40f)] private float starTileLength = 120f;
        [SerializeField, Min(20f)] private float starBandHalfWidthZ = 75f;
        [SerializeField, Range(0f, 0.9f)] private float starParallax = 0.70f;
        [SerializeField, Min(16)] private int starsPerTile = 110;
        [SerializeField] private uint starSeed = 0x51A9F32Du;

        private const string NebulaMaterialPath = "Backdrop/Mat_Backdrop_Nebula";
        private const float NebulaDistance = 400f;
        // En geniş ekranı (21:9) da kaplar
        private const float NebulaMaxAspect = 2.6f;
        private const int StarCorners = 8;

        private Transform _nebula;
        private Mesh _nebulaMesh;
        private Transform _cameraTransform;
        private readonly Transform[] _starTiles = new Transform[3];
        private Mesh _starMesh;
        private bool _initialized;

        private void Awake()
        {
            ResolveCameraOnce();
            BuildBackdropLayers();
        }

        private void Start()
        {
            if (_cameraTransform == null)
            {
                ResolveCameraOnce();
            }

            if (_cameraTransform != null)
            {
                UpdateTilePositions(_cameraTransform.position.x);
                UpdateNebula();
            }
        }

        private void LateUpdate()
        {
            if (!_initialized || _cameraTransform == null)
            {
                return;
            }

            UpdateTilePositions(_cameraTransform.position.x);
            UpdateNebula();
        }

        private void OnDestroy()
        {
            if (_starMesh != null)
            {
                Destroy(_starMesh);
                _starMesh = null;
            }

            if (_nebulaMesh != null)
            {
                Destroy(_nebulaMesh);
                _nebulaMesh = null;
            }
        }

        private void ResolveCameraOnce()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (targetCamera == null)
            {
                targetCamera = FindAnyObjectByType<Camera>();
            }

            _cameraTransform = targetCamera != null ? targetCamera.transform : null;
        }

        private void BuildBackdropLayers()
        {
            Material resolvedStarMat = starMaterial != null
                ? starMaterial
                : (visualPalette != null ? visualPalette.BackdropStarMaterial : null);

            _starMesh = BuildStarTileMesh();

            CreateTileTriplet("StarTile", _starMesh, resolvedStarMat, starPlaneY, _starTiles, -2);
            BuildNebula();
            _initialized = true;
        }

        /// <summary>Kameranın arkasında kalan her şeyi kaplayan bulutsu düzlemini kurar. O(1).</summary>
        private void BuildNebula()
        {
            if (targetCamera == null)
            {
                return;
            }

            float visibleHalf = NebulaDistance * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _nebula = CreateNebula(transform, visibleHalf, out _nebulaMesh);
        }

        /// <summary>
        /// Onaylı bulutsu düzlemini kurar; rota haritası da aynısını kullanır. <paramref name="visibleHalf"/>, düzlemin
        /// uzaklığında ekranın yarı yüksekliğidir. Malzeme yoksa <c>null</c>. Yalnızca kurulumda çağrılır. O(1).
        /// </summary>
        internal static Transform CreateNebula(Transform parent, float visibleHalf, out Mesh mesh)
        {
            mesh = null;
            var material = Resources.Load<Material>(NebulaMaterialPath);
            if (material == null)
            {
                return null;
            }

            float halfHeight = visibleHalf * 1.04f;
            float halfWidth = halfHeight * NebulaMaxAspect;
            // UV birimi ekran yüksekliğidir: ekranın altı -0.5, üstü +0.5
            mesh = BuildScreenQuad(
                "NebulaMesh", halfWidth, halfHeight, halfWidth / (2f * visibleHalf), halfHeight / (2f * visibleHalf));
            return CreateBackdropObject("Nebula", parent, mesh, material, 0).transform;
        }

        // Düzlem kameraya kilitlidir; kayma hissini shader kamera X'inden üretir. O(1), 0 GC
        private void UpdateNebula()
        {
            if (_nebula != null)
            {
                _nebula.SetPositionAndRotation(
                    _cameraTransform.position + (_cameraTransform.forward * NebulaDistance), _cameraTransform.rotation);
            }
        }

        /// <summary>Merkezi orijinde, XY düzleminde UV'li dörtgen. Yalnızca kurulumda çağrılır. O(1).</summary>
        internal static Mesh BuildScreenQuad(string meshName, float halfWidth, float halfHeight, float halfU, float halfV)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-halfWidth, -halfHeight, 0f), new Vector3(-halfWidth, halfHeight, 0f),
                new Vector3(halfWidth, halfHeight, 0f), new Vector3(halfWidth, -halfHeight, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(-halfU, -halfV), new Vector2(-halfU, halfV),
                new Vector2(halfU, halfV), new Vector2(halfU, -halfV),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Gölgesiz, ışık sondasız arka plan nesnesi oluşturur. Yalnızca kurulumda çağrılır. O(1).</summary>
        internal static GameObject CreateBackdropObject(
            string objectName, Transform parent, Mesh mesh, Material material, int sortingOrder)
        {
            var backdrop = new GameObject(objectName);
            backdrop.transform.SetParent(parent, worldPositionStays: false);
            backdrop.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer mr = backdrop.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.sortingOrder = sortingOrder;
            return backdrop;
        }

        private void CreateTileTriplet(string baseName, Mesh sharedMesh, Material sharedMat, float planeY, Transform[] targetArray, int sortingOrder)
        {
            for (int i = 0; i < 3; i++)
            {
                string tileName = i == 0 ? baseName + "_L" : (i == 1 ? baseName + "_C" : baseName + "_R");
                Transform t = CreateBackdropObject(tileName, transform, sharedMesh, sharedMat, sortingOrder).transform;
                t.localPosition = new Vector3(0f, planeY, 0f);
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;

                targetArray[i] = t;
            }
        }

        private void UpdateTilePositions(float camX)
        {
            // Uzak yıldız alanı (hafif parallax, kesintisiz +X / -X sarma)
            float parallaxOffset = camX * starParallax;
            float localCamX = camX - parallaxOffset;
            float starCenter = Mathf.Floor(localCamX / starTileLength);
            for (int i = 0; i < 3; i++)
            {
                float tileX = parallaxOffset + ((starCenter + (i - 1)) * starTileLength);
                _starTiles[i].position = new Vector3(tileX, starPlaneY, 0f);
            }
        }

        private Mesh BuildStarTileMesh()
        {
            int count = Mathf.Max(16, starsPerTile);
            // Her yıldız: parlak merkez + saydam sekizgen kenar (yumuşak, yuvarlak nokta)
            const int perStar = StarCorners + 1;
            var vertices = new Vector3[count * perStar];
            var colors = new Color[count * perStar];
            var triangles = new int[count * StarCorners * 3];

            var rng = new XorShift32(starSeed);
            for (int i = 0; i < count; i++)
            {
                float x = rng.NextRange(0f, starTileLength);
                float z = rng.NextRange(-starBandHalfWidthZ, starBandHalfWidthZ);

                // Küçük toz noktalarından parlak uzak yıldızlara boyut ve soğuk parlaklık çeşitliliği (sarı ton yok)
                float sizeRoll = rng.NextFloat01();
                float halfSize = 0.07f + (sizeRoll * sizeRoll * 0.24f);
                float brightness = 0.35f + (rng.NextFloat01() * 0.65f);
                float blueTint = rng.NextRange(0.88f, 1.0f);
                float alpha = 0.25f + (sizeRoll * 0.65f);
                var starColor = new Color(brightness * 0.85f, brightness * 0.93f, brightness * blueTint, alpha);

                var edgeColor = new Color(starColor.r, starColor.g, starColor.b, 0f);
                int center = i * perStar;
                vertices[center] = new Vector3(x, 0f, z);
                colors[center] = starColor;
                for (int corner = 0; corner < StarCorners; corner++)
                {
                    float angle = corner * (2f * Mathf.PI / StarCorners);
                    vertices[center + 1 + corner] = new Vector3(
                        x + (Mathf.Cos(angle) * halfSize * 1.6f), 0f, z + (Mathf.Sin(angle) * halfSize * 1.6f));
                    colors[center + 1 + corner] = edgeColor;

                    int t = ((i * StarCorners) + corner) * 3;
                    triangles[t] = center;
                    triangles[t + 1] = center + 1 + ((corner + 1) % StarCorners);
                    triangles[t + 2] = center + 1 + corner;
                }
            }

            var mesh = new Mesh { name = "CorridorStarTileMesh" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
