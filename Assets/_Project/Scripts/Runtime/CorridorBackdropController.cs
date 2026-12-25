using UnityEngine;
using UnityEngine.Rendering;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Kamera trene kilitliyken ileri (<c>+X</c>) ve geri (<c>-X</c>) hareket hissini sağlayan Zero-GC
    /// döngüsel koridor kılavuz çizgileri ve uzak yıldız alanı kontrolcüsü. Katman: <c>Game.Runtime</c>.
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
        [SerializeField] private Material guideLineMaterial;
        [SerializeField] private Material starMaterial;

        [Header("Center Route Line (Y ≈ -1.5m, düz orta + ufka hafif kıvrım)")]
        [SerializeField] private float guidePlaneY = -1.5f;
        [SerializeField, Min(30f)] private float routeHalfSpanX = 75f;
        [SerializeField, Min(2f)] private float routeFlatAheadX = 10f;
        [SerializeField, Min(2f)] private float routeFlatBehindX = 12f;
        [SerializeField, Min(10f)] private float routeCurveRefSpan = 28f;
        [SerializeField] private float routeCurveMaxZ = 6.0f;
        [SerializeField, Min(0.01f)] private float routeCoreHalfWidth = 0.055f;
        [SerializeField, Min(0.02f)] private float routeGlowHalfWidth = 0.14f;
        [SerializeField, Range(24, 160)] private int routeSegments = 96;
        [SerializeField, Min(5f)] private float guideTickSpacing = 10f;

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
        private const int RouteMarkerCount = 16;

        private Transform _nebula;
        private Mesh _nebulaMesh;
        private Transform _cameraTransform;
        private Transform _routeLine;
        private readonly Transform[] _routeMarkers = new Transform[RouteMarkerCount];
        private readonly Transform[] _starTiles = new Transform[3];
        private Mesh _guideMesh;
        private Mesh _markerMesh;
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
            if (_guideMesh != null)
            {
                Destroy(_guideMesh);
                _guideMesh = null;
            }

            if (_markerMesh != null)
            {
                Destroy(_markerMesh);
                _markerMesh = null;
            }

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
            Material resolvedGuideMat = guideLineMaterial != null
                ? guideLineMaterial
                : (visualPalette != null ? visualPalette.BackdropGuideLineMaterial : null);
            Material resolvedStarMat = starMaterial != null
                ? starMaterial
                : (visualPalette != null ? visualPalette.BackdropStarMaterial : null);

            _guideMesh = BuildRouteLineMesh();
            _markerMesh = BuildRouteMarkerMesh();
            _starMesh = BuildStarTileMesh();

            _routeLine = CreateBackdropObject("CenterRouteLine", transform, _guideMesh, resolvedGuideMat, 0).transform;
            _routeLine.localPosition = new Vector3(0f, guidePlaneY, 0f);
            _routeLine.localRotation = Quaternion.identity;
            _routeLine.localScale = Vector3.one;

            for (int i = 0; i < RouteMarkerCount; i++)
            {
                Transform marker = CreateBackdropObject("RouteMarker", transform, _markerMesh, resolvedGuideMat, 1).transform;
                marker.localPosition = new Vector3(0f, guidePlaneY + 0.01f, 0f);
                marker.localRotation = Quaternion.identity;
                marker.localScale = Vector3.one;
                _routeMarkers[i] = marker;
            }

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
            // 1. Trenin tam altındaki tek ince rota çizgisi: merkezde düz, ileride ve geride ufka hafif kıvrılır (0 GC)
            if (_routeLine != null)
            {
                _routeLine.position = new Vector3(camX, guidePlaneY, 0f);
            }

            // Rota çizgisi boyunca 1:1 dünya hızında akan küçük yön/mesafe çentikleri (0 GC)
            float spacing = Mathf.Max(5f, guideTickSpacing);
            float startWorldX = Mathf.Floor((camX - (spacing * (RouteMarkerCount * 0.5f))) / spacing) * spacing;
            float markerY = guidePlaneY + 0.01f;
            for (int i = 0; i < RouteMarkerCount; i++)
            {
                Transform marker = _routeMarkers[i];
                if (marker == null)
                {
                    continue;
                }

                float worldX = startWorldX + (i * spacing);
                float localX = worldX - camX;
                float z = EvaluateRouteCurveZ(localX);
                float slope = EvaluateRouteCurveSlope(localX);
                float yawDegrees = -Mathf.Atan(slope) * Mathf.Rad2Deg;
                marker.SetPositionAndRotation(
                    new Vector3(worldX, markerY, z),
                    Quaternion.Euler(0f, yawDegrees, 0f));
            }

            // 2. Uzak yıldız alanı (hafif parallax, kesintisiz +X / -X sarma)
            float parallaxOffset = camX * starParallax;
            float localCamX = camX - parallaxOffset;
            float starCenter = Mathf.Floor(localCamX / starTileLength);
            for (int i = 0; i < 3; i++)
            {
                float tileX = parallaxOffset + ((starCenter + (i - 1)) * starTileLength);
                _starTiles[i].position = new Vector3(tileX, starPlaneY, 0f);
            }
        }

        private float EvaluateRouteCurveZ(float localX)
        {
            float excess;
            if (localX > routeFlatAheadX)
            {
                excess = localX - routeFlatAheadX;
            }
            else if (localX < -routeFlatBehindX)
            {
                excess = -localX - routeFlatBehindX;
            }
            else
            {
                return 0f;
            }

            float t = excess / Mathf.Max(1f, routeCurveRefSpan);
            return routeCurveMaxZ * t * t;
        }

        private float EvaluateRouteCurveSlope(float localX)
        {
            float invSpan = 1f / Mathf.Max(1f, routeCurveRefSpan);
            if (localX > routeFlatAheadX)
            {
                float t = (localX - routeFlatAheadX) * invSpan;
                return 2f * routeCurveMaxZ * t * invSpan;
            }

            if (localX < -routeFlatBehindX)
            {
                float t = (-localX - routeFlatBehindX) * invSpan;
                return -2f * routeCurveMaxZ * t * invSpan;
            }

            return 0f;
        }

        /// <summary>
        /// Trenin tam altında düz, ileride ve geride ufka (+Z) doğru hafif kıvrılan tek ince şerit mesh'i üretir.
        /// Kenar yumuşatmalı 4 köşeli kesit kullanır; yalnızca kurulumda çağrılır. O(S).
        /// </summary>
        private Mesh BuildRouteLineMesh()
        {
            int segs = Mathf.Clamp(routeSegments, 24, 160);
            int rings = segs + 1;
            var vertices = new Vector3[rings * 4];
            var colors = new Color[rings * 4];
            var triangles = new int[segs * 18];

            float coreW = routeCoreHalfWidth;
            float glowW = Mathf.Max(coreW + 0.02f, routeGlowHalfWidth);

            for (int i = 0; i < rings; i++)
            {
                float u = i / (float)segs;
                float localX = Mathf.Lerp(-routeHalfSpanX, routeHalfSpanX, u);
                float z = EvaluateRouteCurveZ(localX);
                float slope = EvaluateRouteCurveSlope(localX);

                // Eğriye dik yatay birim normal vektörü (-slope, 1) normalize
                float invLen = 1f / Mathf.Sqrt((slope * slope) + 1f);
                float nx = -slope * invLen;
                float nz = invLen;

                // Ufka yaklaştıkça saydamlaşarak uzay zeminine yumuşak karışır (sarı yok: soğuk camgöbeği/arduvaz)
                float edgeFactor = Mathf.Abs(localX) / routeHalfSpanX;
                float alpha = edgeFactor <= 0.55f
                    ? 1f
                    : Mathf.Clamp01(1f - ((edgeFactor - 0.55f) / 0.45f));

                var coreColor = new Color(0.76f, 0.93f, 1f, 0.88f * alpha);
                var edgeColor = new Color(0.70f, 0.88f, 1f, 0f);

                int v = i * 4;
                vertices[v] = new Vector3(localX - (nx * glowW), 0f, z - (nz * glowW));
                vertices[v + 1] = new Vector3(localX - (nx * coreW), 0f, z - (nz * coreW));
                vertices[v + 2] = new Vector3(localX + (nx * coreW), 0f, z + (nz * coreW));
                vertices[v + 3] = new Vector3(localX + (nx * glowW), 0f, z + (nz * glowW));

                colors[v] = edgeColor;
                colors[v + 1] = coreColor;
                colors[v + 2] = coreColor;
                colors[v + 3] = edgeColor;
            }

            int tIndex = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;
                for (int strip = 0; strip < 3; strip++)
                {
                    int v0 = a + strip;
                    int v1 = a + strip + 1;
                    int v2 = b + strip + 1;
                    int v3 = b + strip;

                    triangles[tIndex++] = v0;
                    triangles[tIndex++] = v1;
                    triangles[tIndex++] = v2;
                    triangles[tIndex++] = v0;
                    triangles[tIndex++] = v2;
                    triangles[tIndex++] = v3;
                }
            }

            var mesh = new Mesh { name = "CorridorCenterRouteMesh" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Rota çizgisi üzerinde hareket hissini veren tekil küçük çentik mesh'i. Yalnızca kurulumda çağrılır. O(1).</summary>
        private static Mesh BuildRouteMarkerMesh()
        {
            var vertices = new Vector3[4];
            var colors = new Color[4];
            var triangles = new int[6];
            int quadIndex = 0;

            Color markerColor = new Color(0.84f, 0.96f, 1f, 0.80f);
            AddQuadXZ(vertices, colors, triangles, ref quadIndex, -0.07f, 0.07f, -0.24f, 0.24f, markerColor);

            var mesh = new Mesh { name = "CorridorRouteMarkerMesh" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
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

        private static void AddQuadXZ(
            Vector3[] vertices,
            Color[] colors,
            int[] triangles,
            ref int quadIndex,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            Color color)
        {
            int v = quadIndex * 4;
            int t = quadIndex * 6;

            vertices[v] = new Vector3(xMin, 0f, zMin);
            vertices[v + 1] = new Vector3(xMin, 0f, zMax);
            vertices[v + 2] = new Vector3(xMax, 0f, zMax);
            vertices[v + 3] = new Vector3(xMax, 0f, zMin);

            colors[v] = color;
            colors[v + 1] = color;
            colors[v + 2] = color;
            colors[v + 3] = color;

            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;

            quadIndex++;
        }
    }
}
