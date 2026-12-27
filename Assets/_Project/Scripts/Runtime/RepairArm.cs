using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Yardım gemisinin yük vagonundaki iki robot kol. Her kol iki eklemlidir; biri vagonu yakın yandan, öbürü üstünden aşıp
    /// uzak yandan tutar. Yalnızca görseldir. Katman: <c>Game.Runtime</c>. Kurulum bir kez yapılır; hareket O(1), 0 GC.
    /// </summary>
    public sealed class RepairArm
    {
        public const string GripperName = "RepairGripper";
        public const int Count = 2;

        private const string LinkMaterial = "Stations/Repair/Repair_SC_HullLight";
        private const string JointMaterial = "Stations/Repair/Repair_SC_Dark";
        private const string FingerMaterial = "Stations/Repair/Repair_SC_HullMid";
        private const string LightMaterial = "Stations/Repair/Repair_SC_Glow";
        private const float ShoulderHeight = 0.32f;
        private const float SideDistance = 0.6f;
        private const float AlongDistance = 0.42f;
        private const float ParkedAcross = 1.25f;
        private const float ParkedHeight = 1.3f;
        private const float HoverHeight = 1.5f;
        private const float GripHeight = 0.62f;
        private const float FingerLength = 0.56f;

        // Uzanmanın bu payına kadar bilek vagonun üstüne gider, sonra yanına iner
        private const float HoverShare = 0.72f;

        private sealed class Arm
        {
            public TwoBoneArm Bones;
            public Vector3 Shoulder;
            public float Across;
            public float Side;
            public Transform Upper;
            public Transform Lower;
            public Transform Elbow;
            public Transform Gripper;
        }

        private readonly Transform _parent;
        private readonly float _reachSeconds;
        private readonly Arm[] _arms = new Arm[Count];
        private float _reach;

        /// <param name="parent">Geminin kökü; yerel +X trene, +Z geminin önüne bakar.</param>
        /// <param name="mount">Kolların oturduğu nokta (vagonun üstü).</param>
        /// <param name="lane">Geminin trene uzaklığı (m).</param>
        /// <param name="reachSeconds">Kolların uzanma süresi (sn).</param>
        public RepairArm(Transform parent, Vector3 mount, float lane, float reachSeconds)
        {
            _parent = parent;
            _reachSeconds = Mathf.Max(0.01f, reachSeconds);
            _arms[0] = BuildArm(mount + new Vector3(0f, 0f, AlongDistance), lane - SideDistance, -1f, 2.2f);
            _arms[1] = BuildArm(mount - new Vector3(0f, 0f, AlongDistance), lane + SideDistance, 1f, 2.75f);
            Pose();
        }

        /// <summary>İki kol da vagonu tutuyor mu; kaynak yalnızca o zaman yapılır.</summary>
        public bool IsGripping => _reach >= 1f;

        /// <summary>Kol ucunun vagona değdiği nokta (dünya). O(1), 0 GC.</summary>
        public Vector3 GripPoint(int arm)
            => _arms[arm].Gripper.TransformPoint(new Vector3(-_arms[arm].Side * 0.08f, -FingerLength + 0.1f, 0f));

        /// <summary>Kolları hemen toplar; gemi görünmeden önce çağrılır.</summary>
        public void Park()
        {
            _reach = 0f;
            Pose();
        }

        /// <summary>Kolları vagona uzatır veya toplar. O(1), 0 GC.</summary>
        public void Animate(bool working, float deltaTime)
        {
            float target = working ? 1f : 0f;
            if (_reach != target)
            {
                _reach = Mathf.MoveTowards(_reach, target, deltaTime / _reachSeconds);
                Pose();
            }
        }

        private void Pose()
        {
            float travel = Mathf.SmoothStep(0f, 1f, _reach / HoverShare);
            float drop = Mathf.SmoothStep(0f, 1f, (_reach - HoverShare) / (1f - HoverShare));
            for (int i = 0; i < Count; i++)
            {
                Arm arm = _arms[i];
                float x = Mathf.Lerp(ParkedAcross, arm.Across, travel);
                float y = Mathf.Lerp(Mathf.Lerp(ParkedHeight, HoverHeight, travel), GripHeight, drop);
                arm.Bones.Solve(arm.Shoulder.x, arm.Shoulder.y, ref x, ref y, out float elbowX, out float elbowY);

                var elbow = new Vector3(elbowX, elbowY, arm.Shoulder.z);
                var wrist = new Vector3(x, y, arm.Shoulder.z);
                Aim(arm.Upper, arm.Shoulder, elbow);
                Aim(arm.Lower, elbow, wrist);
                arm.Elbow.localPosition = elbow;
                arm.Gripper.localPosition = wrist;
            }
        }

        private static void Aim(Transform link, Vector3 from, Vector3 to)
        {
            link.localPosition = from;
            link.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }

        private Arm BuildArm(Vector3 mount, float across, float side, float length)
        {
            var link = Resources.Load<Material>(LinkMaterial);
            var joint = Resources.Load<Material>(JointMaterial);
            var finger = Resources.Load<Material>(FingerMaterial);
            var glow = Resources.Load<Material>(LightMaterial);
            Quaternion axle = Quaternion.Euler(90f, 0f, 0f); // silindirin ekseni geminin boyuna

            var arm = new Arm
            {
                Bones = new TwoBoneArm(length, length),
                Shoulder = mount + new Vector3(0f, ShoulderHeight, 0f),
                Across = across,
                Side = side,
            };

            Part(_parent, PrimitiveType.Cylinder, joint, mount + new Vector3(0f, 0.1f, 0f), Quaternion.identity, new Vector3(0.48f, 0.12f, 0.48f));
            Part(_parent, PrimitiveType.Cylinder, joint, arm.Shoulder, axle, new Vector3(0.34f, 0.17f, 0.34f));

            // Üst kol iki paralel çubuk, alt kol tek çubuktur
            arm.Upper = Pivot("RepairUpperArm", _parent);
            Part(arm.Upper, PrimitiveType.Cube, link, new Vector3(length * 0.5f, 0f, 0.1f), Quaternion.identity, new Vector3(length, 0.17f, 0.07f));
            Part(arm.Upper, PrimitiveType.Cube, link, new Vector3(length * 0.5f, 0f, -0.1f), Quaternion.identity, new Vector3(length, 0.17f, 0.07f));
            arm.Lower = Pivot("RepairLowerArm", _parent);
            Part(arm.Lower, PrimitiveType.Cube, link, new Vector3(length * 0.5f, 0f, 0f), Quaternion.identity, new Vector3(length, 0.14f, 0.12f));
            arm.Elbow = Pivot("RepairElbow", _parent);
            Part(arm.Elbow, PrimitiveType.Cylinder, joint, Vector3.zero, axle, new Vector3(0.3f, 0.18f, 0.3f));
            Part(arm.Elbow, PrimitiveType.Cylinder, glow, Vector3.zero, axle, new Vector3(0.16f, 0.2f, 0.16f));

            arm.Gripper = Pivot(GripperName, _parent);
            Part(arm.Gripper, PrimitiveType.Cylinder, joint, Vector3.zero, axle, new Vector3(0.24f, 0.15f, 0.24f));
            Part(arm.Gripper, PrimitiveType.Cube, joint, new Vector3(0f, -0.15f, 0f), Quaternion.identity, new Vector3(0.1f, 0.3f, 0.08f));
            for (int i = -1; i <= 1; i += 2)
            {
                var knuckle = new Vector3(side * 0.08f, -0.32f, i * 0.2f);
                Bar(arm.Gripper, finger, new Vector3(0f, 0f, i * 0.12f), knuckle, 0.1f);
                Bar(arm.Gripper, finger, knuckle, new Vector3(0f, -FingerLength, i * 0.2f), 0.09f);
                Part(arm.Gripper, PrimitiveType.Cube, joint, new Vector3(-side * 0.04f, -FingerLength, i * 0.2f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.12f));
            }

            return arm;
        }

        private static void Bar(Transform parent, Material material, Vector3 from, Vector3 to, float width)
        {
            Vector3 step = to - from;
            Part(parent, PrimitiveType.Cube, material, (from + to) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, step.normalized), new Vector3(width, step.magnitude, width));
        }

        private static Transform Pivot(string name, Transform parent)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            return pivot;
        }

        private static void Part(Transform parent, PrimitiveType shape, Material material, Vector3 position, Quaternion rotation, Vector3 size)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Object.Destroy(part.GetComponent<Collider>());
            if (material != null)
            {
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            Transform transform = part.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localRotation = rotation;
            transform.localScale = size;
        }
    }
}
