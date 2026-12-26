using UnityEngine;
using UnityEngine.Rendering.Universal;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Rota haritasında tıklanabilen öğeler.</summary>
    public enum RouteMapHit
    {
        None = 0,
        Station = 1,
        ShortRoute = 2,
        SafeRoute = 3,
        Undo = 4,
        ChangeLast = 5,
    }

    /// <summary>
    /// Blender rota haritasını (<c>Resources/RouteMap/RouteMap</c>) oyun alanından uzakta, kendi kamerasıyla gösterir.
    /// Yalnızca görsel ve tıklama testi yapar; rota mantığı HUD'dadır. Katman: <c>Game.Runtime</c>.
    /// <c>HitTest</c> / <c>SetStation</c> O(1) (6 istasyon), 0 GC.
    /// </summary>
    public sealed class RouteMapView : MonoBehaviour
    {
        public const int StationCount = 6;

        private const float CameraElevation = 38f;
        private const float CameraDistance = 40f;
        private const float SpinDegreesPerSecond = 25f;

        // Bulutsu, harita modelinin arkasında ve kameranın görüş sınırının (120) içinde kalır
        private const float NebulaDistance = 110f;
        // Vurgulu hat, halka ve istasyon lambalarını parlama eşiğinin (1.25) üstüne çıkarır
        private const float LineGlow = 1.55f;
        private const float LampGlow = 2.4f;

        private readonly Transform[] _icons = new Transform[StationCount];

        private static readonly Vector3 Origin = new Vector3(0f, 500f, 0f);

        // Halka sırasıyla 6 istasyonun harita konumu; StationDefinition asset'lerinden gelir
        private readonly Vector2[] _positions = new Vector2[StationCount];

        // Modeldeki özgün istasyon konumları (istasyonları yeni yerine taşımak için)
        private static readonly Vector2[] ModelPositions =
        {
            new Vector2(-6.48f, 1.26f), new Vector2(-4.82f, 7.36f), new Vector2(2.7f, 6.02f),
            new Vector2(7.75f, 1.98f), new Vector2(4.39f, -4.09f), new Vector2(-4.77f, -4.99f),
        };

        private const int LaneSlots = StationCount * StationCount;
        private readonly Renderer[] _lanes = new Renderer[LaneSlots];
        private Material _safeMaterial;
        private Material _safeDimMaterial;
        private Material _shortMaterial;
        private Transform _markerCore;
        private Material _safeGlowMaterial;
        private Material _shortGlowMaterial;
        private Material _ringGlowMaterial;
        private Material _redLampMaterial;
        private Material _tealLampMaterial;
        private Transform _nebula;
        private Mesh _nebulaMesh;

        private readonly Renderer[] _stations = new Renderer[StationCount];
        private readonly Renderer[][] _iconParts = new Renderer[StationCount][];
        private readonly Renderer[] _selects = new Renderer[StationCount];
        private Renderer _btnShort;
        private Renderer _btnSafe;
        private Renderer _btnUndo;
        private Renderer _btnChange;
        private Transform _markerSpin;
        private Camera _camera;
        private bool _ready;

        private Vector3 IconCenter(int index)
        {
            return Origin + new Vector3(_positions[index].x, 0.9f, _positions[index].y);
        }

        /// <summary>İstasyonun (0 tabanlı) harita konumu. O(1).</summary>
        public Vector2 StationPosition(int index) => _positions[index];

        /// <summary>Halkada yan yana olan istasyonlar güvenli hatla bağlıdır. O(1).</summary>
        public static bool AreNeighbours(int a, int b) => StarMap.AreRingNeighbours(a, b, StationCount);

        /// <summary>Model yüklendiyse <c>true</c>.</summary>
        public bool IsReady => _ready;

        /// <summary>
        /// İstasyonları haritadaki konumlarına yerleştirip görünümü kurar; HUD, <c>Awake</c> içinde bir kez çağırır. O(V²).
        /// </summary>
        public void Initialize(StarMap map)
        {
            for (int i = 0; i < StationCount; i++)
            {
                StarNode node = map.GetNodeAt(i);
                _positions[i] = new Vector2(node.MapX, node.MapY);
            }

            var prefab = Resources.Load<GameObject>("RouteMap/RouteMap");
            if (prefab == null)
            {
                Debug.LogError("[RouteMapView] Resources/RouteMap/RouteMap bulunamadı.");
                gameObject.SetActive(false);
                return;
            }

            transform.position = Origin;
            _ringGlowMaterial = CreateGlow(Resources.Load<Material>("RouteMap/Materials/RM_Cyan"));
            GameObject model = Instantiate(prefab, transform, false);

            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                string partName = part.name;
                if (partName == "BtnShort") _btnShort = part;
                else if (partName == "BtnSafe") _btnSafe = part;
                else if (partName == "BtnUndo") _btnUndo = part;
                else if (partName == "BtnChange") _btnChange = part;
                else if (partName == "Static") OpenFloor(part);
                else if (partName == "MarkerSpin") { _markerSpin = part.transform; ApplyRingGlow(part); }
                else if (partName == "Marker") _markerCore = part.transform;
                else if (partName.StartsWith("Station_")) Assign(_stations, partName, part);
                else if (partName.StartsWith("Select_")) { Assign(_selects, partName, part); ApplyRingGlow(part); }
                else if (partName.StartsWith("Safe_") || partName.StartsWith("Short_")) part.enabled = false;
            }

            for (int i = 0; i < StationCount; i++)
            {
                Vector2 delta = _positions[i] - ModelPositions[i];
                var offset = new Vector3(delta.x, 0f, delta.y);
                if (_selects[i] != null) _selects[i].transform.position += offset;
                ReplaceStationIcon(i, offset);
            }

            // Merkez ışını yerine yalnızca dönen halka, bulunulan istasyonu işaretler
            if (_markerCore != null) _markerCore.gameObject.SetActive(false);

            BuildLanes();

            var cameraObject = new GameObject("RouteMapCamera");
            cameraObject.transform.SetParent(transform, false);
            float radians = CameraElevation * Mathf.Deg2Rad;
            cameraObject.transform.localRotation = Quaternion.Euler(CameraElevation, 0f, 0f);
            Vector3 up = cameraObject.transform.localRotation * Vector3.up;
            cameraObject.transform.localPosition =
                (new Vector3(0f, Mathf.Sin(radians), -Mathf.Cos(radians)) * CameraDistance) + (up * 1.0f);

            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = false;
            _camera.nearClipPlane = 1f;
            _camera.farClipPlane = 120f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.04f, 0.06f, 0.09f);
            _camera.depth = 50f;

            // Uçuş ve istasyonla aynı parlama ayarları (sahnedeki Global Volume)
            _camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            _nebula = CorridorBackdropController.CreateNebula(cameraObject.transform, 1f, out _nebulaMesh);
            if (_nebula != null)
            {
                _nebula.localPosition = new Vector3(0f, 0f, NebulaDistance);
            }

            _ready = true;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Destroy(_safeDimMaterial);
            Destroy(_safeGlowMaterial);
            Destroy(_shortGlowMaterial);
            Destroy(_ringGlowMaterial);
            Destroy(_redLampMaterial);
            Destroy(_tealLampMaterial);
            Destroy(_nebulaMesh);
        }

        private void LateUpdate()
        {
            if (!_ready)
            {
                return;
            }

            // Kenarlardaki panel ve düğmeler dar ekranlarda da sığsın
            float halfHeight = Mathf.Max(9.6f, 16.6f / _camera.aspect);
            _camera.fieldOfView = 2f * Mathf.Atan(halfHeight / CameraDistance) * Mathf.Rad2Deg;
            if (_nebula != null)
            {
                float size = halfHeight * (NebulaDistance / CameraDistance);
                _nebula.localScale = new Vector3(size, size, 1f);
            }

            for (int i = 0; i < StationCount; i++)
            {
                if (_icons[i] != null)
                {
                    _icons[i].RotateAround(IconCenter(i), Vector3.up, SpinDegreesPerSecond * Time.unscaledDeltaTime);
                }
            }

            if (_markerSpin != null)
            {
                _markerSpin.RotateAround(_markerSpin.position, Vector3.up, 40f * Time.unscaledDeltaTime);
            }
        }

        /// <summary>Haritayı açar veya kapatır. O(1), 0 GC.</summary>
        public void SetVisible(bool visible)
        {
            if (_ready && gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }

        /// <summary>İstasyonun modelini gösterir veya gizler; gizliyken yeri yine tıklanabilir. O(model parçası), 0 GC.</summary>
        public void SetStationVisible(int index, bool visible)
        {
            if (!_ready || (uint)index >= StationCount)
            {
                return;
            }

            Renderer[] parts = _iconParts[index];
            if (parts == null)
            {
                if (_stations[index] != null) _stations[index].enabled = visible;
                return;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].enabled = visible;
            }
        }

        /// <summary>İstasyonun seçim halkasını açar veya kapatır. O(1), 0 GC.</summary>
        public void SetStationRing(int index, bool ring)
        {
            if (_ready && (uint)index < StationCount && _selects[index] != null)
            {
                _selects[index].enabled = ring;
            }
        }

        /// <summary>Bulunulan istasyonu dönen halkayla işaretler. O(1), 0 GC.</summary>
        public void SetCurrentStation(int index)
        {
            if (_ready && (uint)index < StationCount && _markerSpin != null)
            {
                _markerSpin.position = Origin + new Vector3(_positions[index].x, 0f, _positions[index].y);
            }
        }

        /// <summary>
        /// İki istasyon arasındaki hattı ayarlar. Döşeli güvenli (komşu) hatlar her zaman sönük görünür; kestirme hatlar
        /// yalnızca vurgulanınca görünür. O(1), 0 GC.
        /// </summary>
        public void SetLane(int a, int b, bool highlighted, bool built = true)
        {
            if (!_ready || a == b || (uint)a >= StationCount || (uint)b >= StationCount)
            {
                return;
            }

            Renderer lane = _lanes[(Mathf.Min(a, b) * StationCount) + Mathf.Max(a, b)];
            if (lane == null)
            {
                return;
            }

            if (AreNeighbours(a, b))
            {
                lane.enabled = built;
                lane.sharedMaterial = highlighted ? _safeGlowMaterial : _safeDimMaterial;
            }
            else
            {
                lane.enabled = highlighted && built;
            }
        }

        /// <summary>Ekran noktasındaki (piksel) düğme veya istasyonu bulur. O(1), 0 GC.</summary>
        public RouteMapHit HitTest(Vector2 screenPoint, out int stationIndex)
        {
            stationIndex = -1;
            if (!_ready)
            {
                return RouteMapHit.None;
            }

            if (Contains(_btnShort, screenPoint)) return RouteMapHit.ShortRoute;
            if (Contains(_btnSafe, screenPoint)) return RouteMapHit.SafeRoute;
            if (Contains(_btnUndo, screenPoint)) return RouteMapHit.Undo;
            if (Contains(_btnChange, screenPoint)) return RouteMapHit.ChangeLast;

            for (int i = 0; i < StationCount; i++)
            {
                if (_stations[i] == null)
                {
                    continue;
                }

                Vector3 center = _camera.WorldToScreenPoint(_stations[i].bounds.center);
                float radius = _camera.pixelHeight * 0.065f;
                if (((Vector2)center - screenPoint).sqrMagnitude <= radius * radius)
                {
                    stationIndex = i;
                    return RouteMapHit.Station;
                }
            }

            return RouteMapHit.None;
        }

        /// <summary>İstasyonun adının yazılacağı IMGUI noktası (sol üst köken). O(1), 0 GC.</summary>
        public Vector2 StationLabelPoint(int index)
        {
            if (!_ready || (uint)index >= StationCount || _stations[index] == null)
            {
                return Vector2.zero;
            }

            return ToGui(IconCenter(index) + (_camera.transform.up * -1.45f));
        }

        /// <summary>İstasyonun ortasının IMGUI noktası (sol üst köken). O(1), 0 GC.</summary>
        public Vector2 StationCenterPoint(int index)
            => _ready && (uint)index < StationCount ? ToGui(IconCenter(index)) : Vector2.zero;

        /// <summary>
        /// Haritaya göre verilen kutunun (x, yükseklik, derinlik) ekrandaki IMGUI dikdörtgenini (piksel, sol üst köken)
        /// döndürür. O(1), 0 GC.
        /// </summary>
        public Rect ScreenRect(Vector3 min, Vector3 max)
        {
            if (!_ready)
            {
                return new Rect(0f, 0f, 0f, 0f);
            }

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector2 point = ToGui(transform.position + local);
                minX = Mathf.Min(minX, point.x);
                maxX = Mathf.Max(maxX, point.x);
                minY = Mathf.Min(minY, point.y);
                maxY = Mathf.Max(maxY, point.y);
            }

            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        /// <summary>Vurgulu güvenli hat rengi (açıklama kutusu için). O(1).</summary>
        public Color SafeLaneColor => _safeMaterial != null ? _safeMaterial.color : new Color(0.45f, 0.85f, 0.68f, 1f);

        /// <summary>Sönük güvenli hat rengi. O(1).</summary>
        public Color DimLaneColor => _safeDimMaterial != null ? _safeDimMaterial.color : new Color(0.16f, 0.3f, 0.24f, 1f);

        /// <summary>Kestirme hat rengi. O(1).</summary>
        public Color ShortLaneColor => _shortMaterial != null ? _shortMaterial.color : new Color(0.85f, 0.25f, 0.2f, 1f);

        private Vector2 ToGui(Vector3 world)
        {
            if (!_ready)
            {
                return Vector2.zero;
            }

            Vector3 screen = _camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        private bool Contains(Renderer button, Vector2 screenPoint)
        {
            if (button == null)
            {
                return false;
            }

            Bounds bounds = button.bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;

            for (int corner = 0; corner < 8; corner++)
            {
                var world = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector3 screen = _camera.WorldToScreenPoint(world);
                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
                minY = Mathf.Min(minY, screen.y);
                maxY = Mathf.Max(maxY, screen.y);
            }

            return screenPoint.x >= minX && screenPoint.x <= maxX && screenPoint.y >= minY && screenPoint.y <= maxY;
        }

        private static void Assign(Renderer[] target, string partName, Renderer part)
        {
            int number = partName[partName.Length - 1] - '1';
            if ((uint)number < StationCount)
            {
                target[number] = part;
            }
        }

        /// <summary>Haritanın opak zeminini camlaştırır; arkadaki uzay görünür. Yalnızca <c>Awake</c>. O(n).</summary>
        private static void OpenFloor(Renderer floor)
        {
            Material[] materials = floor.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null && (materials[i].name == "RM_Base" || materials[i].name == "RM_Tile"))
                {
                    var glass = Resources.Load<Material>("RouteMap/Space/" + materials[i].name + "Glass");
                    materials[i] = glass != null ? glass : materials[i];
                }
            }

            floor.sharedMaterials = materials;
        }

        private void ApplyRingGlow(Renderer ring)
        {
            if (_ringGlowMaterial != null)
            {
                ring.sharedMaterial = _ringGlowMaterial;
            }
        }

        /// <summary>Ortak malzemeye dokunmadan parlayan bir kopya üretir. Yalnızca <c>Awake</c>. O(1).</summary>
        private static Material CreateGlow(Material source)
        {
            if (source == null)
            {
                return null;
            }

            Color color = source.color * LineGlow;
            color.a = 1f;
            return new Material(source) { color = color };
        }

        /// <summary>Simgedeki kırmızı/turkuaz lambaları parlayan kopyalarıyla değiştirir. Yalnızca <c>Awake</c>. O(n).</summary>
        private void LightLamps(Renderer icon)
        {
            Material[] materials = icon.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null)
                {
                    continue;
                }

                if (materials[i].name == "Mat_Station_RedGlow")
                {
                    _redLampMaterial = _redLampMaterial != null ? _redLampMaterial : CreateLamp(materials[i]);
                    materials[i] = _redLampMaterial;
                }
                else if (materials[i].name == "Mat_Station_TealGlow")
                {
                    _tealLampMaterial = _tealLampMaterial != null ? _tealLampMaterial : CreateLamp(materials[i]);
                    materials[i] = _tealLampMaterial;
                }
            }

            icon.sharedMaterials = materials;
        }

        private static Material CreateLamp(Material source)
        {
            var lamp = new Material(source);
            Color light = source.GetColor("_BaseColor").linear * LampGlow;
            light.a = 1f;
            lamp.SetColor("_EmissionColor", light);
            return lamp;
        }

        /// <summary>Haritadaki genel simgeyi, istasyonun oyundaki modelinin küçüğüyle değiştirir.</summary>
        private void ReplaceStationIcon(int index, Vector3 offset)
        {
            const float IconSize = 2.4f;

            var prefab = Resources.Load<GameObject>(StationBackdrop.ResourcePath(index));
            if (prefab == null)
            {
                if (_stations[index] != null) _stations[index].transform.position += offset;
                return;
            }

            GameObject icon = Instantiate(prefab, transform, false);
            Renderer model = icon.GetComponentInChildren<Renderer>();
            Vector3 size = model.bounds.size;
            icon.transform.localScale *= IconSize / Mathf.Max(size.x, size.z);

            icon.transform.position += IconCenter(index) - model.bounds.center;
            _icons[index] = icon.transform;
            _iconParts[index] = icon.GetComponentsInChildren<Renderer>();

            if (_stations[index] != null) _stations[index].enabled = false;
            _stations[index] = model;
            LightLamps(model);
        }

        /// <summary>Güvenli (düz) ve kestirme (kesikli) hat ağlarını bir kez üretir. O(V²).</summary>
        private void BuildLanes()
        {
            _safeMaterial = Resources.Load<Material>("RouteMap/Materials/RM_Safe");
            _shortMaterial = Resources.Load<Material>("RouteMap/Materials/RM_Risk");
            if (_safeMaterial == null || _shortMaterial == null)
            {
                Debug.LogError("[RouteMapView] Hat materyalleri yok: 'Last Lifeline/Vagon Modellerini Kur' çalıştırın.");
                return;
            }

            _safeGlowMaterial = CreateGlow(_safeMaterial);
            _shortGlowMaterial = CreateGlow(_shortMaterial);
            _safeDimMaterial = new Material(_safeMaterial);
            Color dim = _safeMaterial.color * 0.35f;
            dim.a = 1f;
            _safeDimMaterial.color = dim;

            for (int a = 0; a < StationCount; a++)
            {
                for (int b = a + 1; b < StationCount; b++)
                {
                    bool safe = AreNeighbours(a, b);
                    var lane = new GameObject(safe ? "SafeLane" : "ShortLane");
                    lane.transform.SetParent(transform, false);
                    lane.AddComponent<MeshFilter>().sharedMesh = BuildStrip(_positions[a], _positions[b], !safe);
                    var meshRenderer = lane.AddComponent<MeshRenderer>();
                    meshRenderer.sharedMaterial = safe ? _safeDimMaterial : _shortGlowMaterial;
                    meshRenderer.enabled = safe;
                    _lanes[(a * StationCount) + b] = meshRenderer;
                }
            }
        }

        private static Mesh BuildStrip(Vector2 from, Vector2 to, bool dashed)
        {
            // İstasyon modellerinin içine girmemesi için uçlardan 1.2 birim kısaltılır
            const float Margin = 1.2f;
            const float Width = 0.18f;

            var start = new Vector3(from.x, 0.55f, from.y);
            var end = new Vector3(to.x, 0.55f, to.y);
            Vector3 direction = (end - start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction) * (Width * 0.5f);
            float length = Vector3.Distance(start, end) - (Margin * 2f);
            float dash = dashed ? 0.45f : length;
            float gap = dashed ? 0.3f : 0f;
            int count = dashed ? Mathf.Max(1, Mathf.CeilToInt(length / (dash + gap))) : 1;

            var vertices = new Vector3[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                float d0 = Margin + (i * (dash + gap));
                float d1 = Mathf.Min(d0 + dash, Margin + length);
                Vector3 p = start + (direction * d0);
                Vector3 q = start + (direction * d1);
                int v = i * 4;
                int t = i * 6;
                vertices[v] = p - side;
                vertices[v + 1] = q - side;
                vertices[v + 2] = q + side;
                vertices[v + 3] = p + side;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
