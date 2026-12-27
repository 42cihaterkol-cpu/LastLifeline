using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Yakıt tankerinin borusu: vagonun üstündeki direkten çıkar, kokpitin tepesine uzanır; bağlanınca ucunda mavi ışık
    /// yanar. Yalnızca görseldir, ne zaman bağlı olduğunu <see cref="FuelRescue"/> bilir. Katman: <c>Game.Runtime</c>.
    /// <para>Kurulum bir kez yapılır (O(parça)); hareket O(parça), 0 GC.</para>
    /// </summary>
    public sealed class FuelHose
    {
        public const string NozzleName = "FuelNozzle";

        private const string HoseMaterial = "Stations/Fuel/Fuel_SC_HullMid";
        private const string MetalMaterial = "Stations/Fuel/Fuel_SC_HullLight";
        private const string LightMaterial = "Stations/Repair/Repair_SC_Glow";
        private const int SegmentCount = 14;
        private const float MastHeight = 0.55f;
        private const float HoseWidth = 0.17f;
        private const float Arch = 1.1f;
        private const float NozzleHeight = 0.3f;

        // Kokpit modelinin orta noktasındaki üst yüzeyi
        private const float CockpitTop = 0.57f;

        private readonly Transform[] _segments = new Transform[SegmentCount];
        private readonly Transform _nozzle;
        private readonly GameObject _light;
        private readonly FuelHoseCurve _curve;
        private readonly Vector3 _origin;
        private float _shown = -1f;

        /// <param name="parent">Tankerin kökü; yerel +X trene bakar.</param>
        /// <param name="mount">Direğin oturduğu nokta (vagonun üstü).</param>
        /// <param name="reach">Trene uzaklık (m).</param>
        public FuelHose(Transform parent, Vector3 mount, float reach)
        {
            var hose = Resources.Load<Material>(HoseMaterial);
            var metal = Resources.Load<Material>(MetalMaterial);
            var glow = Resources.Load<Material>(LightMaterial);
            _origin = new Vector3(mount.x, 0f, mount.z);
            _curve = new FuelHoseCurve(reach, mount.y + MastHeight, CockpitTop + NozzleHeight, Arch);

            Part(parent, "FuelMast", PrimitiveType.Cylinder, metal,
                mount + new Vector3(0f, MastHeight * 0.5f, 0f), new Vector3(0.3f, MastHeight * 0.5f, 0.3f));
            for (int i = 0; i < SegmentCount; i++)
            {
                _segments[i] = Part(parent, "FuelHose", PrimitiveType.Capsule, hose, Vector3.zero, Vector3.one);
            }

            _nozzle = new GameObject(NozzleName).transform;
            _nozzle.SetParent(parent, false);
            Part(_nozzle, "Coupling", PrimitiveType.Cylinder, metal,
                new Vector3(0f, -NozzleHeight * 0.5f, 0f), new Vector3(0.32f, NozzleHeight * 0.5f, 0.32f));
            _light = Part(_nozzle, "Light", PrimitiveType.Cylinder, glow, new Vector3(0f, -NozzleHeight * 0.4f, 0f), new Vector3(0.4f, 0.04f, 0.4f)).gameObject;
            SetExtension(0f, connected: false);
        }

        /// <summary>Boruyu uzatır veya toplar. O(parça), 0 GC.</summary>
        /// <param name="extension">0 toplu, 1 kokpite bağlı.</param>
        /// <param name="connected">Bağlantı ışığı yansın mı.</param>
        public void SetExtension(float extension, bool connected)
        {
            if (_light.activeSelf != connected)
            {
                _light.SetActive(connected);
            }

            if (Mathf.Approximately(extension, _shown))
            {
                return;
            }

            bool wasOut = _shown > 0f;
            bool isOut = extension > 0f;
            if (_shown < 0f || wasOut != isOut)
            {
                _nozzle.gameObject.SetActive(isOut);
                for (int i = 0; i < SegmentCount; i++)
                {
                    _segments[i].gameObject.SetActive(isOut);
                }
            }

            _shown = extension;
            Vector3 from = PointAt(0f);
            for (int i = 0; i < SegmentCount; i++)
            {
                Vector3 to = PointAt(extension * (i + 1) / SegmentCount);
                Vector3 step = to - from;
                float length = step.magnitude;
                _segments[i].localPosition = (from + to) * 0.5f;
                if (length > 0.0001f)
                {
                    _segments[i].localRotation = Quaternion.FromToRotation(Vector3.up, step / length);
                }

                // Kapsülün boyu 2 birimdir; uçları komşusuna girsin diye boru kalınlığı kadar uzun
                _segments[i].localScale = new Vector3(HoseWidth, (length + HoseWidth) * 0.5f, HoseWidth);
                from = to;
            }

            _nozzle.localPosition = from;
        }

        private Vector3 PointAt(float t)
        {
            _curve.PointAt(t, out float across, out float height);
            return _origin + new Vector3(across, height, 0f);
        }

        private static Transform Part(Transform parent, string name, PrimitiveType shape, Material material, Vector3 position, Vector3 size)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = name;
            Object.Destroy(part.GetComponent<Collider>());
            if (material != null)
            {
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            Transform transform = part.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localScale = size;
            return transform;
        }
    }
}
