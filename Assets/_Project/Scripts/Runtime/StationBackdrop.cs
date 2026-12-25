using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Kenetliyken görünen istasyon modeli. Her istasyonun kendi modeli vardır; hepsi
    /// <c>Resources/Stations</c> altından yalnızca <c>Awake</c> içinde bir kez yüklenir.
    /// Katman: <c>Game.Runtime</c>. <c>Show</c>/<c>Hide</c> O(1) (6 istasyon), 0 GC.
    /// </summary>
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

        private readonly GameObject[] _models = new GameObject[6];
        // Ölçeklenmiş modellerin, bu nesnenin merkezine göre sınırları
        private readonly Bounds[] _bounds = new Bounds[6];
        private CorridorCameraFollow _follow;
        private readonly bool[] _anchored = new bool[6];
        private ShipChainController _chain;
        private Transform _hull;
        private float _scale = DefaultScale;
        private Vector3 _shipPosition;
        private float _trainOffset;
        private int _shown = -1;
        private GameObject _planet;
        private Mesh _planetMesh;

        /// <summary>İstasyonun (0 tabanlı) model yolu; rota haritası da aynı modeli kullanır. O(1).</summary>
        public static string ResourcePath(int index) => ResourcePaths[index];

        private void Awake()
        {
            Camera view = Camera.main;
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
                    ApplyStationMaterials(_models[i], MaterialSets[i]);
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
        /// İstasyon kimliğine ait modeli, peron kenarı trenin hemen arkasında ve vagon tabanı hizasında olacak şekilde
        /// gösterir; gövde geriye ve yukarı uzanır. O(n), 0 GC.
        /// </summary>
        public void Show(Vector3 shipPosition, int stationNodeId)
        {
            int index = stationNodeId - 1;
            for (int i = 0; i < _models.Length; i++)
            {
                if (_models[i] != null)
                {
                    _models[i].SetActive(i == index);
                }
            }

            gameObject.SetActive(true);
            if ((uint)index >= _models.Length || _models[index] == null)
            {
                return;
            }

            _shown = index;
            _shipPosition = shipPosition;
            _trainOffset = MeasureTrainOffset();
            Place();
        }

        // Vagon alınıp satıldıkça istasyon trenin ortasında kalır
        private void LateUpdate()
        {
            if (_shown < 0 || !_anchored[_shown])
            {
                return;
            }

            float offset = MeasureTrainOffset();
            if (Mathf.Abs(offset - _trainOffset) > 0.05f)
            {
                _trainOffset = offset;
                Place();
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

        private void Place()
        {
            Vector3 min = _bounds[_shown].min;
            Vector3 max = _bounds[_shown].max;
            Vector3 position;
            if (_anchored[_shown])
            {
                PlatformAnchor anchor = Anchors[_shown];
                position = new Vector3(
                    _shipPosition.x + _trainOffset - (anchor.X * _scale),
                    _shipPosition.y - WagonBottom - (anchor.Top * _scale),
                    _shipPosition.z + PlatformGap - (anchor.Edge * _scale));
            }
            else
            {
                float drop = Mathf.Max(0f, max.y + DepthBelowTrain);
                float back = ScreenGap + (BackPerDrop * Mathf.Max(0f, drop - min.y)) - min.z;
                position = new Vector3(_shipPosition.x + CenterOffsetX, _shipPosition.y - drop, _shipPosition.z + back);
            }

            transform.position = position;
            if (_follow != null)
            {
                _follow.SetStation(position + min, position + max);
            }
        }

        /// <summary>İstasyonu gizler.</summary>
        public void Hide()
        {
            _shown = -1;
            gameObject.SetActive(false);
            if (_follow != null)
            {
                _follow.ClearStation();
            }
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

        private GameObject CreateStation(string resourcePath)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[StationBackdrop] Istasyon modeli bulunamadi: " + resourcePath, this);
                return null;
            }

            return Instantiate(prefab, transform, false);
        }
    }
}
