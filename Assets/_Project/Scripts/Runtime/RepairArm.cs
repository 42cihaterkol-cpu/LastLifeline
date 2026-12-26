using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Acil yardım gemisinin yük vagonundaki tamir kolu: direk, uzanan kol ve ucunda mavi kaynak ışığı. Yalnızca görseldir.
    /// Katman: <c>Game.Runtime</c>. Kurulum bir kez yapılır; hareket O(1), 0 GC.
    /// </summary>
    public sealed class RepairArm
    {
        private const string BodyMaterial = "Stations/Repair/Repair_SC_HullLight";
        private const string JointMaterial = "Stations/Repair/Repair_SC_Dark";
        private const string TorchMaterial = "Stations/Repair/Repair_SC_Glow";
        private const float MastHeight = 0.7f;
        private const float ParkedYaw = 90f;
        private const float TurnDegreesPerSecond = 120f;
        private const float SwingDegrees = 9f;
        private const float SwingSpeed = 5f;
        private const float FlickerSpeed = 31f;
        private const float TorchSize = 0.34f;

        private readonly Transform _boom;
        private readonly Transform _torch;
        private float _yaw = ParkedYaw;

        /// <param name="parent">Geminin kökü; yerel ileri yönü geminin önüdür.</param>
        /// <param name="mount">Kolun oturduğu nokta (vagonun üstü).</param>
        /// <param name="reach">Kolun trene doğru uzunluğu (m).</param>
        public RepairArm(Transform parent, Vector3 mount, float reach)
        {
            var body = Resources.Load<Material>(BodyMaterial);
            var joint = Resources.Load<Material>(JointMaterial);
            var torch = Resources.Load<Material>(TorchMaterial);

            Block(parent, joint, mount + new Vector3(0f, MastHeight * 0.5f, 0f), new Vector3(0.36f, MastHeight, 0.36f));
            _boom = new GameObject("RepairBoom").transform;
            _boom.SetParent(parent, false);
            _boom.localPosition = mount + new Vector3(0f, MastHeight, 0f);

            // Kol yerel +X boyunca uzanır: gemi yan şeritteyken tren o taraftadır
            Block(_boom, body, new Vector3(reach * 0.5f, 0f, 0f), new Vector3(reach, 0.18f, 0.18f));
            Block(_boom, joint, new Vector3(reach, -0.18f, 0f), new Vector3(0.24f, 0.5f, 0.24f));
            _torch = Block(_boom, torch, new Vector3(reach, -0.5f, 0f), Vector3.one * TorchSize);
            _torch.gameObject.SetActive(false);
            ApplyYaw();
        }

        /// <summary>Kolu trene açar veya vagonun üstüne kapatır; çalışırken kol sallanır, kaynak ışığı titrer.</summary>
        public void Animate(bool working, float time, float deltaTime)
        {
            float target = working ? Mathf.Sin(time * SwingSpeed) * SwingDegrees : ParkedYaw;
            _yaw = Mathf.MoveTowards(_yaw, target, TurnDegreesPerSecond * deltaTime);
            ApplyYaw();
            if (_torch.gameObject.activeSelf != working)
            {
                _torch.gameObject.SetActive(working);
            }

            if (working)
            {
                _torch.localScale = Vector3.one * (TorchSize * (0.75f + (0.25f * Mathf.Sin(time * FlickerSpeed))));
            }
        }

        private void ApplyYaw() => _boom.localRotation = Quaternion.Euler(0f, _yaw, 0f);

        private static Transform Block(Transform parent, Material material, Vector3 position, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(block.GetComponent<Collider>());
            if (material != null)
            {
                block.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            Transform transform = block.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localScale = size;
            return transform;
        }
    }
}
