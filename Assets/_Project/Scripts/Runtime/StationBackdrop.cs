using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// İstasyon modelleri. Her istasyonun kendi modeli ve kendi yeri vardır; hepsi <c>Resources/Stations</c> altından
    /// yalnızca <c>Awake</c> içinde bir kez yüklenir. Kalkılan ve gidilen istasyon aynı anda durabilir; görünen istasyonun
    /// yerinden oynamaması kuralı <see cref="StationPlacement"/> içindedir. Katman: <c>Game.Runtime</c>. 0 GC.
    /// <para><see cref="DefaultExecutionOrder"/> (<c>210</c>): görünürlük, kamera (<c>200</c>) yerini aldıktan sonra ölçülür.</para>
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class StationBackdrop : MonoBehaviour
    {
        private const float CenterOffsetX = -6f;
        // Modelin en üst noktası trenin bu kadar altında kalır
        private const float DepthBelowTrain = 1.5f;
        // Ekranda tren ile istasyon arasında kalan boşluk
        private const float ScreenGap = 3f;
        // Aşağı indirilen her metre için geriye kaydırma (perspektif payı dahil)
        private const float BackPerDrop = 1.15f;
        private const float DefaultScale = 2.5f;
        // Vagon modelinin tabanı ve yarı genişliği (+ küçük pay): peron bu hizaya oturur
        private const float WagonBottom = 0.4f;
        private const float PlatformGap = 0.6f;
        // Yerleşmiş istasyon bundan küçük farklar için oynatılmaz: en uzun trende orta en çok 13,75 kayar, en kısa etap 126'dır
        private const float SamePlaceDistance = 20f;

        // Ceres Outpost'un arkasındaki cüce gezegen (Docs/gorsel-stil.md)
        private const string PlanetMaterialPath = "Stations/Ceres/Ceres_Planet";
        private const float PlanetHalfSize = 72f;
        // Kameranın sağ / yukarı / ileri yönlerinde, istasyon merkezine göre
        private static readonly Vector3 PlanetOffset = new Vector3(66f, 66f, 177f);

        /// <summary>Modelin peron kenarı (ölçeksiz): boy ekseninde orta, derinlik ve üst yüzey yüksekliği.</summary>
        private readonly struct PlatformAnchor
        {
            public readonly float X;
            public readonly float Edge;
            public readonly float Top;
            public readonly float Yaw;

            public PlatformAnchor(float x, float edge, float top, float yaw)
            {
                X = x;
                Edge = edge;
                Top = top;
                Yaw = yaw;
            }
        }

        // Sıra ResourcePaths ile aynıdır
        private static readonly PlatformAnchor[] Anchors =
        {
            new PlatformAnchor(-1f, 2.05f, 0.8f, 180f),
            new PlatformAnchor(0f, 1f, -0.3f, 0f),
            new PlatformAnchor(0f, 1f, -0.3f, 0f),
            new PlatformAnchor(0f, 1.95f, 0.9f, 180f),
            new PlatformAnchor(0f, 1f, -0.3f, 0f),
            new PlatformAnchor(0f, 1.95f, 0.9f, 180f),
        };

        // Ön tarafı trenin altında kalan yenilenmiş modeller; yoksa eski model trenin altında ve arkasında durur
        private static readonly string[] RenewedPaths =
        {
            "Stations/LL_Station_Dock", null, null, "Stations/LL_Station_Fuel", null, "Stations/LL_Station_Repair",
        };

        // Sıra, istasyon kimliğiyle aynıdır (1..6)
        private static readonly string[] ResourcePaths =
        {
            "Stations/Station_Dock",     // Alpha Dock
            "Stations/Station_Outpost",  // Ceres Outpost
            "Stations/Station_BioDome",  // Helios BioLab
            "Stations/Station_Fuel",     // Kepler Refinery
            "Stations/Station_Depot",    // Vega Colony
            "Stations/Station_Repair",   // Titan Relay
        };

        // Her istasyonun kendi malzeme klasörü (Resources/Stations/<ad>/<ad>_...); sıra ResourcePaths ile aynıdır
        private static readonly string[] MaterialSets = { "Dock", "Ceres", "BioDome", "Fuel", "Depot", "Repair" };

        // Her model kendi boş nesnesinin altındadır; yerini o nesne belirler
        private readonly GameObject[] _models = new GameObject[6];
        private readonly StationPlacement _places = new StationPlacement(6, SamePlaceDistance);
        private readonly Plane[] _viewPlanes = new Plane[6];
        // İstasyona yanaşacak kokpitin yeri; istasyon buna göre ortalanır
        private readonly float[] _dockX = new float[6];
        // Ölçeklenmiş modellerin, kendi nesnelerinin merkezine göre sınırları
        private readonly Bounds[] _bounds = new Bounds[6];
        // Modellerin taşlara değen yüzeyleri, kendi nesnelerine göre
        private readonly StationFootprint[] _footprints = new StationFootprint[6];
        private Camera _view;
        private float _viewMargin;
        private CorridorCameraFollow _follow;
        private readonly bool[] _anchored = new bool[6];
        private ShipChainController _chain;
        private Transform _hull;
        private float _scale = DefaultScale;
        private Vector3 _shipPosition;
        // Yanaşılan ama henüz yerleştirilmemiş istasyon; yoksa -1
        private int _docking = -1;
        private GameObject _planet;
        private Mesh _planetMesh;

        /// <summary>İstasyonun (0 tabanlı) model yolu; rota haritası da aynı modeli kullanır. O(1).</summary>
        public static string ResourcePath(int index) => ResourcePaths[index];

        /// <summary>Sahnede duran istasyonların taşlara engel olan yüzeyleri. O(1).</summary>
        public StationObstacles Obstacles { get; } = new StationObstacles(6);

        /// <summary>İstasyonun gizlenmeden önce ekran kenarından uzaklaşacağı payı ayarlar. O(1).</summary>
        public void Configure(float viewMargin) => _viewMargin = viewMargin;

        /// <summary>İstasyon (düğüm kimliği) şu an sahnede mi. O(1).</summary>
        public bool IsPlaced(int stationNodeId) => _places.IsPlaced(stationNodeId - 1);

        /// <summary>Sahnedeki istasyonun yol üzerindeki yeri. O(1).</summary>
        public float PositionOf(int stationNodeId) => _places.PositionOf(stationNodeId - 1);

        /// <summary>İstasyon şu an kameranın içinde mi (pay dahil). O(1), 0 GC.</summary>
        public bool IsSeen(int stationNodeId)
        {
            ReadViewPlanes();
            return IsPlaced(stationNodeId) && IsInView(stationNodeId - 1, PositionOf(stationNodeId));
        }

        private void Awake()
        {
            Camera view = Camera.main;
            _view = view;
            _follow = view != null ? view.GetComponent<CorridorCameraFollow>() : null;
            _scale = _follow != null ? _follow.StationScale : DefaultScale;
            _chain = FindAnyObjectByType<ShipChainController>();
            _hull = _chain != null ? _chain.transform : null;

            for (int i = 0; i < ResourcePaths.Length; i++)
            {
                bool renewed = RenewedPaths[i] != null && Resources.Load<GameObject>(RenewedPaths[i]) != null;
                _anchored[i] = RenewedPaths[i] == null || renewed;
                _models[i] = CreateStation(renewed ? RenewedPaths[i] : ResourcePaths[i]);
                if (_models[i] != null)
                {
                    if (_anchored[i])
                    {
                        _models[i].transform.localRotation =
                            Quaternion.Euler(0f, Anchors[i].Yaw, 0f) * _models[i].transform.localRotation;
                    }

                    _models[i].transform.localScale *= _scale;
                    _bounds[i] = MeasureBounds(_models[i]);
                    _footprints[i] = MeasureFootprint(_models[i], i);
                    ApplyStationMaterials(_models[i], MaterialSets[i]);
                    _models[i] = _models[i].transform.parent.gameObject;
                    _models[i].SetActive(false);
                }
            }

            CreatePlanet(view);
        }

        private void OnDestroy()
        {
            if (_planetMesh != null)
            {
                Destroy(_planetMesh);
                _planetMesh = null;
            }
        }

        /// <summary>
        /// İstasyonun malzemelerini <c>Resources/Stations/&lt;ad&gt;</c> altındaki kendi setiyle değiştirir; ortak
        /// malzemeler ve rota haritası etkilenmez. Yalnızca <c>Awake</c> içinde çağrılır. O(n).
        /// </summary>
        private static void ApplyStationMaterials(GameObject model, string setName)
        {
            string prefix = "Stations/" + setName + "/" + setName + "_";
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                    {
                        continue;
                    }

                    var replacement = Resources.Load<Material>(prefix + materials[i].name.Replace("Mat_", string.Empty));
                    if (replacement != null)
                    {
                        materials[i] = replacement;
                    }
                }

                part.sharedMaterials = materials;
            }
        }

        /// <summary>Uzak gezegeni kameraya sabit tek dörtgen olarak kurar; her zaman görünür. O(1).</summary>
        private void CreatePlanet(Camera view)
        {
            var material = Resources.Load<Material>(PlanetMaterialPath);
            if (material == null || view == null)
            {
                return;
            }

            _planetMesh = CorridorBackdropController.BuildScreenQuad("CeresPlanetMesh", PlanetHalfSize, PlanetHalfSize, 1f, 1f);
            // Yıldızların önünde, kılavuz çizgilerinin arkasında çizilir
            _planet = CorridorBackdropController.CreateBackdropObject("CeresPlanet", view.transform, _planetMesh, material, -1);
            _planet.transform.localPosition = PlanetOffset;
            _planet.transform.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Trenin yanaştığı istasyonu gösterir. İstasyon zaten buradaysa kıpırdamaz; oyunun başında ya da yeri tutmuyorsa
        /// aynı karede trenin yanına konur. Diğer istasyonlar ekrandan çıkınca kaldırılır. O(1), 0 GC.
        /// </summary>
        public void Dock(Vector3 shipPosition, int stationNodeId)
        {
            int index = stationNodeId - 1;
            for (int i = 0; i < _places.Count; i++)
            {
                if (i != index)
                {
                    _places.Release(i);
                }
            }

            if ((uint)index >= _models.Length || _models[index] == null)
            {
                return;
            }

            _shipPosition = shipPosition;
            _dockX[index] = shipPosition.x;
            _docking = index;
        }

        // Oyun açılırken vagonlar kendi Start'larında eklenir; tren ortası ancak ondan sonra, kamera yerini almadan ölçülür
        private void Update()
        {
            if (_docking < 0)
            {
                return;
            }

            int index = _docking;
            _docking = -1;
            _places.Dock(index, _dockX[index] + OffsetOf(index).x);
            Apply(index);
            if (_follow != null)
            {
                Vector3 position = PositionAt(index, _places.PositionOf(index));
                _follow.SetStation(position + _bounds[index].min, position + _bounds[index].max);
            }
        }

        /// <summary>
        /// Kalkış: gidilen istasyonu etabın sonuna, kalkılanın yanına ek olarak ister. İkisi de etap boyunca yerinde durur;
        /// Zaman Pusulası'yla geri dönülse de aynı yerdedirler. O(1), 0 GC.
        /// </summary>
        public void Depart(int destinationNodeId, float legLength)
        {
            int index = destinationNodeId - 1;
            if ((uint)index >= _models.Length || _models[index] == null)
            {
                return;
            }

            _dockX[index] = _shipPosition.x + legLength;
            _places.Request(index, _dockX[index] + OffsetOf(index).x);
        }

        // Yer değişiklikleri yalnızca oyuncu görmezken uygulanır
        private void LateUpdate()
        {
            if (_view == null)
            {
                return;
            }

            ReadViewPlanes();
            for (int i = 0; i < _models.Length; i++)
            {
                if (_models[i] == null)
                {
                    continue;
                }

                // Daha yerleşmemiş istasyon, trenin o anki ortasına göre istenir
                if (_places.IsWanted(i) && !_places.IsPlaced(i))
                {
                    _places.Request(i, _dockX[i] + OffsetOf(i).x);
                }

                if (_places.Step(i, IsInView(i, _places.PositionOf(i)), IsInView(i, _places.WantedPositionOf(i))))
                {
                    Apply(i);
                }
            }
        }

        private void ReadViewPlanes()
        {
            if (_view != null)
            {
                GeometryUtility.CalculateFrustumPlanes(_view, _viewPlanes);
            }
        }

        /// <summary>İstasyon bu yerde dursa kamera görür müydü (pay dahil). O(1), 0 GC.</summary>
        private bool IsInView(int index, float x)
        {
            Bounds bounds = _bounds[index];
            bounds.center += PositionAt(index, x);
            bounds.Expand(_viewMargin * 2f);
            return GeometryUtility.TestPlanesAABB(_viewPlanes, bounds);
        }

        private void Apply(int index)
        {
            _models[index].transform.position = PositionAt(index, _places.PositionOf(index));
            _models[index].SetActive(_places.IsPlaced(index));
            if (_places.IsPlaced(index))
            {
                Vector3 position = _models[index].transform.position;
                Obstacles.Place(index, _footprints[index], position.x, position.z);
            }
            else
            {
                Obstacles.Remove(index);
            }
        }

        /// <summary>Bağlı trenin ortasının kokpite göre <c>X</c> farkı. O(n), 0 GC.</summary>
        private float MeasureTrainOffset()
        {
            if (_chain == null || _chain.Chain == null)
            {
                return 0f;
            }

            float hullX = _hull.position.x;
            float minX = hullX;
            float maxX = hullX;
            for (var node = _chain.Chain.Attached.Head; node != null; node = node.Next)
            {
                float x = node.Value.Position.X;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
            }

            return ((minX + maxX) * 0.5f) - hullX;
        }

        private Vector3 PositionAt(int index, float x)
        {
            Vector3 offset = OffsetOf(index);
            return new Vector3(x, _shipPosition.y + offset.y, _shipPosition.z + offset.z);
        }

        /// <summary>
        /// İstasyonun yanaşan kokpite göre yeri: peron kenarı trenin hemen arkasında ve vagon tabanı hizasında, ortası
        /// trenin ortasında; eski modeller trenin altında ve arkasında durur. O(n), 0 GC.
        /// </summary>
        private Vector3 OffsetOf(int index)
        {
            if (_anchored[index])
            {
                PlatformAnchor anchor = Anchors[index];
                return new Vector3(
                    MeasureTrainOffset() - (anchor.X * _scale),
                    -WagonBottom - (anchor.Top * _scale),
                    PlatformGap - (anchor.Edge * _scale));
            }

            float drop = Mathf.Max(0f, _bounds[index].max.y + DepthBelowTrain);
            float back = ScreenGap + (BackPerDrop * Mathf.Max(0f, drop - _bounds[index].min.y)) - _bounds[index].min.z;
            return new Vector3(CenterOffsetX, -drop, back);
        }

        private Bounds MeasureBounds(GameObject model)
        {
            var total = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                Bounds bounds = part.bounds;
                bounds.center -= transform.position;
                if (first)
                {
                    total = bounds;
                    first = false;
                }
                else
                {
                    total.Encapsulate(bounds);
                }
            }

            return total;
        }

        /// <summary>
        /// Modelin üçgenlerinden, taşların uçtuğu yükseklikteki yüzeyini çıkarır. Model dosyasında Read/Write kapalıysa
        /// <c>null</c> döner ve taşlar o istasyondan geçer. Yalnızca <c>Awake</c>. O(model yüzeyi).
        /// </summary>
        private StationFootprint MeasureFootprint(GameObject model, int index)
        {
            Bounds bounds = _bounds[index];
            var footprint = new StationFootprint(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
            Transform holder = model.transform.parent;
            float height = OffsetOf(index).y;
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = part.sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                if (!mesh.isReadable)
                {
                    Debug.LogWarning("[StationBackdrop] Modelin Read/Write ayarı kapalı, taşlar istasyondan geçer: " + holder.name, this);
                    return null;
                }

                Matrix4x4 toHolder = holder.worldToLocalMatrix * part.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                var points = new ModelPoint[vertices.Length];
                for (int v = 0; v < vertices.Length; v++)
                {
                    Vector3 place = toHolder.MultiplyPoint3x4(vertices[v]);
                    points[v] = new ModelPoint(place.x, place.y + height, place.z);
                }

                int[] triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    footprint.AddTriangle(in points[triangles[t]], in points[triangles[t + 1]], in points[triangles[t + 2]]);
                }
            }

            return footprint;
        }

        private GameObject CreateStation(string resourcePath)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[StationBackdrop] Istasyon modeli bulunamadi: " + resourcePath, this);
                return null;
            }

            Transform holder = new GameObject(prefab.name).transform;
            holder.SetParent(transform, false);
            return Instantiate(prefab, holder, false);
        }
    }
}
