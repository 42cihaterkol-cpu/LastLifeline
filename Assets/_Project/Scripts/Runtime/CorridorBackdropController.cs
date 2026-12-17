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

        [Header("Corridor Guide Layer (Y ≈ -1.5m, parallax = 0)")]
        [SerializeField] private float guidePlaneY = -1.5f;
        [SerializeField, Min(20f)] private float guideTileLength = 80f;
        [SerializeField, Min(2f)] private float guideLaneHalfWidth = 9.5f;
        [SerializeField, Min(0.5f)] private float guideDashLength = 3.2f;
        [SerializeField, Min(0.5f)] private float guideDashGap = 2.8f;
        [SerializeField, Min(0.01f)] private float guideDashHalfWidth = 0.06f;
        [SerializeField, Min(0.01f)] private float guideRailHalfWidth = 0.05f;
        [SerializeField, Min(5f)] private float guideTickSpacing = 10f;

        [Header("Distant Starfield Layer (Y ≈ -18m, subtle parallax)")]
        [SerializeField] private float starPlaneY = -18f;
        [SerializeField, Min(40f)] private float starTileLength = 120f;
        [SerializeField, Min(20f)] private float starBandHalfWidthZ = 75f;
        [SerializeField, Range(0f, 0.9f)] private float starParallax = 0.70f;
        [SerializeField, Min(16)] private int starsPerTile = 110;
        [SerializeField] private uint starSeed = 0x51A9F32Du;

        private Transform _cameraTransform;
        private readonly Transform[] _guideTiles = new Transform[3];
        private readonly Transform[] _starTiles = new Transform[3];
        private Mesh _guideMesh;
        private Mesh _starMesh;
        private float _lastGuideCenterTile = float.NaN;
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
            }
        }

        private void LateUpdate()
        {
            if (!_initialized || _cameraTransform == null)
            {
                return;
            }

            UpdateTilePositions(_cameraTransform.position.x);
        }

        private void OnDestroy()
        {
            if (_guideMesh != null)
            {
                Destroy(_guideMesh);
                _guideMesh = null;
            }

            if (_starMesh != null)
            {
                Destroy(_starMesh);
                _starMesh = null;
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

            _guideMesh = BuildGuideTileMesh();
            _starMesh = BuildStarTileMesh();

            CreateTileTriplet("GuideTile", _guideMesh, resolvedGuideMat, guidePlaneY, _guideTiles);
            CreateTileTriplet("StarTile", _starMesh, resolvedStarMat, starPlaneY, _starTiles);
            _initialized = true;
        }

        private void CreateTileTriplet(string baseName, Mesh sharedMesh, Material sharedMat, float planeY, Transform[] targetArray)
        {
            for (int i = 0; i < 3; i++)
            {
                var tileObj = new GameObject(i == 0 ? baseName + "_L" : (i == 1 ? baseName + "_C" : baseName + "_R"));
                Transform t = tileObj.transform;
                t.SetParent(transform, worldPositionStays: false);
                t.localPosition = new Vector3(0f, planeY, 0f);
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;

                MeshFilter mf = tileObj.AddComponent<MeshFilter>();
                mf.sharedMesh = sharedMesh;

                MeshRenderer mr = tileObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                targetArray[i] = t;
            }
        }

        private void UpdateTilePositions(float camX)
        {
            // 1. Koridor kılavuz çizgileri (parallax = 0 -> gerçek 1:1 hız referansı)
            float guideCenter = Mathf.Floor(camX / guideTileLength);
            if (guideCenter != _lastGuideCenterTile)
            {
                _lastGuideCenterTile = guideCenter;
                for (int i = 0; i < 3; i++)
                {
                    float tileX = (guideCenter + (i - 1)) * guideTileLength;
                    _guideTiles[i].position = new Vector3(tileX, guidePlaneY, 0f);
                }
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

        private Mesh BuildGuideTileMesh()
        {
            float dashStride = guideDashLength + guideDashGap;
            int dashCount = Mathf.Max(1, Mathf.FloorToInt(guideTileLength / dashStride));
            int tickCount = Mathf.Max(1, Mathf.FloorToInt(guideTileLength / guideTickSpacing));

            // 2 dış ray + dashCount merkez çizgisi + (2 * tickCount) mesafe çentiği
            int totalQuads = 2 + dashCount + (tickCount * 2);
            var vertices = new Vector3[totalQuads * 4];
            var colors = new Color[totalQuads * 4];
            var triangles = new int[totalQuads * 6];
            int quadIndex = 0;

            Color railColor = new Color(0.85f, 0.95f, 1f, 0.55f);
            Color dashColor = new Color(0.75f, 0.92f, 1f, 0.72f);
            Color minorTickColor = new Color(0.80f, 0.94f, 1f, 0.58f);
            Color majorTickColor = new Color(0.95f, 1.00f, 1f, 0.90f);

            // Üst ve alt ince koridor sınır çizgileri
            AddQuadXZ(vertices, colors, triangles, ref quadIndex, 0f, guideTileLength, guideLaneHalfWidth - guideRailHalfWidth, guideLaneHalfWidth + guideRailHalfWidth, railColor);
            AddQuadXZ(vertices, colors, triangles, ref quadIndex, 0f, guideTileLength, -guideLaneHalfWidth - guideRailHalfWidth, -guideLaneHalfWidth + guideRailHalfWidth, railColor);

            // Merkezde soluk kesikli kılavuz çizgisi
            for (int d = 0; d < dashCount; d++)
            {
                float x0 = d * dashStride;
                float x1 = Mathf.Min(guideTileLength, x0 + guideDashLength);
                AddQuadXZ(vertices, colors, triangles, ref quadIndex, x0, x1, -guideDashHalfWidth, guideDashHalfWidth, dashColor);
            }

            // 10m / 20m aralıklı kısa mesafe çentikleri (iki ray boyunca içe doğru)
            for (int t = 0; t < tickCount; t++)
            {
                float x = t * guideTickSpacing;
                bool isMajor = (t % 2) == 0;
                float halfW = isMajor ? 0.085f : 0.055f;
                float tickLen = isMajor ? 1.15f : 0.55f;
                Color tickCol = isMajor ? majorTickColor : minorTickColor;

                AddQuadXZ(vertices, colors, triangles, ref quadIndex, x - halfW, x + halfW, guideLaneHalfWidth - tickLen, guideLaneHalfWidth, tickCol);
                AddQuadXZ(vertices, colors, triangles, ref quadIndex, x - halfW, x + halfW, -guideLaneHalfWidth, -guideLaneHalfWidth + tickLen, tickCol);
            }

            var mesh = new Mesh { name = "CorridorGuideTileMesh" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh BuildStarTileMesh()
        {
            int count = Mathf.Max(16, starsPerTile);
            var vertices = new Vector3[count * 4];
            var colors = new Color[count * 4];
            var triangles = new int[count * 6];
            int quadIndex = 0;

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

                AddQuadXZ(vertices, colors, triangles, ref quadIndex, x - halfSize, x + halfSize, z - halfSize, z + halfSize, starColor);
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
